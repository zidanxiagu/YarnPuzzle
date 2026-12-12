using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    internal static class WarmLibraryFonts
    {
        // Logical pixels. Only the wordmark and page title use the display face.
        internal const float FeatureSize = 22f;
        internal const float SubtitleSize = 20f;
        internal const float BodySize = 16f;
        internal const float CaptionSize = 14f;
        internal const float CalendarNoteSize = 12f;
        internal static float DisplaySize(float viewportWidth) => Mathf.Clamp(viewportWidth * .105f, 38, 46);

        internal static float WrappedHeight(string text, Font font, float size, float width, int density)
        {
            var settings = new TextGenerationSettings {
                font = font, fontSize = Mathf.RoundToInt(size*density), scaleFactor = 1, lineSpacing = 1,
                textAnchor = TextAnchor.UpperLeft, richText = false,
                generationExtents = new Vector2(Mathf.Max(1,width)*density, 0),
                horizontalOverflow = HorizontalWrapMode.Wrap, verticalOverflow = VerticalWrapMode.Overflow
            };
            using (var generator = new TextGenerator())
                return Mathf.Max(Mathf.Ceil(size*1.25f), Mathf.Ceil(generator.GetPreferredHeight(text,settings)/density));
        }

        private static Font regular, medium, bold;
        private static Font pageRegular, pageMedium;

        internal static Font Rubik(int weight)
        {
            if (weight >= 600) return bold ? bold : (bold = Resources.Load<Font>("Fonts/Rubik-Bold"));
            if (weight >= 500) return medium ? medium : (medium = Resources.Load<Font>("Fonts/Rubik-Medium"));
            return regular ? regular : (regular = Resources.Load<Font>("Fonts/Rubik-Regular"));
        }

        // Secondary pages request different sizes and characters. Separate imports give them
        // independent dynamic atlases, so opening a calendar cannot repack visible library glyphs.
        internal static Font PageRubik(int weight)
        {
            if (weight >= 600) return Rubik(weight);
            if (weight >= 500) return pageMedium ? pageMedium : (pageMedium = Resources.Load<Font>("Fonts/PageRubik-Medium"));
            return pageRegular ? pageRegular : (pageRegular = Resources.Load<Font>("Fonts/PageRubik-Regular"));
        }

        internal static Font ForHeading(bool semibold)
        {
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && (DEVELOPMENT_BUILD || YARNSCAPES_LOCAL_FONT_PREVIEW))
            return LocalBaskerville.LayoutFont(semibold);
#else
            return Rubik(semibold ? 700 : 500);
#endif
        }

        internal static string HeadingSource(bool semibold)
        {
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && (DEVELOPMENT_BUILD || YARNSCAPES_LOCAL_FONT_PREVIEW))
            if (LocalBaskerville.Available(semibold)) return "macOS CoreText / " + LocalBaskerville.Face(semibold);
#endif
            return semibold ? "Rubik Bold (fallback)" : "Rubik Medium (fallback)";
        }

        // The label remains the owner of its semantic text. Only its pixels in a Mac development
        // preview are drawn by the installed typeface; the font file never enters Unity assets.
        internal static void ApplyHeading(Text label, bool semibold, float logicalSize, float tracking, int density, bool fitTitle=false)
        {
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && (DEVELOPMENT_BUILD || YARNSCAPES_LOCAL_FONT_PREVIEW))
            if (LocalBaskerville.Draw(label, semibold, logicalSize, tracking, density, fitTitle)) return;
#endif
            if (!fitTitle) return;
            var rect = label.rectTransform;
            var settings = label.GetGenerationSettings(rect.rect.size);
            using (var generator = new TextGenerator())
            {
                generator.Populate(label.text,settings);
                if (generator.lineCount <= 1) return;
                float height = generator.GetPreferredHeight(label.text,settings) / label.pixelsPerUnit;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(height));
            }
        }
    }
}
