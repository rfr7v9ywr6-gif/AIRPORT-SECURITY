using UnityEngine;

namespace AirportSecurity
{
    /// <summary>窓が表示されたとき、ふわっと現れる（透明度と大きさ）。</summary>
    [RequireComponent(typeof(RectTransform))]
    public class UIFade : MonoBehaviour
    {
        CanvasGroup group;
        float t = 1f;
        const float Duration = 0.14f;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        }

        void OnEnable() { t = 0f; Apply(); }

        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / Duration);
            Apply();
        }

        void Apply()
        {
            float e = 1f - (1f - t) * (1f - t);
            group.alpha = e;
            float s = 0.97f + 0.03f * e;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
