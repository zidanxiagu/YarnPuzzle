using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WoundSpoolGraphic : MaskableGraphic
    {
        private const float CoreRadius = .235f;
        private const float FullRadius = .435f;
        private static readonly int Winding = Shader.PropertyToID("_Winding");
        // The approved spool illustrations were reduced from this same winding shader.
        // Rasterize only when yarn moves; the mip chain filters fine fibers at the small UI size.
        private static Material bakeMaterial;
        private Material owned;
        private RenderTexture surface;
        public override Texture mainTexture => surface ? (Texture)surface : Texture2D.whiteTexture;
        private int capacity = -1;
        private float remaining;
        public RectTransform Outlet { get; private set; }
        private RectTransform shadow;
        private bool ready, reduceMotion;
        private float drawn, spindleAngle, tension, tilt, tiltVelocity;
        public bool ReduceMotion
        {
            get => reduceMotion;
            set
            {
                reduceMotion = value;
                if (value) Rest();
            }
        }

        public static WoundSpoolGraphic Create(RectTransform parent, Color dye)
        {
            var go = new GameObject("WoundSpool", typeof(RectTransform), typeof(CanvasRenderer), typeof(WoundSpoolGraphic));
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();
            var view = go.GetComponent<WoundSpoolGraphic>();
            FrameworkUI.Place(view.rectTransform, 0, 0, 1, 1);
            // The lower wooden rim rests on the tray. Leave the button, ring and number fixed.
            view.rectTransform.pivot = new Vector2(.5f, .08f);
            view.raycastTarget = false;
            view.owned = new Material(Resources.Load<Shader>("UIArtV2/WoundSpool"));
            view.owned.SetColor("_Dye", dye);
            view.material = view.owned;
            if (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
                view.surface = new RenderTexture(128, 256, 0, RenderTextureFormat.ARGB32) {
                name = "Wound yarn surface", useMipMap = true, autoGenerateMips = false,
                filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            else view.owned.EnableKeyword("SPOOL_LIVE");
            if (view.surface && !bakeMaterial)
            {
                bakeMaterial = new Material(view.owned.shader) { hideFlags = HideFlags.HideAndDontSave };
                bakeMaterial.EnableKeyword("SPOOL_BAKE");
                bakeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                bakeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            }
            view.Outlet = new GameObject("YarnOutlet", typeof(RectTransform)).GetComponent<RectTransform>();
            view.Outlet.SetParent(view.rectTransform, false);
            view.Outlet.sizeDelta = view.Outlet.anchoredPosition = Vector2.zero;
            view.SetSupply(1, 1);
            return view;
        }

        protected override void Start()
        {
            base.Start();
            // Both stretched quads can rotate about the same rim without resizing the control.
            shadow = transform.parent.Find("YarnShadow") as RectTransform;
            if (shadow) shadow.pivot = rectTransform.pivot;
            ready = true;
        }

        // Fractional stitches include yarn already pulled by every active needle of this dye.
        public void SetSupply(float remainingStitches, int totalStitches)
        {
            float next = Mathf.Clamp(remainingStitches, 0, Mathf.Max(0, totalStitches));
            if (capacity == totalStitches && remaining == next && (!surface || surface.IsCreated())) return;
            if (ready && !reduceMotion && capacity == totalStitches)
                drawn += Mathf.Max(0f, remaining - next);
            capacity = totalStitches;
            remaining = next;
            float fraction = capacity > 0 ? remaining / capacity : 0f;
            // The package loses radius faster than height. Its annular area times
            // its height always equals the remaining volume, even for the last wrap.
            float height = Mathf.Pow(fraction, .32f);
            float shell = height > 0 ? fraction / height : 0f;
            float radius = Mathf.Sqrt(Mathf.Lerp(CoreRadius * CoreRadius, FullRadius * FullRadius, shell));
            float volumeRadius = Mathf.Sqrt(Mathf.Lerp(CoreRadius * CoreRadius, FullRadius * FullRadius, fraction));
            float revolutions = Mathf.Min(.20f * capacity, .46f * Mathf.Sqrt(Mathf.Max(0, capacity)));
            // A length of yarn turns a small radius farther than it turns a full reel.
            float turns = revolutions * (1f - fraction) * (FullRadius + CoreRadius) / (FullRadius + volumeRadius);
            spindleAngle = turns * (2 * Mathf.PI);
            var winding = new Vector4(radius, height, turns, fraction);
            owned.SetVector(Winding, winding);
            if (surface && (surface.IsCreated() || surface.Create()))
            {
                bakeMaterial.SetColor("_Dye", owned.GetColor("_Dye"));
                bakeMaterial.SetVector(Winding, winding);
                var activeTarget = RenderTexture.active;
                Graphics.Blit(Texture2D.whiteTexture, surface, bakeMaterial, 0);
                surface.GenerateMips();
                RenderTexture.active = activeTarget;
            }
            else if (surface)
            {
                // Some mobile GPUs cannot allocate this target under memory pressure.
                // Draw the same procedural surface directly on the UI mesh in that case.
                if (Application.isPlaying) Destroy(surface); else DestroyImmediate(surface);
                surface = null;
                owned.EnableKeyword("SPOOL_LIVE");
                SetMaterialDirty();
            }
            var rendered = materialForRendering;
            if (rendered != null && rendered != owned)
            {
                if (!surface) rendered.EnableKeyword("SPOOL_LIVE");
                rendered.SetVector(Winding, winding);
            }
            Outlet.anchorMin = Outlet.anchorMax = new Vector2(.5f + radius, .205f + .495f * height);
        }

        private void LateUpdate()
        {
            if (drawn == 0 && tension == 0 && tilt == 0 && tiltVelocity == 0) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0) return;

            float target = 0;
            if (drawn > 0)
            {
                // A rightward pull plus a small eccentricity tied to the actual spindle rotation.
                float pull = .68f + .32f * Mathf.Clamp01(drawn / (12f * dt));
                tension = Mathf.Max(pull, tension - 2.5f * dt);
                target = tension * (-1.6f + 1.2f * Mathf.Sin(spindleAngle));
                drawn = 0;
            }
            else if (tension > 0)
            {
                // The last strand lets go once, even when several regions shared the reel.
                tiltVelocity += 82f * tension;
                tension = 0;
            }

            // Exact damped spring step about the loaded or resting angle, in degrees.
            const float damping = 6.9f, frequency = 23.5f;
            float decay = Mathf.Exp(-damping * dt);
            float c = Mathf.Cos(frequency * dt), s = Mathf.Sin(frequency * dt) / frequency;
            float x = tilt - target, v = tiltVelocity + damping * x;
            tilt = target + decay * (x * c + v * s);
            tiltVelocity = decay * (tiltVelocity * c - (frequency * frequency * x + damping * v) * s);
            if (tension == 0 && Mathf.Abs(tilt) < .04f && Mathf.Abs(tiltVelocity) < .8f)
                Rest();
            else
                SetPose(Quaternion.Euler(0, 0, tilt));
        }

        private void SetPose(Quaternion rotation)
        {
            rectTransform.localRotation = rotation;
            if (shadow) shadow.localRotation = rotation;
        }

        private void Rest()
        {
            drawn = tension = tilt = tiltVelocity = 0;
            SetPose(Quaternion.identity);
        }

        protected override void OnDisable()
        {
            Rest();
            base.OnDisable();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            RestoreSurface();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) RestoreSurface();
        }

        private void RestoreSurface()
        {
            if (surface && !surface.IsCreated() && capacity >= 0)
                SetSupply(remaining, capacity);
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
        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (surface)
            {
                surface.Release();
                if (Application.isPlaying) Destroy(surface); else DestroyImmediate(surface);
            }
            if (owned == null) return;
            if (Application.isPlaying) Destroy(owned); else DestroyImmediate(owned);
        }
    }
}
