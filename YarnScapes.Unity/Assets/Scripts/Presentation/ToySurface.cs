using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Resolution-independent rounded faces; no screen-sized baked UI textures.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ToySurface : MaskableGraphic
    {
        public Color Face = Color.white, Edge = Color.gray;
        public float Radius = 28, Depth = 7;
        public float Stroke;
        public bool Gloss, Pressed, Disabled, Hovered;
        public Sprite Skin;
        public override Texture mainTexture => Skin!=null ? Skin.texture : base.mainTexture;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (r.width <= 0 || r.height <= 0) return;
            if(Skin!=null){DrawSkin(vh,r);return;}
            var depth = Pressed ? 2 : Depth;
            var alpha = Disabled ? .42f : 1;
            for (var i = 3; i >= 1; i--)
            {
                var shadow = new Rect(r.x - i, r.y - i * 1.5f, r.width + i * 2, r.height);
                Shape(vh, shadow, Radius + i, new Color(.15f,.35f,.5f,.035f*alpha), new Color(.15f,.35f,.5f,.035f*alpha));
            }
            Shape(vh, r, Radius, Fade(Edge,alpha), Fade(Edge,alpha));
            if(Stroke>0)
            {
                var inside=new Rect(r.x+Stroke,r.y+Stroke,r.width-2*Stroke,r.height-2*Stroke);
                Shape(vh,inside,Mathf.Max(1,Radius-Stroke),Fade(Face,alpha),Fade(Face,alpha));return;
            }
            var faceRect = new Rect(r.x + 1, r.y + depth, r.width - 2, Mathf.Max(1,r.height - depth));
            var face = Disabled ? Color.Lerp(Face,YarnTheme.Paper,.4f) : Face;
            if (Hovered && !Pressed) face = Color.Lerp(face,Color.white,.07f);
            if (Pressed) face = Color.Lerp(face,Edge,.10f);
            Shape(vh, faceRect, Radius, Fade(Color.Lerp(face,Color.white,.18f),alpha), Fade(face,alpha));
            // Continuous rounded rim instead of the previous floating straight highlight.
            if (!Pressed)Shape(vh,new Rect(faceRect.x+1,faceRect.y+1,faceRect.width-2,faceRect.height-2),Mathf.Max(1,Radius-1),Fade(Color.Lerp(face,Color.white,.10f),alpha),Fade(face,alpha));
            if (Gloss && !Disabled)
            {
                var shine = new Rect(faceRect.x + Radius*.62f,faceRect.yMax-11,Mathf.Min(42,faceRect.width*.13f),5);
                Shape(vh,shine,2.5f,new Color(1,1,1,.65f),new Color(1,1,1,.5f));
            }
        }
        private void DrawSkin(VertexHelper vh,Rect rect)
        {
            if(Pressed){rect.y+=2;rect.height=Mathf.Max(1,rect.height-4);}
            var outer=UnityEngine.Sprites.DataUtility.GetOuterUV(Skin);
            var inner=UnityEngine.Sprites.DataUtility.GetInnerUV(Skin);
            var scale=rect.height/Skin.rect.height;
            var border=Skin.border*scale;
            var xs=new[]{rect.xMin,rect.xMin+border.x,rect.xMax-border.z,rect.xMax};
            var ys=new[]{rect.yMin,rect.yMin+border.y,rect.yMax-border.w,rect.yMax};
            var us=new[]{outer.x,inner.x,inner.z,outer.z};var vs=new[]{outer.y,inner.y,inner.w,outer.w};
            var tint=Disabled?new Color(1,1,1,.42f):Pressed?new Color(.94f,.94f,.94f,1):Color.white;
            for(var y=0;y<3;y++)for(var x=0;x<3;x++)
            {
                var first=vh.currentVertCount;
                for(var i=0;i<4;i++)
                {
                    var cx=x+(i==1||i==2?1:0);var cy=y+(i>=2?1:0);
                    var v=UIVertex.simpleVert;v.position=new Vector2(xs[cx],ys[cy]);v.uv0=new Vector2(us[cx],vs[cy]);v.color=tint;vh.AddVert(v);
                }
                vh.AddTriangle(first,first+1,first+2);vh.AddTriangle(first,first+2,first+3);
            }
        }
        private static Color Fade(Color c,float a) { c.a*=a; return c; }
        private static void Shape(VertexHelper vh,Rect r,float radius,Color top,Color bottom)
        {
            var rad = Mathf.Clamp(radius,0,Mathf.Min(r.width,r.height)*.5f);
            var center = r.center;
            var first = vh.currentVertCount;
            Add(vh,center,Color.Lerp(bottom,top,.5f));
            const int steps = 8;
            for(var corner=0;corner<4;corner++)
            {
                var c = new Vector2(corner==0||corner==3?r.xMax-rad:r.xMin+rad,corner<2?r.yMax-rad:r.yMin+rad);
                for(var i=0;i<=steps;i++)
                {
                    var a=(corner*90+i*90f/steps)*Mathf.Deg2Rad;
                    var p=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*rad;
                    Add(vh,p,Color.Lerp(bottom,top,Mathf.InverseLerp(r.yMin,r.yMax,p.y)));
                }
            }
            var n=4*(steps+1);
            for(var i=0;i<n;i++) vh.AddTriangle(first,first+1+i,first+1+(i+1)%n);
        }
        private static void Add(VertexHelper vh,Vector2 p,Color c)
        {
            var v=UIVertex.simpleVert;v.position=p;v.color=c;vh.AddVert(v);
        }
    }
}
