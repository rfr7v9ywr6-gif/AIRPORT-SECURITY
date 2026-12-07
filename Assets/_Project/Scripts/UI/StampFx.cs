using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>判断結果のスタンプ：大きく傾いた印が押し付けられるように縮んで止まる。</summary>
    public class StampFx : MonoBehaviour
    {
        Text text;
        Outline frame;
        float t = 1f;

        public static StampFx Create(Transform parent, Vector2 anchor, Vector2 pos)
        {
            var rt = UIFactory.Rect(parent, "Stamp", anchor, pos, new Vector2(330, 120));
            rt.localRotation = Quaternion.Euler(0, 0, 12f);
            var fx = rt.gameObject.AddComponent<StampFx>();
            var box = rt.gameObject.AddComponent<Image>();
            box.color = new Color(0, 0, 0, 0f); box.raycastTarget = false;
            fx.frame = rt.gameObject.AddComponent<Outline>();
            fx.frame.effectDistance = new Vector2(4f, -4f);
            fx.text = UIFactory.Label(rt, "Text", "", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(330, 120));
            Object.Destroy(fx.text.GetComponent<Shadow>());
            rt.gameObject.SetActive(false);
            return fx;
        }

        public void Play(string label, Color color)
        {
            gameObject.SetActive(true);
            text.text = "<b>" + label + "</b>";
            text.color = color;
            frame.effectColor = color;
            GetComponent<Image>().color = new Color(color.r, color.g, color.b, 0.08f);
            t = 0f;
            Apply();
        }

        void Update() { if (t < 1f) { t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.22f); Apply(); } }

        void Apply()
        {
            float e = 1f - (1f - t) * (1f - t);
            float s = Mathf.Lerp(2.4f, 1f, e) + (t >= 1f ? 0f : Mathf.Sin(t * Mathf.PI) * 0.04f);
            transform.localScale = new Vector3(s, s, 1f);
            var c = text.color; c.a = Mathf.Lerp(0f, 0.92f, e * 1.4f); text.color = c;
        }
    }
}
