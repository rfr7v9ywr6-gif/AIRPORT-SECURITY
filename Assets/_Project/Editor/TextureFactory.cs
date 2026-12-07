using System.IO;
using UnityEditor;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 内装の質感（テクスチャ）を手続き的に作って PNG で保存する（有料アセットを使わない）。
    /// 色の模様（BaseMap）と凹凸（NormalMap）を作り、材質に設定する。作るのは無い場合だけ。
    /// </summary>
    public static class TextureFactory
    {
        const string Dir = "Assets/_Project/Textures";

        delegate (Color color, float height) Pixel(float u, float v);

        static float Hash(int x, int y, int seed) { unchecked { int h = x * 374761393 + y * 668265263 + seed * 982451653; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, seed), Hash(xi + 1, yi, seed), u), Mathf.Lerp(Hash(xi, yi + 1, seed), Hash(xi + 1, yi + 1, seed), u), v);
        }
        static float Fbm(float x, float y, int seed) { float s = 0, a = 0.5f; for (int i = 0; i < 4; i++) { s += Noise(x, y, seed + i) * a; x *= 2; y *= 2; a *= 0.5f; } return s; }
        /// <summary>周期 p で繰り返すノイズ（タイルの継ぎ目が出ない）</summary>
        static float TileFbm(float u, float v, float p, int seed)
        {
            float a = Fbm(u * p, v * p, seed), b = Fbm((u - 1) * p, v * p, seed), c = Fbm(u * p, (v - 1) * p, seed), d = Fbm((u - 1) * p, (v - 1) * p, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        static void Make(string name, int size, Pixel f, out Texture2D albedo, out Texture2D normal, float bump = 2f)
        {
            string ap = $"{Dir}/{name}.png", np = $"{Dir}/{name}_N.png";
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Project", "Textures");
            if (!File.Exists(ap) || !File.Exists(np))
            {
                var col = new Color[size * size]; var hgt = new float[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var (c, h) = f((x + 0.5f) / size, (y + 0.5f) / size);
                        col[y * size + x] = c; hgt[y * size + x] = h;
                    }
                var a = new Texture2D(size, size, TextureFormat.RGB24, false); a.SetPixels(col); a.Apply();
                var n = new Texture2D(size, size, TextureFormat.RGB24, false);
                var nc = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float l = hgt[y * size + (x + size - 1) % size], r = hgt[y * size + (x + 1) % size];
                        float d = hgt[((y + size - 1) % size) * size + x], u = hgt[((y + 1) % size) * size + x];
                        var nv = new Vector3((l - r) * bump, (d - u) * bump, 1f).normalized;
                        nc[y * size + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f);
                    }
                n.SetPixels(nc); n.Apply();
                File.WriteAllBytes(ap, a.EncodeToPNG()); File.WriteAllBytes(np, n.EncodeToPNG());
                Object.DestroyImmediate(a); Object.DestroyImmediate(n);
                AssetDatabase.ImportAsset(ap); AssetDatabase.ImportAsset(np);
                var ni = (TextureImporter)AssetImporter.GetAtPath(np);
                ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport();
                var ai = (TextureImporter)AssetImporter.GetAtPath(ap);
                ai.anisoLevel = 4; ai.SaveAndReimport();
            }
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
        }

        /// <summary>材質に模様と凹凸を付ける。tiling は 1 枚の模様を繰り返す回数</summary>
        static void Apply(Material m, Texture2D albedo, Texture2D normal, Vector2 tiling, float bumpScale = 1f)
        {
            if (m == null) return;
            m.SetTexture("_BaseMap", albedo); m.mainTexture = albedo;
            m.SetTextureScale("_BaseMap", tiling); m.mainTextureScale = tiling;
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            // 模様に色を付けたので、元の色は白に近づける（明るさは保つ）
            var c = m.GetColor("_BaseColor");
            float lum = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            m.SetColor("_BaseColor", Color.Lerp(c, Color.white * lum, 0.0f));
            EditorUtility.SetDirty(m);
        }

        /// <summary>入国・税関の検査場らしい、柄の入った赤いカーペット（1枚 1.2m 角）</summary>
        public static void ApplyRedCarpet(Material m)
        {
            Make("Carpet_Red2", 1024, (u, v) =>
            {
                // 毛足の細かなノイズ＋落ち着いた色の小柄（遠目に模様がうるさく見えないよう、明暗差を小さく）
                float pile = Hash(Mathf.FloorToInt(u * 1024), Mathf.FloorToInt(v * 1024), 21);
                float n = pile * 0.35f + TileFbm(u, v, 12, 22) * 0.65f;
                float cu = Mathf.Repeat(u * 4f, 1f) - 0.5f, cv = Mathf.Repeat(v * 4f, 1f) - 0.5f;
                float d = Mathf.Abs(cu) + Mathf.Abs(cv);
                float motif = Mathf.Clamp01((0.16f - d) * 40f), ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.33f) * 60f);
                float du = Mathf.Repeat(u * 4f + 0.5f, 1f) - 0.5f, dv = Mathf.Repeat(v * 4f + 0.5f, 1f) - 0.5f;
                float dot = Mathf.Clamp01((0.0035f - (du * du + dv * dv)) * 900f);
                var baseC = new Color(0.36f, 0.075f, 0.09f);
                var c = Color.Lerp(baseC, new Color(0.45f, 0.12f, 0.12f), motif);
                c = Color.Lerp(c, new Color(0.28f, 0.05f, 0.07f), ring * 0.8f);
                c = Color.Lerp(c, new Color(0.56f, 0.38f, 0.24f), dot * 0.75f);
                c *= 0.9f + n * 0.2f; c.a = 1f;
                return (c, n * 0.85f + motif * 0.15f);
            }, out var a, out var nrm, 3.5f);
            Apply(m, a, nrm, new Vector2(10f, 9f), 0.6f);
        }

        /// <summary>検査場の主な材質に質感を付ける（大きさに合わせて繰り返し回数を決める）</summary>
        public static void ApplyAll(System.Collections.Generic.Dictionary<string, Material> m, Material cardboard)
        {
            // テラゾー（石の粒を含む床）：60cm 角のタイル
            Make("Floor_Terrazzo", 512, (u, v) =>
            {
                float g = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                bool grout = g < 0.006f;
                float chips = Hash(Mathf.FloorToInt(u * 170), Mathf.FloorToInt(v * 170), 3);
                float n = TileFbm(u, v, 6, 1);
                float b = 0.92f + n * 0.12f - (chips > 0.93f ? 0.18f : chips < 0.04f ? -0.08f : 0f);
                var c = grout ? new Color(0.62f, 0.62f, 0.6f) : new Color(b, b * 0.99f, b * 0.96f);
                return (c, grout ? 0f : 1f);
            }, out var floorA, out var floorN, 3f);
            Apply(m["Floor"], floorA, floorN, new Vector2(40f, 33f), 0.6f);
            Apply(m["FloorAir"], floorA, floorN, new Vector2(40f, 8f), 0.6f);
            // 列の床（カーペット）
            Make("Carpet", 256, (u, v) =>
            {
                float n = Hash(Mathf.FloorToInt(u * 256), Mathf.FloorToInt(v * 256), 7) * 0.5f + TileFbm(u, v, 8, 2) * 0.5f;
                float stripe = Mathf.Repeat(u * 8f, 1f) < 0.08f ? 0.85f : 1f;
                float b = (0.85f + n * 0.25f) * stripe;
                return (new Color(b, b, b), n);
            }, out var carpetA, out var carpetN, 4f);
            Apply(m["FloorDark"], carpetA, carpetN, new Vector2(6f, 6f), 0.5f);
            // 壁（細かな凹凸のある塗装）
            Make("Wall_Paint", 256, (u, v) =>
            {
                float n = TileFbm(u, v, 16, 4);
                float b = 0.95f + n * 0.06f;
                return (new Color(b, b, b), n);
            }, out var wallA, out var wallN, 1.5f);
            Apply(m["Wall"], wallA, wallN, new Vector2(6f, 2f), 0.3f);
            // 壁の腰パネル：1.2m ごとの目地
            Make("Wall_Panel", 256, (u, v) =>
            {
                bool seam = Mathf.Abs(u - 0.5f) > 0.49f;
                float n = TileFbm(u, v, 4, 5);
                float b = seam ? 0.6f : 0.94f + n * 0.06f;
                return (new Color(b, b, b), seam ? 0f : 1f);
            }, out var panelA, out var panelN, 4f);
            Apply(m["WallPanel"], panelA, panelN, new Vector2(20f, 1f), 0.6f);
            // 天井：60cm の天井板
            Make("Ceiling_Tile", 256, (u, v) =>
            {
                float g = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                bool grid = g < 0.015f;
                float holes = Hash(Mathf.FloorToInt(u * 64), Mathf.FloorToInt(v * 64), 9) > 0.8f ? 0.93f : 1f;
                float b = grid ? 0.72f : 0.97f * holes;
                return (new Color(b, b, b), grid ? 0f : 1f);
            }, out var ceilA, out var ceilN, 2f);
            Apply(m["Ceiling"], ceilA, ceilN, new Vector2(40f, 33f), 0.4f);
            // 金属（ヘアライン）
            Make("Brushed_Metal", 256, (u, v) =>
            {
                float n = Hash(0, Mathf.FloorToInt(v * 256), 11) * 0.6f + TileFbm(u, v, 3, 12) * 0.4f;
                float b = 0.9f + n * 0.1f;
                return (new Color(b, b, b), n);
            }, out var metalA, out var metalN, 1f);
            Apply(m["Steel"], metalA, metalN, Vector2.one, 0.2f);
            Apply(m["SteelDark"], metalA, metalN, Vector2.one, 0.2f);
            Apply(m["Machine"], metalA, null, Vector2.one);
            // 段ボール
            Make("Cardboard", 256, (u, v) =>
            {
                float flute = Mathf.Sin(u * Mathf.PI * 2 * 24) * 0.5f + 0.5f;
                float n = TileFbm(u, v, 5, 13);
                float b = 0.9f + n * 0.12f - flute * 0.03f;
                return (new Color(b, b * 0.98f, b * 0.95f), flute * 0.4f + n * 0.6f);
            }, out var cardA, out var cardN, 2f);
            Apply(cardboard, cardA, cardN, Vector2.one, 0.4f);
        }
    }
}
