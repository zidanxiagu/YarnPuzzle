using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation.Blueprint
{
    public static class WarmLibraryControls
    {
        private static readonly string[] NavCaptions = { "tab.library", "tab.daily", "tab.collection" };
        private static readonly string[] NavLabelIds = { "nav-home-label", "nav-daily-label", "nav-collection-label" };

        // Ready to continue reading the strip. A dead column before the last tab hid the
        // fact that anything was scrollable at all.
        private const float PeekWidth = 22f;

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
                string caption = captionForId != null ? captionForId(id) : WarmText.Category(id);
                bool first = i == 0;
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

            // If the tabs miss the strip by less than a finger, tighten the padding until they
            // fit. Six short English labels do fit at 390; long translations fall through to
            // the scrolling branch below, which now always shows a sliver of the next tab.
            float needed = x - 3;
            if (needed > rect.width)
            {
                for (float tighter = padding - 1; tighter >= 2; tighter -= 1)
                {
                    float test = 0;
                    for (int i = 0; i < geometry.Length; i++)
                    {
                        var id = categoryIds[i];
                        string caption = captionForId != null ? captionForId(id) : WarmText.Category(id);
                        if (!CategoryAdvances.TryGetValue(caption, out var advance))
                            advance = Mathf.Max(Measure(regular, caption, density), Measure(medium, caption, density));
                        test += Mathf.Max(44, advance + 2 * (i == 0 ? 3 : tighter)) + 3;
                    }
                    if (test - 3 > rect.width) continue;
                    padding = tighter;
                    x = 0;
                    for (int i = 0; i < geometry.Length; i++)
                    {
                        var id = categoryIds[i];
                        string caption = captionForId != null ? captionForId(id) : WarmText.Category(id);
                        if (!CategoryAdvances.TryGetValue(caption, out var advance))
                            advance = Mathf.Max(Measure(regular, caption, density), Measure(medium, caption, density));
                        float pad = i == 0 ? 3 : padding;
                        float width = Mathf.Max(44, advance + 2 * pad);
                        geometry[i].left = x;
                        geometry[i].width = width;
                        geometry[i].textLeft = i == 0 ? pad : (width-advance)*.5f;
                        geometry[i].underlineWidth = i == 0 ? 18 : width-2*pad;
                        x += width + 3;
                    }
                    break;
                }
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
            if (overflow > 0) AddScrollAffordance(strip, rect.width, rect.height);
            return categories;
        }

        // Fade the trailing edge so the clipped tab reads as "more to the right" rather than
        // as a strip that ends mid-word.
        private static void AddScrollAffordance(RectTransform strip, float width, float height)
        {
            var fade = Box(strip, "ScrollFade", width - PeekWidth, 0, PeekWidth, height);
            fade.SetAsLastSibling();
            var image = fade.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = FadeSprite();
            image.type = Image.Type.Simple;
            image.color = new Color(1, 1, 1, 1);
        }

        private static Sprite fadeSprite;

        // Paper on the right, transparent on the left. Built once, in code, so the atlas
        // bake does not need a new tile.
        private static Sprite FadeSprite()
        {
            if (fadeSprite) return fadeSprite;
            const int steps = 64;
            var texture = new Texture2D(steps, 1, TextureFormat.RGBA32, false) {
                name = "CategoryScrollFade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var paper = (Color)WarmUI.Paper;
            for (int x = 0; x < steps; x++)
            {
                float t = 1 - x / (float)(steps - 1);
                texture.SetPixel(x, 0, new Color(paper.r, paper.g, paper.b, Mathf.SmoothStep(0, 1, t)));
            }
            texture.Apply(false, true);
            return fadeSprite = Sprite.Create(texture, new Rect(0, 0, steps, 1), new Vector2(.5f, .5f), 100,
                0, SpriteMeshType.FullRect);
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
                // Glyph plus caption is the footer's own artwork, so it keeps Transition.None.
                // The ring and spoken name come from the shared preparer; the caption is loaded
                // after this point, so it re-attaches there once the localised text is known.
                WarmUI.Prepare(button,hit,null,motion:true,transition:null);
                var glyph = buttonRect.GetComponent<ApprovedWarmNavGlyph>() ?? buttonRect.gameObject.AddComponent<ApprovedWarmNavGlyph>();
                glyph.Bind(tab, selected==tab, viewportSize, new Vector2(originLeft+left,originTop+1));
                glyphs[i] = glyph;
                var labelRect = buttonRect.Find(NavLabelIds[i]) as RectTransform;
                if (!labelRect) labelRect = Box(buttonRect, NavLabelIds[i], 0, 0, 0, 0);
                Place(labelRect, 0, (height-51)*.5f + 33, (right-left)*density, 18*density);
                labelRect.localScale = Vector3.one/density;
                var label = labelRect.GetComponent<Text>() ?? labelRect.gameObject.AddComponent<Text>();
                label.fontSize = Mathf.RoundToInt(WarmLibraryFonts.NavSize)*density;
                label.text = WarmText.Get(NavCaptions[i]);
                label.alignment = TextAnchor.MiddleCenter;
                label.supportRichText = label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                // Medium, not Bold: the footer used to be the heaviest type in the app and
                // competed with the page title. Localised captions shrink instead of clipping.
                label.resizeTextForBestFit = true;
                // The nav caption is now 13, so the floor has to sit below it or a long German
                // label has nowhere left to shrink to. 10 is still legible at the footer's
                // 3x density on a phone.
                label.resizeTextMinSize = Mathf.Max(1, Mathf.RoundToInt(10*density));
                label.resizeTextMaxSize = label.fontSize;
                if (WarmText.IsRightToLeft) label.alignment = TextAnchor.MiddleCenter;
                var artwork = buttonRect.GetComponent<WarmLibraryNavLabel>() ?? buttonRect.gameObject.AddComponent<WarmLibraryNavLabel>();
                artwork.Bind(label, selected==tab);
                // The caption now exists; this is the footer's accessible name ("Library", not
                // "TabLibrary" and not "nav-home-label").
                WarmFocusRing.Attach(button,label.text);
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
                font = font, fontSize = Mathf.RoundToInt(WarmLibraryFonts.NavSize)*density, scaleFactor = 1,
                lineSpacing = 1, richText = false,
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
