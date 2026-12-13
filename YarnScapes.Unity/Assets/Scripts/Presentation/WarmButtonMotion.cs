using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    internal sealed class WarmButtonMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerEnterHandler, IPointerExitHandler, ISubmitHandler
    {
        private const float PressTime = .065f;
        private const float ReleaseTime = .18f;
        private readonly List<Graphic> graphics = new List<Graphic>();
        private readonly List<WarmButtonInk> inks = new List<WarmButtonInk>();
        private RectTransform rect;
        private Button button;
        private Coroutine animation;
        private int? pointer;
        private bool inside;
        private float amount;

        internal static void Attach(Button target)
        {
            if (!target.TryGetComponent<WarmButtonMotion>(out _)) target.gameObject.AddComponent<WarmButtonMotion>();
        }

        private void Awake()
        {
            rect = (RectTransform)transform;
            button = GetComponent<Button>();
        }

        private bool CanPress => isActiveAndEnabled && button && button.IsActive() && button.IsInteractable();

        // A graphic can be on the hit object itself (settings rows), below it (cards), or
        // generated after the button (calibrated labels). Their original transforms stay intact.
        private void CollectInk()
        {
            inks.Clear();
            GetComponentsInChildren(true, graphics);
            foreach (var graphic in graphics)
            {
                if (graphic.GetComponentInParent<Button>(true) != button) continue;
                // The focus ring is navigation chrome, not button ink: scaling it with the press
                // would make the outline breathe every time a key is held.
                if (graphic.GetComponentInParent<WarmFocusRing>(true)) continue;
                if (!graphic.TryGetComponent<WarmButtonInk>(out var ink)) ink = graphic.gameObject.AddComponent<WarmButtonInk>();
                ink.Bind(rect);
                inks.Add(ink);
            }
            graphics.Clear();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!CanPress || pointer.HasValue || e.button != PointerEventData.InputButton.Left) return;
            pointer = e.pointerId;
            inside = true;
            BeginPress();
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (pointer != e.pointerId || !inside) return;
            inside = false;
            Release(false);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (pointer != e.pointerId || inside || e.dragging || !CanPress) return;
            inside = true;
            BeginPress();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (pointer != e.pointerId || e.button != PointerEventData.InputButton.Left) return;
            // ScrollRect's drag takeover sends pointer-up on the former press target.
            bool completed = inside && !e.dragging && CanPress;
            pointer = null;
            inside = false;
            Release(completed);
        }

        public void OnSubmit(BaseEventData e)
        {
            if (!CanPress || pointer.HasValue) return;
            CollectInk();
            Release(true);
        }

        private void BeginPress()
        {
            StopAnimation();
            CollectInk();
            SetAmount(Mathf.Max(amount, .38f));
            // The visual press and the haptic arrive together; the tick is rate-limited inside
            // WarmHaptics so a scroll drag cannot retrigger it.
            WarmHaptics.Tick();
            animation = StartCoroutine(Animate(true, false));
        }

        private void Release(bool rebound)
        {
            StopAnimation();
            if (!CanPress) { ResetMotion(); return; }
            if (rebound) SetAmount(Mathf.Max(amount, .68f));
            if (Mathf.Abs(amount) > .0001f) animation = StartCoroutine(Animate(false, rebound));
        }

        private IEnumerator Animate(bool pressing, bool rebound)
        {
            float start = amount, startTime = Time.unscaledTime;
            float duration = pressing ? PressTime : rebound ? ReleaseTime : PressTime;
            while (CanPress)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - startTime) / duration);
                float next;
                if (pressing) next = Mathf.Lerp(start, 1, 1 - (1-t)*(1-t));
                else if (!rebound) next = start * (1-Mathf.SmoothStep(0,1,t));
                else
                {
                    // A damped return: one shallow overshoot, then exactly the resting mesh.
                    next = start * (1-t)*(1-t)*Mathf.Cos(t*1.18f*Mathf.PI);
                }
                SetAmount(next);
                if (t >= 1) break;
                yield return null;
            }
            if (pressing)
            {
                // A held control can become disabled before the input module delivers pointer-up.
                while (CanPress && pointer.HasValue && inside) yield return null;
            }
            if (!CanPress) { pointer = null; inside = false; SetAmount(0); }
            animation = null;
        }

        private void StopAnimation()
        {
            if (animation != null) StopCoroutine(animation);
            animation = null;
        }

        private void SetAmount(float value)
        {
            if (value == amount) return;
            amount = value;
            float size = Mathf.Max(1, Mathf.Max(rect.rect.width, rect.rect.height));
            float scale = 1 - value * Mathf.Min(.045f, 4.5f / size);
            foreach (var ink in inks) if (ink) ink.SetPose(scale, -value);
        }

        private void ResetMotion()
        {
            StopAnimation();
            pointer = null;
            inside = false;
            SetAmount(0);
        }

        private void OnApplicationFocus(bool focused) { if (!focused) ResetMotion(); }
        private void OnApplicationPause(bool paused) { if (paused) ResetMotion(); }
        private void OnDisable() { ResetMotion(); }
    }
}
