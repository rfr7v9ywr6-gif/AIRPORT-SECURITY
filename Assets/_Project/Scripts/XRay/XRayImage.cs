using UnityEngine;

namespace AirportSecurity
{
    public enum XRayViewMode { Color, Grayscale, OrganicOnly, InorganicMetal, Inverted, HighPenetration }

    /// <summary>
    /// 荷物のX線画像（仕様書 4-2）。荷物データ（外装＋中のアイテムの形・材質・厚み）から、
    /// 画素ごとに材質別の厚みを積み上げて作る。表示モードや写った範囲に応じて色を付けて Texture2D にする。
    /// 画像の横＝荷物の長さ（ベルトの進む向き）、縦＝荷物の幅。
    /// </summary>
    public class XRayImage
    {
        public readonly int Width, Height;
        public readonly float PixelsPerCm;
        readonly float[] organic, inorganic, metal;
        Color32[] buffer;
        float[] total;

        XRayImage(int w, int h, float ppc)
        {
            Width = w; Height = h; PixelsPerCm = ppc;
            organic = new float[w * h]; inorganic = new float[w * h]; metal = new float[w * h];
        }

        /// <summary>画像全体の材質別の写りの合計（有機物・無機物・金属）</summary>
        public Vector3 Totals()
        {
            Vector3 t = Vector3.zero;
            for (int i = 0; i < organic.Length; i++) { t.x += organic[i]; t.y += inorganic[i]; t.z += metal[i]; }
            return t;
        }

        /// <summary>画素 (x, y) の材質別の厚み（cm）</summary>
        public Vector3 Thickness(int x, int y) { int i = y * Width + x; return new Vector3(organic[i], inorganic[i], metal[i]); }

        public static XRayImage Render(BaggageInstance bag, XRayConfig cfg)
        {
            float ppc = cfg != null ? cfg.pixelsPerCm : 6f;
            var size = bag.SizeCm;
            var img = new XRayImage(Mathf.Max(8, Mathf.RoundToInt(size.x * ppc)), Mathf.Max(8, Mathf.RoundToInt(size.y * ppc)), ppc);
            foreach (var s in BagSpec.Shell(bag.BagType)) img.Draw(s, Vector2.zero, 0f);
            // 底の補強板（正常）：薄い板が全体に写る
            if (bag.ReinforcedBottom) img.Draw(new XRayShape { type = XRayShapeType.Rect, size = new Vector2(size.x * 0.8f, size.y * 0.75f), material = XRayMaterial.Inorganic, thickness = 0.45f }, Vector2.zero, 0f);
            for (int i = 0; i < bag.Items.Count; i++)
            {
                var p = bag.Items[i];
                if (p.item == null || p.item.shapes == null) continue;
                switch (p.conceal)
                {
                    case Concealment.Lining:
                        // 底・内張りに薄く広げて隠した物：荷物の底全体が少し厚く写る
                        img.Draw(LiningSheet(bag, p.item), p.position, 0f);
                        break;
                    case Concealment.Shell:
                        // 本体（キャリーバーの収納部）の中：金属の板の陰に隠れる。高透過でないと見分けにくい
                        img.Draw(new XRayShape { type = XRayShapeType.Rect, size = new Vector2(size.x * 0.5f, 3.6f), material = XRayMaterial.Organic, thickness = 2.2f }, p.position, 0f);
                        break;
                    case Concealment.Container when p.host >= 0 && p.host < bag.Items.Count:
                        {
                            // 入れ物の中に押し込んだ物：入れ物の中に、周りと違う濃い影として重なる
                            var host = bag.Items[p.host];
                            float sc = FitScale(p.item, host.item);
                            foreach (var s in p.item.shapes) img.Draw(s, host.position, host.rotation, sc);
                            break;
                        }
                    default:
                        foreach (var s in p.item.shapes) img.Draw(s, p.position, p.rotation);
                        break;
                }
            }
            return img;
        }

        /// <summary>荷物の外装を描かずに、中のアイテムだけを size（cm）の範囲で描く（マニュアル用）</summary>
        public static XRayImage RenderSingle(BaggageInstance bag, XRayConfig cfg, Vector2 size)
        {
            float ppc = Mathf.Min(10f, 300f / Mathf.Max(size.x, size.y));
            var img = new XRayImage(Mathf.Max(8, Mathf.RoundToInt(size.x * ppc)), Mathf.Max(8, Mathf.RoundToInt(size.y * ppc)), ppc);
            foreach (var p in bag.Items)
                if (p.item != null) foreach (var s in p.item.shapes) img.Draw(s, p.position, p.rotation);
            return img;
        }

        /// <summary>入れ物の中に収まる大きさの割合</summary>
        public static float FitScale(ItemData payload, ItemData host)
        {
            if (payload == null || host == null) return 0.6f;
            var a = payload.Footprint; var b = host.Footprint;
            return Mathf.Clamp(Mathf.Min(b.x / Mathf.Max(1f, a.x), b.y / Mathf.Max(1f, a.y)) * 0.75f, 0.2f, 1f);
        }

        /// <summary>底・内張りに広げた物の写り（同じ量を薄く広げる）</summary>
        public static XRayShape LiningSheet(BaggageInstance bag, ItemData item)
        {
            var size = bag.SizeCm;
            var area = new Vector2(size.x * 0.62f, size.y * 0.5f);
            float vol = 0f; float org = 0f, ino = 0f, met = 0f;
            foreach (var s in item.shapes)
            {
                float v = s.size.x * s.size.y * s.thickness;
                vol += v;
                if (s.material == XRayMaterial.Organic) org += v; else if (s.material == XRayMaterial.Inorganic) ino += v; else met += v;
            }
            var mat = met >= org && met >= ino ? XRayMaterial.Metal : ino > org ? XRayMaterial.Inorganic : XRayMaterial.Organic;
            float t = Mathf.Clamp(vol / (area.x * area.y), 0.25f, 1.4f);
            return new XRayShape { type = XRayShapeType.Rect, size = area, material = mat, thickness = t };
        }

        /// <summary>形を1つ描く（offset・rotation はアイテムの配置、scale は大きさの倍率）</summary>
        void Draw(XRayShape s, Vector2 offset, float rotation, float scale = 1f)
        {
            if (scale != 1f) { s.center *= scale; s.size *= scale; }
            float rot = rotation * Mathf.Deg2Rad;
            float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
            Vector2 center = offset + new Vector2(cr * s.center.x - sr * s.center.y, sr * s.center.x + cr * s.center.y);
            float total = (rotation + s.rotation) * Mathf.Deg2Rad;
            float ct = Mathf.Cos(total), st = Mathf.Sin(total);
            float hx = s.size.x / 2f, hy = s.size.y / 2f;
            float ex = Mathf.Abs(ct) * hx + Mathf.Abs(st) * hy, ey = Mathf.Abs(st) * hx + Mathf.Abs(ct) * hy;
            float ox = Width / 2f, oy = Height / 2f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((center.x - ex) * PixelsPerCm + ox));
            int x1 = Mathf.Min(Width - 1, Mathf.CeilToInt((center.x + ex) * PixelsPerCm + ox));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((center.y - ey) * PixelsPerCm + oy));
            int y1 = Mathf.Min(Height - 1, Mathf.CeilToInt((center.y + ey) * PixelsPerCm + oy));
            var layer = s.material == XRayMaterial.Organic ? organic : s.material == XRayMaterial.Inorganic ? inorganic : metal;
            for (int y = y0; y <= y1; y++)
            {
                float wy = (y + 0.5f - oy) / PixelsPerCm - center.y;
                for (int x = x0; x <= x1; x++)
                {
                    float wx = (x + 0.5f - ox) / PixelsPerCm - center.x;
                    // 形の向きに戻す
                    float u = ct * wx + st * wy, v = -st * wx + ct * wy;
                    float t = Coverage(s, u, v, hx, hy);
                    if (t > 0f) layer[y * Width + x] += t * s.thickness;
                }
            }
        }

        /// <summary>形の中なら厚みの割合（丸みがあれば縁ほど薄い）、外なら 0</summary>
        internal static float Coverage(XRayShape s, float u, float v, float hx, float hy)
        {
            float r; // 0＝中心、1＝縁
            switch (s.type)
            {
                case XRayShapeType.Rect:
                    r = Mathf.Max(Mathf.Abs(u) / hx, Mathf.Abs(v) / hy);
                    break;
                case XRayShapeType.Ellipse:
                    r = Mathf.Sqrt((u / hx) * (u / hx) + (v / hy) * (v / hy));
                    break;
                case XRayShapeType.Capsule:
                    {
                        float rad = Mathf.Min(hx, hy);
                        bool alongU = hx >= hy;
                        float a = alongU ? u : v, b = alongU ? v : u, half = (alongU ? hx : hy) - rad;
                        float da = Mathf.Max(0f, Mathf.Abs(a) - half);
                        r = Mathf.Sqrt(da * da + b * b) / rad;
                        break;
                    }
                case XRayShapeType.Triangle:
                    {
                        // 底辺が -u 側、先端が +u 側（刃物の刃など）
                        if (u < -hx || u > hx) return 0f;
                        float allowed = hy * (1f - (u + hx) / (2f * hx));
                        if (allowed <= 0f) return 0f;
                        r = Mathf.Abs(v) / allowed;
                        break;
                    }
                default: return 0f;
            }
            if (r > 1f) return 0f;
            if (s.hollow > 0f && r < s.hollow) return 0f;
            return s.rounded ? Mathf.Sqrt(Mathf.Max(0.05f, 1f - r * r)) : 1f;
        }

        /// <summary>
        /// 色を付けて tex に書き込む。revealed は進行方向の先頭から写った割合、frontIsPositive は先頭がどちら側か。
        /// 写っていない部分は暗い色になる。
        /// </summary>
        public void Paint(Texture2D tex, XRayConfig cfg, XRayViewMode mode, float revealed, bool frontIsPositive, int seed = 0)
        {
            buffer ??= new Color32[Width * Height];
            float mo = cfg.organicAttenuation, mi = cfg.inorganicAttenuation, mm = cfg.metalAttenuation;
            Color co = cfg.organicColor, ci = cfg.inorganicColor, cm = cfg.metalColor;
            Color32 unscanned = cfg.unscannedColor;
            int revealCols = Mathf.RoundToInt(Mathf.Clamp01(revealed) * Width);
            // 輪郭の強調に使う、画素ごとの写りの強さ
            total ??= new float[Width * Height];
            for (int i = 0; i < total.Length; i++)
            {
                float a = mode switch
                {
                    XRayViewMode.OrganicOnly => organic[i] * mo,
                    XRayViewMode.InorganicMetal => inorganic[i] * mi + metal[i] * mm,
                    XRayViewMode.HighPenetration => (organic[i] * mo * 1.4f + inorganic[i] * mi + metal[i] * mm * 0.08f) * 0.5f,
                    _ => organic[i] * mo + inorganic[i] * mi + metal[i] * mm,
                };
                total[i] = a;
            }
            uint hash = (uint)(seed * 2654435761u + 17u);
            for (int x = 0; x < Width; x++)
            {
                bool shown = frontIsPositive ? x >= Width - revealCols : x < revealCols;
                for (int y = 0; y < Height; y++)
                {
                    int i = y * Width + x;
                    if (!shown) { buffer[i] = unscanned; continue; }
                    float ao = organic[i] * mo, ai = inorganic[i] * mi, am = metal[i] * mm;
                    hash = hash * 1664525u + 1013904223u;
                    float n = ((hash >> 8) & 0xFFFF) / 65535f - 0.5f;
                    Color c;
                    switch (mode)
                    {
                        case XRayViewMode.Grayscale: c = Gray(ao + ai + am); break;
                        case XRayViewMode.Inverted: { var g = Gray(ao + ai + am); c = new Color(1f - g.r, 1f - g.g, 1f - g.b); break; }
                        case XRayViewMode.OrganicOnly: c = Tint(ao, 0f, 0f, co, ci, cm, 1f); c = Color.Lerp(c, Gray((ai + am) * 0.35f), (ai + am) > 0.01f && ao < 0.01f ? 1f : 0f); break;
                        case XRayViewMode.InorganicMetal: c = Tint(0f, ai, am, co, ci, cm, 1f); break;
                        case XRayViewMode.HighPenetration: c = Tint(ao * 1.4f, ai, am * 0.08f, co, ci, cm, 0.5f); break;
                        default: c = Tint(ao, ai, am, co, ci, cm, 1f); break;
                    }
                    float edge = 0f;
                    if (cfg.edgeEnhance > 0f && x + 1 < Width && y + 1 < Height)
                        edge = Mathf.Abs(total[i] - total[i + 1]) + Mathf.Abs(total[i] - total[i + Width]);
                    float k = (1f + n * cfg.noise * 2f) * (1f - Mathf.Clamp01(edge * cfg.edgeEnhance) * 0.6f);
                    buffer[i] = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
                }
            }
            tex.SetPixels32(buffer);
            tex.Apply(false);
        }

        static Color Gray(float a)
        {
            float g = 0.08f + 0.92f * Mathf.Exp(-a * 1.2f);
            return new Color(g, g, g);
        }

        static Color Tint(float ao, float ai, float am, Color co, Color ci, Color cm, float scale)
        {
            ao *= scale; ai *= scale; am *= scale;
            float a = ao + ai + am;
            if (a < 0.003f) return Color.white;
            Color hue = (co * ao + ci * ai + cm * am) / a;
            float sat = 1f - Mathf.Exp(-a * 3.5f);
            float dark = 0.1f + 0.9f * Mathf.Exp(-a * 0.8f);
            var c = Color.Lerp(Color.white, hue, sat) * dark;
            c.a = 1f;
            return c;
        }

        public Texture2D CreateTexture()
        {
            return new Texture2D(Width, Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "XRayImage" };
        }
    }
}
