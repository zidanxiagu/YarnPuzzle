using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    /// <summary>
    /// Letter spacing that survives into a release build. Unity's legacy Text has no
    /// tracking property, so the display face would lose its design spacing the moment the
    /// old macOS-only preview rasterisation was dropped. This shifts each glyph quad by its
    /// index; spaces are quads too, so word gaps stay proportional.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class WarmTextTracking : BaseMeshEffect
    {
        private float spacing;

        internal void Set(float perCharacter) => spacing = perCharacter;

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || Mathf.Approximately(spacing, 0f)) return;
            int quads = mesh.currentVertCount / 4;
            if (quads <= 0) return;
            UIVertex vertex = default;
            for (int quad = 0; quad < quads; quad++)
            {
                float shift = spacing * quad;
                if (Mathf.Approximately(shift, 0f)) continue;
                for (int corner = 0; corner < 4; corner++)
                {
                    int index = quad * 4 + corner;
                    mesh.PopulateUIVertex(ref vertex, index);
                    vertex.position.x += shift;
                    mesh.SetUIVertex(vertex, index);
                }
            }
        }
    }
}
