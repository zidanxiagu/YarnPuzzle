using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace YarnScapes.Editor
{
    // Isolated RawImage calibration; only transparent glyph textures are available to this renderer.
    public static class ApprovedWarmNavProof
    {
        [Serializable] private sealed class Glyph { public string asset; public int x, y; }
        [Serializable] private sealed class Sample { public string id; public int width, height; public Glyph[] glyphs; }
        [Serializable] private sealed class Fixture { public Sample[] cases; }
        [Serializable] private sealed class Device { public string unityVersion, graphicsDevice, colorSpace; }

        public static void Render()
        {
            var output = Environment.GetEnvironmentVariable("YARN_WARM_NAV_OUTPUT");
            var assets = Environment.GetEnvironmentVariable("YARN_WARM_NAV_ASSETS");
            var fixture = JsonUtility.FromJson<Fixture>(File.ReadAllText(Path.Combine(output, "fixture.json")));
            var textures = new Dictionary<string, Texture2D>();
            try
            {
                foreach (var sample in fixture.cases)
                {
                    var scene = EditorSceneManager.NewPreviewScene();
                    try
                    {
                        var cameraObject = new GameObject("NativeGlyphCamera", typeof(Camera));
                        SceneManager.MoveGameObjectToScene(cameraObject, scene);
                        var camera = cameraObject.GetComponent<Camera>();
                        camera.scene = scene;
                        camera.enabled = false;
                        camera.orthographic = true;
                        camera.transform.position = new Vector3(0,0,-100);
                        camera.orthographicSize = sample.height / 2f;
                        camera.aspect = (float)sample.width / sample.height;
                        camera.clearFlags = CameraClearFlags.SolidColor;
                        camera.backgroundColor = Color.white;
                        camera.allowHDR = camera.allowMSAA = false;

                        var root = new GameObject("PixelViewport", typeof(RectTransform), typeof(Canvas));
                        SceneManager.MoveGameObjectToScene(root, scene);
                        var canvas = root.GetComponent<Canvas>();
                        canvas.renderMode = RenderMode.WorldSpace;
                        canvas.worldCamera = camera;
                        ((RectTransform)root.transform).sizeDelta = new Vector2(sample.width, sample.height);
                        foreach (var glyph in sample.glyphs)
                        {
                            if (!textures.TryGetValue(glyph.asset, out var texture))
                            {
                                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                                textures.Add(glyph.asset, texture);
                                if (!texture.LoadImage(File.ReadAllBytes(Path.Combine(assets, glyph.asset + "@2x.png"))) ||
                                    texture.width != 98 || texture.height != 62 ||
                                    (texture.format != TextureFormat.RGBA32 && texture.format != TextureFormat.ARGB32 &&
                                     texture.format != TextureFormat.BGRA32))
                                    throw new InvalidDataException("Expected a 98 x 62 uncompressed RGBA glyph: " + glyph.asset + " (" + texture.format + ")");
                                texture.filterMode = FilterMode.Point;
                                texture.wrapMode = TextureWrapMode.Clamp;
                            }
                            var item = new GameObject(glyph.asset, typeof(RectTransform), typeof(RawImage));
                            var rect = (RectTransform)item.transform;
                            rect.SetParent(root.transform, false);
                            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                            rect.anchoredPosition = new Vector2(glyph.x, -glyph.y);
                            rect.sizeDelta = new Vector2(texture.width, texture.height);
                            item.GetComponent<RawImage>().texture = texture;
                        }
                        Canvas.ForceUpdateCanvases();
                        ApprovedWarmFrameProof.Capture(camera, sample.width, sample.height, Path.Combine(output, sample.id + ".png"));
                    }
                    finally { EditorSceneManager.ClosePreviewScene(scene); }
                }
                var device = new Device { unityVersion = Application.unityVersion, graphicsDevice = SystemInfo.graphicsDeviceName,
                    colorSpace = QualitySettings.activeColorSpace.ToString() };
                File.WriteAllText(Path.Combine(output, "device.json"), JsonUtility.ToJson(device, true));
            }
            finally
            {
                foreach (var texture in textures.Values) UnityEngine.Object.DestroyImmediate(texture);
            }
            Debug.Log("APPROVED_WARM_NAV_GLYPHS_RENDERED " + output);
        }
    }
}
