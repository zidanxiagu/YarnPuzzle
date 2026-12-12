using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Editor
{
    public static class ApprovedWarmFrameProof
    {
        // Native UGUI surface calibration only. No golden image is loaded by Unity.
        [MenuItem("YarnScapes/UI Fidelity/Approved Warm/Render Frame Calibration")]
        public static void Render()
        {
            var output = Path.GetFullPath(Environment.GetEnvironmentVariable("YARN_WARM_FRAME_OUTPUT")
                ?? "Temp/ApprovedWarm/frame");
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var cameraObject = new GameObject("FrameCalibrationCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0, 0, -100f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.magenta;
                camera.allowHDR = camera.allowMSAA = false;

                var canvasObject = new GameObject("LogicalViewport", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                var viewport = canvasObject.GetComponent<RectTransform>();
                var frame = canvasObject.AddComponent<ApprovedWarmFrame>();
                foreach (var size in new[] { new Vector2Int(360,800), new Vector2Int(376,668),
                    new Vector2Int(390,844), new Vector2Int(576,768), new Vector2Int(700,740) })
                {
                    viewport.sizeDelta = size;
                    frame.Configure(true, 0f);
                    camera.orthographicSize = size.y / 2f;
                    camera.aspect = (float)size.x / size.y;
                    Canvas.ForceUpdateCanvases();
                    Capture(camera, 2*size.x, 2*size.y, Path.Combine(output, "frame-"+size.x+".png"));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            Debug.Log("APPROVED_WARM_FRAME_RENDERED " + output);
        }

        internal static void Capture(Camera camera, int width, int height, string path)
        {
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB, 1);
            var previous = RenderTexture.active;
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(pixels);
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
