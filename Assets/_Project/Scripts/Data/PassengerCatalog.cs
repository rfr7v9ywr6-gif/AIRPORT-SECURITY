using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>乗客のタイプ（仕様書 5-2）</summary>
    public enum PassengerType { Tourist, Business, Family, Hurried, Unaware, Mistaken, Smuggler, Student, Courier }

    /// <summary>申告書の書き方</summary>
    public enum Honesty { Honest, Unaware, Forgetful, Smuggler }

    /// <summary>
    /// 乗客の作り方（仕様書 5）。タイプごとの出やすさ・持って来る荷物（検査データ）・申告の仕方・歩く速さと、
    /// 名前・出発地・旅行目的の候補。見た目・名前・出発地はタイプと関係なく選ぶ（外見や国籍で違反を決めつけない）。
    /// </summary>
    [CreateAssetMenu(menuName = "Airport Security/Passenger Catalog", fileName = "PassengerCatalog")]
    public class PassengerCatalog : ScriptableObject
    {
        [Serializable]
        public class TypeDef
        {
            public PassengerType type;
            public string label;
            public Honesty honesty;
            public float weight = 1f;
            public float walkSpeed = 1.2f;
            [Tooltip("持って来る荷物の検査データ")] public List<BaggageTemplate> templates = new List<BaggageTemplate>();
            [Tooltip("旅行目的の候補")] public List<string> purposes = new List<string>();
        }

        public List<TypeDef> types = new List<TypeDef>();
        public List<string> names = new List<string>();
        public List<string> origins = new List<string>();
        public string destination = "日本（東京）";
        [Range(0f, 1f)] [Tooltip("体に金属を身に着けている確率（金属探知ゲートが反応する）")] public float metalOnBodyChance = 0.12f;

        [Header("見た目")]
        public Material[] skins;
        public Material[] clothes;
        public Material[] hair;
        public Material shoes;

        public TypeDef Find(PassengerType t) => types.Find(x => x.type == t);

        public TypeDef PickType(System.Random rng)
        {
            float total = 0f;
            foreach (var t in types) if (t.templates.Count > 0) total += t.weight;
            double r = rng.NextDouble() * total;
            foreach (var t in types)
            {
                if (t.templates.Count == 0) continue;
                r -= t.weight;
                if (r <= 0) return t;
            }
            return types[0];
        }

        public static string TypeName(PassengerType t) => t switch
        {
            PassengerType.Tourist => "一般旅行客",
            PassengerType.Business => "ビジネス客",
            PassengerType.Family => "家族連れ",
            PassengerType.Hurried => "急いでいる乗客",
            PassengerType.Unaware => "ルールを知らない乗客",
            PassengerType.Mistaken => "申告を間違えた乗客",
            PassengerType.Smuggler => "違反品を持ち込もうとする乗客",
            PassengerType.Student => "留学生",
            PassengerType.Courier => "運び屋（依頼されて運ぶ乗客）",
            _ => t.ToString(),
        };
    }
}
