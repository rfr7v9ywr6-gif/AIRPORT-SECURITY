using UnityEngine;

namespace AirportSecurity
{
    /// <summary>判定の評価ポイント（仕様書 8-1）。Inspector で調整する。</summary>
    [CreateAssetMenu(menuName = "Airport Security/Judgment Config", fileName = "JudgmentConfig")]
    public class JudgmentConfig : ScriptableObject
    {
        [Header("加点")]
        [Tooltip("違反の無い乗客を正しく通した")] public int correctPass = 50;
        [Tooltip("違反品を正しく処理した")] public int correctViolation = 120;
        [Tooltip("二次検査で違反品をすべて特定した")] public int secondaryFoundBonus = 30;

        [Header("減点")]
        [Tooltip("違反品の見逃し（重大）")] public int missedViolation = -300;
        [Tooltip("違反の無い乗客を不当に止めた")] public int wrongfulStop = -150;
        [Tooltip("違反は見つけたが、処理が軽すぎた")] public int tooLenient = -150;
        [Tooltip("違反は見つけたが、処理が重すぎた")] public int tooStrict = -60;
        [Tooltip("必要の無い二次検査")] public int unnecessarySecondary = -20;
        [Tooltip("X線検査も二次検査もせずに判定した")] public int notInspected = -30;

        [Header("検査の速さ（乗客が来てから判断するまで）")]
        [Tooltip("この秒数以内に正しく判断すると加点")] public float fastThreshold = 75f;
        public int fastBonus = 10;
        [Tooltip("この秒数を超えると減点")] public float slowThreshold = 180f;
        public int slowPenalty = -20;

        [Header("二次検査")]
        [Tooltip("荷物を開けるのにかかる時間（秒）")] public float openDuration = 2.5f;
    }
}
