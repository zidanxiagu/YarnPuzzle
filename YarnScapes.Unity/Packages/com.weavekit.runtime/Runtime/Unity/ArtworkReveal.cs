using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WeaveKit.Core;

namespace WeaveKit.Unity
{
    // One progress texel per logical cell. Each needle animates a separate material
    // parameter so a partially pulled loop is never counted as a saved stitch.
    [RequireComponent(typeof(RawImage))]
    public sealed class ArtworkReveal : MonoBehaviour
    {
        private GridDefinition grid;
        private BoardState state;
        private Texture2D progress;
        private static readonly int[] ActiveStitches = {
            Shader.PropertyToID("_ActiveStitch"), Shader.PropertyToID("_ActiveStitch1"),
            Shader.PropertyToID("_ActiveStitch2"), Shader.PropertyToID("_ActiveStitch3")
        };
        private static readonly int GridSize = Shader.PropertyToID("_GridSize");
        private static readonly int UnselectedFade = Shader.PropertyToID("_UnselectedFade");
        private static readonly int StitchChart = Shader.PropertyToID("_StitchChart");
        private Vector4 chart;
        // The sheen is separate from progress so changing spools or saving never
        // interrupts an earlier region or bakes a highlight into restored yarn.
        private static readonly int SheenMap = Shader.PropertyToID("_SheenMap");
        private static readonly int SheenActive = Shader.PropertyToID("_SheenActive");
        private Texture2D sheen;
        private Color32[] sheenPixels;
        private struct LoopLight
        {
            public int Pixel;
            public float Start;
            public bool Spark, Reduced;
        }
        private readonly List<LoopLight> lights = new List<LoopLight>();
        public bool IsFinishingRegion => lights.Count != 0;
        private bool layeredGuide;
        private Color32[] pixels;
        private byte[] guideTones;
        private byte[] fringeOwners;
        private Material ownedMaterial;
        private RawImage image;
        private bool dirty;
        private int overviewResolution, activeSlots;
        private bool atFit, overviewDirty = true, showingOverview;
        private RenderTexture overview;
        private static readonly int SourceAlphaFactor = Shader.PropertyToID("_SourceAlphaFactor");
        private static readonly int OverviewTex = Shader.PropertyToID("_OverviewTex");
        private static readonly int SampleOverview = Shader.PropertyToID("_SampleOverview");
        public Texture2D Artwork { get; private set; }
        public Texture2D ProgressTexture => progress;

        public void Initialize(GridDefinition definition, BoardState board, BoardViewSettings settings)
        {
            var shader = Resources.Load<Shader>(settings.KnitStitches ? "WeaveKit/KnittedArtwork" : "WeaveKit/ArtworkReveal");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("Artwork reveal shader unavailable.");
            grid = definition; state = board; Artwork = settings.FilledTexture;
            image = GetComponent<RawImage>(); image.texture = Artwork; image.color = Color.white; image.raycastTarget = false;
            progress = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false, true)
            { name = "ArtworkProgress", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            pixels = new Color32[grid.Cells.Count];
            ownedMaterial = new Material(shader) { name = "ArtworkRevealMaterial" };
            ownedMaterial.SetTexture("_ProgressTex", progress);
            if (settings.KnitStitches)
            {
                // Porter–Duff source-over retains the alpha of an opaque board mat and
                // preserves coverage when this same fabric is drawn on a transparent target.
                if (settings.OverviewResolution > 0)
                    ownedMaterial.SetInt(SourceAlphaFactor, (int)UnityEngine.Rendering.BlendMode.One);
                overviewResolution = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)
                    ? settings.OverviewResolution : 0;
                guideTones = CreateGuideTones(settings.Palette);
                layeredGuide = settings.LayeredStitchGuide;
                if ((settings.UnworkedArtwork != null || layeredGuide) && grid.TotalCount < grid.Cells.Count)
                    fringeOwners = FindFringeOwners();
                ownedMaterial.SetTexture("_FiberTex", Resources.Load<Texture2D>("WeaveKit/Wool/wool_filaments"));
                ownedMaterial.SetTexture("_KnitSwatch", Resources.Load<Texture2D>("WeaveKit/Wool/Stockinette"));
                ownedMaterial.SetTexture("_UnworkedTex", settings.UnworkedArtwork);
                ownedMaterial.SetFloat("_HasUnworkedTex", settings.UnworkedArtwork != null ? 1f : 0f);
            }
            else ownedMaterial.SetColor("_SelectedTint", settings.SelectedCellTint);
            image.material = ownedMaterial;
            Refresh(-1); Upload();
        }

        // Small parts of a photographed yarn can cross the chart's empty-cell boundary.
        // Store a relative offset in each such cell's unused alpha byte so its fibers
        // can follow the live progress of the closest playable stitch.
        private byte[] FindFringeOwners()
        {
            var owners = new byte[grid.Cells.Count];
            for (int i = 0; i < owners.Length; i++)
            {
                if (grid.IsPaintable(i)) continue;
                int x = i % grid.Width, y = i / grid.Width;
                int nearest = int.MaxValue;
                for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= grid.Width || yy >= grid.Height) continue;
                    int distance = dx * dx + dy * dy;
                    if (distance >= nearest || !grid.IsPaintable(yy * grid.Width + xx)) continue;
                    nearest = distance;
                    owners[i] = (byte)(1 + (dy + 2) * 5 + dx + 2);
                }
            }
            return owners;
        }

        private static byte[] CreateGuideTones(Color[] palette)
        {
            var lightness = new float[palette.Length];
            var order = new int[palette.Length];
            for (int i = 0; i < palette.Length; i++)
            {
                var dye = palette[i].linear;
                lightness[i] = Mathf.LinearToGammaSpace(.2126f * dye.r + .7152f * dye.g + .0722f * dye.b);
                order[i] = i;
            }
            Array.Sort(order, (a, b) =>
            {
                int byLight = lightness[a].CompareTo(lightness[b]);
                return byLight != 0 ? byLight : a.CompareTo(b);
            });

            var tones = new byte[palette.Length];
            float darkest = lightness[order[0]], lightest = lightness[order[order.Length - 1]];
            for (int rank = 0; rank < order.Length; rank++)
            {
                int dye = order[rank];
                // Spread similar dyes across the charcoal-to-chalk range without reversing their lightness.
                float position = order.Length == 1 ? lightness[dye] : Mathf.Lerp(
                    Mathf.InverseLerp(darkest, lightest, lightness[dye]), (float)rank / (order.Length - 1), .90f);
                tones[dye] = (byte)Mathf.RoundToInt(Mathf.Lerp(54f, 233f, position));
            }
            return tones;
        }

        private int PixelIndex(int cell) => (grid.Height - 1 - cell / grid.Width) * grid.Width + cell % grid.Width;
        public void Refresh(int selected)
        {
            if (guideTones != null) SetGuideFocus(!layeredGuide && state.Remaining(selected) > 0);
            for (var i = 0; i < pixels.Length; i++)
            {
                var paintable = grid.IsPaintable(i);
                var revealed = !paintable || state.IsFilled(i);
                byte detail = 255;
                if (guideTones != null)
                    detail = paintable ? guideTones[grid.Cells[i]] : fringeOwners?[i] ?? (byte)0;
                pixels[PixelIndex(i)] = new Color32((byte)(revealed ? 255 : 0),
                    (byte)(!revealed && grid.Cells[i] == selected ? 255 : 0), (byte)(paintable ? 255 : 0), detail);
            }
            dirty = true;
        }
        public void RevealCell(int index)
        {
            int pixel = PixelIndex(index);
            if (guideTones != null && pixels[pixel].g != 0 && state.Remaining(grid.Cells[index]) == 0)
                SetGuideFocus(false);
            pixels[pixel].r = 255;
            pixels[pixel].g = 0;
            dirty = true;
        }
        private void SetGuideFocus(bool focused)
        {
            SetRenderVector(GridSize, new Vector4(grid.Width, grid.Height, fringeOwners != null ? 1f : 0f, focused ? 1f : 0f));
        }
        internal void SetOverviewZoom(float zoom)
        {
            if (overviewResolution <= 0) return;
            atFit = zoom == 1f;
            if (atFit && image.canvas && image.canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                // At high device density use native sampling instead of enlarging the overview.
                var r = image.rectTransform;
                float width = r.TransformVector(Vector3.right * r.rect.width).magnitude;
                float height = r.TransformVector(Vector3.up * r.rect.height).magnitude;
                atFit = Mathf.Max(width, height) <= overviewResolution;
            }
            if (!atFit) ShowOverview(false);
        }
        internal void SetStitchChart(float width, float readableSize)
        {
            // The spool mask stays visible even when the fitted board has no labels or grid.
            float seams = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12, 21, readableSize));
            float detail = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12, 25, readableSize));
            var next = new Vector4(width, seams, detail, Mathf.Lerp(.90f, 1f, detail));
            if (chart == next) return;
            chart = next;
            SetRenderVector(StitchChart, chart);
            if (atFit) overviewDirty = true;
        }

        internal void SetUnselectedFade(float fade)
        {
            ownedMaterial.SetFloat(UnselectedFade, fade);
            var rendered = image.materialForRendering;
            if (rendered != null && rendered != ownedMaterial) rendered.SetFloat(UnselectedFade, fade);
        }
        internal void SetActiveStitch(int slot, int index, float phase)
        {
            if (index >= 0)
            {
                activeSlots |= 1 << slot;
                ShowOverview(false);
            }
            else activeSlots &= ~(1 << slot);
            var stitch = index < 0 ? Vector4.zero : new Vector4(index % grid.Width, index / grid.Width, phase, 1f);
            SetRenderVector(ActiveStitches[slot], stitch);
        }
        private void SetRenderVector(int property, Vector4 value)
        {
            ownedMaterial.SetVector(property, value);
            var rendered = image.materialForRendering;
            if (rendered != null && rendered != ownedMaterial) rendered.SetVector(property, value);
        }
        // Only committed stitches for the needle that just finished. Parallel
        // needles can finish in any order, including within the same frame.
        public void FinishRegion(IReadOnlyList<int> stitches, bool reducedMotion)
        {
            if (guideTones == null || stitches.Count == 0) return;
            if (!sheen)
            {
                sheen = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false, true)
                { name = "Completed stitches", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                sheenPixels = new Color32[pixels.Length];
                ownedMaterial.SetTexture(SheenMap, sheen);
                var rendered = image.materialForRendering;
                if (rendered && rendered != ownedMaterial) rendered.SetTexture(SheenMap, sheen);
            }
            // Short diagonal travel independent of region size, with a common
            // interval where the entire newly knitted patch catches the light.
            float Along(int cell) => cell % grid.Width - .58f * (cell / grid.Width);
            float lo = Along(stitches[0]), hi = lo;
            for (int i=1; i<stitches.Count; i++)
            {
                float s = Along(stitches[i]);
                lo = Mathf.Min(lo,s);
                hi = Mathf.Max(hi,s);
            }
            float travel = reducedMotion ? 0 : Mathf.Min(.19f, (hi-lo)*.042f);
            float now = Time.unscaledTime;
            for (int i=0; i<stitches.Count; i++)
            {
                int cell = stitches[i];
                lights.Add(new LoopLight { Pixel = PixelIndex(cell), Reduced = reducedMotion,
                    Start = now + travel * Mathf.InverseLerp(lo, hi, Along(cell)),
                    Spark = !reducedMotion && i % 8 == 0 });
            }
            ShowOverview(false);
            SetRenderVector(SheenActive, Vector4.one);
        }

        internal void ClearSheen()
        {
            if (!sheen) return;
            lights.Clear();
            Array.Clear(sheenPixels, 0, sheenPixels.Length);
            SetRenderVector(SheenActive, Vector4.zero);
            overviewDirty = true;
        }

        private void UpdateSheen()
        {
            if (lights.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i=lights.Count-1; i>=0; i--)
            {
                var light = lights[i];
                float t = (now-light.Start) / (light.Reduced ? .22f : .39f);
                if (t < 0) continue;
                if (t >= 1)
                {
                    sheenPixels[light.Pixel] = default;
                    lights[i] = lights[lights.Count-1];
                    lights.RemoveAt(lights.Count-1);
                    continue;
                }
                float power = Mathf.SmoothStep(0,1,t/.26f) * Mathf.SmoothStep(0,1,(1-t)/.67f);
                sheenPixels[light.Pixel] = new Color32((byte)(power*(light.Reduced ? 112 : 255)),
                    (byte)(255*t), (byte)(light.Spark ? 255 : 0), (byte)(light.Reduced ? 0 : 255));
            }
            if (lights.Count == 0)
            {
                SetRenderVector(SheenActive, Vector4.zero);
                overviewDirty = true;
                return;
            }
            sheen.SetPixels32(sheenPixels);
            sheen.Apply(false, false);
        }

        private void LateUpdate() { UpdateSheen(); Upload(); }
        public void Upload()
        {
            if (progress == null) return;
            if (dirty)
            {
                progress.SetPixels32(pixels);
                progress.Apply(false, false);
                dirty = false;
                overviewDirty = true;
            }
            if (overviewResolution <= 0 || !atFit || activeSlots != 0 || IsFinishingRegion) return;
            if (overviewDirty || !overview || !overview.IsCreated()) RebuildOverview();
            ShowOverview(overviewResolution > 0);
        }
        private void ShowOverview(bool visible)
        {
            if (showingOverview == visible) return;
            showingOverview = visible;
            ownedMaterial.SetFloat(SampleOverview, visible ? 1f : 0f);
            var rendered = image.materialForRendering;
            if (rendered != ownedMaterial && rendered) rendered.SetFloat(SampleOverview, visible ? 1f : 0f);
        }

        // Rebuild only after the live progress mask/selection changes. The working surface
        // is always rendered from current artwork + stitches, never loaded as a saved preview.
        private void RebuildOverview()
        {
            if (!overview)
            {
                float density = (float)overviewResolution / Mathf.Max(grid.Width, grid.Height);
                overview = new RenderTexture(Mathf.Max(1, Mathf.RoundToInt(grid.Width * density)),
                    Mathf.Max(1, Mathf.RoundToInt(grid.Height * density)), 0, RenderTextureFormat.ARGB32)
                { name = "StitchOverview", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }
            ShowOverview(false);
            if (!overview.IsCreated() && !overview.Create())
            {
                overviewResolution = 0;
                return;
            }

            var previous = RenderTexture.active;
            try
            {
                ownedMaterial.SetTexture(OverviewTex, null);
                RenderTexture.active = overview;
                GL.Clear(false, true, Color.clear);
                Graphics.Blit(Artwork, overview, ownedMaterial);
            }
            finally
            {
                RenderTexture.active = previous;
            }
            ownedMaterial.SetTexture(OverviewTex, overview);
            var rendered = image.materialForRendering;
            if (ownedMaterial != rendered && rendered) rendered.SetTexture(OverviewTex, overview);
            overviewDirty = false;
        }

        private void OnDestroy()
        {
            if (image != null) { image.texture = null; image.material = null; }
            if (overview) { overview.Release(); DestroyOwned(overview); }
            if (ownedMaterial != null) DestroyOwned(ownedMaterial);
            if (progress != null) DestroyOwned(progress);
            if (sheen != null) DestroyOwned(sheen);
        }
        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
