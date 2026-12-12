using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation.Blueprint
{
    /// <summary>The approved layout shell, in logical pixels. Attach to a full viewport
    /// whose Canvas units match the design viewport; put live UI in the two slots.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class ApprovedWarmFrame : MonoBehaviour
    {
        private RectTransform outerLine, paper, divider;
        private float bottomInset;
        private bool navigationVisible = true;

        public RectTransform Content { get; private set; }
        public RectTransform Navigation { get; private set; }

        public void Configure(bool showNavigation, float bottomSafeInset)
        {
            navigationVisible = showNavigation;
            bottomInset = Mathf.Max(0, bottomSafeInset);
            if (!paper)
            {
                var viewport = (RectTransform)transform;
                var backdrop = Slot(viewport, "Outside", new Color32(232, 233, 227, 255));
                outerLine = Slot(backdrop, "FrameBorder", new Color32(219, 221, 214, 255));
                paper = Slot(backdrop, "Page", new Color32(245, 245, 240, 255));
                Content = Slot(paper, "Content", null);
                Navigation = Slot(paper, "Navigation", new Color32(255, 255, 255, 255));
                divider = Slot(Navigation, "Divider", new Color32(219, 221, 214, 255));
            }
            Layout();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (divider) Layout();
        }

        private void Layout()
        {
            var viewport = ((RectTransform)transform).rect;
            var width = Mathf.Min(viewport.width, 670f);
            CenterColumn(paper, width);
            CenterColumn(outerLine, width + (viewport.width >= 520f ? 2f : 0f));

            float barHeight = navigationVisible
                ? 1f + (viewport.height <= 710f ? 56f : 63f) + Mathf.Max(3f, bottomInset)
                : 0f;
            Content.offsetMin = new Vector2(0, barHeight);
            Navigation.gameObject.SetActive(navigationVisible);
            Navigation.anchorMin = Vector2.zero;
            Navigation.anchorMax = Vector2.right;
            Navigation.offsetMin = Vector2.zero;
            Navigation.offsetMax = new Vector2(0, barHeight);
            divider.anchorMin = Vector2.up;
            divider.anchorMax = Vector2.one;
            divider.offsetMin = Vector2.down;
            divider.offsetMax = Vector2.zero;
        }

        private static RectTransform Slot(Transform parent, string name, Color32? color)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (color.HasValue)
            {
                var fill = rect.gameObject.AddComponent<Image>();
                fill.color = color.Value;
                fill.raycastTarget = false;
            }
            return rect;
        }

        private static void CenterColumn(RectTransform rect, float width)
        {
            rect.anchorMin = new Vector2(.5f, 0f);
            rect.anchorMax = new Vector2(.5f, 1f);
            rect.offsetMin = new Vector2(-width / 2f, 0f);
            rect.offsetMax = new Vector2(width / 2f, 0f);
        }
    }
}
