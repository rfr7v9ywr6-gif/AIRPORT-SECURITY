using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>アイテムの分類（仕様書 4-3）</summary>
    public enum ItemCategory { General, Quarantine, Contraband, Dangerous }

    /// <summary>
    /// 持ち込みの扱いの初期値。国・ステージごとの規則（Phase 3 の RuleSet）で上書きできるようにする。
    /// </summary>
    public enum ItemRule { Allowed, DeclareRequired, Prohibited }

    /// <summary>X線での見え方を決める材質（実際の装置と同じ色分け：有機物＝橙、無機物＝緑、金属＝青）</summary>
    public enum XRayMaterial { Organic, Inorganic, Metal }

    public enum XRayShapeType { Rect, Ellipse, Capsule, Triangle }

    /// <summary>違反品の正しい処理（仕様書 7）。数値が大きいほど重い対応。Unset は「規則で決める」</summary>
    public enum Disposition { Unset = 0, Pass = 1, Confiscate = 2, Agency = 3, Security = 4 }

    /// <summary>申告書のどの質問に当たるか</summary>
    public enum DeclareGroup { None, FoodAnimalPlant, CashValuables, Prohibited }

    /// <summary>X線画像に写る形の1部品（アイテムの中心からの位置・大きさは cm）</summary>
    [Serializable]
    public struct XRayShape
    {
        public XRayShapeType type;
        public Vector2 center;
        public Vector2 size;
        [Tooltip("回転（度）")] public float rotation;
        public XRayMaterial material;
        [Tooltip("厚み（cm）。厚いほど濃く写る")] public float thickness;
        [Tooltip("丸み：中心ほど厚く、縁ほど薄く写る（果物・瓶など）")] public bool rounded;
        [Tooltip("中空の割合（0＝中まで詰まっている、0.7＝外周だけ）")] [Range(0f, 0.95f)] public float hollow;
    }

    /// <summary>
    /// 検査対象アイテム（仕様書 4-3）。名前・分類・持ち込みの扱い・X線での形を持つ。
    /// </summary>
    [CreateAssetMenu(menuName = "Airport Security/Item", fileName = "Item")]
    public class ItemData : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string description;
        public ItemCategory category;
        public ItemRule defaultRule = ItemRule.Allowed;
        [Tooltip("価格の目安（円）。未申告の高額品の判定に使う")] public int value;
        [Tooltip("申告されていないときの正しい処理（Unset なら分類から決める）")] public Disposition undeclaredAction;
        [Tooltip("申告されているときの正しい処理（Unset なら分類から決める）")] public Disposition declaredAction;
        [Tooltip("X線画像に写る形")] public List<XRayShape> shapes = new List<XRayShape>();

        [Header("ラベル・重さ・構造（開披検査で使う）")]
        [Tooltip("商品名（架空のブランド）")] public string brand;
        [Tooltip("ラベルの表示（内容物の種類・容量など）")] public string labelText;
        [Tooltip("重さの目安（g）。0 なら形から推定")] public int weight;
        [Tooltip("中に物を入れられる（容器・電子機器・本・靴など）。隠匿に使われることがある")] public bool container;

        /// <summary>重さ（g）。設定が無ければ形・材質・厚みから推定する</summary>
        public int Grams
        {
            get
            {
                if (weight > 0) return weight;
                float g = 0f;
                if (shapes != null)
                    foreach (var s in shapes)
                    {
                        float vol = s.size.x * s.size.y * Mathf.Max(0.1f, s.thickness) * (1f - s.hollow * s.hollow) * (s.type == XRayShapeType.Rect ? 1f : 0.75f);
                        g += vol * (s.material == XRayMaterial.Metal ? 2.5f : s.material == XRayMaterial.Inorganic ? 1.1f : 0.45f);
                    }
                return Mathf.Max(20, Mathf.RoundToInt(g));
            }
        }

        public bool IsViolation => defaultRule != ItemRule.Allowed;

        /// <summary>申告書の該当する質問</summary>
        public DeclareGroup Group => category switch
        {
            ItemCategory.General => DeclareGroup.None,
            ItemCategory.Quarantine => DeclareGroup.FoodAnimalPlant,
            _ => defaultRule == ItemRule.DeclareRequired ? DeclareGroup.CashValuables : DeclareGroup.Prohibited,
        };

        /// <summary>X線の形全体の大きさ（cm）</summary>
        public Vector2 Footprint
        {
            get
            {
                if (shapes == null || shapes.Count == 0) return new Vector2(10f, 10f);
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                foreach (var s in shapes)
                {
                    float r = s.rotation * Mathf.Deg2Rad;
                    float hx = Mathf.Abs(Mathf.Cos(r)) * s.size.x / 2 + Mathf.Abs(Mathf.Sin(r)) * s.size.y / 2;
                    float hy = Mathf.Abs(Mathf.Sin(r)) * s.size.x / 2 + Mathf.Abs(Mathf.Cos(r)) * s.size.y / 2;
                    min = Vector2.Min(min, s.center - new Vector2(hx, hy));
                    max = Vector2.Max(max, s.center + new Vector2(hx, hy));
                }
                return max - min;
            }
        }

        public static string CategoryName(ItemCategory c) => c switch
        {
            ItemCategory.General => "一般",
            ItemCategory.Quarantine => "検疫対象",
            ItemCategory.Contraband => "密輸・不正品",
            ItemCategory.Dangerous => "危険物",
            _ => c.ToString(),
        };
    }
}
