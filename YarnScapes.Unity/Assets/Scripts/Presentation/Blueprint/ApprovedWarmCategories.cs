using System;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation.Blueprint
{
    /// <summary>Interactive category strip for the approved library calibration.
    /// Measurements are logical pixels relative to the strip's top left.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class ApprovedWarmCategories : MonoBehaviour
    {
        [Serializable]
        public sealed class TabGeometry
        {
            public string caption;
            public float left, width, height, textLeft, textTop, textHeight, underlineWidth;
        }

        public event Action<int> SelectionChanged;
        public int Selected { get; private set; } = -1;
        private Text[] labels;
        private string[] controlIds;
        private GameObject[] marks;
        private Font regular, medium;
        private ApprovedWarmCategoryInk calibratedInk;
        private RawImage[] inkViews;
        private TabGeometry[] geometry;
        private Vector2 viewportOrigin;
        private int viewportWidth;
        private static readonly Color32 Accent = new Color32(38, 112, 77, 255);
        private static readonly Color32 Ink = new Color32(52, 68, 60, 255);
        private Sprite underlineSprite;
        private Texture2D underlineTexture;

        public void Build(TabGeometry[] tabs, float width, float height, int density, bool useApprovedInk = false,
            RectTransform logicalViewport = null, Transform dividerParent = null)
        {
            if (labels != null) throw new InvalidOperationException("Create a new strip for a different layout.");
            regular = Resources.Load<Font>("Fonts/Rubik-Regular");
            medium = Resources.Load<Font>("Fonts/Rubik-Medium");
            if (!regular || !medium) throw new InvalidOperationException("Bundled Rubik fonts missing.");
            labels = new Text[tabs.Length];
            controlIds = new string[tabs.Length];
            marks = new GameObject[tabs.Length];
            geometry = tabs;
            inkViews = new RawImage[tabs.Length];
            var canvas = GetComponentInParent<Canvas>();
            if (logicalViewport || canvas)
            {
                var viewport = logicalViewport ? logicalViewport : (RectTransform)canvas.rootCanvas.transform;
                var local = viewport.InverseTransformPoint(transform.position);
                viewportOrigin = new Vector2(local.x - viewport.rect.xMin, viewport.rect.yMax - local.y);
                viewportWidth = Mathf.RoundToInt(viewport.rect.width);
                if (useApprovedInk) calibratedInk = ApprovedWarmCategoryInk.Load(density);
            }
            if (calibratedInk == null) CreateUnderline(density);

            // Chromium paints CSS borders and rounded boxes on whole logical pixels.
            // Preserve the sub-pixel advance of the text separately.
            var position = ((RectTransform)transform).anchoredPosition;
            var origin = logicalViewport ? viewportOrigin : new Vector2(position.x, -position.y);
            float snapX = Mathf.Round(origin.x) - origin.x;
            float lineTop = Mathf.Round(origin.y + height - 1) - origin.y;
            float lineWidth = Mathf.Round(origin.x + width) - Mathf.Round(origin.x);
            var line = Box(dividerParent ? dividerParent : transform, "Divider", snapX, lineTop, lineWidth, 1).gameObject.AddComponent<Image>();
            line.color = new Color32(219, 221, 214, 255);
            line.raycastTarget = false;
            for (int i = 0; i < tabs.Length; ++i)
            {
                var metric = tabs[i];
                var tab = Box(transform, metric.caption, metric.left, 0, metric.width, metric.height);
                var hit = tab.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var button = tab.gameObject.AddComponent<Button>();
                // The strip paints its own selected ink, so it keeps Transition.None; the shared
                // preparer still supplies the ring, the label and the press motion every other
                // control in the app has. The caption is the spoken name, not the GameObject name.
                WarmUI.Prepare(button,hit,metric.caption,motion:true,transition:null);
                int index = i;
                button.onClick.AddListener(() => Select(index));

                float baselineTop = Mathf.Round(origin.y + metric.textTop) - origin.y - .5f;
                var label = Box(tab, "Label", metric.textLeft, baselineTop,
                    (metric.width - metric.textLeft) * density, metric.textHeight * density);
                label.localScale = Vector3.one / density;
                var text = label.gameObject.AddComponent<Text>();
                text.fontSize = 15 * density;
                text.text = metric.caption;
                text.alignment = TextAnchor.MiddleLeft;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.supportRichText = text.raycastTarget = false;
                labels[i] = text;
                if (calibratedInk != null)
                {
                    var ink = Box(tab, "Text ink", 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
                    ink.raycastTarget = false;
                    inkViews[i] = ink;
                }

                float textX = origin.x + metric.left + metric.textLeft;
                float markLeft = metric.textLeft + Mathf.Round(textX) - textX;
                float markWidth = Mathf.Round(textX + metric.underlineWidth) - Mathf.Round(textX);
                var mark = Box(tab, "Selection", markLeft, lineTop - 3, markWidth, 3);
                var image = mark.gameObject.AddComponent<Image>();
                image.sprite = calibratedInk != null ? calibratedInk.Underline : underlineSprite;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = density;
                image.color = calibratedInk != null ? (Color32)Color.white : Accent;
                image.raycastTarget = false;
                marks[i] = mark.gameObject;
            }
            Select(0);
        }

        public void Select(int index)
        {
            if (index < 0 || index >= labels.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (index == Selected) return;
            Selected = index;
            for (int i = 0; i < labels.Length; ++i)
            {
                bool active = i == index;
                RefreshLabel(i, active);
                marks[i].SetActive(active);
            }
            SelectionChanged?.Invoke(index);
        }

        public void SetControlId(int index, string id)
        {
            controlIds[index] = id;
            labels[index].transform.parent.name = id;
        }

        public string GetCaption(int index) => labels[index].text;

        public void SetCaption(int index, string caption)
        {
            labels[index].text = caption ?? string.Empty;
            labels[index].transform.parent.name = controlIds[index] ?? labels[index].text;
            RefreshLabel(index, Selected == index);
            // The ring cached the old caption as its spoken name; a translation must replace it.
            WarmFocusRing.Attach(labels[index].GetComponentInParent<Button>(), labels[index].text);
        }

        private void RefreshLabel(int index, bool active)
        {
            var text = labels[index];
            text.font = active ? medium : regular;
            var color = active ? Accent : Ink;
            if (calibratedInk != null)
            {
                var tab = geometry[index];
                var ink = inkViews[index];
                bool matched = calibratedInk.Place(ink, text.text, active, viewportWidth,
                    viewportOrigin + new Vector2(tab.left, 0), tab.width);
                ink.enabled = matched;
                // Keep a live Text with the real caption for semantics and localization.
                // Only the known English raster takes over painting; new captions stay native.
                if (matched) color.a = 0;
            }
            text.color = color;
        }

        // Generate a nine-sliced three-unit capsule from geometry, at the target pixel density.
        private void CreateUnderline(int density)
        {
            int side = 3 * density;
            float radius = side / 2f;
            underlineTexture = new Texture2D(side + 1, side, TextureFormat.RGBA32, false);
            underlineTexture.filterMode = FilterMode.Bilinear;
            underlineTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < side; y++)
            for (int x = 0; x <= side; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < 8; sy++)
                for (int sx = 0; sx < 8; sx++)
                {
                    float px = x + (sx + .5f) / 8;
                    float dx = px - Mathf.Clamp(px, radius, radius + 1);
                    float dy = y + (sy + .5f) / 8 - radius;
                    if (dx * dx + dy * dy <= radius * radius) coverage++;
                }
                underlineTexture.SetPixel(x, y, new Color(1, 1, 1, coverage / 64f));
            }
            underlineTexture.Apply();
            underlineSprite = Sprite.Create(underlineTexture, new Rect(0, 0, side + 1, side),
                new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, 0, radius, 0));
        }

        private void OnDestroy()
        {
            calibratedInk?.Dispose();
            if (Application.isPlaying) { Destroy(underlineSprite); Destroy(underlineTexture); }
            else { DestroyImmediate(underlineSprite); DestroyImmediate(underlineTexture); }
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
