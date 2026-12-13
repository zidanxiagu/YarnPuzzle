using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Presentation
{
    /// <summary>Sliced surfaces and isolated SVG symbols. All dimensions use the approved CSS units.</summary>
    internal static class WarmLibraryPrimitives
    {
        internal enum Kind { Hero, Card, HeroMat, CardMat, Primary, Track, Fill, Yarn, Settings, Arrow, Fresh, Progress, Complete, Calendar, AccentTrack, Segment, SegmentActive, WideCard, Outline }

        // The baked track is 1.31:1 against white, so an empty bar had no visible edge. The
        // trough stays as baked and a darker rail is drawn behind it: the rail reaches 3.28:1
        // on white (the WCAG 1.4.11 floor for an informative graphic), and the fill keeps
        // 4.58:1 against the trough. Image.color multiplies the sprite, so every tint here
        // below white only darkens; larger values are impossible and would clip.
        internal static readonly Color TrackRail = new Color(122/255f,148/255f,132/255f,1f);

        private static readonly int[] Width = {25,21,15,13,44,12,12,25,21,17,13,13,13,20,12,21,17,23,17};
        private static readonly int[] Height = {25,21,15,13,46,4,4,25,21,17,13,13,13,20,4,21,41,23,17};
        private static readonly int[] Radius = {10,8,6,5,14,2,2,0,0,0,0,0,0,0,2,8,6,9,6};
        private static readonly Sprite[] Sprites = new Sprite[Width.Length];
        private static Texture2D atlas;
        private static readonly Texture2D[] DensityAtlases=new Texture2D[7];
        private static readonly Sprite[,] DensityCaps=new Sprite[7,4];
        private static Material premultiplied;

        public static Image Paint(RectTransform target, Kind kind)
        {
            // CSS snaps painted box edges to whole logical pixels without moving the
            // content layout. Keep labels, art and hit rectangles at their measured origins.
            var paintTarget = target;
            if (Radius[(int)kind] > 0)
            {
                var frame = target.GetComponentInParent<ApprovedWarmFrame>();
                if (frame)
                {
                    var viewport = (RectTransform)frame.transform;
                    var topLeft = viewport.InverseTransformPoint(target.TransformPoint(
                        new Vector2(target.rect.xMin,target.rect.yMax)));
                    float left = topLeft.x - viewport.rect.xMin, top = viewport.rect.yMax - topLeft.y;
                    float right = left+target.rect.width, bottom = top+target.rect.height;
                    paintTarget = new GameObject("Paint",typeof(RectTransform)).GetComponent<RectTransform>();
                    paintTarget.SetParent(target,false);
                    paintTarget.SetAsFirstSibling();
                    paintTarget.anchorMin = paintTarget.anchorMax = paintTarget.pivot = Vector2.up;
                    paintTarget.anchoredPosition = new Vector2(RoundEdge(left)-left,top-RoundEdge(top));
                    paintTarget.sizeDelta = new Vector2(RoundEdge(right)-RoundEdge(left),RoundEdge(bottom)-RoundEdge(top));
                }
            }
            var image = paintTarget.gameObject.AddComponent<Image>();
            image.sprite = SpriteFor(kind);
            image.raycastTarget = false;
            if (Radius[(int)kind] > 0)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 2;
                var canvas=target.GetComponentInParent<Canvas>();
                float scale=canvas ? canvas.rootCanvas.scaleFactor : 2;
                if (Mathf.Abs(scale-2)>.001f) UseControlCaps(image,kind,scale);
            }
            return image;
        }

        private static float RoundEdge(float n) => Mathf.Floor(n+.5f);

        private static void UseControlCaps(Image image,Kind kind,float scale)
        {
            int slot;
            switch(kind)
            {
                case Kind.Primary: slot=0;break;
                case Kind.Outline: slot=1;break;
                case Kind.Segment: slot=2;break;
                case Kind.SegmentActive: slot=3;break;
                default: return;
            }
            int density=Mathf.Clamp(Mathf.CeilToInt(scale-.001f),1,6);
            if (!DensityCaps[density,slot])
            {
                var texture=DensityAtlases[density];
                if (!texture)
                {
                    var source=Resources.Load<TextAsset>("WarmControlSurfaces/Caps"+density+".png");
                    if (!source) return;
                    texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    texture.LoadImage(source.bytes,true);
                    texture.filterMode=FilterMode.Bilinear;
                    texture.wrapMode=TextureWrapMode.Clamp;
                    Resources.UnloadAsset(source);
                    DensityAtlases[density]=texture;
                }
                int i=(int)kind;
                var rect=new Rect((slot*52+3)*density,texture.height-(3+Height[i])*density,Width[i]*density,Height[i]*density);
                float margin=Radius[i]*density, vertical=kind==Kind.Primary || kind==Kind.SegmentActive ? 0 : margin;
                DensityCaps[density,slot]=Sprite.Create(texture,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect,new Vector4(margin,vertical,margin,vertical));
            }
            if (!premultiplied) premultiplied=new Material(Resources.Load<Shader>("UIArtV2/WarmPremultipliedSurface")) {hideFlags=HideFlags.HideAndDontSave};
            image.sprite=DensityCaps[density,slot];
            image.pixelsPerUnitMultiplier=density;
            image.material=premultiplied;
        }

        internal static Sprite SpriteFor(Kind kind)
        {
            var i = (int)kind;
            if (Sprites[i]) return Sprites[i];
            if (!atlas)
            {
                var source = Resources.Load<TextAsset>("ApprovedWarmLibraryUI/Primitives.png");
                atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                if (!source || !atlas.LoadImage(source.bytes, true))
                    throw new System.InvalidOperationException("Missing approved library UI primitives");
                atlas.filterMode = FilterMode.Bilinear;
                atlas.wrapMode = TextureWrapMode.Clamp;
            }
            float x = (i%4 * 64 + 4)*2, top = (i/4 * 64 + 4)*2;
            var pixels = new Rect(x, atlas.height - top - Height[i]*2, Width[i]*2, Height[i]*2);
            bool horizontal = kind == Kind.Primary || kind == Kind.SegmentActive || kind == Kind.Track || kind == Kind.Fill || kind == Kind.AccentTrack;
            float cap = Radius[i]*2;
            var borders = new Vector4(cap, horizontal ? 0 : cap, kind == Kind.Fill ? 0 : cap, horizontal ? 0 : cap);
            return Sprites[i] = Sprite.Create(atlas, pixels, Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, borders);
        }
    }
}
