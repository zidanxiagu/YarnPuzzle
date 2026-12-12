using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    /// <summary>Continuous, seekable thread paths and the exposed portion of the metal needle.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CompletionStitchGraphic : MaskableGraphic
    {
        private Texture2D source;
        private Material ink;
        private float seconds,zoom=1;
        private Vector2 center;
        private static readonly Vector2 Left=new Vector2(-6.2f,-4.1f), Heel=new Vector2(0,4.8f), Right=new Vector2(6.1f,-4.25f);
        private readonly Vector2[] path=new Vector2[50];
        private readonly float[] lengths=new float[50];
        public override Texture mainTexture=>source?(Texture)source:Texture2D.whiteTexture;
        public void Configure(Texture2D image,Vector2 focus)
        {
            raycastTarget=false;source=image;
            if(!ink)
            {
                var shader=Resources.Load<Shader>("CompletionArt/NeedleAndYarn");
                if(shader&&shader.isSupported){ink=new Material(shader){name="Last stitch and needle",hideFlags=HideFlags.DontSave};material=ink;}
            }
            if(ink)ink.SetVector("_ThreadUV",focus);
            SetAllDirty();
        }

        public void SetPose(float t,Vector2 origin,float scale)
        {
            if(seconds==t&&center==origin&&zoom==scale)return;
            bool hadGeometry=seconds<2.08f;
            seconds=t;center=origin;zoom=scale;
            if(hadGeometry||seconds<2.08f)SetVerticesDirty();
        }

        private Vector2 Position(Vector2 p)
        {
            var r=rectTransform.rect;
            return new Vector2(r.xMin+center.x+p.x*zoom,r.yMax-center.y-p.y*zoom);
        }

        private static int Curve(Vector2[] points,int start,Vector2 a,Vector2 b,Vector2 c,Vector2 d,int pieces)
        {
            for(int i=0;i<=pieces;i++)
            {
                float t=(float)i/pieces,s=1-t;
                points[start+i]=a*(s*s*s)+b*(3*s*s*t)+c*(3*s*t*t)+d*(t*t*t);
            }
            return start+pieces+1;
        }

        private void Ribbon(VertexHelper vh,int count,float width,float phase,float opacity,float kind)
        {
            lengths[0]=0;for(int i=1;i<count;i++)lengths[i]=lengths[i-1]+Vector2.Distance(path[i-1],path[i]);
            float length=lengths[count-1];if(length<.01f || opacity<=0)return;
            var tint=new Color(1,1,1,opacity);int first=vh.currentVertCount;
            for(int i=0;i<count;i++)
            {
                Vector2 tangent=(path[Mathf.Min(count-1,i+1)]-path[Mathf.Max(i-1,0)]).normalized;
                float taper=.3f+.7f*Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(lengths[i],length-lengths[i])/(.85f*width)));
                var normal=new Vector2(-tangent.y,tangent.x)*(width*.58f*taper);
                float u=lengths[i]/(width*7)+phase*.0143f;
                vh.AddVert(Position(path[i]-normal),tint,new Vector2(u,kind+.01f));
                vh.AddVert(Position(path[i]+normal),tint,new Vector2(u,kind+.99f));
                if(i==0)continue;
                int k=first+i*2;vh.AddTriangle(k-2,k-1,k);vh.AddTriangle(k,k-1,k+1);
            }
        }

        private void Patch(VertexHelper vh,Vector2 start,Vector2 axis,Vector2 across,float u0,float u1,float kind,float alpha)
        {
            int k=vh.currentVertCount;var tint=new Color(1,1,1,alpha);
            vh.AddVert(Position(start-across),tint,new Vector2(u0,kind+.01f));
            vh.AddVert(Position(start+across),tint,new Vector2(u0,kind+.99f));
            vh.AddVert(Position(start+axis+across),tint,new Vector2(u1,kind+.99f));
            vh.AddVert(Position(start+axis-across),tint,new Vector2(u1,kind+.01f));
            vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k+2,k+3,k);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if(!source||!ink||seconds>=2.08f)return;
            float t=seconds,alpha=1-CompletionArtworkGraphic.Ease(t,1.69f,2.08f);
            float locked=CompletionArtworkGraphic.Ease(t,1.035f,1.37f),open=CompletionArtworkGraphic.Ease(t,.14f,.79f)*(1-locked);
            float travel=53*CompletionArtworkGraphic.Ease(t,.30f,1.40f)+32*CompletionArtworkGraphic.Ease(t,1.18f,1.53f);
            var along=new Vector2(Mathf.Cos(-.59f),Mathf.Sin(-.59f));
            var perp=new Vector2(-along.y,along.x);
            int k=Curve(path,0,Left,new Vector2(-5,-1),new Vector2(-2.2f,3.3f),Heel,14);
            k=Curve(path,k-1,Heel,new Vector2(1.6f,3.6f),new Vector2(5,-1.8f),Right,14);
            Ribbon(vh,k,4.05f,0,.36f*alpha,6);
            Patch(vh,Right-new Vector2(4.15f,0),new Vector2(8.3f,0),new Vector2(0,2.85f),0,1,4,alpha*(1-locked*.58f));
            k=Curve(path,0,Left,new Vector2(-5,-1),new Vector2(-2.2f,3.3f),Heel,18);
            Ribbon(vh,k,3.55f,0,alpha,0);
            var far=Vector2.Lerp(new Vector2(2.7f,.75f),new Vector2(-6.1f,-19.6f),open);
            k=Curve(path,0,Heel,Vector2.Lerp(new Vector2(.8f,3.7f),new Vector2(-14,1.7f),open),
                Vector2.Lerp(new Vector2(2.1f,2),new Vector2(-17.6f,-18.5f),open),far,20);
            k=Curve(path,k-1,far,Vector2.Lerp(new Vector2(3.6f,-.4f),new Vector2(3.3f,-23),open),
                Vector2.Lerp(new Vector2(5.4f,-2.9f),new Vector2(15.8f,-12.2f),open),Right,20);
            Ribbon(vh,k,3+.65f*locked,5.7f*locked,alpha,0);
            if(travel>26.35f)
            {
                float eye=travel-26.35f,slack=3.5f*(1-CompletionArtworkGraphic.Ease(t,.75f,1.3f));
                var end=Right+along*eye;
                k=Curve(path,0,Right,Right+new Vector2(eye*.23f,slack),end+new Vector2(-eye*.22f,slack),end,15);
                Ribbon(vh,k,1.48f,travel*.28f,alpha*(1-CompletionArtworkGraphic.Ease(t,1.24f,1.56f)),0);
            }
            float exposed=Mathf.Min(29.5f,travel);
            if(exposed>.01f)
            {
                float needleAlpha=alpha*(1-CompletionArtworkGraphic.Ease(t,1.44f,1.67f));
                Patch(vh,Right+along*(travel-exposed),along*exposed,perp*1.84f,1-exposed/29.5f,1,2,needleAlpha);
            }
        }
        protected override void OnDestroy(){if(ink)CompletionArtworkGraphic.DestroyOwned(ink);base.OnDestroy();}
    }
}
