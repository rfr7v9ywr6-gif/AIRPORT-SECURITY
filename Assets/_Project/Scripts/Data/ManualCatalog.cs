using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>マニュアルの大分類</summary>
    public enum ManualCategory { FoodAgri, AnimalPlant, Contraband, Dangerous, Procedure }

    /// <summary>持ち込みの判定（マニュアルの表示用）</summary>
    public enum ManualStatus { Allowed, Conditional, Prohibited }

    /// <summary>
    /// 税関検査マニュアル（検査員ハンドブック）の内容。項目ごとに、問題点・確認ポイント・対応・類似品・関連アイテムを持つ。
    /// 国ごとの判定は RuleSet（国・地域の規則）が持つ。
    /// </summary>
    [CreateAssetMenu(menuName = "Airport Security/Manual Catalog", fileName = "ManualCatalog")]
    public class ManualCatalog : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string id;
            public string title;
            public ManualCategory category;
            [Tooltip("小分類（例：肉製品）")] public string subcategory;
            [Tooltip("この項目に当たるアイテム（最初のアイテムを画像に使う）")] public List<ItemData> items = new List<ItemData>();
            [Tooltip("イラストの色（形の順番）。足りない分は材質の色")] public List<Color> colors = new List<Color>();
            [TextArea(2, 5)] public string problem;
            public List<string> checkpoints = new List<string>();
            [TextArea(2, 4)] public string response;
            public List<string> similar = new List<string>();
            [Tooltip("検索用の別名（ひらがな・英語など）")] public string keywords;
            [Tooltip("このミッションが解放されたら項目も解放（空なら最初から）")] public string unlockMission;
        }

        public List<Entry> entries = new List<Entry>();
        [Tooltip("掲載する国・地域の規則（最初が標準＝日本）")] public List<RuleSet> countries = new List<RuleSet>();

        public Entry Find(string id) => entries.Find(e => e.id == id);
        public Entry ForItem(ItemData item) => item == null ? null : entries.Find(e => e.items.Contains(item));

        public static string CategoryName(ManualCategory c) => c switch
        {
            ManualCategory.FoodAgri => "食品・農産物",
            ManualCategory.AnimalPlant => "動植物・生物",
            ManualCategory.Contraband => "密輸・不正品",
            ManualCategory.Procedure => "検査の手続き",
            _ => "危険物",
        };

        public static string StatusName(ManualStatus s) => s switch
        {
            ManualStatus.Allowed => "持ち込み可",
            ManualStatus.Conditional => "条件付き",
            _ => "持ち込み禁止",
        };

        public static string StatusColor(ManualStatus s) => s switch
        {
            ManualStatus.Allowed => "#80F29A",
            ManualStatus.Conditional => "#FFD060",
            _ => "#FF7060",
        };
    }
}
