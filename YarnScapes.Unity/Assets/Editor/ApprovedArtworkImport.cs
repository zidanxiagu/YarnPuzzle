using UnityEditor;
using UnityEngine;

namespace YarnScapes.Editor
{
    public sealed class ApprovedArtworkImport : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            const string root = "Assets/Resources/LevelArtwork/";
            if (!assetPath.StartsWith(root + "Approved/", System.StringComparison.Ordinal) &&
                !assetPath.StartsWith(root + "Subjects/", System.StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            // The retained kitten has separate gameplay and gallery images.
            // All other approved pieces are also sampled in small gallery cards.
            bool gallerySubject = assetPath != root + "Approved/level_90000001.png";
            importer.mipmapEnabled = gallerySubject;
            importer.isReadable = false;
            importer.filterMode = gallerySubject ? FilterMode.Trilinear : FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.crunchedCompression = false;
            // Opaque RGB boards remain opaque. Cutout artwork retains its authored
            // alpha, with edge colors extended into transparent texels for bilinear filtering.
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
        }
    }
}
