using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WoundSpoolGraphic : MaskableGraphic
    {
        private Material owned;
        public static void Create(RectTransform parent, Color dye)
        {
            var go = new GameObject("WoundSpool", typeof(RectTransform), typeof(CanvasRenderer), typeof(WoundSpoolGraphic));
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();
            var view = go.GetComponent<WoundSpoolGraphic>();
            FrameworkUI.Place(view.rectTransform, 0, 0, 1, 1);
            view.raycastTarget = false;
            view.owned = new Material(Resources.Load<Shader>("UIArtV2/WoundSpool"));
            view.owned.SetColor("_Dye", dye);
            view.material = view.owned;
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            for (var i = 0; i < 4; i++)
            {
                var right = i == 1 || i == 2; var top = i >= 2;
                var vertex = UIVertex.simpleVert;
                vertex.position = new Vector2(right ? r.xMax : r.xMin, top ? r.yMax : r.yMin);
                vertex.uv0 = new Vector2(right ? 1 : 0, top ? 1 : 0);
                vertex.color = color; vh.AddVert(vertex);
            }
            vh.AddTriangle(0, 1, 2); vh.AddTriangle(0, 2, 3);
        }
        protected override void OnDestroy() { base.OnDestroy(); if (owned != null) Destroy(owned); }
    }
}
