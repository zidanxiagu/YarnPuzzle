using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YarnScapes.Presentation.Blueprint
{
    // A vertical gesture starting on a category still scrolls the library.
    public sealed class WarmLibraryCategoryScroll : ScrollRect
    {
        private ScrollRect outer;
        private bool dragOuter;

        public override void OnBeginDrag(PointerEventData data)
        {
            outer = transform.parent.GetComponentInParent<ScrollRect>();
            dragOuter = outer && outer.vertical && Mathf.Abs(data.delta.y) > Mathf.Abs(data.delta.x);
            if (dragOuter) outer.OnBeginDrag(data);
            else base.OnBeginDrag(data);
        }

        public override void OnDrag(PointerEventData data)
        {
            if (dragOuter) outer.OnDrag(data);
            else base.OnDrag(data);
        }

        public override void OnEndDrag(PointerEventData data)
        {
            if (dragOuter) outer.OnEndDrag(data);
            else base.OnEndDrag(data);
            dragOuter = false;
        }
    }
}
