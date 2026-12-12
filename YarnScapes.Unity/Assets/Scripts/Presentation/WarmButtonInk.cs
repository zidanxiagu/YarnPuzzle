using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Transform only the generated vertices. Raycast bounds, scroll content coordinates,
    // animated spool yarn outlets and native text layout continue to use the real RectTransforms.
    [DisallowMultipleComponent]
    internal sealed class WarmButtonInk : BaseMeshEffect
    {
        private RectTransform origin;
        private float scale = 1, drop;

        internal void Bind(RectTransform root)
        {
            if (origin == root) return;
            origin = root;
            SetPose(1,0);
        }

        internal void SetPose(float visualScale, float offsetY)
        {
            if (scale == visualScale && drop == offsetY) return;
            scale = visualScale;
            drop = offsetY;
            if (graphic) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || !origin || (scale == 1 && drop == 0)) return;
            var rect = graphic.rectTransform;
            Vector3 center = rect.InverseTransformPoint(origin.TransformPoint(origin.rect.center));
            Vector3 shift = rect.InverseTransformVector(origin.TransformVector(new Vector3(0,drop,0)));
            UIVertex vertex = default;
            for (int i = 0; i < mesh.currentVertCount; ++i)
            {
                mesh.PopulateUIVertex(ref vertex,i);
                vertex.position = center + (vertex.position - center)*scale + shift;
                mesh.SetUIVertex(vertex,i);
            }
        }
    }
}
