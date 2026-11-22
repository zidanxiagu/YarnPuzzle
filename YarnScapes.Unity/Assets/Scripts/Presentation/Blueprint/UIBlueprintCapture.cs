using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;

namespace YarnScapes.Presentation.Blueprint
{
    public sealed class UIBlueprintCapture : MonoBehaviour
    {
        private string output;
        private readonly Result result = new Result();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            for (var i=0;i+1<args.Length;i++) if (args[i] == "--ui-blueprint-output")
                new GameObject("BlueprintCapture").AddComponent<UIBlueprintCapture>().output = Path.GetFullPath(args[i+1]);
        }
        private IEnumerator Start()
        {
            Directory.CreateDirectory(output);
            var routine = Run();
            while (true)
            {
                object current = null; bool more;
                try { more=routine.MoveNext(); if (more) current=routine.Current; }
                catch (Exception ex) { result.failures.Add(ex.ToString()); break; }
                if (!more) break; yield return current;
            }
            File.WriteAllText(Path.Combine(output,"scaffold-checks.json"),JsonUtility.ToJson(result,true));
            Application.Quit(result.failures.Count == 0 ? 0 : 2);
        }
        private IEnumerator Run()
        {
            yield return null;
            var view = FindObjectOfType<UIBlueprintView>(); var spec=UIBlueprintSpec.Load();
            Check("isolated_from_production_app", FindObjectOfType<YarnScapesApp>() == null);
            yield return new WaitForEndOfFrame();
            view.Build("home"); yield return null; yield return new WaitForEndOfFrame();
            Click(view,"resume"); yield return null; yield return new WaitForEndOfFrame(); Check("resume_routes_to_gameplay",view.pageId=="gameplay");
            Click(view,"back"); yield return null; yield return new WaitForEndOfFrame(); Check("back_routes_home",view.pageId=="home");
            Click(view,"nav-collection"); yield return null; yield return new WaitForEndOfFrame(); Check("native_nav_routes_collection",view.pageId=="collection");
            view.SetText("summary","2 completed • 1 in progress");
            Check("dynamic_text_binding",view.Slot("summary").GetComponentInChildren<UnityEngine.UI.Text>().text.StartsWith("2 completed"));
            foreach (var area in new[]{new Rect(0,0,941,1672),new Rect(0,40,1170,2452),new Rect(0,0,2048,1536)})
            {
                var scale=UIBlueprintView.FitScale(area,new Vector2(941,1672));
                Check("contain_"+area.width+"x"+area.height,941*scale<=area.width+.01f && 1672*scale<=area.height+.01f);
            }
            // macOS Retina can round a requested 941-pixel window to 942. Render the
            // actual UGUI tree to an exact-sized target instead of resizing a screenshot.
            var canvas=view.GetComponent<Canvas>();
            var cameraObject=new GameObject("NativeCaptureCamera",typeof(Camera));
            var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;camera.orthographic=true;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            var target=new RenderTexture(spec.width,spec.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.antiAliasing=1;target.Create();camera.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=10;
            view.captureAtNativeSize=true;
            Check("native_render_target_resolution",target.width==spec.width && target.height==spec.height);
            foreach (var page in spec.pages)
            {
                view.Build(page.id); yield return null; Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
                var geometry = view.Measurements();
                Check(page.id+"_all_nodes_present", geometry.Count == page.nodes.Length);
                Check(page.id+"_pixel_rects_match_contract", geometry.All(m => m.rect.Zip(page.nodes.First(n=>n.id==m.id).rect,(a,b)=>Mathf.Abs(a-b)).All(d=>d<.05f)));
                camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;
                var bytes = new Texture2D(spec.width,spec.height,TextureFormat.RGB24,false);
                bytes.ReadPixels(new Rect(0,0,spec.width,spec.height),0,0);bytes.Apply();RenderTexture.active=previous;
                var png=bytes.EncodeToPNG(); Destroy(bytes);
                File.WriteAllBytes(Path.Combine(output,page.id+".png"),png);
                var metadata=new Metadata
                {
                    page=page.id, renderSource="scaffold", referenceOverlayVisible=false,
                    width=spec.width, height=spec.height, referenceSha256=page.referenceSha256,
                    contractSha256=Hash(Encoding.UTF8.GetBytes(Resources.Load<TextAsset>("UIBlueprint/t1c1-v1").text)),
                    actualSha256=Hash(png), fixture=page.fixture, nodes=geometry
                };
                File.WriteAllText(Path.Combine(output,page.id+".capture.json"),JsonUtility.ToJson(metadata,true));
            }
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;view.captureAtNativeSize=false;
            camera.targetTexture=null;target.Release();Destroy(target);Destroy(cameraObject);

        }
        private static void Click(UIBlueprintView view,string id)
        {
            Canvas.ForceUpdateCanvases(); var rect=view.Slot(id);
            var position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
            var data=new PointerEventData(EventSystem.current){position=position,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
            if(hits.Count==0)throw new Exception("No raycast target for "+id);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        }
        private void Check(string id,bool pass) { if(pass)result.checks.Add(id);else throw new Exception(id); }
        private static string Hash(byte[] bytes) { using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(); }
        [Serializable] private sealed class Result
        {
            public string scope="Structural scaffolding only; NOT visual fidelity approval.";
            public List<string> checks=new List<string>(),failures=new List<string>();
        }
        [Serializable] private sealed class Metadata
        {
            public string page,renderSource,referenceSha256,contractSha256,actualSha256,fixture;
            public string captureMethod="Unity camera + exact-size render target; no bitmap resizing or reference compositing";
            public bool referenceOverlayVisible;
            public int width,height;
            public List<UINodeMeasurement> nodes;
        }
    }
}
