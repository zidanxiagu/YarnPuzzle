using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Presentation;

namespace YarnScapes.Editor
{
    // Exercise Editor-mode fake-null behavior and the exact ScrollRect clipping path.
    public static class UIGraphicDependencyVerification
    {
        private const string Output="Acceptance/2026-11-18/canvas-renderer-fix";
        [MenuItem("YarnScapes/Verify UI Graphic Dependencies")]
        public static void Verify()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Run this Editor regression outside Play Mode so existing runtime objects cannot contaminate it.");
            var report=new Report();GameObject root=null;
            Application.LogCallback onLog=(message,trace,type)=>
            {
                if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)
                    report.failures.Add(message);
            };
            Application.logMessageReceived+=onLog;
            try
            {
                root=new GameObject("UIGraphicDependencyFixture",typeof(RectTransform),typeof(Canvas));
                root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
                var bareSurface=new GameObject("StandaloneSurface",typeof(RectTransform));bareSurface.transform.SetParent(root.transform,false);
                var surface=bareSurface.AddComponent<ToySurface>();
                Check(report,"ToySurface adds CanvasRenderer without factory",bareSurface.GetComponent<CanvasRenderer>()!=null);
                var bareIcon=new GameObject("StandaloneIcon",typeof(RectTransform));bareIcon.transform.SetParent(root.transform,false);
                var icon=bareIcon.AddComponent<YarnIcon>();
                Check(report,"YarnIcon adds CanvasRenderer without factory",bareIcon.GetComponent<CanvasRenderer>()!=null);
                var caption = new GameObject("Number",typeof(RectTransform));
                caption.transform.SetParent(root.transform,false);
                var number = caption.AddComponent<Text>();
                Check(report,"Spool number Text owns a CanvasRenderer before clipping",caption.GetComponent<CanvasRenderer>()!=null);
                number.SetClipRect(new Rect(0,0,100,100),true);
                number.SetClipSoftness(Vector2.one);
                surface.SetClipRect(new Rect(0,0,100,100),true);icon.SetClipRect(new Rect(0,0,100,100),true);
                surface.SetClipSoftness(Vector2.one);icon.SetClipSoftness(Vector2.one);
                Check(report,"direct mask clipping supports both custom graphics",report.failures.Count==0);

                // Invoke the internal production factory without making it a public API for tests.
                var factory=typeof(YarnScapesApp).Assembly.GetType("YarnScapes.Presentation.FrameworkUI",true);
                var flags=BindingFlags.Public|BindingFlags.Static;
                var content=(RectTransform)factory.GetMethod("Scroll",flags).Invoke(null,new object[]{root.transform,"ProbeScroll",.1f,.1f,.8f,.8f,true});
                content.sizeDelta=new Vector2(2200,0);
                var button=(Button)factory.GetMethod("Button",flags).Invoke(null,new object[]{content,"ProbeButton","VERIFY",0f,0f,.5f,1f,null,true,false});
                factory.GetMethod("Icon",flags).Invoke(null,new object[]{button.transform,YarnIconKind.Book,.1f,.1f,.2f,.2f,null});
                var scroll=content.GetComponentInParent<ScrollRect>();
                Canvas.ForceUpdateCanvases();
                Check(report,"factory Surface owns CanvasRenderer",button.transform.Find("Surface").GetComponent<CanvasRenderer>()!=null);
                Check(report,"factory icon owns CanvasRenderer",button.GetComponentInChildren<YarnIcon>().GetComponent<CanvasRenderer>()!=null);
                foreach(var position in new[]{0f,1f,.5f})
                {
                    scroll.horizontalNormalizedPosition=position;
                    Canvas.ForceUpdateCanvases();scroll.GetComponent<RectMask2D>().PerformClipping();
                }
                Check(report,"horizontalNormalizedPosition forces clipping without exceptions",report.failures.Count==0);
                button.gameObject.SetActive(false);Canvas.ForceUpdateCanvases();
                button.gameObject.SetActive(true);Canvas.ForceUpdateCanvases();
                Check(report,"reactivated graphics remain valid clip targets",root.GetComponentsInChildren<MaskableGraphic>().All(x=>x.GetComponent<CanvasRenderer>()!=null)&&report.failures.Count==0);
            }
            catch(Exception ex){report.failures.Add(ex.ToString());}
            finally
            {
                if(root!=null)UnityEngine.Object.DestroyImmediate(root);
                try { Canvas.ForceUpdateCanvases(); } catch(Exception ex) { report.failures.Add(ex.ToString()); }
                Application.logMessageReceived-=onLog;
                Directory.CreateDirectory(Output);File.WriteAllText(Output+"/checks.json",JsonUtility.ToJson(report,true));
            }
            if(report.failures.Count>0)throw new Exception("UI graphic dependency regression failed: "+string.Join("; ",report.failures));
            Debug.Log("UI_GRAPHIC_DEPENDENCIES_PASSED="+report.checks.Count);
        }
        private static void Check(Report report,string name,bool pass)
        {
            if(!pass)throw new Exception(name);report.checks.Add(name);
        }
        [Serializable] private sealed class Report
        {
            public string scope="Real Unity Editor CanvasRenderer creation and RectMask2D/ScrollRect clipping. Does not alter scenes or user saves.";
            public List<string> checks=new List<string>(),failures=new List<string>();
        }
    }
}
