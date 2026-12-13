using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Presentation
{
    /// <summary>The keyboard and gamepad entry point for a page. A built page never selected a
    /// control, so the first directional press had nowhere to start and the focus ring could
    /// never appear on any screen. Touch must not light a ring, so the first selection waits
    /// for navigation input: a tap alone never arms it.</summary>
    internal sealed class WarmFocus : MonoBehaviour
    {
        // Per canvas, not per process: the app canvas and the weaving canvas are alive at
        // different times and each owns its own control order.
        private RectTransform page;
        private Selectable first;
        private bool armed;
        private GameObject lastSelected;
        private readonly List<Selectable> controls = new List<Selectable>();
        private readonly List<List<Selectable>> bands = new List<List<Selectable>>();
        private readonly List<ScrollRect> scrollers = new List<ScrollRect>();

        /// <summary>Registers a page. The nearest overlay wins, then the approved frame, so a
        /// settings sheet opened over the weaving chrome does not hand the ring back to the board
        /// beneath it, while a plain page still spans the mast, the content and the footer.</summary>
        internal static void Begin(RectTransform node)
        {
            if (!Application.isPlaying || !node) return;
            for (var cursor = node; cursor; cursor = cursor.parent as RectTransform)
            {
                if (cursor.GetComponent<WarmOverlayFade>()) { Root(cursor); return; }
                if (cursor.GetComponent<ApprovedWarmFrame>()) { Root(cursor); return; }
            }
            var canvas = node.GetComponentInParent<Canvas>();
            Root(canvas ? (RectTransform)canvas.rootCanvas.transform : node);
        }

        /// <summary>Registers only what is under this node. A modal must not hand navigation
        /// back to the page it covers.</summary>
        internal static void BeginExactly(RectTransform scope)
        {
            if (!Application.isPlaying || !scope) return;
            Root(scope);
        }

        private static void Root(RectTransform scope)
        {
            var canvas = scope.GetComponentInParent<Canvas>();
            var host = canvas ? canvas.rootCanvas.gameObject : scope.gameObject;
            var driver = host.GetComponent<WarmFocus>();
            if (!driver) driver = host.AddComponent<WarmFocus>();
            // Geometry decides the wiring, so the rects have to be final before they are read.
            Canvas.ForceUpdateCanvases();
            driver.page = scope;
            driver.armed = false;
            driver.lastSelected = null;
            driver.Wire();
        }

        private void Wire()
        {
            controls.Clear();
            bands.Clear();
            page.GetComponentsInChildren(true, controls);
            for (int i = controls.Count - 1; i >= 0; --i)
            {
                var control = controls[i];
                // A scrollbar is navigation chrome the arrows already drive; putting it in the
                // ring order makes every page twice as long to traverse.
                if (!control || !control.IsActive() || !control.IsInteractable() ||
                    control.GetComponentInParent<Scrollbar>(true)) controls.RemoveAt(i);
            }
            controls.Sort(ByReadingOrder);
            foreach (var control in controls)
            {
                if (bands.Count == 0 || !SameBand(bands[bands.Count - 1][0], control))
                    bands.Add(new List<Selectable>());
                bands[bands.Count - 1].Add(control);
            }
            foreach (var band in bands)
                band.Sort((a, b) => Left((RectTransform)a.transform).CompareTo(Left((RectTransform)b.transform)));
            for (int row = 0; row < bands.Count; ++row)
            for (int column = 0; column < bands[row].Count; ++column)
            {
                var control = bands[row][column];
                var navigation = new Navigation { mode = Navigation.Mode.Explicit };
                // Left and right stay inside the band; up and down cross to the nearest column,
                // which is what a grid expects and a single column degrades into cleanly.
                if (column > 0) navigation.selectOnLeft = bands[row][column - 1];
                if (column + 1 < bands[row].Count) navigation.selectOnRight = bands[row][column + 1];
                navigation.selectOnUp = Nearest(row - 1, control);
                navigation.selectOnDown = Nearest(row + 1, control);
                control.navigation = navigation;
            }
            first = controls.Count > 0 ? controls[0] : null;
        }

        private int ByReadingOrder(Selectable a, Selectable b)
        {
            var left = (RectTransform)a.transform;
            var right = (RectTransform)b.transform;
            int top = Top(right).CompareTo(Top(left));
            return top != 0 ? top : Left(left).CompareTo(Left(right));
        }

        private static bool SameBand(Selectable a, Selectable b)
        {
            var left = (RectTransform)a.transform;
            var right = (RectTransform)b.transform;
            float height = Mathf.Min(left.rect.height * left.lossyScale.y, right.rect.height * right.lossyScale.y);
            return Mathf.Abs(Top(left) - Top(right)) <= Mathf.Max(4f, height * .5f);
        }

        private Selectable Nearest(int row, Selectable from)
        {
            if (row < 0 || row >= bands.Count) return null;
            float x = CenterX((RectTransform)from.transform);
            Selectable best = null;
            float distance = float.MaxValue;
            foreach (var candidate in bands[row])
            {
                float delta = Mathf.Abs(CenterX((RectTransform)candidate.transform) - x);
                if (delta >= distance) continue;
                distance = delta;
                best = candidate;
            }
            return best;
        }

        private static float Top(RectTransform rect) =>
            rect.TransformPoint(new Vector3(rect.rect.xMin, rect.rect.yMax)).y;

        private static float Left(RectTransform rect) =>
            rect.TransformPoint(new Vector3(rect.rect.xMin, rect.rect.yMax)).x;

        private static float CenterX(RectTransform rect) => rect.TransformPoint(rect.rect.center).x;

        private void Update()
        {
            if (!Application.isPlaying) return;
            bool navigating = NavigationPressed();
            if (!armed)
            {
                if (!navigating) return;
                armed = true;
            }
            var events = EventSystem.current;
            if (!events) return;
            var current = events.currentSelectedGameObject;
            if (!current || !current.activeInHierarchy)
            {
                if (first) events.SetSelectedGameObject(first.gameObject);
                current = events.currentSelectedGameObject;
            }
            if (!current) return;
            if (current != lastSelected)
            {
                lastSelected = current;
                KeepVisible(current);
            }
            // The ring normally appears from OnSelect, which only fires when the selection
            // changes. A tap selects without a ring, so pressing a direction key on an
            // already-selected control would move the player with nothing to look at.
            if (navigating) LightRing(current);
        }

        private static void LightRing(GameObject selected)
        {
            if (selected && selected.TryGetComponent<WarmFocusRing>(out var ring)) ring.SetRing(true);
        }

        private static bool NavigationPressed()
        {
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow) ||
                Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.A) ||
                Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.D) ||
                Input.GetKeyDown(KeyCode.Tab)) return true;
            return Mathf.Abs(Input.GetAxisRaw("Horizontal")) > .5f ||
                   Mathf.Abs(Input.GetAxisRaw("Vertical")) > .5f;
        }

        // uGUI scrolls on drag, not on selection. Without this the ring happily walks onto a
        // card that is still below the fold and the player sees it vanish.
        private void KeepVisible(GameObject selected)
        {
            var rect = selected ? selected.transform as RectTransform : null;
            if (!rect) return;
            scrollers.Clear();
            selected.GetComponentsInParent(true, scrollers);
            foreach (var scroll in scrollers)
            {
                if (!scroll || !scroll.viewport || !scroll.content) continue;
                var view = scroll.viewport;
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(view, rect);
                var area = view.rect;
                float vertical = 0f, horizontal = 0f;
                if (scroll.vertical)
                {
                    if (bounds.max.y > area.yMax) vertical = bounds.max.y - area.yMax;
                    else if (bounds.min.y < area.yMin) vertical = bounds.min.y - area.yMin;
                }
                if (scroll.horizontal)
                {
                    if (bounds.max.x > area.xMax) horizontal = bounds.max.x - area.xMax;
                    else if (bounds.min.x < area.xMin) horizontal = bounds.min.x - area.xMin;
                }
                float range = scroll.content.rect.height - area.height;
                if (scroll.vertical && range > 0 && Mathf.Abs(vertical) > .5f)
                    scroll.verticalNormalizedPosition =
                        Mathf.Clamp01(scroll.verticalNormalizedPosition + vertical / range);
                range = scroll.content.rect.width - area.width;
                if (scroll.horizontal && range > 0 && Mathf.Abs(horizontal) > .5f)
                    scroll.horizontalNormalizedPosition =
                        Mathf.Clamp01(scroll.horizontalNormalizedPosition + horizontal / range);
            }
            scrollers.Clear();
        }
    }
}
