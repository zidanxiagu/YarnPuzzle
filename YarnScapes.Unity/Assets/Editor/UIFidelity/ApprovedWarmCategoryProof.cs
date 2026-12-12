using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Editor
{
    public static class ApprovedWarmCategoryProof
    {
        [Serializable] private sealed class Cases { public Sample[] cases; }
        [Serializable] private sealed class Sample
        {
            public int width, height, density;
            public float left, top, stripWidth, stripHeight;
            public ApprovedWarmCategories.TabGeometry[] tabs;
        }

        public static void Render()
        {
            var fixture = Environment.GetEnvironmentVariable("YARN_WARM_CATEGORY_FIXTURE");
            var output = Path.GetFullPath(Environment.GetEnvironmentVariable("YARN_WARM_CATEGORY_OUTPUT")
                ?? "Temp/ApprovedWarm/categories");
            Directory.CreateDirectory(output);
            var cases = JsonUtility.FromJson<Cases>(File.ReadAllText(fixture)).cases;
            foreach (var sample in cases) RenderSample(sample, output);
            Debug.Log("APPROVED_WARM_CATEGORIES_RENDERED " + output);
        }

        private static void RenderSample(Sample sample, string output)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var cameraObject = new GameObject("CategoryCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.enabled = false;
                camera.transform.position = new Vector3(0, 0, -100);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.magenta;
                camera.allowMSAA = camera.allowHDR = false;
                camera.orthographic = true;
                camera.orthographicSize = sample.height / 2f;
                camera.aspect = (float)sample.width / sample.height;
                var root = new GameObject("Viewport", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                SceneManager.MoveGameObjectToScene(root, scene);
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                var viewport = (RectTransform)root.transform;
                viewport.sizeDelta = new Vector2(sample.width, sample.height);
                var frame = root.AddComponent<ApprovedWarmFrame>();
                frame.Configure(true, 0);

                var go = new GameObject("Categories", typeof(RectTransform), typeof(ApprovedWarmCategories));
                var strip = (RectTransform)go.transform;
                strip.SetParent(frame.Content, false);
                strip.anchorMin = strip.anchorMax = strip.pivot = Vector2.up;
                strip.sizeDelta = new Vector2(sample.stripWidth, sample.stripHeight);
                strip.anchoredPosition = new Vector2(sample.left, -sample.top);
                var control = go.GetComponent<ApprovedWarmCategories>();
                control.Build(sample.tabs, sample.stripWidth, sample.stripHeight, sample.density, true);
                Canvas.ForceUpdateCanvases();
                var input = new GameObject("Pointer", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(input, scene);
                var events = input.GetComponent<EventSystem>();
                var sequence = new List<string>();
                control.SelectionChanged += i => sequence.Add(sample.tabs[i].caption);
                var first = strip.Find(sample.tabs[0].caption);
                control.SetCaption(0, "Uncalibrated label");
                if (control.GetCaption(0) != "Uncalibrated label" || first.Find("Text ink").GetComponent<RawImage>().enabled
                    || first.Find("Label").GetComponent<Text>().color.a != 1)
                    throw new InvalidDataException("Dynamic native text fallback did not activate");
                control.SetCaption(0, sample.tabs[0].caption);
                var raycaster = root.GetComponent<GraphicRaycaster>();
                int w = sample.width * sample.density, h = sample.height * sample.density;
                var target = RenderTexture.GetTemporary(w, h, 24);
                try
                {
                    camera.targetTexture = target;
                    camera.Render();
                    for (int step = 1; step <= sample.tabs.Length; ++step)
                    {
                        int index = step % sample.tabs.Length;
                        var tab = strip.Find(sample.tabs[index].caption) as RectTransform;
                        var pointer = new PointerEventData(events) { position = camera.WorldToScreenPoint(tab.TransformPoint(tab.rect.center)) };
                        var hits = new List<RaycastResult>();
                        raycaster.Raycast(pointer, hits);
                        if (hits.Count == 0 || hits[0].gameObject != tab.gameObject)
                            throw new InvalidDataException("No pointer hit at center of " + tab.name);
                        ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
                        if (control.GetCaption(index) != tab.name || !tab.Find("Text ink").GetComponent<RawImage>().enabled)
                            throw new InvalidDataException("Semantic caption or calibrated selected state missing: " + tab.name);
                        if (control.Selected != index || sequence.Count != step)
                            throw new InvalidDataException("Selection event missing: " + tab.name);
                        foreach (var other in sample.tabs)
                            if (strip.Find(other.caption + "/Selection").gameObject.activeSelf != (other.caption == tab.name))
                                throw new InvalidDataException("Incorrect selected underline: " + tab.name);
                    }
                }
                finally { camera.targetTexture = null; RenderTexture.ReleaseTemporary(target); }
                File.WriteAllLines(Path.Combine(output, "clicks-" + sample.width + ".txt"), sequence);
                Canvas.ForceUpdateCanvases();
                ApprovedWarmFrameProof.Capture(camera, w, h, Path.Combine(output, "library-" + sample.width + ".png"));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
