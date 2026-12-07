using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>ランダムイベントの調整値（仕様書 13）。出やすさ・制限時間・加点と減点。</summary>
    [CreateAssetMenu(menuName = "Airport Security/Event Config", fileName = "EventConfig")]
    public class EventConfig : ScriptableObject
    {
        [Serializable]
        public struct Weight { public EventType type; public float weight; }

        public List<Weight> weights = new List<Weight>
        {
            new Weight { type = EventType.Malfunction, weight = 1f }, new Weight { type = EventType.Congestion, weight = 1.2f },
            new Weight { type = EventType.Trouble, weight = 1f }, new Weight { type = EventType.Suspicious, weight = 0.8f },
            new Weight { type = EventType.DogReaction, weight = 0.8f }, new Weight { type = EventType.Audit, weight = 0.7f },
            new Weight { type = EventType.Intel, weight = 0.9f },
        };
        [Tooltip("イベントとイベントの間の最短の時間（秒）。多すぎて検査できなくならないように")] public float minGap = 45f;
        [Tooltip("勤務開始から最初のイベントまでの最短の時間（秒）")] public float firstDelay = 40f;

        [Header("故障")]
        public float repairTime = 3f;
        [Tooltip("設備管理室があるときの点検時間")] public float repairTimeWithRoom = 1.5f;

        [Header("混雑")]
        public int congestionPassengers = 2;

        [Header("トラブル・不審物")]
        public float troubleLimit = 45f;
        public int troubleResolved = 15, troublePenalty = -40;
        public float suspiciousLimit = 60f;
        public int suspiciousReported = 30, suspiciousPenalty = -50;

        [Header("監査・特別検査の要請")]
        public int auditCount = 3;
        public int auditBonus = 30, auditPenalty = -30;
        public int intelBonus = 50;

        public float WeightOf(EventType t) { foreach (var w in weights) if (w.type == t) return w.weight; return 0f; }

        public static string Name(EventType t) => t switch
        {
            EventType.Malfunction => "検査装置の故障",
            EventType.Congestion => "検査所の混雑",
            EventType.Trouble => "乗客同士のトラブル",
            EventType.Suspicious => "不審物（持ち主不明の荷物）",
            EventType.DogReaction => "探知犬の反応",
            EventType.Audit => "検査監査",
            _ => "特別検査の要請",
        };
    }
}
