using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    public enum MissionTier { Beginner, Intermediate, Advanced, Special, Story }

    /// <summary>
    /// ミッション（仕様書 9）：勤務の内容（乗客の数・種類・難しさ・制限時間）と、クリア条件・報酬・解放条件。
    /// </summary>
    [CreateAssetMenu(menuName = "Airport Security/Mission", fileName = "Mission")]
    public class MissionData : ScriptableObject
    {
        [Serializable]
        public struct TypeWeight { public PassengerType type; public float weight; }

        public string id;
        public string title;
        [TextArea] public string description;
        public MissionTier tier;
        [Tooltip("並べる順番")] public int order;
        [Tooltip("何度でも遊べる通常勤務")] public bool repeatable;

        [Header("勤務の内容")]
        [Tooltip("この勤務で対応する乗客の数")] public int passengerCount = 6;
        [Tooltip("制限時間（秒）。0 で制限なし")] public float timeLimit;
        [Tooltip("荷物の難易度の上限")] [Range(1, 5)] public int maxDifficulty = 2;
        [Tooltip("同時にいる乗客の上限")] public int maxConcurrent = 4;
        [Tooltip("乗客が来る間隔（秒）")] public Vector2 spawnInterval = new Vector2(18f, 30f);
        [Tooltip("乗客のタイプの出やすさ（空なら標準）")] public List<TypeWeight> typeWeights = new List<TypeWeight>();

        [Header("クリア条件")]
        [Tooltip("必要な正答率（0〜1）")] [Range(0f, 1f)] public float requiredAccuracy = 0.6f;
        [Tooltip("許される見逃しの数")] public int maxMissed = 1;

        [Header("報酬")]
        [Tooltip("勤務報酬（基本給）")] public int salary = 2000;
        [Tooltip("初めてクリアしたときのミッション報酬")] public int clearReward = 3000;

        [Header("解放条件")]
        [Tooltip("必要なランク（0＝研修生）")] public int requiredRank;
        [Tooltip("先にクリアしておくミッション")] public List<MissionData> prerequisites = new List<MissionData>();
        [Tooltip("必要な人員（例：dog）")] public string requiredStaff;

        [Header("担当する国・地域")]
        [Tooltip("この勤務で使う規則（空なら標準＝日本）")] public RuleSet ruleSet;
        [Tooltip("勤務する空港・検査場の名前（空なら標準）")] public string airportName;
        [Tooltip("乗客の渡航先（空なら標準）")] public string destinationName;

        [Header("イベント・目標")]
        [Tooltip("1分あたりのランダムイベントの起きやすさ（0 で起きない）")] public float eventRate;
        [Tooltip("勤務の途中で必ず起きるイベント")] public List<EventType> forcedEvents = new List<EventType>();
        [Tooltip("特別な検査目標：この分類の違反品を見つける")] public bool useObjective;
        public ItemCategory objectiveCategory = ItemCategory.Quarantine;
        public int objectiveCount = 3;

        [Header("大型貨物検査")]
        [Tooltip("乗客ではなく貨物を検査する勤務")] public bool isCargo;
        [Tooltip("必要な施設（例：cargo_area）")] public string requiredFacility;

        [Header("メインストーリー")]
        [Tooltip("ストーリーの章（0＝ストーリーではない勤務）")] public int storyChapter;
        [Tooltip("ストーリーの勤務の順番（1〜）")] public int storyIndex;

        public bool IsStory => storyChapter > 0;

        public static string TierName(MissionTier t) => t switch
        {
            MissionTier.Story => "ストーリー",
            MissionTier.Beginner => "初級",
            MissionTier.Intermediate => "中級",
            MissionTier.Advanced => "上級",
            _ => "特別任務",
        };
    }
}
