using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    /// <summary>One place that answers "is haptics on?" for input feedback. Completion owns its
    /// own reward pattern; this covers the light tick a press should give.</summary>
    internal static class WarmHaptics
    {
        private static bool? enabledOverride;
        private static float lastTick = -1f;

        /// <summary>Set by the settings screen so a press honours the player's choice without
        /// every caller holding a reference to the store.</summary>
        internal static void SetEnabled(bool enabled) => enabledOverride = enabled;

        internal static bool Enabled => enabledOverride ?? true;

        internal static void Tick()
        {
            if (!Enabled) return;
            // A drag over a scroll view fires press and resume repeatedly. 45 ms keeps the tick
            // tied to a deliberate press instead of machine-gunning the motor.
            if (Time.unscaledTime - lastTick < .045f) return;
            lastTick = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidTick();
#elif UNITY_IOS && !UNITY_EDITOR
            // UISelectionFeedbackGenerator, shipped in the same plugin file that carries the
            // completion impact. Silence if the device has no Taptic engine: the call is a no-op
            // there, so there is nothing to guard against.
            WovenPressTick();
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void WovenPressTick();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            enabledOverride = null;
            lastTick = -1f;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void AndroidTick()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                using (var view = window.Call<AndroidJavaObject>("getDecorView"))
                using (var api = new AndroidJavaClass("android.os.Build$VERSION"))
                using (var feedback = new AndroidJavaClass("android.view.HapticFeedbackConstants"))
                {
                    // VIRTUAL_KEY is the tick a keyboard gives: the lightest constant that has
                    // existed since API 5. CLOCK_TICK sounds like a stopwatch, not a press.
                    if (view.Call<bool>("hasWindowFocus"))
                        view.Call<bool>("performHapticFeedback", feedback.GetStatic<int>("VIRTUAL_KEY"));
                }
            }
            catch (AndroidJavaException) { /* Activity gone; a tick is not worth a retry. */ }
        }
#endif
    }

    /// <summary>Draws a focus ring for keyboard and gamepad navigation and carries a spoken
    /// label for the control. Boxes built by <see cref="WarmUI"/> have no accessible name, so
    /// without this a screen reader announces "SettingsIcon" instead of "Settings".</summary>
    [DisallowMultipleComponent]
    internal sealed class WarmFocusRing : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerDownHandler
    {
        private const string RingName = "FocusRing";
        private RectTransform ring;
        private string explicitLabel;

        /// <summary>The name a screen reader should say. Resolved lazily: most controls are
        /// bound to a button before their caption exists (a card is clickable first and labelled
        /// a few lines later), and a cached string would either be empty or stuck on the English
        /// text after a language change.</summary>
        internal string SpokenLabel
        {
            get
            {
                if (!string.IsNullOrEmpty(explicitLabel)) return explicitLabel;
                var caption = GetComponentInChildren<Text>(true);
                return caption ? caption.text : null;
            }
        }

        internal static WarmFocusRing Attach(Selectable target, string spokenLabel = null)
        {
            if (!target) return null;
            var component = target.GetComponent<WarmFocusRing>();
            if (!component) component = target.gameObject.AddComponent<WarmFocusRing>();
            component.Build(spokenLabel);
            return component;
        }

        /// <summary>Reveals or hides the ring from outside. Navigation input can arrive while the
        /// control is already selected (a tap selected it first), and uGUI sends no second
        /// OnSelect then, so only the driver can light the ring in that case.</summary>
        internal void SetRing(bool visible) => SetVisible(visible);

        private void Build(string spokenLabel)
        {
            if (!string.IsNullOrEmpty(spokenLabel)) explicitLabel = spokenLabel;
            if (ring) return;
            var self = (RectTransform)transform;
            // Four thin edges drawn just outside the control, never a filled plate: a child
            // graphic renders on top of its parent's face, so a filled ring would cover the
            // button it is meant to outline.
            ring = WarmUI.Box(self, RingName, 0, 0, self.rect.width, self.rect.height);
            ring.anchorMin = Vector2.zero;
            ring.anchorMax = Vector2.one;
            ring.pivot = Vector2.one * .5f;
            ring.offsetMin = new Vector2(-2.5f, -2.5f);
            ring.offsetMax = new Vector2(2.5f, 2.5f);
            ring.gameObject.SetActive(false);
            // 2-unit stroke, drawn as four separate rectangles just outside the control.
            const float stroke = 2f;
            Edge(ring, "Top", new Vector2(0, 1), Vector2.one, stroke, horizontal: true);
            Edge(ring, "Bottom", Vector2.zero, new Vector2(1, 0), stroke, horizontal: true);
            Edge(ring, "Left", new Vector2(0, 0), new Vector2(0, 1), stroke, horizontal: false);
            Edge(ring, "Right", new Vector2(1, 0), Vector2.one, stroke, horizontal: false);
        }

        private static void Edge(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            float stroke, bool horizontal)
        {
            var edge = WarmUI.Box(parent, name, 0, 0, 0, 0);
            edge.anchorMin = anchorMin;
            edge.anchorMax = anchorMax;
            edge.pivot = Vector2.one * .5f;
            // A horizontal edge spans the width and is `stroke` tall; a vertical edge spans the
            // height. Anchors already pin it to the side of the parent that matters.
            if (horizontal)
            {
                edge.offsetMin = new Vector2(0, anchorMin.y > .5f ? 0 : -stroke);
                edge.offsetMax = new Vector2(0, anchorMin.y > .5f ? stroke : 0);
            }
            else
            {
                edge.offsetMin = new Vector2(anchorMin.x > .5f ? 0 : -stroke, 0);
                edge.offsetMax = new Vector2(anchorMin.x > .5f ? stroke : 0, 0);
            }
            var image = edge.gameObject.AddComponent<Image>();
            image.color = WarmUI.Green;
            image.raycastTarget = false;
        }

        public void OnPointerDown(PointerEventData eventData) => SetVisible(false);

        public void OnSelect(BaseEventData eventData)
        {
            // A tap also selects in uGUI: Selectable.OnPointerDown calls SetSelectedGameObject,
            // so every click would light the ring. That select passes the PointerEventData of the
            // click, and Selectable's own OnPointerDown runs before this component's, so timing
            // cannot tell the two apart. The event type can: only keyboard and gamepad
            // navigation selects with a bare BaseEventData, so the ring stays tap-free.
            if (eventData is PointerEventData) return;
            SetVisible(true);
        }

        public void OnDeselect(BaseEventData eventData) => SetVisible(false);

        private void OnDisable() => SetVisible(false);

        private void SetVisible(bool visible)
        {
            // The driver asks on every frame a direction key is held; only a real change may
            // touch the hierarchy.
            if (ring && ring.gameObject.activeSelf != visible) ring.gameObject.SetActive(visible);
        }
    }
}
