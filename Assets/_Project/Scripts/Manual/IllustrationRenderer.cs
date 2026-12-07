using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// マニュアルのイラストを、アイテムの形のデータから描く（平らな色＋陰影＋輪郭）。
    /// 大きな形から順に描くので、包装などの薄い物は後ろになる。
    /// </summary>
    public static class IllustrationRenderer
    {
        static readonly Dictionary<ItemData, Texture2D> cache = new Dictionary<ItemData, Texture2D>();

        public static Color MaterialColor(XRayMaterial m) => m switch
        {
            XRayMaterial.Organic => new Color(0.8f, 0.62f, 0.4f),
            XRayMaterial.Inorganic => new Color(0.72f, 0.84f, 0.8f),
            _ => new Color(0.6f, 0.63f, 0.68f),
        };

        public static Texture2D Render(ItemData item, IList<Color> colors, int pixels = 300)
        {
            if (item == null) return null;
            if (cache.TryGetValue(item, out var cached) && cached != null) return cached;
            var fp = item.Footprint + new Vector2(4f, 4f);
            float ppc = pixels / Mathf.Max(fp.x, fp.y);
            int w = Mathf.Max(16, Mathf.RoundToInt(fp.x * ppc)), h = Mathf.Max(16, Mathf.RoundToInt(fp.y * ppc));
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.95f, 0.95f, 0.93f);
            // 形の中心をそろえる
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var s in item.shapes) { min = Vector2.Min(min, s.center - s.size / 2f); max = Vector2.Max(max, s.center + s.size / 2f); }
            Vector2 mid = (min + max) / 2f;
            var order = item.shapes.Select((s, i) => (s, i)).OrderByDescending(t => t.s.size.x * t.s.size.y).ToList();
            var edge = new bool[w * h];
            foreach (var (s, idx) in order)
            {
                Color c = colors != null && idx < colors.Count && colors[idx].a > 0f ? colors[idx] : MaterialColor(s.material);
                float alpha = s.thickness < 0.35f ? 0.35f : 1f;
                float rot = s.rotation * Mathf.Deg2Rad, ct = Mathf.Cos(rot), st = Mathf.Sin(rot);
                float hx = s.size.x / 2f, hy = s.size.y / 2f;
                for (int y = 0; y < h; y++)
                {
                    float wy = (y + 0.5f - h / 2f) / ppc + mid.y - s.center.y;
                    for (int x = 0; x < w; x++)
                    {
                        float wx = (x + 0.5f - w / 2f) / ppc + mid.x - s.center.x;
                        float u = ct * wx + st * wy, v = -st * wx + ct * wy;
                        float cov = XRayImage.Coverage(s, u, v, hx, hy);
                        if (cov <= 0f) continue;
                        // 丸みのある物は中心を明るく、縁を暗く
                        float shade = s.rounded ? 0.75f + 0.35f * cov : 1f;
                        var col = c * shade; col.a = 1f;
                        int i = y * w + x;
                        px[i] = Color.Lerp(px[i], col, alpha);
                        // 外周に近い画素を輪郭にする
                        float cov2 = XRayImage.Coverage(s, u + 1.2f / ppc, v + 1.2f / ppc, hx, hy) * XRayImage.Coverage(s, u - 1.2f / ppc, v - 1.2f / ppc, hx, hy);
                        edge[i] = alpha >= 1f && cov2 <= 0f;
                    }
                }
            }
            for (int i = 0; i < px.Length; i++) if (edge[i]) px[i] = Color.Lerp(px[i], new Color(0.15f, 0.15f, 0.17f), 0.8f);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Illust_" + item.id };
            tex.SetPixels(px);
            tex.Apply(false);
            cache[item] = tex;
            return tex;
        }

        /// <summary>X線での見え方（アイテム1つだけを写した画像）</summary>
        public static Texture2D RenderXRay(ItemData item, XRayConfig cfg)
        {
            if (item == null || cfg == null) return null;
            var fp = item.Footprint + new Vector2(6f, 6f);
            var bag = new BaggageInstance { Id = "MANUAL_" + item.id, BagType = BagType.Tray, Declaration = "" };
            bag.Items.Add(new ItemPlacement { item = item, position = Vector2.zero, rotation = 0f });
            var img = XRayImage.RenderSingle(bag, cfg, fp);
            var tex = img.CreateTexture();
            img.Paint(tex, cfg, XRayViewMode.Color, 1f, false, 1);
            return tex;
        }
    }
}
