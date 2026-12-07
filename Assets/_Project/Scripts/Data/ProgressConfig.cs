using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>ランク・報酬・総合評価の調整値（仕様書 8）。</summary>
    [CreateAssetMenu(menuName = "Airport Security/Progress Config", fileName = "ProgressConfig")]
    public class ProgressConfig : ScriptableObject
    {
        [Serializable]
        public struct Rank
        {
            public string name;
            [Tooltip("必要な累計評価ポイント")] public int requiredEvaluation;
            [Tooltip("昇進報酬（円）")] public int promotionReward;
        }

        public List<Rank> ranks = new List<Rank>();
        public List<MissionData> missions = new List<MissionData>();

        [Header("報酬")]
        [Tooltip("正しい判断1件あたりの報酬（円）")] public int rewardPerCorrect = 300;
        [Tooltip("クリア済みミッションを再びクリアしたときの報酬の割合")] [Range(0f, 1f)] public float repeatClearRate = 0.25f;
        [Tooltip("時間切れで対応できなかった乗客1人あたりの減点")] public int unhandledPenalty = -100;
        [Tooltip("最初の所持金（円）")] public int startingMoney = 5000;

        [Header("総合評価（正答率）")]
        public float gradeS = 0.95f;
        public float gradeA = 0.85f;
        public float gradeB = 0.7f;
        public float gradeC = 0.5f;

        public int RankIndexFor(int evaluation)
        {
            int idx = 0;
            for (int i = 0; i < ranks.Count; i++) if (evaluation >= ranks[i].requiredEvaluation) idx = i;
            return idx;
        }

        public string RankName(int i) => ranks.Count == 0 ? "研修生" : ranks[Mathf.Clamp(i, 0, ranks.Count - 1)].name;

        /// <summary>総合評価 S〜D（見逃しがあると A 以上にはならない）</summary>
        public string Grade(float accuracy, int missed)
        {
            if (accuracy >= gradeS && missed == 0) return "S";
            if (accuracy >= gradeA && missed == 0) return "A";
            if (accuracy >= gradeB) return "B";
            if (accuracy >= gradeC) return "C";
            return "D";
        }
    }
}
