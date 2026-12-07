using UnityEngine;
using UnityEngine.EventSystems;

namespace AirportSecurity
{
    /// <summary>ボタンの手触り：カーソルを重ねると小さな音と拡大、押すと縮む。</summary>
    public class ButtonFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        float target = 1f, scale = 1f;
        UnityEngine.UI.Outline edge;
        bool hover;

        void Awake() => edge = GetComponent<UnityEngine.UI.Outline>();
        public void OnPointerEnter(PointerEventData e) { target = 1.03f; hover = true; SetEdge(); AudioManager.Play(Sfx.Hover, 0.5f); }
        public void OnPointerExit(PointerEventData e) { target = 1f; hover = false; SetEdge(); }
        void SetEdge() { if (edge != null) edge.effectColor = hover ? new Color(0.55f, 0.88f, 1f, 0.85f) : UIFactory.Border; }
        public void OnPointerDown(PointerEventData e) => target = 0.97f;
        public void OnPointerUp(PointerEventData e) => target = 1.03f;
        void OnDisable() { target = scale = 1f; hover = false; SetEdge(); transform.localScale = Vector3.one; }

        void Update()
        {
            if (Mathf.Abs(scale - target) < 0.001f) return;
            scale = Mathf.MoveTowards(scale, target, Time.unscaledDeltaTime * 0.6f);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
