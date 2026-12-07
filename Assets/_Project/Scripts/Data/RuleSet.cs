using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 国・ステージごとの持ち込み規則（仕様書 4-3・14）。アイテムごとの正しい処理を、申告の有無に分けて決める。
    /// ここに無いアイテムは、アイテム自身の設定（undeclaredAction / declaredAction）、それも無ければ分類から決める。
    /// 現実の制度を参考にしつつ、ゲームとして分かりやすく単純化している。
    /// </summary>
    [CreateAssetMenu(menuName = "Airport Security/Rule Set", fileName = "RuleSet")]
    public class RuleSet : ScriptableObject
    {
        [Serializable]
        public struct Override
        {
            public ItemData item;
            public Disposition undeclared;
            public Disposition declared;
        }

        /// <summary>マニュアルに載せる、項目ごとの判定</summary>
        [Serializable]
        public struct ManualRule
        {
            public string entryId;
            public ManualStatus status;
            [TextArea] public string note;
            [Tooltip("true：ゲーム独自の基準（実際の制度とは別）")] public bool gameOnly;
        }

        public string countryName = "日本";
        [Tooltip("国・地域コード（JP・US など）")] public string code = "JP";
        [TextArea] public string summary;
        public List<Override> overrides = new List<Override>();

        [Header("マニュアル")]
        public List<ManualRule> manualRules = new List<ManualRule>();
        [Tooltip("参考にした公的機関と公式サイト")] [TextArea] public string sources;
        [Tooltip("内容を作った時期・前提")] public string referenceNote = "ゲーム制作時に、各機関が公開している一般的な情報を参考にした";
        [TextArea] public string disclaimer = "ゲーム用に大幅に簡略化した内容です。実際の規則は変更されることがあり、品目・原産国・数量・許可証の有無などで扱いが変わります。実際の旅行では必ず公式情報を確認してください。";

        public bool TryGetManualRule(string entryId, out ManualRule rule)
        {
            foreach (var r in manualRules) if (r.entryId == entryId) { rule = r; return true; }
            rule = default;
            return false;
        }

        /// <summary>このアイテムの正しい処理</summary>
        public Disposition Resolve(ItemData item, bool declared)
        {
            if (item == null) return Disposition.Pass;
            foreach (var o in overrides)
                if (o.item == item)
                {
                    var v = declared ? o.declared : o.undeclared;
                    if (v != Disposition.Unset) return v;
                }
            var own = declared ? item.declaredAction : item.undeclaredAction;
            if (own != Disposition.Unset) return own;
            return Default(item, declared);
        }

        /// <summary>分類による初期値</summary>
        public static Disposition Default(ItemData item, bool declared)
        {
            if (!item.IsViolation) return Disposition.Pass;
            switch (item.category)
            {
                case ItemCategory.Quarantine: return declared ? Disposition.Agency : Disposition.Confiscate;
                case ItemCategory.Contraband: return item.defaultRule == ItemRule.DeclareRequired ? (declared ? Disposition.Pass : Disposition.Agency) : Disposition.Confiscate;
                case ItemCategory.Dangerous: return Disposition.Confiscate;
            }
            return Disposition.Pass;
        }

        public static string Name(Disposition d) => d switch
        {
            Disposition.Pass => "通過許可",
            Disposition.Confiscate => "没収・所定の処理",
            Disposition.Agency => "専門機関へ引き継ぎ",
            Disposition.Security => "警備担当者へ引き継ぎ",
            _ => "未設定",
        };
    }
}
