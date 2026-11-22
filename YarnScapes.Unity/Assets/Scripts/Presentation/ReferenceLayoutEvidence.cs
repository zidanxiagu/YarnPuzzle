using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Opt-in native captures of the production hierarchy, never the blueprint preview scene.
    public static class ReferenceLayoutEvidence
    {
        public static bool Enabled=>Array.IndexOf(Environment.GetCommandLineArgs(),"--layout-evidence")>=0;
        public static void ProbeFonts(string directory,string page)
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--font-probe")<0)return;
            foreach(var weight in new[]{500,600,700})
            {
                ReferenceLabel.ProbeWeight=weight;
                foreach(var label in UnityEngine.Object.FindObjectsOfType<ReferenceLabel>())label.EnsureCurrentMetrics();
                Capture(Path.Combine(directory,"font-"+weight),page);
            }
            ReferenceLabel.ProbeWeight=0;
            foreach(var label in UnityEngine.Object.FindObjectsOfType<ReferenceLabel>())label.EnsureCurrentMetrics();
        }
        public static void Capture(string directory,string page)
        {
            var artboard=UnityEngine.Object.FindObjectsOfType<ReferenceArtboard>().First(x=>x.gameObject.activeInHierarchy);
            var root=(RectTransform)artboard.transform;var canvas=artboard.GetComponentInParent<Canvas>();var scaler=canvas.GetComponent<CanvasScaler>();
            var oldMode=canvas.renderMode;var oldCamera=canvas.worldCamera;var oldScale=canvas.scaleFactor;var scalerWasEnabled=scaler.enabled;
            var cameraObject=new GameObject("ReferenceMeasurementCamera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();
            camera.enabled=false;camera.orthographic=true;camera.orthographicSize=836;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=YarnTheme.Sky;
            var target=new RenderTexture(941,1672,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.antiAliasing=1;target.Create();camera.targetTexture=target;
            Directory.CreateDirectory(directory);
            try
            {
                ReferenceArtboard.NativeCapture=true;scaler.enabled=false;canvas.scaleFactor=1;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=10;
                artboard.Fit();Canvas.ForceUpdateCanvases();
                foreach(var label in root.GetComponentsInChildren<ReferenceLabel>())label.EnsureCurrentMetrics();
                Canvas.ForceUpdateCanvases();camera.Render();Save(target,Path.Combine(directory,page+".png"));
                var evidence=new Evidence{page=page};
                foreach(var element in root.GetComponentsInChildren<ReferenceElement>().Where(x=>x.Page==page))
                {
                    var rect=(RectTransform)element.transform;var bounds=Bounds(root,rect,rect.rect);
                    var item=new Element{id=element.Id,rect=Values(bounds)};
                    var label=element.GetComponent<ReferenceLabel>()??element.GetComponentInChildren<ReferenceLabel>();
                    if(label!=null)
                    {
                        item.text=label.text;item.displayText=label.DisplayText;item.fontSize=label.fontSize;
                        item.glyphRect=Values(Bounds(root,label.rectTransform,label.VisibleGlyphBounds));
                    }
                    evidence.elements.Add(item);
                }
                File.WriteAllText(Path.Combine(directory,page+".layout.json"),JsonUtility.ToJson(evidence,true));
            }
            finally
            {
                canvas.renderMode=oldMode;canvas.worldCamera=oldCamera;canvas.scaleFactor=oldScale;scaler.enabled=scalerWasEnabled;
                ReferenceArtboard.NativeCapture=false;artboard.Fit();camera.targetTexture=null;target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(cameraObject);Canvas.ForceUpdateCanvases();
            }
        }
        private static Rect Bounds(RectTransform root,RectTransform node,Rect local)
        {
            var a=(Vector2)root.InverseTransformPoint(node.TransformPoint(local.min));var b=(Vector2)root.InverseTransformPoint(node.TransformPoint(local.max));
            return new Rect(a.x+470.5f,836-b.y,b.x-a.x,b.y-a.y);
        }
        private static float[] Values(Rect r)=>new[]{r.x,r.y,r.width,r.height};
        private static void Save(RenderTexture target,string path)
        {
            var previous=RenderTexture.active;RenderTexture.active=target;var texture=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0);texture.Apply();RenderTexture.active=previous;
            File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.Destroy(texture);
        }
        [Serializable] private sealed class Evidence
        {
            public string page,source="production Bootstrap; native camera capture; no reference compositing";
            public int width=941,height=1672;public List<Element> elements=new List<Element>();
        }
        [Serializable] private sealed class Element
        {
            public string id,text,displayText;public int fontSize;public float[] rect,glyphRect;
        }
    }
}
