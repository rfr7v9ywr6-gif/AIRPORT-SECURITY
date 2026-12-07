using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>3D空間に置く画像（モニター画面のX線画像など）。+Z 方向を見ている人に正しい向きで見える。</summary>
    public class WorldImage : MonoBehaviour
    {
        [Tooltip("表示範囲（m）")] [SerializeField] Vector2 size = new Vector2(0.4f, 0.3f);
        [SerializeField] Color background = new Color(0.07f, 0.08f, 0.1f);

        RawImage image;
        RectTransform frame;

        public RawImage Image => image;

        public void Setup(Vector2 s) => size = s;

        void Awake()
        {
            const float ppm = 1000f;
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size * ppm;
            rt.localScale = Vector3.one / ppm;
            var bg = new GameObject("Background", typeof(RectTransform)).AddComponent<Image>();
            bg.rectTransform.SetParent(rt, false);
            bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
            bg.color = background;
            bg.raycastTarget = false;
            image = new GameObject("Image", typeof(RectTransform)).AddComponent<RawImage>();
            frame = image.rectTransform;
            frame.SetParent(rt, false);
            image.raycastTarget = false;
            image.enabled = false;
        }

        /// <summary>画像を枠いっぱいに縦横比を保って表示する（null で消す）</summary>
        public void Show(Texture tex, Rect uv, float aspect)
        {
            image.enabled = tex != null;
            if (tex == null) return;
            image.texture = tex;
            image.uvRect = uv;
            var full = size * 1000f;
            var fit = full.x / full.y > aspect ? new Vector2(full.y * aspect, full.y) : new Vector2(full.x, full.x / aspect);
            frame.sizeDelta = fit;
        }
    }
}
