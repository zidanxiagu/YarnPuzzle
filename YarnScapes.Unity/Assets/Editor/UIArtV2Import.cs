using UnityEditor;
using UnityEngine;

namespace YarnScapes.Editor
{
    public sealed class UIArtV2Import : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if(assetPath.StartsWith("Assets/Resources/NativeGallery/")&&assetPath.EndsWith(".png"))
            {
                var native=(TextureImporter)assetImporter;native.textureType=TextureImporterType.Default;
                native.alphaIsTransparency=false;native.sRGBTexture=true;native.mipmapEnabled=true;
                native.npotScale=TextureImporterNPOTScale.None;native.maxTextureSize=2048;
                native.textureCompression=TextureImporterCompression.Uncompressed;
                native.wrapMode=TextureWrapMode.Clamp;native.filterMode=FilterMode.Trilinear;return;
            }
            if(!assetPath.StartsWith("Assets/Resources/UIArtV2/")||!assetPath.EndsWith(".png"))return;
            var importer=(TextureImporter)assetImporter;importer.textureType=TextureImporterType.Default;
            importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.npotScale=TextureImporterNPOTScale.None;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=4096;
            importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;
            if(assetPath.EndsWith("/fuzzy-wool-tile.png")||assetPath.EndsWith("/plush-stitch-light.png")||assetPath.EndsWith("/rounded-chenille-v1.png"))
            {
                importer.alphaIsTransparency=false;importer.sRGBTexture=true;importer.mipmapEnabled=true;
                importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Trilinear;importer.maxTextureSize=2048;
            }
        }
    }
}
