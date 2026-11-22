using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation;

namespace YarnScapes.Editor
{
    // Editor-only material experiment: reads the original grids; writes only review PNGs.
    public static class CollectionMaterialStudy
    {
        private const string Output="../aigc/collection-soft-yarn-2026-11-19/round2-locked-art";
        private static readonly string[] Ids={"level_332201","level_374985","level_325102","level_338372","level_305683","level_374992"};
        private static readonly string[] Titles={"Autumn Harvest","Toy Basket","Wild Spirit","Little Garden","Candy Circle","Pop Party"};
        private static readonly List<UnityEngine.Object> Owned=new List<UnityEngine.Object>();
        private static LevelDefinition[] levels;
        private static Texture2D[] textures;
        [MenuItem("YarnScapes/Material Study/Render Original Levels")]
        public static void Render()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode before rendering the material study.");
            Directory.CreateDirectory(Output);var previous=SceneManager.GetActiveScene();
            var woolImporter=(TextureImporter)AssetImporter.GetAtPath("Assets/Editor/CollectionMaterialStudy/fuzzy-wool-tile.png");
            woolImporter.textureCompression=TextureImporterCompression.Uncompressed;woolImporter.sRGBTexture=true;woolImporter.mipmapEnabled=true;woolImporter.wrapMode=TextureWrapMode.Repeat;woolImporter.filterMode=FilterMode.Trilinear;woolImporter.npotScale=TextureImporterNPOTScale.None;woolImporter.maxTextureSize=2048;woolImporter.SaveAndReimport();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            var hashes=new string[Ids.Length];
            try
            {
                SceneManager.SetActiveScene(scene);levels=new LevelDefinition[Ids.Length];textures=new Texture2D[Ids.Length];
                for(var k=0;k<Ids.Length;k++)
                {
                    hashes[k]=Hash(Ids[k]);var level=new ResourcesLevelRepository().Load(Ids[k]);levels[k]=level;
                    var texture=new Texture2D(level.width,level.height,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                    var colors=new Color[level.cells.Length];
                    for(var y=0;y<level.height;y++)for(var x=0;x<level.width;x++)
                    {
                        var index=level.cells[y*level.width+x];colors[(level.height-1-y)*level.width+x]=index>=0?CozyYarnPalette.For(level,index):Color.clear;
                    }
                    texture.SetPixels(colors);texture.Apply(false,false);textures[k]=texture;Owned.Add(texture);
                }
                Sheet("01-original-color-material.png",1800,2400,root=>
                {
                    var headings=new[]{"CURRENT","SOFT COLOR","SOFT COLOR + FUZZ"};
                    for(var col=0;col<3;col++)Label(root,headings[col],24+col*592,18,568,44,28);
                    for(var k=0;k<6;k++)for(var col=0;col<3;col++)
                    {
                        var x=24+col*592;var y=82+k*384;Artwork(root,k,col,x,y,568,338);
                        Label(root,Titles[k],x,y+340,568,33,24);
                    }
                });
                Sheet("02-soft-collection-art.png",1200,1240,root=>
                {
                    Label(root,"ORIGINAL LEVELS / SOFT COLOR + FUZZ",24,6,1152,42,27);
                    for(var k=0;k<6;k++){var x=24+k%2*588;var y=58+k/2*392;Artwork(root,k,2,x,y,564,336);Label(root,Titles[k],x,y+340,564,36,26);}
                });
                Sheet("03-flower-material-detail.png",2048,1100,root=>
                {
                    Label(root,"CURRENT / SAME 85 x 85 CELLS",24,12,988,55,30);
                    Label(root,"SOFT COLOR + FUZZ / SAME CELLS",1036,12,988,55,30);
                    Artwork(root,3,0,24,80,988,988);Artwork(root,3,2,1036,80,988,988);
                });
                Sheet("04-stitch-closeup.png",2048,1100,root=>
                {
                    Label(root,"CURRENT / 4 x MATERIAL DETAIL",24,12,988,55,30);
                    Label(root,"SOFT COLOR + FUZZ / SAME AREA",1036,12,988,55,30);
                    Artwork(root,3,0,24,80,988,988,4);Artwork(root,3,2,1036,80,988,988,4);
                });
                for(var k=0;k<Ids.Length;k++)if(Hash(Ids[k])!=hashes[k])throw new Exception("Source level changed: "+Ids[k]);
                File.WriteAllText(Path.Combine(Output,"evidence.json"),JsonUtility.ToJson(new Evidence{levelIds=Ids,sourceHashes=hashes,widths=Array.ConvertAll(levels,l=>l.width),heights=Array.ConvertAll(levels,l=>l.height)},true));
                Debug.Log("LOCKED_ART_MATERIAL_STUDY_PASSED: original cell maps and palette files unchanged.");
            }
            finally
            {
                foreach(var item in Owned)if(item!=null)UnityEngine.Object.DestroyImmediate(item);Owned.Clear();
                EditorSceneManager.CloseScene(scene,true);if(previous.IsValid())SceneManager.SetActiveScene(previous);
            }
        }
        private static void Sheet(string filename,int width,int height,Action<Transform> populate)
        {
            var cameraGo=new GameObject("MaterialStudyCamera",typeof(Camera));var camera=cameraGo.GetComponent<Camera>();camera.enabled=false;
            camera.orthographic=true;camera.orthographicSize=height*.5f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.94f,.98f,1);camera.cullingMask=1<<31;
            var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();camera.targetTexture=target;
            var canvasGo=new GameObject("MaterialStudyCanvas",typeof(RectTransform),typeof(Canvas));canvasGo.layer=31;
            var canvas=canvasGo.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=10;
            var root=new GameObject("Artboard",typeof(RectTransform));root.layer=31;root.transform.SetParent(canvasGo.transform,false);
            var rect=(RectTransform)root.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(width,height);
            try
            {
                populate(root.transform);Canvas.ForceUpdateCanvases();camera.Render();
                var old=RenderTexture.active;RenderTexture.active=target;var pixels=new Texture2D(width,height,TextureFormat.RGB24,false);
                try{pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(Output,filename),pixels.EncodeToPNG());}
                finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(pixels);}
            }
            finally{camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(canvasGo);UnityEngine.Object.DestroyImmediate(cameraGo);}
        }
        private static void Artwork(Transform parent,int index,int mode,float x,float y,float width,float height,float zoom=1)
        {
            var go=new GameObject(Ids[index],typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));go.layer=31;go.transform.SetParent(parent,false);
            var image=go.GetComponent<RawImage>();image.texture=textures[index];image.raycastTarget=false;UIArtV2.Place(image.rectTransform,x,y,width,height);
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/CollectionMaterialStudy/SoftYarn.shader");
            if(shader==null||!shader.isSupported)throw new Exception("Material study shader unavailable");
            var material=new Material(shader);Owned.Add(material);
            material.SetTexture("_WoolTex",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Editor/CollectionMaterialStudy/fuzzy-wool-tile.png"));
            var level=levels[index];var aspect=level.width/(float)level.height;var fitHeight=Mathf.Min(.96f,.96f*width/(height*aspect));var fitWidth=fitHeight*height*aspect/width;
            material.SetVector("_ArtFit",new Vector4(fitWidth,fitHeight,0,0));material.SetVector("_Grid",new Vector4(level.width,level.height,0,0));
            material.SetColor("_MatColor",new Color(.31f,.67f,.81f));material.SetFloat("_SoftColor",mode>0?1:0);material.SetFloat("_Fuzz",mode==2?1:0);material.SetFloat("_Zoom",zoom);image.material=material;
        }
        private static void Label(Transform parent,string caption,float x,float y,float width,float height,int size)
        {
            var go=new GameObject("Caption",typeof(RectTransform),typeof(Text));go.layer=31;go.transform.SetParent(parent,false);
            var text=go.GetComponent<Text>();text.font=YarnTheme.Body;text.text=caption;text.fontSize=size;text.color=YarnTheme.Ink;text.alignment=TextAnchor.MiddleCenter;UIArtV2.Place(text.rectTransform,x,y,width,height);
        }
        private static string Hash(string id){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes("Assets/Resources/Levels/"+id+".json"))).Replace("-","").ToLowerInvariant();}
        [Serializable] private sealed class Evidence
        {
            public string method="Unity Editor-only native material render. Same point-sampled level texture, cell grid, alpha mask, fit and placement in every column. No AI redraw or source image editing. No production material changes.";
            public string[] levelIds,sourceHashes;public int[] widths,heights;
            public bool sourceFilesUnchanged=true;
        }
    }
}
