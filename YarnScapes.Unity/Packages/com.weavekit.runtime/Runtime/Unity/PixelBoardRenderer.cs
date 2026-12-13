using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WeaveKit.Core;

namespace WeaveKit.Unity
{
    public sealed class PixelBoardRenderer : MonoBehaviour, IBoardViewportTarget, IBoardZoomFeedback, IBoardNumberPolicy
    {
        public const float BoardSize = 960f;
        public const int MaxConcurrentRoutes = 4;
        private GridDefinition level;
        private BoardViewSettings settings;
        private BoardState state;
        private IRegionRoutePlanner routePlanner;
        private readonly RegionPlayback[] playbacks = new RegionPlayback[MaxConcurrentRoutes];
        private bool cancelling;
        private Color[] palette;
        private PixelCellView[] cells;
        private BatchedBoardGraphic[] unfilledBatches, restoredBatches, numberBatches;
        private int cellsPerBatch = BatchedBoardGraphic.CellsPerBatch;
        private BatchedBoardGraphic[] unselectedNumberBatches = Array.Empty<BatchedBoardGraphic>();
        private float zoomFade;
        private bool[] geometryReady;
        private readonly Queue<int> pendingGeometry = new Queue<int>();
        public bool IsRestoringGeometry => pendingGeometry.Count > 0;
        private Sprite[] artSprites, unfilledSprites;
        private Sprite shadowSprite;
        private GameObject shadowObject, gridSurface;
        private Sprite fallback;
        private int selectedColor = -1;
        private bool showNumbers;
        private Action<int> cellClicked;
        private PlushYarnBoard plushBoard;
        private ArtworkReveal artworkReveal;
        public bool UsesArtworkReveal => artworkReveal != null;
        public ArtworkReveal ArtworkView => artworkReveal;
        // The slot stays associated with one spool until that route ends or is cancelled.
        public event Action<int, int, int> RouteStarted; // slot, color, seed
        public event Action<int, int, float> RouteStitchProgressed; // slot, cell, phase
        public event Action<int, int> RouteStitchReached; // slot, cell
        public event Action<int, int> RouteEnded; // slot, color
        public event Action<int, int> RouteCancelled; // slot, color
        public event Action<int> StitchStarted;
        public event Action<int> StitchReached;
        public event Action<int, float> StitchProgressed;
        public event Action FillEnded;
        public event Action FillCancelled;
        public int FilledCount => state?.FilledCount ?? 0;
        public int TotalCount => state?.TotalCount ?? 0;
        public int ActiveRouteCount
        {
            get
            {
                int count = 0;
                foreach (var route in playbacks) if (route != null && route.IsPlaying) count++;
                return count;
            }
        }
        public bool IsFilling => ActiveRouteCount > 0;
        public int Width => level.Width;
        public int Height => level.Height;
        public int SelectedColor => selectedColor;
        public RectTransform Rect => (RectTransform)transform;
        public bool UsesReferenceYarnMaterial { get; private set; }
        public bool UsesPlushGeometry => plushBoard != null && plushBoard.Ready;

        public void Build(GridDefinition definition, BoardViewSettings viewSettings, Action<int> clicked,
            IRegionRoutePlanner routePlanner = null)
        {
            if (state != null) throw new InvalidOperationException("Create a new board view when changing definitions.");
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (viewSettings == null || viewSettings.Palette == null || viewSettings.Palette.Length != definition.ColorCount)
                throw new ArgumentException("Provide one display color per grid color.", nameof(viewSettings));
            if (viewSettings.Width <= 0 || float.IsNaN(viewSettings.Width) || float.IsInfinity(viewSettings.Width))
                throw new ArgumentOutOfRangeException(nameof(viewSettings.Width));
            level = definition; settings = viewSettings; palette = (Color[])settings.Palette.Clone();
            fallback = settings.FallbackSprite; cellClicked = clicked;
            this.routePlanner = routePlanner;
            if (this.routePlanner == null)
                this.routePlanner = settings.KnitStitches ? (IRegionRoutePlanner)new KnitRegionRoutePlanner() : new DepthFirstRegionRoutePlanner();
            state = new BoardState(level);
            for (int slot = 0; slot < playbacks.Length; slot++) CreatePlayback(slot);
            UsesReferenceYarnMaterial = settings.SmoothFilledTexture;
            Rect.anchorMin = Rect.anchorMax = Rect.pivot = new Vector2(.5f, .5f);
            Rect.sizeDelta = new Vector2(settings.Width, settings.Width * level.Height / level.Width);
            Rect.anchoredPosition = Vector2.zero;
            var shadowTexture = settings.ShadowTexture;
            if (shadowTexture != null)
            {
                shadowObject = new GameObject("SoftYarnShadow", typeof(RectTransform), typeof(Image));
                shadowObject.transform.SetParent(transform, false);
                var shadowRect = (RectTransform)shadowObject.transform;
                shadowRect.anchorMin = Vector2.zero; shadowRect.anchorMax = Vector2.one;
                shadowRect.offsetMin = shadowRect.offsetMax = new Vector2(.5f, -1.8f);
                var image = shadowObject.GetComponent<Image>();
                shadowSprite = Sprite.Create(shadowTexture, new Rect(0, 0, shadowTexture.width, shadowTexture.height), new Vector2(.5f, .5f), 100);
                image.sprite = shadowSprite; image.raycastTarget = false;
            }
            // Put all grid layers below the raised wool, including the temporary restored artwork.
            var surface = gridSurface = new GameObject("GridSurface", typeof(RectTransform));
            surface.transform.SetParent(transform, false);
            var surfaceRect = (RectTransform)surface.transform;
            surfaceRect.anchorMin = Vector2.zero; surfaceRect.anchorMax = Vector2.one;
            surfaceRect.offsetMin = surfaceRect.offsetMax = Vector2.zero;
            if (!settings.RevealFilledArtwork && settings.Wool != null)
            {
                plushBoard = gameObject.AddComponent<PlushYarnBoard>();
                if (!plushBoard.Initialize(level, palette, settings.Wool)) { Destroy(plushBoard); plushBoard = null; }
            }
            if (settings.RevealFilledArtwork)
            {
                if (settings.FilledTexture == null) throw new ArgumentException("Artwork reveal requires a texture.", nameof(viewSettings));
                var artwork = new GameObject("ApprovedArtwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage), typeof(ArtworkReveal));
                artwork.transform.SetParent(surface.transform, false);
                var artRect = (RectTransform)artwork.transform;
                artRect.anchorMin = Vector2.zero; artRect.anchorMax = Vector2.one;
                artRect.offsetMin = artRect.offsetMax = Vector2.zero;
                artworkReveal = artwork.GetComponent<ArtworkReveal>();
                artworkReveal.Initialize(level, state, settings);
                if (settings.KnitStitches)
                {
                    // Four keyline quads and one ink quad per digit must fit in a UGUI mesh.
                    int maxDigits = level.ColorCount.ToString().Length;
                    cellsPerBatch = Mathf.Min(cellsPerBatch, 64999 / (20 * maxDigits));
                    unselectedNumberBatches = BuildBatches(surface.transform, BatchedBoardGraphic.Layer.UnselectedNumbers);
                    foreach (var batch in unselectedNumberBatches) batch.enabled = false;
                }
                var labelLayer = settings.KnitStitches ? BatchedBoardGraphic.Layer.SelectedNumbers : BatchedBoardGraphic.Layer.Numbers;
                numberBatches = BuildBatches(surface.transform, labelLayer);
                foreach (var batch in numberBatches) batch.enabled = false;
            }
            else if (UsesPlushGeometry)
            {
                geometryReady = new bool[level.Cells.Count];
                unfilledBatches = BuildBatches(surface.transform, BatchedBoardGraphic.Layer.Unfilled);
                restoredBatches = BuildBatches(surface.transform, BatchedBoardGraphic.Layer.Restored);
                numberBatches = BuildBatches(surface.transform, BatchedBoardGraphic.Layer.Numbers);
                foreach (var batch in numberBatches) batch.enabled = false;
            }
            else
            {
                // Keep the standalone flat renderer and its per-cell pulse/flash behavior.
                cells = new PixelCellView[level.Cells.Count];
                artSprites = BuildSprites(settings.FilledTexture, settings.SmoothFilledTexture);
                unfilledSprites = BuildSprites(settings.UnfilledTexture, settings.SmoothUnfilledTexture, settings.UnfilledTextureIsCellTile);
                BuildFlatCells(surface.transform);
            }
            RefreshUnfilled();
        }
        private BatchedBoardGraphic[] BuildBatches(Transform parent, BatchedBoardGraphic.Layer layer)
        {
            var count = (level.Cells.Count + cellsPerBatch - 1) / cellsPerBatch;
            var result = new BatchedBoardGraphic[count];
            for (var i = 0; i < count; i++)
            {
                var go = new GameObject(layer + "_" + i, typeof(RectTransform), typeof(BatchedBoardGraphic));
                go.transform.SetParent(parent, false);
                var graphic = go.GetComponent<BatchedBoardGraphic>();
                graphic.rectTransform.anchorMin = Vector2.zero; graphic.rectTransform.anchorMax = Vector2.one;
                graphic.rectTransform.offsetMin = graphic.rectTransform.offsetMax = Vector2.zero;
                graphic.Initialize(level, state, geometryReady, settings, layer, i * cellsPerBatch, cellsPerBatch);
                result[i] = graphic;
            }
            return result;
        }
        private void BuildFlatCells(Transform parent)
        {
            var size = settings.Width / level.Width;
            var font = settings.Font;
            var longNumberScales = level.ColorCount >= 100 ? new float[level.ColorCount] : null;
            for (var i = 0; i < cells.Length; i++)
            {
                // Transparent cells still have grid coordinates, but need no UI objects.
                if (!Paintable(i)) continue;
                var go = new GameObject("Cell_" + i, typeof(RectTransform), typeof(Image), typeof(PixelCellView));
                go.transform.SetParent(parent, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.sizeDelta = Vector2.one * size;
                rect.anchoredPosition = new Vector2((i % level.Width + .5f) * size, -(i / level.Width + .5f) * size);
                var image = go.GetComponent<Image>(); image.raycastTarget = false;
                var labelObject = new GameObject("Number", typeof(RectTransform), typeof(Text));
                labelObject.transform.SetParent(go.transform, false);
                var label = labelObject.GetComponent<Text>();
                // Rasterize glyphs at sufficient resolution before scaling with the board.
                const float glyphScale = 6;
                label.font = font; label.fontSize = Mathf.RoundToInt(size * .64f * glyphScale);
                label.alignment = TextAnchor.MiddleCenter;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.raycastTarget = false;
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, .5f);
                label.rectTransform.sizeDelta = Vector2.one * size * glyphScale;
                int colorIndex = level.Cells[i];
                float scale = 1f / glyphScale;
                if (colorIndex >= 99 && font != null)
                {
                    if (longNumberScales[colorIndex] == 0)
                    {
                        label.fontStyle = settings.NumberFontStyle;
                        label.text = (colorIndex + 1).ToString();
                        // UGUI rounds the centered line to atlas pixels on both ends.
                        float advance = label.preferredWidth + 2f;
                        longNumberScales[colorIndex] = Mathf.Min(scale, size * .96f / advance);
                    }
                    scale = longNumberScales[colorIndex];
                }
                label.rectTransform.localScale = Vector3.one * scale;
                cells[i] = go.GetComponent<PixelCellView>();
                cells[i].Initialize(i, image, label, null, null);
            }
        }

        public void ClickScreenPoint(Vector2 point, Camera camera)
        {
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, point, camera, out local)) return;
            var x = Mathf.FloorToInt((local.x - Rect.rect.xMin) / Rect.rect.width * level.Width);
            var y = Mathf.FloorToInt((Rect.rect.yMax - local.y) / Rect.rect.height * level.Height);
            if (x >= 0 && y >= 0 && x < level.Width && y < level.Height) cellClicked?.Invoke(y * level.Width + x);
        }
        public IReadOnlyList<int> ConnectedRoute(int seed, int color)
            => routePlanner.Build(state, seed, color);
        private void CreatePlayback(int slot)
        {
            var route = playbacks[slot] = gameObject.AddComponent<RegionPlayback>();
            route.Initialize(new FillSession(state, routePlanner), settings.RouteStepSeconds, settings.KnitStitches);
            route.Started += seed =>
            {
                RouteStarted?.Invoke(slot, route.ColorIndex, seed);
                StitchStarted?.Invoke(seed);
            };
            route.StitchProgressed += (cell, phase) =>
            {
                if (artworkReveal != null) artworkReveal.SetActiveStitch(slot, cell, phase);
                RouteStitchProgressed?.Invoke(slot, cell, phase);
                StitchProgressed?.Invoke(cell, phase);
            };
            route.CellFilled += cell => FillVisual(cell, true);
            route.Reached += cell =>
            {
                RouteStitchReached?.Invoke(slot, cell);
                StitchReached?.Invoke(cell);
            };
            route.Completed += () =>
            {
                ClearStitch(slot);
                RouteEnded?.Invoke(slot, route.ColorIndex);
                if (!IsFilling) FillEnded?.Invoke();
            };
            route.Cancelled += () =>
            {
                ClearStitch(slot);
                RouteCancelled?.Invoke(slot, route.ColorIndex);
                if (!IsFilling) FillCancelled?.Invoke();
            };
        }

        public bool TryFill(int index, int color)
        {
            if (!isActiveAndEnabled || cancelling) return false;
            foreach (var route in playbacks)
                if (route != null && !route.IsPlaying) return route.TryPlay(index, color);
            return false;
        }

        public void CancelFills()
        {
            if (cancelling) return;
            cancelling = true;
            try
            {
                foreach (var route in playbacks) if (route != null) route.Cancel();
            }
            finally { cancelling = false; }
        }

        public int FindUnfilled(int color) => state.FindUnfilled(color);
        public bool IsReserved(int index) => state.IsReserved(index);
        public int AvailableCount(int color) => state.AvailableCount(color);
        public int FindAvailable(int color) => state.FindAvailable(color);
        public int Remaining(int color) => state.Remaining(color);
        public Vector3 CellWorldPosition(int index)
        {
            if (index < 0 || index >= level.Cells.Count) throw new ArgumentOutOfRangeException(nameof(index));
            var rect = Rect.rect;
            return Rect.TransformPoint(new Vector3(
                rect.xMin + (index % level.Width + .5f) * rect.width / level.Width,
                rect.yMax - (index / level.Width + .5f) * rect.height / level.Height, 0));
        }
        public int[] GetFilledIndices() => state.GetFilledIndices();
        public void RestoreProgress(int[] indices) => RestoreProgress(indices, false);
        public void RestoreProgress(int[] indices, bool deferGeometry)
        {
            foreach (var index in state.Restore(indices))
            {
                if (deferGeometry && UsesPlushGeometry) pendingGeometry.Enqueue(index);
                else FillVisual(index, false);
            }
            RefreshUnfilled();
        }
        private void Update()
        {
            if (pendingGeometry.Count == 0) return;
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            var budget = System.Diagnostics.Stopwatch.Frequency * .004;
            do { FillVisual(pendingGeometry.Dequeue(), false); }
            while (pendingGeometry.Count > 0 && System.Diagnostics.Stopwatch.GetTimestamp() - started < budget);
        }
        private void ClearStitch(int slot)
        {
            if (settings.KnitStitches && artworkReveal != null) artworkReveal.SetActiveStitch(slot, -1, 0);
        }

        private void FillVisual(int index, bool animate)
        {
            if (UsesArtworkReveal)
            {
                artworkReveal.RevealCell(index);
                var labels = unselectedNumberBatches.Length > 0 && level.Cells[index] != selectedColor ? unselectedNumberBatches : numberBatches;
                labels[index / cellsPerBatch].SetVerticesDirty();
            }
            else if (UsesPlushGeometry)
            {
                plushBoard.Fill(index, animate);
                geometryReady[index] = true;
                var batch = index / cellsPerBatch;
                unfilledBatches[batch].SetVerticesDirty();
                restoredBatches[batch].SetVerticesDirty();
                numberBatches[batch].SetVerticesDirty();
            }
            else
            {
                cells[index].SetFilled(SpriteAt(artSprites,index), artSprites != null ? Color.white : GetColor(level.Cells[index]));
                if (animate) { cells[index].Pulse(settings.CellPulseSeconds);cells[index].Flash(.12f); }
            }
        }
        public void ResetBoard()
        {
            CancelFills(); state.Reset();
            if (artworkReveal != null) artworkReveal.ClearSheen();
            pendingGeometry.Clear();
            if (UsesPlushGeometry) { plushBoard.Clear(); Array.Clear(geometryReady, 0, geometryReady.Length); }
            if (cells != null) foreach (var cell in cells) if (cell != null) cell.ResetAnimation();
            RefreshUnfilled();
        }
        public void SelectColor(int color)
        {
            if (color < 0 || color >= level.ColorCount) throw new ArgumentOutOfRangeException(nameof(color));
            selectedColor = color; RefreshUnfilled();
        }
        public void ClearSelection()
        {
            if (selectedColor < 0) return;
            selectedColor = -1;
            RefreshUnfilled();
        }
        // This rect inherits canvas logical units. Its local scale already includes
        // fit, pinch and pixel snapping. Wide screens still need a deliberate zoom.
        private float CellWidth => Rect.rect.width * Mathf.Abs(Rect.localScale.x) / level.Width;
        private static float ReadableSize(float width, float zoom) =>
            Mathf.Min(width, 12f + 40f * Mathf.Max(0f, zoom - 1f));
        private bool LayeredGuide => unselectedNumberBatches.Length > 0 && settings.LayeredStitchGuide;
        public bool NumbersVisibleAt(float zoom, float defaultThreshold) => LayeredGuide
            ? ReadableSize(CellWidth, zoom) > 16f : zoom >= defaultThreshold;

        public void SetNumberVisibility(bool visible)
        {
            if (showNumbers == visible) return;
            showNumbers = visible;
            if (numberBatches == null)
            {
                RefreshUnfilled();
                return;
            }
            // SetViewZoom will enable the two layered batches independently.
            if (visible && LayeredGuide) return;
            foreach (var batch in numberBatches) batch.enabled = visible;
            foreach (var batch in unselectedNumberBatches) batch.enabled = visible;
        }
        public void SetViewZoom(float zoom)
        {
            if (unselectedNumberBatches.Length == 0) return;
            artworkReveal.SetOverviewZoom(zoom);
            if (LayeredGuide)
            {
                float width = CellWidth;
                float size = ReadableSize(width, zoom);
                // Keep all matching stitches visible at fit. Only the labels start hidden.
                artworkReveal.SetStitchChart(width, size);
                if (!showNumbers) return;
                float current = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(16, 18.25f, size));
                float others = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(22, 27, size));
                float activeEm = Mathf.Clamp(.60f * width, 12f, 20f) / width;
                float otherEm = Mathf.Clamp(.51f * width, 11f, 17f) / width;
                foreach (var batch in numberBatches) batch.SetLabelStyle(current, activeEm);
                foreach (var batch in unselectedNumberBatches) batch.SetLabelStyle(others, otherEm);
                return;
            }
            float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1, 3.5f, zoom));
            if (Mathf.Approximately(fade, zoomFade)) return;
            zoomFade = fade;
            artworkReveal.SetUnselectedFade(.45f * fade);
        }
        public Color GetColor(int index) => palette[index];
        private bool Paintable(int i) => level.IsPaintable(i);
        private void RefreshUnfilled()
        {
            if (UsesArtworkReveal)
            {
                artworkReveal.Refresh(selectedColor);
                foreach (var batch in numberBatches) batch.Refresh(selectedColor);
                foreach (var batch in unselectedNumberBatches) batch.Refresh(selectedColor);
                return;
            }
            if (unfilledBatches != null)
            {
                foreach (var batch in unfilledBatches) batch.Refresh(selectedColor);
                foreach (var batch in restoredBatches) batch.Refresh(selectedColor);
                foreach (var batch in numberBatches) batch.Refresh(selectedColor);
                return;
            }
            for (var i = 0; i < cells.Length; i++)
            {
                if (!Paintable(i) || state.IsFilled(i)) continue;
                var selected = level.Cells[i] == selectedColor;
                cells[i].SetUnfilled(SpriteAt(unfilledSprites, i), selected ? settings.SelectedCellTint : Color.white, showNumbers ? (level.Cells[i] + 1).ToString() : "", settings.NumberFontStyle);
                cells[i].SetLabelColor(selected ? settings.SelectedNumberColor : settings.NumberColor);
            }
        }
        private Sprite SpriteAt(Sprite[] sprites, int i) => sprites == null ? fallback : sprites[i];
        private Sprite[] BuildSprites(Texture2D texture, bool smooth = false, bool singleTile = false)
        {
            if (texture == null) return null;
            texture.filterMode = smooth ? FilterMode.Trilinear : FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var result = new Sprite[level.Cells.Count];
            for (var y = 0; y < level.Height; y++)
            for (var x = 0; x < level.Width; x++)
            {
                if (!Paintable(y * level.Width + x)) continue;
                var left = Mathf.RoundToInt(x * texture.width / (float)level.Width);
                var right = Mathf.RoundToInt((x + 1) * texture.width / (float)level.Width);
                var top = Mathf.RoundToInt(y * texture.height / (float)level.Height);
                var bottom = Mathf.RoundToInt((y + 1) * texture.height / (float)level.Height);
                if(singleTile){left=top=0;right=texture.width;bottom=texture.height;}
                result[y * level.Width + x] = Sprite.Create(texture, new Rect(left, texture.height - bottom, right - left, bottom - top), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            }
            return result;
        }
        private void OnDisable() => CancelFills();
        private void OnDestroy()
        {
            CancelFills();
            foreach (var route in playbacks) if (route != null) DestroyOwned(route);
            if (plushBoard != null) DestroyOwned(plushBoard);
            pendingGeometry.Clear();
            if (gridSurface != null) DestroyOwned(gridSurface);
            if (shadowObject != null) DestroyOwned(shadowObject);
            if (artSprites != null) foreach (var sprite in artSprites) DestroyOwned(sprite);
            if (unfilledSprites != null) foreach (var sprite in unfilledSprites) DestroyOwned(sprite);
            if (shadowSprite != null) DestroyOwned(shadowSprite);
        }
        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
