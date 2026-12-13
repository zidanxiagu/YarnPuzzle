using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    internal static class WarmLibraryFonts
    {
        // Logical pixels. One five-step ladder, used by every page. Anything outside this
        // list is a bug. The audit found seven steps where 14/15/16 read as the same size on
        // a 390pt screen, so 16 and 14 collapse into 17/13 and 20 merges into 22.
        internal const float DisplayMin = 36f;
        internal const float DisplayMax = 40f;
        internal const float FeatureSize = 22f;
        internal const float BodySize = 17f;
        internal const float SegmentSize = 15f;
        internal const float CaptionSize = 13f;

        // The footer used to be Bold 15, the heaviest type in the app. 13 Medium keeps it
        // below the card titles it was competing with.
        internal const float NavSize = 13f;

        // 1.0 stacked two lines on top of each other; 1.25 is the UI body range the audit
        // asks for and reads as two separate lines at every size in the ladder above.
        internal const float LineSpacing = 1.25f;

        // Corner radii: three steps only. Primitive atlases keep their baked radii; this
        // governs the code-drawn rounded surfaces (buttons, dialogs, pills, chips).
        internal const float RadiusSmall = 6f;
        internal const float RadiusMedium = 10f;
        internal const float RadiusPill = 14f;

        internal static float DisplaySize(float viewportWidth) =>
            Mathf.Clamp(viewportWidth * .099f, DisplayMin, DisplayMax);

        // Serif tracking is tight at display sizes but destructive below them.
        internal static float TitleTracking(float size) => -size * .022f;
        internal static float BrandTracking(float size) => -size * .012f;

        internal static float WrappedHeight(string text, Font font, float size, float width, int density)
        {
            var settings = new TextGenerationSettings {
                font = font, fontSize = Mathf.RoundToInt(size*density), scaleFactor = 1, lineSpacing = LineSpacing,
                textAnchor = TextAnchor.UpperLeft, richText = false,
                generationExtents = new Vector2(Mathf.Max(1,width)*density, 0),
                horizontalOverflow = HorizontalWrapMode.Wrap, verticalOverflow = VerticalWrapMode.Overflow
            };
            using (var generator = new TextGenerator())
                return Mathf.Max(Mathf.Ceil(size*LineSpacing*1.05f), Mathf.Ceil(generator.GetPreferredHeight(text,settings)/density));
        }

        private static Font regular, medium, bold;
        private static Font pageRegular, pageMedium, pageBold;
        private static Font headingRegular, headingMedium;

        internal static Font Rubik(int weight)
        {
            if (weight >= 600) return bold ? bold : (bold = Resources.Load<Font>("Fonts/Rubik-Bold"));
            if (weight >= 500) return medium ? medium : (medium = Resources.Load<Font>("Fonts/Rubik-Medium"));
            return regular ? regular : (regular = Resources.Load<Font>("Fonts/Rubik-Regular"));
        }

        // Secondary pages request different sizes and characters. Separate imports give them
        // independent dynamic atlases, so opening a calendar cannot repack visible library glyphs.
        // Every weight is covered here: falling back to the shared Rubik-Bold would reintroduce
        // exactly the atlas repack this split exists to prevent.
        internal static Font PageRubik(int weight)
        {
            if (weight >= 600) return pageBold ? pageBold : (pageBold = Resources.Load<Font>("Fonts/PageRubik-Bold"));
            if (weight >= 500) return pageMedium ? pageMedium : (pageMedium = Resources.Load<Font>("Fonts/PageRubik-Medium"));
            return pageRegular ? pageRegular : (pageRegular = Resources.Load<Font>("Fonts/PageRubik-Regular"));
        }

        // The display face is bundled. It is the same file in the editor, a development
        // build and a release build, so the player sees the drawing the design was made from.
        // Newsreader is SIL OFL 1.1; see Fonts/Newsreader-OFL.txt.
        internal static Font ForHeading(int weight)
        {
            if (weight >= 600)
                return headingMedium ? headingMedium : (headingMedium = Resources.Load<Font>("Fonts/Newsreader-Medium"));
            return headingRegular ? headingRegular : (headingRegular = Resources.Load<Font>("Fonts/Newsreader-Regular"));
        }

        internal static Font ForHeading(bool semibold) => ForHeading(semibold ? 600 : 400);

        internal static string HeadingSource(bool semibold) =>
            (semibold ? "Newsreader-Medium" : "Newsreader-Regular") + " (bundled)";

        internal static void ApplyHeading(Text label, bool semibold, float logicalSize, float tracking,
            int density, bool fitTitle=false)
        {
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
