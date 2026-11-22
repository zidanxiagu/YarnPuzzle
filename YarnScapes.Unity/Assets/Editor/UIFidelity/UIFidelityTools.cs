using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Editor
{
    public static class UIFidelityTools
    {
        public const string ScenePath="Assets/Scenes/UIBlueprint.unity";
        public const string Output="Acceptance/2026-11-18/ui-fidelity";
        [MenuItem("YarnScapes/UI Fidelity/Generate Scaffold")]
        public static void Generate()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode before generating assets.");
            Directory.CreateDirectory("Assets/Prefabs/UIBlueprint"); Directory.CreateDirectory(Output);
            var spec=UIBlueprintSpec.Load(); Validate(spec);
            var old=SceneManager.GetActiveScene(); var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var camera=new GameObject("PreviewCamera",typeof(Camera)).GetComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.cullingMask=0;
                new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
                GameObject home=null;
                foreach(var page in spec.pages)
                {
                    var canvas=new GameObject("Blueprint_"+page.id,typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.GraphicRaycaster));
                    canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
                    var view=canvas.AddComponent<UIBlueprintView>();view.Build(page.id);
                    PrefabUtility.SaveAsPrefabAsset(canvas,"Assets/Prefabs/UIBlueprint/"+page.id+".prefab");
                    if(page.id=="home")home=canvas;else UnityEngine.Object.DestroyImmediate(canvas);
                }
                var preview=new GameObject("BlueprintPreview").AddComponent<UIBlueprintPreview>();preview.view=home.GetComponent<UIBlueprintView>();
                EditorSceneManager.SaveScene(scene,ScenePath);
                File.WriteAllText(Output+"/scaffold-generated.json",JsonUtility.ToJson(new Generated{pages=spec.pages.Length,nodes=spec.pages.Sum(x=>x.nodes.Length),missingArt=spec.assets.Count(x=>x.status!="approved")},true));
            }
            finally {EditorSceneManager.CloseScene(scene,true);if(old.IsValid())SceneManager.SetActiveScene(old);}
            AssetDatabase.Refresh(); Debug.Log("UI_BLUEPRINT_GENERATED");
        }
        private static void Validate(UIBlueprintSpec spec)
        {
            foreach(var page in spec.pages)
            {
                using(var sha=SHA256.Create())
                {
                    var actual=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(page.referenceAsset))).Replace("-","").ToLowerInvariant();
                    if(actual!=page.referenceSha256)throw new Exception("Reference changed: "+page.id);
                }
                var ids=new System.Collections.Generic.HashSet<string>();
                foreach(var node in page.nodes)
                {
                    if(!string.IsNullOrEmpty(node.parent)&&!ids.Contains(node.parent))throw new Exception("Parent must precede "+node.id);
                    if(!ids.Add(node.id))throw new Exception("Duplicate node "+node.id);
                    if(node.rect.Length!=4||node.Bounds.width<=0||node.Bounds.height<=0)throw new Exception("Invalid rect "+node.id);
                }
                var importer=AssetImporter.GetAtPath(page.referenceAsset) as TextureImporter;
                importer.textureType=TextureImporterType.Default;importer.mipmapEnabled=false;importer.npotScale=TextureImporterNPOTScale.None;
                importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=2048;importer.SaveAndReimport();
            }
        }
        [MenuItem("YarnScapes/UI Fidelity/Build Scaffold Mac")]
        public static void Build()
        {
            Generate();
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName="Builds/UIBlueprint.app",target=BuildTarget.StandaloneOSX,options=BuildOptions.None});
            File.WriteAllText(Output+"/build.json",JsonUtility.ToJson(new BuildResult{result=report.summary.result.ToString(),errors=report.summary.totalErrors,warnings=report.summary.totalWarnings},true));
            if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new Exception("UI scaffold build failed.");
            Debug.Log("UI_BLUEPRINT_BUILD_PASSED");
        }
        [Serializable] private sealed class Generated{public int pages,nodes,missingArt;public string visualStatus="BLOCKED: art, font and final page references are not approved.";}
        [Serializable] private sealed class BuildResult{public string result;public int errors,warnings;}
    }
}
