using UnityEngine;
using WeaveKit.Core;
using WeaveKit.Unity;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    /// <summary>The project boundary: recovered level DTOs, display dyes and resource paths stay here.</summary>
    public static class YarnScapesComposition
    {
        public static GridDefinition Grid(LevelDefinition level)
            => new GridDefinition(level.width, level.height, level.palette.Length, level.cells, level.emptyCellValue);

        public static Color[] Palette(LevelDefinition level)
        {
            var colors = new Color[level.palette.Length];
            for (var i = 0; i < colors.Length; i++) colors[i] = CozyYarnPalette.Soft(CozyYarnPalette.For(level, i));
            return colors;
        }

        public static WoolRenderAssets WoolAssets() => WeaveKitResources.LoadWool();

        public static BoardViewSettings BoardSettings(LevelDefinition level, Sprite fallback, Texture2D art)
        {
            var approved = art != null && art.name == level.levelId;
            var filled = Resources.Load<Texture2D>("YarnMaterialsV1/" + level.levelId + "_filled");
            var unfilled = Resources.Load<Texture2D>("YarnMaterialsV1/" + level.levelId + "_unfilled");
            var settings = new BoardViewSettings
            {
                Palette = Palette(level), FallbackSprite = fallback,
                Font = WarmLibraryFonts.Rubik(700), NumberFontStyle = FontStyle.Normal,
                FilledTexture = approved ? art : filled != null ? filled : art,
                SmoothFilledTexture = approved || filled != null, RevealFilledArtwork = approved,
                KnitStitches = approved, OverviewResolution = approved && Application.isPlaying ? 780 : 0,
                UnworkedArtwork = approved && level.unfilledImageResource?.StartsWith(LevelArtwork.UnworkedRoot, System.StringComparison.Ordinal) == true
                    ? Resources.Load<Texture2D>(level.unfilledImageResource) : null,
                UnfilledTexture = UIArtV2.NumberedCell,
                UnfilledTextureIsCellTile = true, SmoothUnfilledTexture = true,
                ShadowTexture = approved ? null : Resources.Load<Texture2D>("YarnMaterialsV1/" + level.levelId + "_shadow"),
                CellPulseSeconds = level.fillAnimationSeconds, RouteStepSeconds = level.routeStepSeconds,
                Wool = approved ? null : WoolAssets()
            };
            if (approved) settings.NumberColor = new Color32(24, 24, 24, 255);
            return settings;
        }
    }
}
