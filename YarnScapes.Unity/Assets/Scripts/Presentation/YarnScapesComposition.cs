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
            return new BoardViewSettings
            {
                Palette = Palette(level), FallbackSprite = fallback,
                Font = YarnTheme.Body,
                SelectedCellTint = YarnTheme.Hex(0xD3F8FF),
                SelectedNumberColor = YarnTheme.Ink,
                NumberColor = YarnTheme.Ink,
                FilledTexture = approved ? art : filled != null ? filled : art,
                SmoothFilledTexture = approved || filled != null, RevealFilledArtwork = approved,
                UnfilledTexture = UIArtV2.NumberedCell,
                UnfilledTextureIsCellTile = true, SmoothUnfilledTexture = true,
                ShadowTexture = approved ? null : Resources.Load<Texture2D>("YarnMaterialsV1/" + level.levelId + "_shadow"),
                CellPulseSeconds = level.fillAnimationSeconds, RouteStepSeconds = level.routeStepSeconds,
                Wool = approved ? null : WoolAssets()
            };
        }
    }
}
