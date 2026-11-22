using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace YarnScapes.Presentation
{
    public sealed class GallerySwipePager : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public float Top,Bottom;
        public Action<int> TurnPage;
        private Vector2 start;
        private bool tracking;
        private Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,e.position,e.pressEventCamera,out var point);
            return point;
        }
        public void OnBeginDrag(PointerEventData e)
        {
            start=Local(e);var top=((RectTransform)transform).rect.yMax-start.y;
            tracking=top>=Top&&top<=Bottom;
        }
        public void OnDrag(PointerEventData e) { }
        public void OnEndDrag(PointerEventData e)
        {
            var delta=Local(e)-start;var accepted=tracking&&Mathf.Abs(delta.x)>=70&&Mathf.Abs(delta.x)>Mathf.Abs(delta.y)*1.4f;tracking=false;
            if(accepted)TurnPage?.Invoke(delta.x<0?1:-1);
        }
    }
}
