using System;
using UnityEngine;
using UnityEngine.UI;
using WeaveKit.Core;

namespace WeaveKit.Unity
{
    // The color image is never re-lit or re-dyed. Only unfinished logical cells
    // are desaturated; the completed board samples the exact approved artwork.
    [RequireComponent(typeof(RawImage))]
    public sealed class ArtworkReveal : MonoBehaviour
    {
        private GridDefinition grid;
        private BoardState state;
        private Texture2D progress;
        private Color32[] pixels;
        private Material ownedMaterial;
        private RawImage image;
        private bool dirty;
        public Texture2D Artwork { get; private set; }
        public Texture2D ProgressTexture => progress;

        public void Initialize(GridDefinition definition, BoardState board, BoardViewSettings settings)
        {
            var shader = Resources.Load<Shader>("WeaveKit/ArtworkReveal");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("Artwork reveal shader unavailable.");
            grid = definition; state = board; Artwork = settings.FilledTexture;
            image = GetComponent<RawImage>(); image.texture = Artwork; image.color = Color.white; image.raycastTarget = false;
            progress = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false, true)
            { name = "ArtworkProgress", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            pixels = new Color32[grid.Cells.Count];
            ownedMaterial = new Material(shader) { name = "ArtworkRevealMaterial" };
            ownedMaterial.SetTexture("_ProgressTex", progress);
            ownedMaterial.SetColor("_SelectedTint", settings.SelectedCellTint);
            image.material = ownedMaterial;
            Refresh(-1); Upload();
        }

        private int PixelIndex(int cell) => (grid.Height - 1 - cell / grid.Width) * grid.Width + cell % grid.Width;
        public void Refresh(int selected)
        {
            for (var i = 0; i < pixels.Length; i++)
            {
                var revealed = !grid.IsPaintable(i) || state.IsFilled(i);
                pixels[PixelIndex(i)] = new Color32((byte)(revealed ? 255 : 0),
                    (byte)(!revealed && grid.Cells[i] == selected ? 255 : 0), 0, 255);
            }
            dirty = true;
        }
        public void RevealCell(int index)
        {
            pixels[PixelIndex(index)] = new Color32(255, 0, 0, 255);
            dirty = true;
        }
        private void LateUpdate() { Upload(); }
        public void Upload()
        {
            if (!dirty || progress == null) return;
            progress.SetPixels32(pixels); progress.Apply(false, false); dirty = false;
        }
        private void OnDestroy()
        {
            if (image != null) { image.texture = null; image.material = null; }
            if (ownedMaterial != null) DestroyOwned(ownedMaterial);
            if (progress != null) DestroyOwned(progress);
        }
        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
