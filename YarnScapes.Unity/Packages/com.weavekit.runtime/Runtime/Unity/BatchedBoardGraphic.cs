using UnityEngine;
using UnityEngine.UI;
using WeaveKit.Core;

namespace WeaveKit.Unity
{
    // A bounded set of quads replaces thousands of Image/Text objects and Sprite slices.
    // Each layer shares the board's state and uses the original atlas sampling coordinates.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BatchedBoardGraphic : MaskableGraphic
    {
        public const int CellsPerBatch = 1024;
        public enum Layer { Unfilled, Restored, Numbers, SelectedNumbers, UnselectedNumbers }
        private GridDefinition grid;
        private BoardState state;
        private bool[] geometryReady;
        private BoardViewSettings settings;
        private Layer layer;
        private int start, end, selected = -1;
        private Texture2D atlas;
        private Font font;
        private bool populating;
        private float labelAlpha = 1f, emRatio;
        private readonly UIVertex[] quad = new UIVertex[4];
        private string[] labels;
        private bool IsNumberLayer => layer == Layer.Numbers || layer == Layer.SelectedNumbers || layer == Layer.UnselectedNumbers;

        public override Texture mainTexture => IsNumberLayer && font != null
            ? font.material.mainTexture : atlas != null ? atlas
            : settings?.FallbackSprite != null ? settings.FallbackSprite.texture : base.mainTexture;

        public void Initialize(GridDefinition definition, BoardState progress, bool[] rendered,
            BoardViewSettings options, Layer kind, int first)
        {
            Initialize(definition, progress, rendered, options, kind, first, CellsPerBatch);
        }

        internal void Initialize(GridDefinition definition, BoardState progress, bool[] rendered,
            BoardViewSettings options, Layer kind, int first, int batchSize)
        {
            grid = definition; state = progress; geometryReady = rendered; settings = options;
            layer = kind; start = first; end = Mathf.Min(first + batchSize, grid.Cells.Count);
            font = options.Font;
            // The temporary restored surface uses the same gray knit with the display dye,
            // so its colors agree with the final wool even when the source art uses other dyes.
            atlas = options.UnfilledTexture;
            if (atlas != null)
            {
                atlas.filterMode = options.SmoothUnfilledTexture ? FilterMode.Trilinear : FilterMode.Point;
                atlas.wrapMode = TextureWrapMode.Clamp;
            }
            labels = new string[grid.ColorCount];
            for (var i = 0; i < labels.Length; i++) labels[i] = (i + 1).ToString();
            raycastTarget = false;
            SetAllDirty();
        }

        public void Refresh(int colorIndex) { selected = colorIndex; SetVerticesDirty(); }

        // Reuse the atlas and don't rebuild any meshes when only panning.
        internal void SetLabelStyle(float opacity, float ratio)
        {
            if (opacity <= 0f) { enabled = false; return; }
            bool changed = !Mathf.Approximately(emRatio, ratio) || !Mathf.Approximately(labelAlpha, opacity);
            emRatio = ratio;
            labelAlpha = opacity;
            if (!enabled) enabled = true;
            else if (changed) SetVerticesDirty();
        }

        protected override void OnEnable() { base.OnEnable(); Font.textureRebuilt += FontRebuilt; }
        protected override void OnDisable() { Font.textureRebuilt -= FontRebuilt; base.OnDisable(); }
        private void FontRebuilt(Font changed)
        {
            if (changed != font || !IsNumberLayer || populating || !IsActive()) return;
            if (CanvasUpdateRegistry.IsRebuildingGraphics() || CanvasUpdateRegistry.IsRebuildingLayout()) UpdateGeometry();
            else SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (grid == null) return;
            var rect = rectTransform.rect;
            var width = rect.width / grid.Width;
            var height = rect.height / grid.Height;
            var keyline = emRatio == 0 && (layer == Layer.SelectedNumbers || layer == Layer.UnselectedNumbers)
                ? Mathf.Min(width, height) * .055f : 0f;
            var numberWidth = width * .96f - 2f * keyline;
            var fontSize = Mathf.Max(1, Mathf.RoundToInt(settings.Width / grid.Width * .64f * 6));
            populating = true;
            try
            {
                if (IsNumberLayer)
                {
                    if (font == null) return;
                    font.RequestCharactersInTexture("0123456789", fontSize, settings.NumberFontStyle);
                }
                for (var index = start; index < end; index++)
                {
                    if (!grid.IsPaintable(index)) continue;
                    if (layer == Layer.Restored)
                    {
                        if (!state.IsFilled(index) || geometryReady[index]) continue;
                    }
                    else if (state.IsFilled(index)) continue;
                    var x = index % grid.Width; var y = index / grid.Width;
                    var left = rect.xMin + x * width; var top = rect.yMax - y * height;
                    var isSelected = grid.Cells[index] == selected;
                    if (IsNumberLayer)
                    {
                        if ((layer == Layer.SelectedNumbers && !isSelected) || (layer == Layer.UnselectedNumbers && isSelected)) continue;
                        AddNumber(vh, labels[grid.Cells[index]], fontSize, numberWidth, left + width * .5f, top - height * .5f,
                            isSelected ? settings.SelectedNumberColor : settings.NumberColor,
                            layer == Layer.UnselectedNumbers ? keyline : 0f);
                        continue;
                    }
                    var tint = layer == Layer.Restored ? settings.Palette[grid.Cells[index]]
                        : isSelected ? settings.SelectedCellTint : Color.white;
                    var uv = new Vector4(0, 0, 1, 1);
                    if (atlas != null && !settings.UnfilledTextureIsCellTile)
                    {
                        uv = new Vector4(Mathf.RoundToInt(x * atlas.width / (float)grid.Width) / (float)atlas.width,
                            1 - Mathf.RoundToInt((y + 1) * atlas.height / (float)grid.Height) / (float)atlas.height,
                            Mathf.RoundToInt((x + 1) * atlas.width / (float)grid.Width) / (float)atlas.width,
                            1 - Mathf.RoundToInt(y * atlas.height / (float)grid.Height) / (float)atlas.height);
                    }
                    else if (settings.FallbackSprite != null)
                        uv = UnityEngine.Sprites.DataUtility.GetOuterUV(settings.FallbackSprite);
                    AddQuad(vh, left, top - height, left + width, top, tint,
                        new Vector2(uv.x, uv.y), new Vector2(uv.x, uv.w), new Vector2(uv.z, uv.w), new Vector2(uv.z, uv.y));
                }
            }
            finally { populating = false; }
        }

        private void AddNumber(VertexHelper vh, string text, int size, float availableWidth, float centerX, float centerY, Color tint, float outline)
        {
            var advance = 0f; var minY = int.MaxValue; var maxY = int.MinValue;
            foreach (var c in text)
                if (font.GetCharacterInfo(c, out var glyph, size, settings.NumberFontStyle))
                { advance += glyph.advance; minY = Mathf.Min(minY, glyph.minY); maxY = Mathf.Max(maxY, glyph.maxY); }
            if (minY == int.MaxValue || availableWidth <= 0) return;
            // Use the same glyph atlas for both layers. In the chart view, leave
            // some horizontal padding even when the thread number has several digits.
            var divisor = text.Length > 2 ? Mathf.Max(6f, advance / availableWidth) : 6f;
            var outlineColor = Color.white;
            if (emRatio > 0f)
            {
                divisor = Mathf.Max(advance / (availableWidth * .86f), size * grid.Width / (emRatio * rectTransform.rect.width));
                tint.a *= labelAlpha;
                // On cutout motifs a white digit can overhang a transparent stitch.
                // Protect its silhouette without putting a backing behind the cell.
                if (layer == Layer.SelectedNumbers && grid.TotalCount < grid.Cells.Count)
                {
                    outline = .055f * size / divisor;
                    outlineColor = new Color(0f, 0f, 0f, .46f * tint.a);
                }
            }
            var x = centerX - advance / (2f * divisor);
            var baseline = centerY - (minY + maxY) / (2f * divisor);
            foreach (var c in text)
                if (font.GetCharacterInfo(c, out var glyph, size, settings.NumberFontStyle))
                {
                    float left = x + glyph.minX / divisor, right = x + glyph.maxX / divisor;
                    float bottom = baseline + glyph.minY / divisor, top = baseline + glyph.maxY / divisor;
                    if (outline > 0)
                    {
                        AddGlyph(-outline, 0f, outlineColor);
                        AddGlyph(outline, 0f, outlineColor);
                        AddGlyph(0f, -outline, outlineColor);
                        AddGlyph(0f, outline, outlineColor);
                    }
                    AddGlyph(0f, 0f, tint);

                    void AddGlyph(float dx, float dy, Color color)
                    {
                        AddQuad(vh, left + dx, bottom + dy, right + dx, top + dy, color,
                            glyph.uvBottomLeft, glyph.uvTopLeft, glyph.uvTopRight, glyph.uvBottomRight);
                    }
                    x += glyph.advance / divisor;
                }
        }

        private void AddQuad(VertexHelper vh, float left, float bottom, float right, float top, Color tint,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            for (var i = 0; i < 4; i++) { quad[i] = UIVertex.simpleVert; quad[i].color = tint; }
            quad[0].position = new Vector3(left, bottom); quad[0].uv0 = uv0;
            quad[1].position = new Vector3(left, top); quad[1].uv0 = uv1;
            quad[2].position = new Vector3(right, top); quad[2].uv0 = uv2;
            quad[3].position = new Vector3(right, bottom); quad[3].uv0 = uv3;
            vh.AddUIVertexQuad(quad);
        }
    }
}
