using System;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    [RequireComponent(typeof(CanvasRenderer)), DisallowMultipleComponent]
    public sealed class CompletionRibbons : MaskableGraphic
    {
        private const float EndTime = 4.42f;
        private struct Dye
        {
            public readonly Color Base, Dark, Light;
            public Dye(Color baseColor, Color dark, Color light) { Base = baseColor; Dark = dark; Light = light; }
        }
        private static Color Ink(byte r, byte g, byte b) => new Color32(r, g, b, 255);
        private static readonly Dye Coral = new Dye(Ink(220,100,79), Ink(149,65,59), Ink(255,205,169));
        private static readonly Dye Honey = new Dye(Ink(229,168,64), Ink(155,103,43), Ink(255,232,163));
        private static readonly Dye Leaf = new Dye(Ink(95,151,108), Ink(54,97,75), Ink(203,229,177));
        private static readonly Dye Blue = new Dye(Ink(103,159,178), Ink(63,104,130), Ink(207,236,232));
        private static readonly Dye Plum = new Dye(Ink(173,100,131), Ink(111,65,95), Ink(240,192,204));

        private struct Strip
        {
            public readonly bool Left;
            public readonly float Delay, Life, Apex, StartY, Rise, Reach, Drift, Length, Width, Radius, Turns, Slant, Spin, Phase;
            public readonly Dye Dye;
            public Strip(bool left, float delay, float life, float apex, float startY, float rise, float reach,
                float drift, float length, float width, float radius, float turns, float slant, float spin, float phase, Dye dye)
            {
                Left=left; Delay=delay; Life=life; Apex=apex; StartY=startY; Rise=rise; Reach=reach; Drift=drift;
                Length=length; Width=width; Radius=radius; Turns=turns; Slant=slant; Spin=spin; Phase=phase; Dye=dye;
            }
        }
        // Back-to-front launch order and centerlines from the approved 390 × 844 choreography.
        private static readonly Strip[] Pieces =
        {
            new Strip(true, .105f,1.24f,.59f,485,246,155,96,55,5.4f,7.4f,1.53f,-1.25f,1.38f,.6f,Honey),
            new Strip(false,.063f,1.30f,.57f,514,224,113,64,64,4.3f,7,.81f,-.78f,-1.43f,2.5f,Blue),
            new Strip(true, .176f,1.23f,.64f,530,214,58,21,46,4.5f,5.1f,.66f,-1.24f,-1.33f,1.5f,Leaf),
            new Strip(false,.160f,1.25f,.58f,500,289,171,111,52,5.3f,6.3f,1.37f,-1.04f,1.42f,.2f,Honey),
            new Strip(true, .064f,1.30f,.54f,512,313,71,42,75,6.2f,10.5f,1.43f,-.95f,-1.18f,4.7f,Leaf),
            new Strip(false,.013f,1.38f,.58f,526,273,73,43,83,7.5f,11.6f,1.72f,-.69f,-1.02f,4.2f,Coral),
            new Strip(true, .128f,1.27f,.62f,520,225,141,85,55,5.6f,6,.67f,-.76f,1.35f,1.9f,Plum),
            new Strip(false,.114f,1.28f,.67f,526,213,43,28,60,5.7f,7.8f,.88f,-1.23f,1.56f,2.3f,Honey),
            new Strip(true, 0,1.53f,.62f,527,270,92,61,104,10.7f,13.3f,1.72f,-.96f,.94f,3.1f,Coral),
            new Strip(false,.037f,1.54f,.61f,515,298,106,73,103,10.1f,13,1.62f,-.98f,1.06f,.5f,Leaf),
            new Strip(true, .090f,1.47f,.72f,545,195,51,30,72,7.1f,9.6f,.81f,-.65f,-1.40f,.3f,Honey),
            new Strip(false,.177f,1.40f,.66f,543,194,91,54,69,6.3f,8.6f,1.28f,-.87f,-1.35f,1.2f,Plum)
        };

        private struct Section { public Vector2 Position; public float Depth, Face; }
        private readonly Section[] sections = new Section[65];
        private readonly float[] depths = new float[64];
        private readonly int[] order = new int[64];
        private float playhead;

        public static CompletionRibbons Create(RectTransform parent)
        {
            var node = new GameObject("CompletionRibbons", typeof(RectTransform), typeof(CompletionRibbons));
            var rect = (RectTransform)node.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var ribbons = node.GetComponent<CompletionRibbons>();
            ribbons.raycastTarget = false;
            return ribbons;
        }

        public void SetTime(float seconds)
        {
            float active = seconds > CompletionFeedback.RewardTime && seconds < EndTime ? seconds : 0;
            if (playhead == active) return;
            playhead = active;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (playhead == 0) return;
            Rect r = rectTransform.rect;
            float scale = Mathf.Min(r.width / 390, r.height / 844);
            if (scale <= 0) return;
            foreach (var piece in Pieces)
            {
                float age = playhead - CompletionFeedback.RewardTime - piece.Delay;
                if (age > 0 && age < piece.Life) DrawStrip(mesh, piece, age, r, scale);
            }
        }

        private static float Smooth(float a, float b, float x)
        {
            float u = Mathf.InverseLerp(a, b, x);
            return u * u * (3 - 2 * u);
        }

        private void DrawStrip(VertexHelper mesh, Strip s, float age, Rect rect, float scale)
        {
            float up = Mathf.Clamp01(age / s.Apex);
            float fall = Mathf.InverseLerp(s.Apex, s.Life, age);
            float launch = 1 - Mathf.Pow(1-up, 2.45f);
            float inward = s.Left ? 1 : -1;
            float breeze = Mathf.Sin(4.4f*fall + s.Phase) - Mathf.Sin(s.Phase);
            float x = (s.Left ? -18 : rect.width/scale + 18) + inward * (s.Reach*launch - s.Drift*Smooth(0,1,fall)) + 8*breeze*fall;
            float y = (s.StartY/844)*rect.height/scale - s.Rise*(1-(1-up)*(1-up)) + (s.Rise+58)*Mathf.Pow(fall,1.72f);
            float opened = Smooth(0,.25f,age);
            float length = s.Length * Mathf.Lerp(.46f,1,opened) * (1+.10f*fall);
            float roll = s.Radius * Mathf.Lerp(.36f,1,opened) * (1-.18f*fall);
            float angle = s.Slant + s.Spin*age*.95f + .18f*Mathf.Sin(age*5 + s.Phase)*opened;
            Vector2 axis = new Vector2(inward * Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 normal = new Vector2(-axis.y, axis.x);
            float alpha = Smooth(0,.062f,age)*(1-Smooth(s.Life-.24f,s.Life,age));
            int count = Mathf.CeilToInt(length/2);

            for (int i = 0; i <= count; i++)
            {
                float u = (float)i/count;
                float helix = 2*Mathf.PI*s.Turns*u + s.Phase + age*(4.1f+.52f*s.Turns);
                float z = Mathf.Cos(helix)*roll;
                float along = length*(u-.5f)*.88f + z*.73f;
                float across = Mathf.Sin(helix)*roll + length*.105f*Mathf.Sin(Mathf.PI*u)*(fall+.18f);
                var p = new Vector2(x,y) + axis*along + normal*across;
                p.y += z*.12f + (u*u-u)*11*fall;
                sections[i] = new Section { Position=p, Depth=z, Face=Mathf.Cos(helix-.37f+.42f*Mathf.Sin(Mathf.PI*u)) };
            }

            int first = mesh.currentVertCount;
            for (int i = 0; i <= count; i++)
            {
                var section = sections[i];
                Vector2 tangent = (sections[Mathf.Min(i+1,count)].Position - sections[Mathf.Max(i-1,0)].Position).normalized;
                float f = section.Face, facing = Mathf.Abs(f);
                Vector2 half = new Vector2(-tangent.y,tangent.x) * (s.Width*(.13f+.87f*facing)*.5f);
                Vector2 a = section.Position + half, b = section.Position - half;
                float shadow = f >= 0 ? .20f*(1-facing) : .28f+.30f*(1-facing);
                float ridge = Mathf.Exp(-(f-.72f)*(f-.72f)/.075f);
                float light = f > 0 ? .12f+.60f*ridge : .05f+.15f*facing;
                Add(mesh, a, rect, scale, Color.Lerp(s.Dye.Base,s.Dye.Dark,shadow+.20f),alpha);
                Add(mesh, Vector2.Lerp(a,b,.28f), rect, scale, Color.Lerp(s.Dye.Base,s.Dye.Dark,shadow*.60f),alpha);
                Add(mesh, Vector2.Lerp(a,b,.69f), rect, scale, Color.Lerp(s.Dye.Base,s.Dye.Light,light),alpha);
                Add(mesh, b, rect, scale, Color.Lerp(s.Dye.Base,s.Dye.Dark,shadow+.08f),alpha);
                if (i == count) continue;
                depths[i] = section.Depth + sections[i+1].Depth;
                order[i] = i;
            }

            // The projected curl crosses itself. Submit the back folds before
            // the front folds, while sharing vertices at every seam.
            Array.Sort(depths, order, 0, count);
            for (int i = 0; i < count; i++)
            {
                int start = first + 4 * order[i];
                for (int j = start; j < start + 3; j++)
                {
                    mesh.AddTriangle(j, j + 1, j + 4);
                    mesh.AddTriangle(j + 1, j + 5, j + 4);
                }
            }
        }

        private static void Add(VertexHelper mesh, Vector2 p, Rect rect, float scale, Color color, float alpha)
        {
            color.a = alpha;
            mesh.AddVert(new Vector3(rect.xMin + p.x*scale, rect.yMax - p.y*scale, 0), color, Vector2.zero);
        }
    }
}
