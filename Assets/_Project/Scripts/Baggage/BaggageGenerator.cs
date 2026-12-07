using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 検査データ（BaggageTemplate）から荷物を作る。必ず入るアイテムに一般品を加え、荷物の中に配置する。
    /// 同じ番号（seed）からは同じ荷物ができる。
    /// </summary>
    public static class BaggageGenerator
    {
        static int counter;

        public static string NextId() => $"BG-{++counter:0000}";
        public static void ResetCounter() => counter = 0;

        public static BaggageInstance Generate(BaggageTemplate template, int seed, string id = null)
        {
            var rng = new System.Random(seed);
            var bag = new BaggageInstance
            {
                Id = id ?? NextId(),
                Template = template,
                BagType = template.bagType,
                Declaration = template.declaration,
                Difficulty = template.difficulty,
                Feature = template.feature,
            };
            var items = new List<ItemData>();
            if (template.fillerPool != null && template.fillerPool.Count > 0)
            {
                int n = rng.Next(template.fillerCount.x, template.fillerCount.y + 1);
                for (int i = 0; i < n; i++) items.Add(template.fillerPool[rng.Next(template.fillerPool.Count)]);
            }
            // 必ず入るアイテムは後に置く（一般品と重なって見つけにくくなることもある）
            if (template.requiredItems != null) foreach (var it in template.requiredItems) if (it != null) items.Add(it);

            var size = BagSpec.Size(template.bagType);
            var area = new Vector2(size.x - 6f, size.y - 6f);
            var placed = new List<Rect>();
            foreach (var item in items) bag.Items.Add(Place(item, area, placed, rng));
            return bag;
        }

        /// <summary>中身を指定して荷物を作る（ストーリーの事件など）</summary>
        public static BaggageInstance FromItems(BagType type, IList<ItemData> items, string declaration, int seed, string id = null)
        {
            var rng = new System.Random(seed);
            var bag = new BaggageInstance { Id = id ?? NextId(), BagType = type, Declaration = declaration, Difficulty = 4 };
            var size = BagSpec.Size(type);
            var area = new Vector2(size.x - 6f, size.y - 6f);
            var placed = new List<Rect>();
            foreach (var item in items) bag.Items.Add(Place(item, area, placed, rng));
            return bag;
        }

        static ItemPlacement Place(ItemData item, Vector2 area, List<Rect> placed, System.Random rng)
        {
            var fp = item.Footprint;
            ItemPlacement best = default;
            float bestOverlap = float.MaxValue;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                // 長い物は荷物の長さの向きに置きやすい
                bool turn = fp.y > fp.x ? rng.NextDouble() < 0.75 : rng.NextDouble() < 0.25;
                float rot = (turn ? 90f : 0f) + (float)(rng.NextDouble() * 24.0 - 12.0);
                var ext = turn ? new Vector2(fp.y, fp.x) : fp;
                float fx = Mathf.Max(0f, (area.x - ext.x) / 2f), fy = Mathf.Max(0f, (area.y - ext.y) / 2f);
                var pos = new Vector2((float)(rng.NextDouble() * 2 - 1) * fx, (float)(rng.NextDouble() * 2 - 1) * fy);
                var rect = new Rect(pos - ext / 2f, ext);
                float overlap = 0f;
                foreach (var r in placed)
                {
                    float w = Mathf.Min(r.xMax, rect.xMax) - Mathf.Max(r.xMin, rect.xMin);
                    float h = Mathf.Min(r.yMax, rect.yMax) - Mathf.Max(r.yMin, rect.yMin);
                    if (w > 0 && h > 0) overlap += w * h;
                }
                if (overlap < bestOverlap) { bestOverlap = overlap; best = new ItemPlacement { item = item, position = pos, rotation = rot }; }
                if (overlap <= 0f) break;
            }
            var bfp = Mathf.Abs(Mathf.Repeat(best.rotation + 45f, 180f) - 90f) < 45f ? fp : new Vector2(fp.y, fp.x);
            placed.Add(new Rect(best.position - bfp / 2f, bfp));
            return best;
        }
    }
}
