using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// 3D空間に置く文字（案内表示・モニター画面など）。起動時に OS の日本語フォントで作る。
    /// 文字はこのオブジェクトの +Z 方向を見ている人に読める向きで表示される。
    /// </summary>
    public class WorldLabel : MonoBehaviour
    {

        [TextArea] [SerializeField] string text = "";
        [Tooltip("文字の高さ（m）")] [SerializeField] float height = 0.2f;
        [Tooltip("表示範囲（m）")] [SerializeField] Vector2 size = new Vector2(2f, 0.5f);
        [SerializeField] Color color = Color.white;
        [SerializeField] TextAnchor align = TextAnchor.MiddleCenter;
        [SerializeField] bool bold;

        Text label;

        public string Text
        {
            get => text;
            set { text = value; if (label != null) label.text = value; }
        }

        public void Setup(string t, float h, Vector2 s, Color c, TextAnchor a = TextAnchor.MiddleCenter, bool b = false)
        {
            text = t; height = h; size = s; color = c; align = a; bold = b;
        }

        void Awake()
        {
            // 小さな文字（モニター画面など）ほど細かく描いて、ぼやけないようにする
            float PixelsPerMeter = Mathf.Max(200f, 40f / Mathf.Max(0.005f, height));
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size * PixelsPerMeter;
            rt.localScale = Vector3.one / PixelsPerMeter;
            label = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            var lr = label.rectTransform;
            lr.SetParent(rt, false);
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
            label.font = UIFactory.Font;
            label.fontSize = Mathf.RoundToInt(height * PixelsPerMeter);
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            label.alignment = align;
            label.supportRichText = true;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.lineSpacing = 1.05f;
            label.text = text;
        }
    }
}
