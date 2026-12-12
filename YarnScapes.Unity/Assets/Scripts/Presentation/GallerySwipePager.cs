using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace YarnScapes.Presentation
{
    public sealed class GallerySwipePager : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public float Top, Bottom;
        public RectTransform Content;
        public Action<int> TurnPage;
        private Vector2 start, rest;
        private bool tracking;

        private Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
                e.position, e.pressEventCamera, out var point);
            return point;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            start = Local(e);
            float top = ((RectTransform)transform).rect.yMax - start.y;
            tracking = top >= Top && top <= Bottom;
            if (Content != null) rest = Content.anchoredPosition;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!tracking || Content == null) return;
            var delta = Local(e) - start;
            if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                Content.anchoredPosition = rest + Vector2.right * Mathf.Clamp(delta.x * .4f, -84, 84);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!tracking) return;
            tracking = false;
            if (Content != null) Content.anchoredPosition = rest;
            var delta = Local(e) - start;
            if (Mathf.Abs(delta.x) >= 70 && Mathf.Abs(delta.x) > Mathf.Abs(delta.y) * 1.4f)
                TurnPage?.Invoke(delta.x < 0 ? 1 : -1);
        }
    }
}
