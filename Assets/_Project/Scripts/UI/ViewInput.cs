using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AirportSecurity
{
    /// <summary>3D表示（RawImage）のマウス操作：クリック・ドラッグ・ホイールを、表示上の位置（0〜1）で知らせる。</summary>
    public class ViewInput : MonoBehaviour, IPointerClickHandler, IDragHandler, IScrollHandler, IBeginDragHandler
    {
        public Action<Vector2> Clicked;
        public Action<Vector2> Dragged;
        public Action<float> Scrolled;

        public void OnPointerClick(PointerEventData e)
        {
            if (e.dragging) return;
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var lp)) return;
            var r = rt.rect;
            Clicked?.Invoke(new Vector2((lp.x - r.xMin) / r.width, (lp.y - r.yMin) / r.height));
        }

        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) => Dragged?.Invoke(e.delta);
        public void OnScroll(PointerEventData e) => Scrolled?.Invoke(e.scrollDelta.y);
    }
}
