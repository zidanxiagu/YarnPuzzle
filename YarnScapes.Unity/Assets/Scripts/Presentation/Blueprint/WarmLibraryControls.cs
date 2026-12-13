using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation.Blueprint
{
    public static class WarmLibraryControls
    {
        private static readonly string[] NavCaptions = { "Library", "Daily", "Collection", "More" };
        private static readonly string[] NavLabelIds = { "nav-home-label", "nav-daily-label", "nav-collection-label", "nav-more-label" };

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

        // A fourth destination is opt-in. With no handler it has no hit area or
        // empty slot, and the three normal destinations use the full bar width.
        public static void Navigation(RectTransform navigationSlot, Vector2 viewportSize,
            HomeTab selected, Action<HomeTab> onSelected, Action onMore = null)
        {
            int count = onMore == null ? 3 : 4;
            float span = Mathf.Max(0,navigationSlot.rect.width-14) / count;
            var keys = new[] { "library","daily","collection","more" };
            var icons = new Image[count];
            var halos = new RectTransform[count];
            var labels = new B2Label[count];

            void Highlight(HomeTab current)
            {
                for (int j=0; j<count; j++)
                {
                    bool active = j == (int)current;
                    halos[j].gameObject.SetActive(active);
                    icons[j].sprite = B2UI.SpriteFor(keys[j] + (active ? "On" : ""));
                    var label = labels[j];
                    label.Weight = active ? 700 : 500;
                    label.font = WarmLibraryFonts.PageRubik(label.Weight);
                    label.color = B2UI.C(active ? "#216C48" : "#516358");
                }
            }

            var extra = navigationSlot.Find("TabMore");
            if (extra) extra.gameObject.SetActive(onMore!=null);
            for (int i=0; i<count; i++)
            {
                int index=i;
                string id = i==3 ? "TabMore" : "Tab"+(HomeTab)i;
                var slot = navigationSlot.Find(id) as RectTransform;
                if (!slot)
                {
                    slot = Box(navigationSlot,id,0,0,span,70);
                    WarmUI.Hit(slot,null).transition = Selectable.Transition.None;
                    B2UI.Panel(slot,"Highlight",0,8,61,32,"#E1F1E7",16);
                    B2UI.Skin(slot,"Icon",keys[i],0,8.5f,49,31);
                    B2UI.Text(slot,NavLabelIds[i],NavCaptions[i],0,43.5f,span,18,13.5f,500,
                        "#516358",TextAnchor.MiddleCenter,-.14f);
                }
                Place(slot,7+span*i,1,span,70);
                halos[i]=(RectTransform)slot.Find("Highlight");
                icons[i]=slot.Find("Icon").GetComponent<Image>();
                labels[i]=slot.Find(NavLabelIds[i]).GetComponent<B2Label>();
                Place(halos[i],(span-61)/2,8,61,32);
                Place(icons[i].rectTransform,(span-49)/2,8.5f,49,31);
                labels[i].rectTransform.sizeDelta = new Vector2(span*2,36);
                var button = slot.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => {
                    if (index==3) { onMore?.Invoke(); return; }
                    var tab=(HomeTab)index;
                    Highlight(tab);
                    onSelected?.Invoke(tab);
                });
            }
            Highlight(selected);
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
