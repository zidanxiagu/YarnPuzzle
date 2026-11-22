using System.IO;
using UnityEditor;
using UnityEngine;
using WeaveKit.Core;
using WeaveKit.Unity;
using YarnScapes.Presentation;

namespace YarnScapes.Editor
{
    public static class PlushStitchBake
    {
        // Bake the live tube geometry, fiber shells and contact shadows once.
        // All gallery colors continue to come from the original level cells.
        public static void Bake()
        {
            var host=new GameObject("NeutralWoolBake",typeof(RectTransform),typeof(PlushYarnBoard));
            try
            {
                var renderer=host.GetComponent<PlushYarnBoard>();
                renderer.Initialize(new GridDefinition(10,10,1,new int[100],-1),new[]{Color.white},YarnScapesComposition.WoolAssets());
                for(var i=0;i<100;i++)renderer.Fill(i,false);
                var full=renderer.CaptureTexture(1280);
                // The central 8 x 8 stitches have neighboring courses on all
                // sides. Omit the outer silhouette from this repeating tile.
                var tile=new Texture2D(1024,1024,TextureFormat.RGBA32,false);
                tile.SetPixels(full.GetPixels(128,128,1024,1024));tile.Apply();
                File.WriteAllBytes("Assets/Resources/UIArtV2/plush-stitch-light.png",tile.EncodeToPNG());
                Object.DestroyImmediate(tile);Object.DestroyImmediate(full);
            }
            finally {Object.DestroyImmediate(host);}
            AssetDatabase.ImportAsset("Assets/Resources/UIArtV2/plush-stitch-light.png",ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
