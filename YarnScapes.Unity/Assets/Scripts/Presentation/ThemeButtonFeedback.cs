using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    [RequireComponent(typeof(Button))]
    public sealed class ThemeButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public ToySurface Surface;
        private Button button;
        private bool disabled;
        private void Awake() { button=GetComponent<Button>(); }
        private void LateUpdate()
        {
            if(Surface==null)return;
            var next=!button.IsInteractable();
            if(next==disabled)return;
            disabled=next;Surface.Disabled=next;Surface.SetVerticesDirty();
            foreach(var text in GetComponentsInChildren<Text>()) { var c=text.color;c.a=next ? .45f : 1; text.color=c; }
        }
        public void OnPointerDown(PointerEventData e) { if(button.IsInteractable())SetPressed(true); }
        public void OnPointerUp(PointerEventData e) { SetPressed(false); }
        public void OnPointerEnter(PointerEventData e) { if(Surface!=null){Surface.Hovered=true;Surface.SetVerticesDirty();} }
        public void OnPointerExit(PointerEventData e) { SetPressed(false);if(Surface!=null){Surface.Hovered=false;Surface.SetVerticesDirty();} }
        private void SetPressed(bool value) { if(Surface!=null){Surface.Pressed=value;Surface.SetVerticesDirty();} }
        private void OnDisable() { SetPressed(false); }
    }
}
