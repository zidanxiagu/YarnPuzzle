using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Editor
{
    public static class ApprovedWarmNavButtonProof
    {
        [Serializable] private sealed class Fixture { public Sample[] cases; }
        [Serializable] private sealed class Sample { public string id; public int width,height,active; public Slot[] buttons; }
        [Serializable] private sealed class Slot { public string role; public float[] bounds; }
        [Serializable] private sealed class Events { public List<int> selectedAfterRaycast = new List<int>(); }
        [Serializable] private sealed class Device { public string unityVersion, graphicsDevice, colorSpace; }

        public static void Render()
        {
            var output = Environment.GetEnvironmentVariable("YARN_WARM_NAV_BUTTON_OUTPUT");
            var fixture = JsonUtility.FromJson<Fixture>(File.ReadAllText(Path.Combine(output, "fixture.json")));
            foreach (var sample in fixture.cases)
            {
                var scene = EditorSceneManager.NewPreviewScene();
                try { RenderSample(sample, scene, output); }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            var device = new Device { unityVersion=Application.unityVersion, graphicsDevice=SystemInfo.graphicsDeviceName,
                colorSpace=QualitySettings.activeColorSpace.ToString() };
            File.WriteAllText(Path.Combine(output, "device.json"), JsonUtility.ToJson(device,true));
        }

        private static void RenderSample(Sample sample, Scene scene, string output)
        {
            var camObject = new GameObject("IconCamera",typeof(Camera));
            SceneManager.MoveGameObjectToScene(camObject,scene);
            var camera = camObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = sample.height/2f;
            camera.aspect = (float)sample.width/sample.height;
            camera.transform.position = new Vector3(0,0,-100);
            camera.allowHDR = camera.allowMSAA = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.white;

            var root = new GameObject("Viewport",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(root,scene);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            var size = new Vector2(sample.width,sample.height);
            ((RectTransform)root.transform).sizeDelta = size;
            var input = new GameObject("NativePointer",typeof(EventSystem));
            SceneManager.MoveGameObjectToScene(input,scene);
            var events = new Events();
            var buttons = new Button[3];
            var glyphs = new ApprovedWarmNavGlyph[3];
            for (int i=0;i<3;i++)
            {
                var slot=sample.buttons[i];
                var go=new GameObject(slot.role,typeof(RectTransform),typeof(Image),typeof(Button),typeof(ApprovedWarmNavGlyph));
                var rect=(RectTransform)go.transform;
                rect.SetParent(root.transform,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.up;
                var box=slot.bounds;
                rect.anchoredPosition=new Vector2(box[0],-box[1]);
                rect.sizeDelta=new Vector2(box[2],box[3]);
                var image=go.GetComponent<Image>();
                image.color=Color.clear;
                var button=buttons[i]=go.GetComponent<Button>();
                button.targetGraphic=image;
                button.transition=Selectable.Transition.None;
                var glyph=glyphs[i]=go.GetComponent<ApprovedWarmNavGlyph>();
                glyph.Bind((HomeTab)i,i==sample.active,size,new Vector2(box[0],box[1]));
                int index=i;
                button.onClick.AddListener(() => {
                    for (int j=0;j<glyphs.Length;j++) glyphs[j].SetSelected(j==index);
                    events.selectedAfterRaycast.Add(index);
                });
            }
            int width=sample.width*2,height=sample.height*2;
            var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,1);
            var previous=RenderTexture.active;
            var pixels=new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                camera.targetTexture=target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                var raycaster=root.GetComponent<GraphicRaycaster>();
                for(int step=1;step<=3;step++)
                {
                    int index=(sample.active+step)%3;
                    var rect=(RectTransform)buttons[index].transform;
                    var position=camera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
                    var pointer=new PointerEventData(input.GetComponent<EventSystem>()) { position=position };
                    var hits=new List<RaycastResult>();
                    raycaster.Raycast(pointer,hits);
                    if(hits.Count==0 || hits[0].gameObject!=buttons[index].gameObject)
                        throw new InvalidOperationException("Missed native Button at "+sample.id+"/"+index);
                    ExecuteEvents.Execute(hits[0].gameObject,pointer,ExecuteEvents.pointerClickHandler);
                    for (int j=0;j<3;j++)
                        if(glyphs[j].IsSelected!=(j==index))
                            throw new InvalidOperationException("Selection did not follow pointer");
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,width,height),0,0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(output,sample.id+".png"),pixels.EncodeToPNG());
                File.WriteAllText(Path.Combine(output,sample.id+".json"),JsonUtility.ToJson(events,true));
            }
            finally
            {
                RenderTexture.active=previous;
                camera.targetTexture=null;
                UnityEngine.Object.DestroyImmediate(pixels);
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
