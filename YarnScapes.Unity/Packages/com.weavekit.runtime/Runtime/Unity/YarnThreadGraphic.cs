using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WeaveKit.Unity
{
    // Create the renderer before UGUI registers this graphic, including in Editor Play Mode.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class YarnThreadGraphic : MaskableGraphic
    {
        private RectTransform source;
        private ICellPositionSource board;
        private ThreadStyle style;
        private int targetIndex;
        private Vector2 tip;
        private float opacity;
        private bool weaving;
        private Image tipGraphic;
        private PixelBoardRenderer knittingBoard;
        private StitchNeedleTip needle;
        private RectTransform knittingViewport;
        private float phase;
        private float yarnWidth;
        private Vector2 loopRoot, loopControl, eye;
        private readonly List<int> trail = new List<int>();
        private Texture2D yarnTexture;
        private float textureDistance;
        private bool HasTarget => board != null && !(board is Object native && native == null);
        public override Texture mainTexture => yarnTexture != null ? yarnTexture : base.mainTexture;
        public bool IsVisible => opacity > .05f;
        public RectTransform SourceViewport { get; set; }

        public void Initialize(ICellPositionSource target, Sprite sparkleSprite, Texture2D texture = null, ThreadStyle options = null)
        {
            InitializeThread(target, texture, options);
            var go = new GameObject("ThreadTip", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            tipGraphic = go.GetComponent<Image>(); tipGraphic.sprite = sparkleSprite;
            tipGraphic.raycastTarget = false;
            tipGraphic.rectTransform.sizeDelta = Vector2.one * style.TipSize;
            tipGraphic.enabled = false;
        }

        public void InitializeKnitting(PixelBoardRenderer target, RectTransform viewport, Texture2D texture, ThreadStyle options)
        {
            InitializeThread(target, texture, options);
            knittingBoard = target;
            knittingViewport = viewport;
            var go = new GameObject("ThreadTip", typeof(RectTransform), typeof(StitchNeedleTip));
            go.transform.SetParent(transform, false);
            needle = go.GetComponent<StitchNeedleTip>();
            needle.rectTransform.pivot = new Vector2(0, .5f);
            needle.raycastTarget = false;
            needle.enabled = false;
            tipGraphic = needle;
        }

        private void InitializeThread(ICellPositionSource target, Texture2D texture, ThreadStyle options)
        {
            if (board != null) throw new System.InvalidOperationException("Thread is already initialized.");
            board = target ?? throw new System.ArgumentNullException(nameof(target));
            style = options ?? new ThreadStyle(); raycastTarget = false;
            yarnTexture = texture;
            yarnWidth = style.Width;
        }
        public void Begin(RectTransform spool, int index, Color threadColor)
        {
            source = spool; targetIndex = index;
            color = threadColor;
            opacity = 1; weaving = true; phase = 0; trail.Clear();
            tip = SpoolPoint();
        }
        public void Reach(int index)
        {
            if (trail.Count == 0 || trail[trail.Count - 1] != index) trail.Add(index);
            if (trail.Count > Mathf.Max(1, style.TrailLength)) trail.RemoveAt(0);
            targetIndex = index;
        }
        public void SetStitchPhase(int index, float normalizedPhase)
        {
            targetIndex = index;
            phase = Mathf.Clamp01(normalizedPhase);
        }

        public void End() { weaving = false; }
        public void Clear()
        { opacity = 0; weaving = false; trail.Clear(); if (tipGraphic != null) tipGraphic.enabled = false; SetVerticesDirty(); }
        protected override void OnDisable() { Clear(); base.OnDisable(); }
        protected override void OnDestroy()
        {
            if (tipGraphic != null) Destroy(tipGraphic.gameObject);
            board = null;
            base.OnDestroy();
        }
        private Vector2 Local(Vector3 world) => rectTransform.InverseTransformPoint(world);
        private Vector2 SpoolPoint() => ClampToSpoolStrip(Local(source.TransformPoint(new Vector3(0, source.rect.height * .3f, 0))));

        // The yarn is drawn above the board. When its reel scrolls out of the strip,
        // let the yarn emerge at that edge and keep the initial tangent inside it.
        private Vector2 ClampToSpoolStrip(Vector2 threadPoint)
        {
            var strip = SourceViewport;
            if (strip == null) return threadPoint;
            var p = strip.InverseTransformPoint(rectTransform.TransformPoint(threadPoint));
            var x = Mathf.Clamp(p.x, strip.rect.xMin, strip.rect.xMax);
            if (x == p.x) return threadPoint;
            p.x = x;
            return Local(strip.TransformPoint(p));
        }
        private void LateUpdate()
        {
            if (!HasTarget || source == null) { if (opacity > 0) Clear(); return; }
            if (opacity <= 0) return;
            if (!weaving)
            {
                opacity = Mathf.MoveTowards(opacity, 0, Time.unscaledDeltaTime * style.FadeSpeed);
                if (opacity <= 0) { Clear(); return; }
            }
            if (needle != null)
            {
                PoseNeedle();
                SetVerticesDirty();
                return;
            }
            var destination = Local(board.CellWorldPosition(targetIndex));
            tip = Vector2.Lerp(tip, destination, 1 - Mathf.Exp(-Time.unscaledDeltaTime * style.FollowSpeed));
            tipGraphic.enabled = opacity > .01f;
            tipGraphic.rectTransform.anchoredPosition = tip;
            tipGraphic.rectTransform.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * 180);
            tipGraphic.rectTransform.localScale = Vector3.one * (1 + .2f * Mathf.Sin(Time.unscaledTime * 24));
            tipGraphic.color = new Color(1, .9f, .55f, opacity);
            SetVerticesDirty();
        }
        private void PoseNeedle()
        {
            Vector3 world = board.CellWorldPosition(targetIndex);
            needle.enabled = knittingViewport.rect.Contains(knittingViewport.InverseTransformPoint(world));
            if (!needle.enabled) return;

            Vector2 center = Local(world);
            RectTransform cloth = knittingBoard.Rect;
            float cell = rectTransform.InverseTransformVector(
                cloth.TransformVector(Vector3.right * (cloth.rect.width / knittingBoard.Width))).magnitude;
            yarnWidth = Mathf.Clamp(cell * .26f, 1.6f, style.Width * 3.6f);
            var foot = new Vector2(0, -.39f);
            var left = new Vector2(-.29f, .37f);
            var right = new Vector2(.29f, .37f);
            // Same needle holes and timing as the V that forms in ArtworkReveal.
            Vector2 needlePoint;
            if (phase < .38f)
                needlePoint = Vector2.Lerp(foot, left, Mathf.SmoothStep(0, 1, phase / .38f));
            else if (phase < .56f)
                needlePoint = Vector2.Lerp(left, right, Mathf.SmoothStep(0, 1, (phase - .38f) / .18f));
            else
                needlePoint = Vector2.Lerp(right, foot, Mathf.SmoothStep(0, 1, (phase - .56f) / .34f));

            tip = center + needlePoint * cell;
            float under = Mathf.Clamp01(1f - Mathf.Abs(phase - .47f) / .09f);
            float slack = Mathf.Sin(Mathf.PI * phase);
            float length = Mathf.Clamp(cell * 1.55f, 12, 94);
            float angle = Mathf.Lerp(12f, 31f, slack);
            var rotation = Quaternion.Euler(0, 0, angle);
            var rect = needle.rectTransform;
            rect.anchoredPosition = tip;
            rect.localRotation = rotation;
            rect.sizeDelta = new Vector2(length, Mathf.Clamp(length * .095f, 1.6f, 7.5f));
            needle.color = new Color(1, 1, 1, opacity);
            needle.SetBuried(under);
            eye = tip + (Vector2)(rotation * (Vector3.right * (length * StitchNeedleTip.EyePosition)));
            // The free bight is anchored at the cloth. Its excess length disappears
            // into the stitch as the needle seats; no line is drawn from the last cell.
            loopRoot = center + (phase < .56f ? foot : right) * cell;
            loopControl = Vector2.Lerp(loopRoot, eye, .52f) + new Vector2(.15f, .90f) * (cell * slack);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (source == null || opacity <= 0 || !HasTarget) return;
            var start = SpoolPoint();
            if (needle != null && !needle.enabled) return;
            var end = needle != null ? eye : tip;
            var control = (start + end) * .5f + Vector2.right * Mathf.Min(90, Mathf.Abs(end.y - start.y) * .15f);
            if (style.SourceExitOffset.sqrMagnitude > 0) control = start + style.SourceExitOffset;
            control = ClampToSpoolStrip(control);
            int segments = Mathf.Max(2, style.CurveSegments);
            if (needle != null)
            {
                // Draw the entire shadow before the strand so adjacent bends cannot darken each other.
                WorkingYarn(vh, start, control, segments, true);
                WorkingYarn(vh, start, control, segments, false);
                return;
            }
            textureDistance = 0;
            ThreadArc(vh, start, control, end, segments);
            for (var i = 1; i < trail.Count; i++)
                ThreadSegment(vh, Local(board.CellWorldPosition(trail[i - 1])), Local(board.CellWorldPosition(trail[i])));
        }

        private void WorkingYarn(VertexHelper mesh, Vector2 start, Vector2 control, int segments, bool shadow)
        {
            textureDistance = 0;
            Color tint = shadow ? new Color(.20f, .11f, .055f, .24f * opacity) : color;
            if (!shadow) tint.a = opacity;
            var offset = shadow ? Vector2.down * (yarnWidth * .18f) : Vector2.zero;
            WorkingArc(mesh, start, control, eye, segments, offset, tint);
            WorkingArc(mesh, eye, loopControl, loopRoot, 12, offset, tint);
        }

        private void WorkingArc(VertexHelper mesh, Vector2 start, Vector2 control, Vector2 end,
            int segments, Vector2 offset, Color tint)
        {
            // The photographed sample spans 2.1 yarn diameters along its twist. Transparent
            // margins leave room for stray fibers on both sides of the opaque core.
            float repeat = yarnWidth * 2.1f;
            var previous = start;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                var a = Vector2.Lerp(start, control, t);
                var b = Vector2.Lerp(control, end, t);
                var point = Vector2.Lerp(a, b, t);
                var tangent = b - a;
                if (tangent.sqrMagnitude < .0001f) tangent = end - start;
                var normal = new Vector2(-tangent.y, tangent.x).normalized;
                // Yarn compresses in the needle eye and opens to its full loft again in the bight.
                float pinch = Mathf.SmoothStep(.26f, 1f, Vector2.Distance(point, eye) / (1.8f * yarnWidth));
                var edge = normal * (yarnWidth * .84f * pinch);
                textureDistance += Vector2.Distance(previous, point);
                float u = textureDistance / repeat;
                int v = mesh.currentVertCount;
                mesh.AddVert(point + offset - edge, tint, new Vector2(u, 0));
                mesh.AddVert(point + offset + edge, tint, new Vector2(u, 1));
                if (i > 0)
                {
                    mesh.AddTriangle(v - 2, v - 1, v + 1);
                    mesh.AddTriangle(v - 2, v + 1, v);
                }
                previous = point;
            }
        }

        private void ThreadArc(VertexHelper vh, Vector2 start, Vector2 control, Vector2 end, int segments)
        {
            var previous = start;
            for (var i = 1; i <= segments; i++)
            {
                var t = i / (float)segments; var u = 1 - t;
                var point = u * u * start + 2 * u * t * control + t * t * end;
                ThreadSegment(vh, previous, point); previous = point;
            }
        }
        private void ThreadSegment(VertexHelper vh, Vector2 a, Vector2 b)
        {
            var from = textureDistance / Mathf.Max(1, style.TextureRepeatLength);
            textureDistance += Vector2.Distance(a, b);
            var to = textureDistance / Mathf.Max(1, style.TextureRepeatLength);
            var shadowOffset = Vector2.down * style.ShadowOffset;
            Segment(vh, a + shadowOffset, b + shadowOffset, style.ShadowWidth, new Color(.12f, .08f, .05f, .22f * opacity), from, to);
            var shade = color; shade.a = opacity;
            Segment(vh, a, b, yarnWidth, shade, from, to);
        }
        private static void Segment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color tint, float from, float to)
        {
            if ((a - b).sqrMagnitude < .001f) return;
            var n = new Vector2(-(b - a).y, (b - a).x).normalized * width * .5f;
            var v = vh.currentVertCount;
            vh.AddVert(a - n, tint, new Vector2(from, 0)); vh.AddVert(a + n, tint, new Vector2(from, 1));
            vh.AddVert(b + n, tint, new Vector2(to, 1)); vh.AddVert(b - n, tint, new Vector2(to, 0));
            vh.AddTriangle(v, v + 1, v + 2); vh.AddTriangle(v, v + 2, v + 3);
        }
    }
}
