using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // The strip can move several tabs at once. A horizontal gesture on the
    // artwork advances only one. Lock to the initial axis so an ordinary
    // vertical scroll never changes the selected category.
    internal sealed class B2LibraryScroll : ScrollRect
    {
        public Action<int> Step;
        public float RestingX;
        private bool sideways;

        public override void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            var delta = e.position - e.pressPosition;
            sideways = Mathf.Abs(delta.x) > Mathf.Abs(delta.y);
            if (sideways == horizontal) base.OnBeginDrag(e);
            else StopMovement();
        }

        public override void OnDrag(PointerEventData e)
        {
            if (sideways == horizontal) base.OnDrag(e);
        }

        public override void OnEndDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            if (sideways == horizontal) base.OnEndDrag(e);
            if (!sideways) return;
            float move = (e.pressPosition.x - e.position.x) / GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            if (horizontal)
            {
                StopMovement();
                content.anchoredPosition = new Vector2(RestingX,0);
            }
            if (Mathf.Abs(move) <= 22) return;
            int count = horizontal ? Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(move)/90f)) : 1;
            Step?.Invoke(move > 0 ? count : -count);
        }
    }
}
