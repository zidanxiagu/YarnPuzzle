using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    [RequireComponent(typeof(RawImage))]
    public sealed class KnitGalleryPreview : MonoBehaviour
    {
        public RawImage ArtworkImage { get; private set; }
        public string LevelId { get; private set; }
        public bool UsesApprovedArtwork => ArtworkImage != null && ArtworkImage.texture != null;
        public bool FillsViewport => transform.parent != null && transform.parent.GetComponent<Mask>() != null;
        private string resourcePath, requestedPath;
        private bool usesThumbnail;
        private static Material grayMaterial;
        private static int grayUsers;
        private Material progressMaterial;
        private Texture2D progressMask;

        public void Set(string path) => SetArtwork(path, false);

        private void SetArtwork(string path, bool thumbnail)
        {
            ReleaseProgress();
            if (path == requestedPath && thumbnail == usesThumbnail && UsesApprovedArtwork) return;
            ReleaseTexture();
            var backdrop = GetComponent<RawImage>();
            backdrop.color = YarnTheme.GalleryBackground;
            backdrop.raycastTarget = false;

            requestedPath = path;
            usesThumbnail = thumbnail;
            resourcePath = path;
            var subject = thumbnail ? LevelArtwork.AcquireThumbnail(path, out resourcePath) : LevelArtwork.AcquireResource(path);
            if (subject == null)
            {
                Debug.LogError("Missing gallery artwork: " + path, this);
                return;
            }

            LevelId = subject.name;
            if (ArtworkImage == null)
            {
                var picture = new GameObject("ApprovedArtworkImage", typeof(RectTransform), typeof(RawImage));
                picture.transform.SetParent(transform, false);
                ArtworkImage = picture.GetComponent<RawImage>();
                ArtworkImage.raycastTarget = false;
                picture.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            }
            var alignment = ArtworkImage.GetComponent<CollectionArtSnap>();
            if (thumbnail && !alignment) alignment = ArtworkImage.gameObject.AddComponent<CollectionArtSnap>();
            if (alignment) alignment.enabled = thumbnail;
            ArtworkImage.texture = subject;
            ArtworkImage.enabled = true;
            ArtworkImage.GetComponent<AspectRatioFitter>().aspectRatio = (float)subject.width / subject.height;
        }

        public void Set(string path, int width, int height, LevelProgressRecord record)
            => SetProgress(path, width, height, record, false);

        internal void SetCollection(string path, int width, int height, LevelProgressRecord record)
            => SetProgress(path, width, height, record, true);

        private void SetProgress(string path, int width, int height, LevelProgressRecord record, bool thumbnail)
        {
            SetArtwork(path, thumbnail);
            if (!UsesApprovedArtwork) return;
            if (record?.completed == true)
            {
                if (thumbnail)
                    ArtworkImage.material = progressMaterial = CreateProgressMaterial("Finished thumbnail", Texture2D.whiteTexture, true);
                return;
            }

            var indices = record?.filledIndices;
            if (indices == null || indices.Length == 0 || width <= 0 || height <= 0)
            {
                if (thumbnail)
                {
                    ArtworkImage.material = progressMaterial = CreateProgressMaterial("Unworked thumbnail", Texture2D.blackTexture, true);
                    return;
                }
                if (grayMaterial == null)
                    grayMaterial = CreateProgressMaterial("Unworked Gallery Artwork", Texture2D.blackTexture);
                grayUsers++;
                progressMaterial = grayMaterial;
            }
            else
            {
                var pixels = new Color32[width * height];
                foreach (var cell in indices)
                {
                    if ((uint)cell >= (uint)pixels.Length) continue;
                    // Chart rows start at the top. Texture row zero lies at the bottom.
                    int textureIndex = (height - 1 - cell / width) * width + cell % width;
                    pixels[textureIndex] = new Color32(255, 0, 0, 255);
                }
                progressMask = new Texture2D(width, height, TextureFormat.RGBA32, true, true)
                {
                    name = "Gallery Stitches " + LevelId, filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
                };
                progressMask.SetPixels32(pixels);
                progressMask.Apply(true, true);
                progressMaterial = CreateProgressMaterial("Gallery Progress " + LevelId, progressMask, thumbnail);
            }
            ArtworkImage.material = progressMaterial;
        }

        private static Material CreateProgressMaterial(string name, Texture2D mask, bool thumbnail = false)
        {
            var shader = Resources.Load<Shader>("WeaveKit/ArtworkReveal");
            var material = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            material.EnableKeyword("GALLERY_STITCHES");
            if (thumbnail)
            {
                material.EnableKeyword("COLLECTION_SAMPLE");
                material.SetInt("_SourceAlphaFactor", (int)UnityEngine.Rendering.BlendMode.One);
            }
            material.SetTexture("_ProgressTex", mask);
            return material;
        }

        private void ReleaseProgress()
        {
            if (progressMaterial == null) return;
            if (ArtworkImage != null)
            {
                ArtworkImage.material = null;
                // UGUI caches stencil variants of the base material on masked cards.
                ArtworkImage.RecalculateMasking();
            }
            if (progressMaterial == grayMaterial)
            {
                if (--grayUsers == 0)
                {
                    DestroyOwned(grayMaterial);
                    grayMaterial = null;
                }
            }
            else
            {
                DestroyOwned(progressMaterial);
                DestroyOwned(progressMask);
            }
            progressMaterial = null;
            progressMask = null;
        }

        private static void DestroyOwned(Object value)
        {
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }

        private void ReleaseTexture()
        {
            if (ArtworkImage != null)
            {
                ArtworkImage.texture = null;
                ArtworkImage.enabled = false;
            }
            LevelArtwork.ReleaseResource(resourcePath);
            resourcePath = requestedPath = null;
            LevelId = null;
        }

        private void OnDestroy()
        {
            ReleaseProgress();
            ReleaseTexture();
        }
    }
}
