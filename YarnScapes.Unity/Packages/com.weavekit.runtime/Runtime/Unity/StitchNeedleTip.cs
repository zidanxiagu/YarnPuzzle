using UnityEngine;
using UnityEngine.UI;

namespace WeaveKit.Unity
{
    // The pivot is the sharp end. The last section is a ring, so the yarn
    // and the cloth show through the eye as the thread pulls tight.
    public sealed class StitchNeedleTip : Image
    {
        public const float EyePosition = .83f;
        private float buried;

        public void SetBuried(float amount)
        {
            if (Mathf.Approximately(buried, amount)) return;
            buried = amount;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var length = rect.width;
            var radius = rect.height * .5f;
            var dark = new Color32(94, 78, 69, 255);
            var light = new Color32(255, 247, 225, 255);
            var rim = new Color32(171, 161, 146, 255);

            // Hide the point for the short interval it travels behind the upper loop.
            var entry = buried * .23f;
            var firstRadius = Mathf.Lerp(0f, radius * .58f, buried);
            ShaftSection(mesh, length * entry, firstRadius, length * .25f, radius * .60f, dark, light, rim);
            ShaftSection(mesh, length * .25f, radius * .60f, length * .69f, radius * .74f, dark, light, rim);

            const int sides = 20;
            var start = mesh.currentVertCount;
            for (int i = 0; i < sides; ++i)
            {
                var angle = 2f * Mathf.PI * i / sides;
                var x = Mathf.Cos(angle);
                var y = Mathf.Sin(angle);
                var tint = Color.Lerp(dark, light, y * .5f + .5f) * color;
                mesh.AddVert(new Vector2((EyePosition + .17f * x) * length, radius * y), tint, Vector2.zero);
                mesh.AddVert(new Vector2((EyePosition + .09f * x) * length, radius * .42f * y), tint, Vector2.zero);
            }
            for (int i = 0; i < sides; ++i)
            {
                var a = start + i * 2;
                var next = start + ((i + 1) % sides) * 2;
                mesh.AddTriangle(a, a + 1, next);
                mesh.AddTriangle(a + 1, next + 1, next);
            }
        }

        private void ShaftSection(VertexHelper mesh, float x0, float r0, float x1, float r1, Color dark, Color light, Color rim)
        {
            int start = mesh.currentVertCount;
            for (int i = 0; i < 2; ++i)
            {
                float x = i == 0 ? x0 : x1;
                float r = i == 0 ? r0 : r1;
                mesh.AddVert(new Vector2(x, -r), dark * color, Vector2.zero);
                mesh.AddVert(new Vector2(x, r * .23f), light * color, Vector2.zero);
                mesh.AddVert(new Vector2(x, r), rim * color, Vector2.zero);
            }
            mesh.AddTriangle(start, start + 1, start + 3);
            mesh.AddTriangle(start + 1, start + 4, start + 3);
            mesh.AddTriangle(start + 1, start + 2, start + 4);
            mesh.AddTriangle(start + 2, start + 5, start + 4);
        }
    }
}
