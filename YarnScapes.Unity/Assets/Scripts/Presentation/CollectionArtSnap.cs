using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Object-fit computes the picture within its inset first. Snap its four painted
    // edges to logical pixels, retaining the same UVs for the yarn and progress mask.
    internal sealed class CollectionArtSnap : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive() || vertices.currentVertCount == 0) return;
            var canvas = graphic.canvas.rootCanvas;
            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) return;
            float density = canvas.scaleFactor;
            var rect = (RectTransform)transform;
            var v = default(UIVertex);
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref v, i);
                var pixel = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(v.position));
                pixel.x = Mathf.Floor(pixel.x / density + .5f) * density;
                pixel.y = Screen.height - Mathf.Floor((Screen.height - pixel.y) / density + .5f) * density;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, pixel, null, out var local);
                v.position = local;
                vertices.SetUIVertex(v, i);
            }
        }
    }
}
