using System;
using UnityEngine;

namespace WeaveKit.Unity
{
    public interface ICellPositionSource { Vector3 CellWorldPosition(int index); }
    public interface IBoardZoomFeedback { void SetViewZoom(float zoom); }
    // Optional for boards whose label threshold depends on the fitted cell size.
    public interface IBoardNumberPolicy { bool NumbersVisibleAt(float zoom, float defaultThreshold); }
    public interface IBoardViewportTarget : ICellPositionSource
    {
        RectTransform Rect { get; }
        int FindUnfilled(int color);
        void SetNumberVisibility(bool visible);
        void ClickScreenPoint(Vector2 point, Camera camera);
    }

    [Serializable]
    public sealed class BoardViewSettings
    {
        public float Width = 960f;
        public Color[] Palette;
        public Font Font;
        public FontStyle NumberFontStyle = FontStyle.Bold;
        public Color SelectedCellTint = new Color32(79, 79, 79, 255);
        public Color SelectedNumberColor = Color.white;
        public Color NumberColor = new Color32(64, 64, 64, 207);
        public Sprite FallbackSprite;
        public Texture2D FilledTexture, UnfilledTexture, ShadowTexture;
        public bool SmoothFilledTexture, SmoothUnfilledTexture;
        public bool UnfilledTextureIsCellTile;
        // Preserve an authored textile image and reveal it using the unchanged logical grid.
        public bool RevealFilledArtwork;
        public bool KnitStitches;
        public bool LayeredStitchGuide;
        // Longest side of the idle overview; zoom and needle motion use full-resolution fabric.
        public int OverviewResolution;
        // Optional undyed cloth photographed in the same coordinates as FilledTexture.
        public Texture2D UnworkedArtwork;
        public float CellPulseSeconds = .12f;
        public float RouteStepSeconds = .045f;
        public WoolRenderAssets Wool;
    }

    [Serializable]
    public sealed class WoolRenderAssets
    {
        public Shader Strand, Fiber, Pile, Bed, Height, Composite;
        public Texture2D Filaments;
        public int RenderLayer = 30;
        public int GeometrySeed = 326863;
    }

    [Serializable]
    public sealed class ThreadStyle
    {
        // Optional local tangent for a side outlet; zero retains the default curve.
        public Vector2 SourceExitOffset = Vector2.zero;
        public float Width = 7.5f;
        public float ShadowWidth = 9f;
        public float ShadowOffset = 2.5f;
        public float TextureRepeatLength = 180f;
        public float FollowSpeed = 32f;
        public float FadeSpeed = 3f;
        public int TrailLength = 16;
        public int CurveSegments = 48;
        public float TipSize = 32f;
    }

    [Serializable]
    public sealed class ViewportSettings
    {
        public float Padding = 28f;
        // Fraction of the centered board to keep visible at 1x. A full grid is the default.
        public Vector2 FitFraction = Vector2.one;
        public bool SnapFitToLogicalPixels;
        public float MaxZoom = 8f;
        public float FocusZoom = 3.2f;
        public float NumberZoom = 1.15f;
        public float ScrollFactor = 1.2f;
    }
}
