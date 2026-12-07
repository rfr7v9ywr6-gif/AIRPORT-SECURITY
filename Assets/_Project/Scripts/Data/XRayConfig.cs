using UnityEngine;

namespace AirportSecurity
{
    /// <summary>X線画像の調整値（仕様書 4-2・10-1）。画像の鮮明さは設備レベル（Phase 5）でも変わる。</summary>
    [CreateAssetMenu(menuName = "Airport Security/XRay Config", fileName = "XRayConfig")]
    public class XRayConfig : ScriptableObject
    {
        [Tooltip("画像の細かさ（1cm あたりのピクセル数）")] public float pixelsPerCm = 8f;
        [Tooltip("ざらつき（0＝なし）。設備レベルが上がると減る")] [Range(0f, 0.3f)] public float noise = 0.05f;
        [Tooltip("物の輪郭を強調する強さ")] [Range(0f, 3f)] public float edgeEnhance = 1.2f;

        [Header("材質ごとの写りやすさ（1cm あたり）")]
        public float organicAttenuation = 0.14f;
        public float inorganicAttenuation = 0.3f;
        public float metalAttenuation = 0.7f;

        [Header("色")]
        public Color organicColor = new Color(1f, 0.6f, 0.15f);
        public Color inorganicColor = new Color(0.3f, 0.78f, 0.28f);
        public Color metalColor = new Color(0.2f, 0.42f, 0.95f);
        public Color unscannedColor = new Color(0.07f, 0.08f, 0.1f);
    }
}
