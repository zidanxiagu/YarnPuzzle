using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // A nine-slice distance field built into the mesh. UV0 stores distance to the
    // nearest corner in radius units. The fragment shader measures one real screen
    // pixel, including after the control has been rotated or the Canvas scaled.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class WarmRoundedImage : Image
    {
        private static Material coverage;
        private float radius;
        internal void Setup(float cornerRadius)
        {
            radius = cornerRadius;
            if (!coverage)
                coverage = new Material(Resources.Load<Shader>("UIArtV2/WarmRoundedCoverage")) {
                    name = "Warm rounded surface", hideFlags = HideFlags.HideAndDontSave
                };
            material = coverage;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect bounds = rectTransform.rect;
            float r = Mathf.Min(radius, Mathf.Min(bounds.width,bounds.height)*.5f);
            if (r <= 0) return;
            float pixel = 1f / Mathf.Max(.1f, canvas ? canvas.rootCanvas.scaleFactor : 1);
            float pad = 1.5f*pixel, edge = 1+pad/r;
            for (int y=0; y<4; y++)
            {
                float py = y==0 ? bounds.yMin-pad : y==1 ? bounds.yMin+r : y==2 ? bounds.yMax-r : bounds.yMax+pad;
                float v = y==0 ? -edge : y==3 ? edge : 0;
                for (int x=0; x<4; x++)
                {
                    float px = x==0 ? bounds.xMin-pad : x==1 ? bounds.xMin+r : x==2 ? bounds.xMax-r : bounds.xMax+pad;
                    float u = x==0 ? -edge : x==3 ? edge : 0;
                    mesh.AddVert(new Vector3(px,py),color,new Vector2(u,v));
                }
            }
            for (int y=0;y<3;y++) for (int x=0;x<3;x++)
            {
                int a=y*4+x;
                mesh.AddTriangle(a,a+4,a+5);
                mesh.AddTriangle(a,a+5,a+1);
            }
        }
    }
}
