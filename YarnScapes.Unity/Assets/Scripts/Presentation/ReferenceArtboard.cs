using System;
using UnityEngine;

namespace YarnScapes.Presentation
{
    // Keep reference-sized controls, and give the layout the entire usable window.
    public sealed class ReferenceArtboard : MonoBehaviour
    {
        public static bool NativeCapture;
        public Action LayoutChanged { get; set; }
        private static readonly Vector2 ReferenceSize = new Vector2(941f, 1672f);
        private static readonly Vector2 Center = new Vector2(.5f, .5f);
        private Canvas parentCanvas;
        private RectTransform frame;

        private void LateUpdate() => Fit();

        public void Fit()
        {
            if (parentCanvas == null) parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas == null) return;
            if (frame == null) frame = (RectTransform)transform;
            var size = ReferenceSize;
            var scale = 1f;
            var position = Vector2.zero;
            if (!NativeCapture)
            {
                var safe = Screen.safeArea;
                if (safe.width <= 0 || safe.height <= 0) return;
                var pixelsPerUnit = Mathf.Min(safe.width / ReferenceSize.x, safe.height / ReferenceSize.y);
                var canvasScale = Mathf.Max(.001f, parentCanvas.scaleFactor);
                size = safe.size / pixelsPerUnit;
                scale = pixelsPerUnit / canvasScale;
                position = (safe.center - new Vector2(Screen.width, Screen.height) * .5f) / canvasScale;
            }
            bool resized = (frame.sizeDelta - size).sqrMagnitude > .001f;
            frame.anchorMin = frame.anchorMax = frame.pivot = Center;
            if (resized) frame.sizeDelta = size;
            frame.anchoredPosition = position;
            frame.localScale = new Vector3(scale, scale, 1f);
            if (resized) LayoutChanged?.Invoke();
        }
    }
}
