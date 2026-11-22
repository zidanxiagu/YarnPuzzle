using System.IO;
using UnityEditor;
using UnityEngine;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Editor
{
    public sealed class UIFidelityWindow : EditorWindow
    {
        private UIBlueprintSpec spec;
        private int pageIndex, mode, region;
        private float opacity=.5f;
        private Texture2D actual,difference;
        private string actualPath="";
        [MenuItem("YarnScapes/UI Fidelity/Comparison Workbench")]
        public static void Open() {GetWindow<UIFidelityWindow>("UI Fidelity").Show();}
        private void OnEnable(){spec=UIBlueprintSpec.Load();}
        private void OnDisable(){Release();}
        private void Release(){if(actual!=null)DestroyImmediate(actual);if(difference!=null)DestroyImmediate(difference);actual=difference=null;}
        private void OnGUI()
        {
            if(spec==null)return;
            EditorGUILayout.HelpBox("DESIGN WORKBENCH — reference/placeholder views are never visual acceptance. Art and font approval are still blocked.",MessageType.Warning);
            EditorGUILayout.BeginHorizontal();
            var next=EditorGUILayout.Popup("Page",pageIndex,new[]{"Home / S5","Gameplay / T1+C1","Collection / T1+C1"});
            if(next!=pageIndex){pageIndex=next;region=0;Release();actualPath="";}
            if(GUILayout.Button("Load player PNG",GUILayout.Width(140)))
            {
                var path=EditorUtility.OpenFilePanel("Load actual player capture",UIFidelityTools.Output,"png");
                if(!string.IsNullOrEmpty(path)){Release();actual=new Texture2D(2,2,TextureFormat.RGBA32,false);actual.LoadImage(File.ReadAllBytes(path));actualPath=path;}
            }
            EditorGUILayout.EndHorizontal();
            mode=GUILayout.Toolbar(mode,new[]{"Reference","Actual","Overlay","Difference"});
            opacity=EditorGUILayout.Slider("Overlay opacity",opacity,0,1);
            var page=spec.pages[pageIndex]; var names=new string[page.nodes.Length+1];names[0]="No region outline";
            for(var i=0;i<page.nodes.Length;i++)names[i+1]=page.nodes[i].id;
            region=EditorGUILayout.Popup("Inspect node",region,names);
            EditorGUILayout.LabelField("Reference",page.referenceStatus+" · 941 × 1672");
            EditorGUILayout.LabelField("Actual",string.IsNullOrEmpty(actualPath)?"No capture loaded":actual.width+" × "+actual.height+" · "+Path.GetFileName(actualPath));
            var reference=AssetDatabase.LoadAssetAtPath<Texture2D>(page.referenceAsset);
            var available=GUILayoutUtility.GetRect(100,10000,100,10000,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
            var scale=Mathf.Min(available.width/spec.width,available.height/spec.height);
            var display=new Rect(available.center.x-spec.width*scale*.5f,available.y,spec.width*scale,spec.height*scale);
            if(mode==0||mode==2)GUI.DrawTexture(display,reference,ScaleMode.StretchToFill);
            if(actual!=null&&(mode==1||mode==2))
            {
                GUI.color=new Color(1,1,1,mode==2?opacity:1);GUI.DrawTexture(display,actual,ScaleMode.StretchToFill);GUI.color=Color.white;
            }
            if(mode==3&&actual!=null)
            {
                if(actual.width==spec.width&&actual.height==spec.height)
                {
                    if(difference==null)difference=MakeDifference(reference,actual);
                    GUI.DrawTexture(display,difference,ScaleMode.StretchToFill);
                }
                else GUI.Label(display,"Native dimensions required for strict difference. Use VerifyUIFidelity.py for rescaled diagnosis.");
            }
            if(region>0)
            {
                var r=page.nodes[region-1].Bounds;
                r=new Rect(display.x+r.x*scale,display.y+r.y*scale,r.width*scale,r.height*scale);
                Handles.DrawSolidRectangleWithOutline(r,new Color(1,0,1,.04f),Color.magenta);
                GUI.Label(new Rect(r.x,r.y,260,22),page.nodes[region-1].id);
            }
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Generate native prefabs"))UIFidelityTools.Generate();
            if(GUILayout.Button("Build isolated preview"))UIFidelityTools.Build();
            EditorGUILayout.EndHorizontal();
        }
        private static Texture2D MakeDifference(Texture2D reference,Texture2D capture)
        {
            // Read the source file, avoiding any import readability/texture-compression dependency.
            var raw=new Texture2D(2,2,TextureFormat.RGBA32,false);raw.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(reference)));
            var a=raw.GetPixels32();var b=capture.GetPixels32();var result=new Color32[a.Length];
            for(var i=0;i<a.Length;i++)result[i]=new Color32((byte)Mathf.Min(255,Mathf.Abs(a[i].r-b[i].r)*4),(byte)Mathf.Min(255,Mathf.Abs(a[i].g-b[i].g)*4),(byte)Mathf.Min(255,Mathf.Abs(a[i].b-b[i].b)*4),255);
            var texture=new Texture2D(raw.width,raw.height,TextureFormat.RGBA32,false);texture.SetPixels32(result);texture.Apply();DestroyImmediate(raw);return texture;
        }
    }
}
