using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation.Blueprint
{
    public static class WarmLibraryControls
    {
        private static readonly string[] NavCaptions = { "Library", "Daily", "Collection" };
        private static readonly string[] NavLabelIds = { "nav-home-label", "nav-daily-label", "nav-collection-label" };

        // DOM text range advances at 15px in the approved Rubik font, in CSS layout units (1/64px).
        // Additional categories size themselves to the larger of the regular and selected native text.
        private static readonly Dictionary<string, float> CategoryAdvances = new Dictionary<string, float>
        {
            { "All", 18.359375f }, { "Animals", 55.6875f }, { "Nature", 47.484375f },
            { "Objects", 53.09375f }, { "Mandala", 58.421875f }
        };

        public static ApprovedWarmCategories Categories(RectTransform parent, Rect rect,
            IReadOnlyList<string> categoryIds, string selectedId, Action<string> onSelected,
            Func<string,string> captionForId = null)
        {
            var frame = parent.GetComponentInParent<ApprovedWarmFrame>();
            var viewport = frame ? (RectTransform)frame.transform :
                (RectTransform)parent.GetComponentInParent<Canvas>().rootCanvas.transform;
            float viewportWidth = viewport.rect.width;
            int density = Density(viewportWidth);
            float padding = viewportWidth <= 380 ? 6 : Mathf.Clamp(viewportWidth * .05f - 10, 6, 12);
            padding = Mathf.Round(padding * 64) / 64;
            var geometry = new ApprovedWarmCategories.TabGeometry[categoryIds.Count];
            int selected = 0;
            float x = 0;
            var regular = Resources.Load<Font>("Fonts/Rubik-Regular");
            var medium = Resources.Load<Font>("Fonts/Rubik-Medium");
            for (int i = 0; i < geometry.Length; i++)
            {
                var id = categoryIds[i];
                string caption = captionForId != null ? captionForId(id) : (id == "Animal" ? "Animals" : id);
                bool first = i == 0;
                if (i == 5) x = Mathf.Max(x, rect.width + 3);
                float advance;
                if (!CategoryAdvances.TryGetValue(caption, out advance))
                    advance = Mathf.Max(Measure(regular, caption, density), Measure(medium, caption, density));
                float pad = first ? 5 : padding;
                float width = Mathf.Max(44, advance + 2 * pad);
                geometry[i] = new ApprovedWarmCategories.TabGeometry {
                    caption = caption, left = x, width = width, height = 45,
                    textLeft = first ? pad : (width-advance)*.5f, textTop = 13.5f,
                    textHeight = 18, underlineWidth = first ? 18 : width-2*pad
                };
                x += width + 3;
                if (id == selectedId) selected = i;
            }

            var strip = Box(parent, "CategoryStrip", rect.x, rect.y, rect.width, rect.height);
            var content = strip;
            float overflow = Mathf.Max(0, x - 3 - rect.width);
            if (overflow > 0)
            {
                var hit = strip.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                // Keep the snapped 1px divider outside this mask. A fractional viewport edge
                // otherwise attenuates its last physical pixel row. Only the moving tabs clip.
                var clip = Box(strip, "Viewport", 0, 0, rect.width, rect.height);
                clip.gameObject.AddComponent<RectMask2D>();
                var scroll = strip.gameObject.AddComponent<WarmLibraryCategoryScroll>();
                content = Box(clip, "Categories", 0, 0, rect.width + overflow, rect.height);
                scroll.horizontal = true;
                scroll.vertical = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.viewport = clip;
                scroll.content = content;
                scroll.scrollSensitivity = 36;
            }

            var categories = content.gameObject.AddComponent<ApprovedWarmCategories>();
            if (geometry.Length == 0) return categories;
            categories.Build(geometry, rect.width, rect.height, density, true, viewport,
                content == strip ? null : strip);
            for (int i = 0; i < categoryIds.Count; i++)
                categories.SetControlId(i, "Category_" + categoryIds[i]);
            categories.Select(selected);
            if (overflow > 0)
            {
                var tab = geometry[selected];
                float toSelected = Mathf.Clamp(tab.left + tab.width - rect.width, 0, overflow);
                content.anchoredPosition = new Vector2(-toSelected, 0);
            }
            categories.SelectionChanged += i => onSelected?.Invoke(categoryIds[i]);
            return categories;
        }

        public static void Navigation(RectTransform navigationSlot, Vector2 viewportSize,
            HomeTab selected, Action<HomeTab> onSelected)
        {
            int density = Density(viewportSize.x);
            float width = navigationSlot.rect.width;
            float height = viewportSize.y <= 710 ? 56 : 63;
            float span = Mathf.Max(0, width-24);
            float originLeft = (viewportSize.x-width)*.5f;
            float originTop = viewportSize.y-navigationSlot.rect.height;
            var glyphs = new ApprovedWarmNavGlyph[3];
            var labels = new WarmLibraryNavLabel[3];
            for (int i=0; i<3; i++)
            {
                var tab = (HomeTab)i;
                string id = "Tab"+tab;
                var buttonRect = navigationSlot.Find(id) as RectTransform;
                if (!buttonRect) buttonRect = Box(navigationSlot, id, 0, 0, 0, 0);
                float left = 12 + Mathf.Floor(span*i/3*64)/64;
                float right = 12 + Mathf.Floor(span*(i+1)/3*64)/64;
                Place(buttonRect, left, 1, right-left, height);
                var hit = buttonRect.GetComponent<Image>() ?? buttonRect.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var button = buttonRect.GetComponent<Button>() ?? buttonRect.gameObject.AddComponent<Button>();
                WarmButtonMotion.Attach(button);
                button.transition = Selectable.Transition.None;
                button.targetGraphic = hit;
                var glyph = buttonRect.GetComponent<ApprovedWarmNavGlyph>() ?? buttonRect.gameObject.AddComponent<ApprovedWarmNavGlyph>();
                glyph.Bind(tab, selected==tab, viewportSize, new Vector2(originLeft+left,originTop+1));
                glyphs[i] = glyph;
                var labelRect = buttonRect.Find(NavLabelIds[i]) as RectTransform;
                if (!labelRect) labelRect = Box(buttonRect, NavLabelIds[i], 0, 0, 0, 0);
                Place(labelRect, 0, (height-51)*.5f + 33, (right-left)*density, 18*density);
                labelRect.localScale = Vector3.one/density;
                var label = labelRect.GetComponent<Text>() ?? labelRect.gameObject.AddComponent<Text>();
                label.fontSize = 15*density;
                label.text = NavCaptions[i];
                label.alignment = TextAnchor.MiddleCenter;
                label.supportRichText = label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                var artwork = buttonRect.GetComponent<WarmLibraryNavLabel>() ?? buttonRect.gameObject.AddComponent<WarmLibraryNavLabel>();
                artwork.Bind(label, selected==tab);
                labels[i] = artwork;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => {
                    for (int j=0; j<glyphs.Length; j++)
                    {
                        bool active = (HomeTab)j==tab;
                        glyphs[j].SetSelected(active);
                        labels[j].SetSelected(active);
                    }
                    onSelected?.Invoke(tab);
                });
            }
        }

        private static int Density(float logicalWidth)
        {
            return Mathf.Clamp(Mathf.RoundToInt(Screen.width / Mathf.Max(1, logicalWidth)), 1, 8);
        }

        private static float Measure(Font font, string text, int density)
        {
            var settings = new TextGenerationSettings {
                font = font, fontSize = 15*density, scaleFactor = 1, lineSpacing = 1, richText = false,
                textAnchor = TextAnchor.UpperLeft, horizontalOverflow = HorizontalWrapMode.Overflow,
                verticalOverflow = VerticalWrapMode.Overflow, generationExtents = new Vector2(100000, 200)
            };
            using (var generator = new TextGenerator())
                return Mathf.Ceil(generator.GetPreferredWidth(text, settings)) / density;
        }

        private static RectTransform Box(RectTransform parent, string id, float x, float y, float w, float h)
        {
            var rect = new GameObject(id, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.gameObject.layer = parent.gameObject.layer;
            Place(rect,x,y,w,h);
            return rect;
        }

        private static void Place(RectTransform rect,float x,float y,float width,float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x,-y);
            rect.sizeDelta = new Vector2(width,height);
        }
    }
}
