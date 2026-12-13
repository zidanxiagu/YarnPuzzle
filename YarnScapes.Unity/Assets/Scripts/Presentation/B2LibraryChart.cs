using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WeaveKit.Core;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    // A single masked mesh, with one quad per visible stitch, previews the
    // largest contiguous patch of the first yarn from the actual playable grid.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class B2LibraryChart : MaskableGraphic
    {
        private static Texture2D dot;
        private LevelDefinition level;
        private HashSet<int> patch;
        private Color32[] muted;
        private Color32 dye;
        private bool kitten;
        public override Texture mainTexture => dot;

        public Vector2 Prepare(LevelDefinition chart)
        {
            raycastTarget = false;
            level = chart;
            kitten = level.levelId == "level_90000001";
            if (!dot)
            {
                const int pixels = 12;
                dot = new Texture2D(pixels,pixels,TextureFormat.RGBA32,false) {
                    wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, name = "Library chart stitch"
                };
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Abs(x-5.5f)-3);
                        float dy = Mathf.Max(0, Mathf.Abs(y-5.5f)-3);
                        dot.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(2.7f-Mathf.Sqrt(dx*dx+dy*dy))));
                    }
                dot.Apply(false,true);
            }

            patch = new HashSet<int>();
            var board = new BoardState(YarnScapesComposition.Grid(level));
            var planner = new KnitRegionRoutePlanner();
            for (int i = 0; i < level.cells.Length; i++)
            {
                if (!board.CanFill(i,0)) continue;
                var region = planner.Build(board,i,0);
                foreach (int j in region) board.TryFill(j);
                if (region.Count > patch.Count) patch = new HashSet<int>(region);
            }

            var first = level.palette[0];
            dye = kitten ? B2UI.C("#ed853a") : new Color(first.r,first.g,first.b);
            muted = new Color32[level.palette.Length];
            for (int i = 0; i < muted.Length; i++)
            {
                var c = level.palette[i];
                int l = Mathf.RoundToInt((c.r*.3f + c.g*.587f + c.b*.113f)*255*.72f+56);
                muted[i] = new Color32((byte)(l-3),(byte)(l+3),(byte)(l-6),255);
            }
            SetAllDirty();
            if (kitten)
            {
                muted[0] = B2UI.C("#acb6aa");
                muted[1] = B2UI.C("#d3d9cd");
                muted[2] = B2UI.C("#514c42");
                return new Vector2(28,45)/134;
            }
            if (patch.Count == 0) return new Vector2(.5f,.5f);
            Vector2 Cell(int i) => new Vector2((i%level.width+.5f)/level.width,(i/level.width+.5f)/level.height);
            Vector2 mean = Vector2.zero;
            foreach (int i in patch) mean += Cell(i);
            mean /= patch.Count;
            float closest = float.MaxValue;
            Vector2 marker = mean;
            foreach (int i in patch)
            {
                float distance = (mean-Cell(i)).sqrMagnitude;
                if (distance < closest) { closest = distance; marker = Cell(i); }
            }
            return marker;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (level == null) return;
            var bounds = rectTransform.rect;
            float size = Mathf.Min(bounds.width/level.width, bounds.height/level.height);
            float left = bounds.center.x - level.width*size*.5f, top = bounds.center.y + level.height*size*.5f;
            for (int i = 0; i < level.cells.Length; i++)
            {
                int ink = level.cells[i];
                if (ink < 0 || ink == level.backgroundColorIndex) continue;
                int n = mesh.currentVertCount;
                float x = left + i%level.width*size, y = top - i/level.width*size;
                Color32 tint = patch.Contains(i) ? dye : muted[ink];
                mesh.AddVert(new Vector2(x,y),tint,Vector2.up);
                mesh.AddVert(new Vector2(x+size,y),tint,Vector2.one);
                mesh.AddVert(new Vector2(x+size,y-size),tint,Vector2.right);
                mesh.AddVert(new Vector2(x,y-size),tint,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);
                mesh.AddTriangle(n+2,n+3,n);
            }
        }
    }
}
