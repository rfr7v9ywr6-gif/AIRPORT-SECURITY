using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>アイテムと荷物テンプレートの一覧、荷物の見た目に使うマテリアル。</summary>
    [CreateAssetMenu(menuName = "Airport Security/Baggage Catalog", fileName = "BaggageCatalog")]
    public class BaggageCatalog : ScriptableObject
    {
        public List<ItemData> items = new List<ItemData>();
        public List<BaggageTemplate> templates = new List<BaggageTemplate>();
        [Tooltip("空のトレイ用")] public BaggageTemplate trayTemplate;

        [Header("荷物の見た目")]
        public Material[] bagColors;
        public Material metal, darkPlastic, cardboard, tape, trayPlastic, labelPaper;

        public ItemData FindItem(string id) => items.Find(i => i != null && i.id == id);
        public BaggageTemplate FindTemplate(string id) => templates.Find(t => t != null && t.id == id);

        /// <summary>難易度 maxDifficulty 以下のテンプレートから、出やすさに応じて選ぶ</summary>
        public BaggageTemplate PickTemplate(System.Random rng, int maxDifficulty = 5)
        {
            float total = 0f;
            foreach (var t in templates) if (t != null && t.weight > 0f && t.difficulty <= maxDifficulty) total += t.weight;
            double r = rng.NextDouble() * total;
            foreach (var t in templates)
            {
                if (t == null || t.weight <= 0f || t.difficulty > maxDifficulty) continue;
                r -= t.weight;
                if (r <= 0) return t;
            }
            return templates.Find(t => t != null);
        }
    }
}
