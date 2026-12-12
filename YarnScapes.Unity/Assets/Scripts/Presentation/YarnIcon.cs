using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    [System.Serializable] internal sealed class ReferenceSymbol { public string key;public int width,height;public int[] runs; }
    [System.Serializable] internal sealed class ReferenceSymbolTable { public ReferenceSymbol[] entries; }
    public enum YarnIconKind { Book, Calendar, Album, Gear, Back, Play, Save, Reset, Fit, Plus, Minus, Check, Yarn, Spark, SparkRight, Warning, Lock }

    // Small UI symbols share stroke width and scale with the canvas instead of relying on font glyphs.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class YarnIcon : MaskableGraphic
    {
        public YarnIconKind Kind;
        public bool FitToRect;
        public int SparkCount=2;
        public string ReferenceKey;
        private static ReferenceSymbolTable referenceSymbols;
        private string atlasKey;
        private Texture2D atlas,coverage;
        private Material inkMaterial;
        private Rect atlasRect;
        private bool lastAtlas;
        private ToySurface feedback;
        private bool UseAtlas
        {
            get
            {
                if(string.IsNullOrEmpty(ReferenceKey))return false;
                if(atlasKey!=ReferenceKey)
                {
                    atlasKey=ReferenceKey;var pair=ReferenceKey.Split('/');
                    var node=ReferenceUI.Node(pair[0],pair[1]);if(node==null)return false;
                    atlasRect=node.Bounds;atlas=Resources.Load<Texture2D>("UIArtV2/Round7/"+pair[0]);
                    if(referenceSymbols==null)referenceSymbols=JsonUtility.FromJson<ReferenceSymbolTable>(Resources.Load<TextAsset>("UIBlueprint/symbols-round7").text);
                    var symbol=System.Array.Find(referenceSymbols.entries,s=>s.key==ReferenceKey);
                    if(inkMaterial!=null)Destroy(inkMaterial);if(coverage!=null)Destroy(coverage);
                    if(symbol!=null){inkMaterial=ReferenceInk.Create(atlasRect,atlasRect,symbol.runs,out coverage);inkMaterial.SetFloat("_KeyCyan",ReferenceKey=="home/nav-home-icon"||ReferenceKey=="collection/nav-collection-icon"?1:0);}
                    var button=GetComponentInParent<Button>();feedback=button==null?null:button.GetComponentInChildren<ToySurface>(true);
                }
                var light=ReferenceKey=="home/nav-home-icon"||ReferenceKey=="collection/nav-collection-icon"||ReferenceKey.EndsWith("resume-play")||ReferenceKey.EndsWith("save-icon");
                if(Kind!=YarnIconKind.Spark&&Kind!=YarnIconKind.SparkRight&&Kind!=YarnIconKind.Check&&light!=(color.r>.65f))return false;
                return atlas!=null&&inkMaterial!=null&&(feedback==null||(!feedback.Pressed&&!feedback.Disabled));
            }
        }
        public override Texture mainTexture => UseAtlas?atlas:base.mainTexture;
        public override Material defaultMaterial => UseAtlas?inkMaterial:base.defaultMaterial;
        protected override void OnDestroy(){base.OnDestroy();if(inkMaterial!=null)Destroy(inkMaterial);if(coverage!=null)Destroy(coverage);}
        private void LateUpdate(){if(lastAtlas!=UseAtlas){lastAtlas=UseAtlas;SetVerticesDirty();SetMaterialDirty();}}
        private VertexHelper mesh;
        private Rect bounds;
        private float stroke;
        private Color drawColor;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();mesh=vh;drawColor=color;bounds=rectTransform.rect;
            if(UseAtlas)
            {
                var vertices=new UIVertex[4];
                for(var j=0;j<4;j++)
                {
                    var right=j>=2;var top=j==1||j==2;vertices[j]=UIVertex.simpleVert;vertices[j].color=Color.white;
                    vertices[j].position=new Vector2(right?bounds.xMax:bounds.xMin,top?bounds.yMax:bounds.yMin);
                    vertices[j].uv0=new Vector2((atlasRect.x+(right?atlasRect.width:0))/941f,1-(atlasRect.y+(top?0:atlasRect.height))/1672f);
                }
                vh.AddUIVertexQuad(vertices);return;
            }
            if(!string.IsNullOrEmpty(ReferenceKey))
            {
                if(referenceSymbols==null)referenceSymbols=JsonUtility.FromJson<ReferenceSymbolTable>(Resources.Load<TextAsset>("UIBlueprint/symbols-round7").text);
                var symbol=System.Array.Find(referenceSymbols.entries,s=>s.key==ReferenceKey);
                if(symbol!=null)
                {
                    var vertices=new UIVertex[4];var sx=bounds.width/symbol.width;var sy=bounds.height/symbol.height;
                    for(var i=0;i+3<symbol.runs.Length;i+=4)
                    {
                        var runs=symbol.runs;var x0=bounds.xMin+runs[i+1]*sx;var x1=bounds.xMin+runs[i+2]*sx;var top=bounds.yMax-runs[i]*sy;
                        var tint=color;tint.a*=runs[i+3]/255f;
                        for(var j=0;j<4;j++){vertices[j]=UIVertex.simpleVert;vertices[j].color=tint;}
                        vertices[0].position=new Vector2(x0,top-sy);vertices[1].position=new Vector2(x0,top);vertices[2].position=new Vector2(x1,top);vertices[3].position=new Vector2(x1,top-sy);vh.AddUIVertexQuad(vertices);
                    }
                    return;
                }
            }
            var side=Mathf.Min(bounds.width,bounds.height)*1.1f;var center=bounds.center;
            bounds=new Rect(center.x-side*.5f,center.y-side*.5f,side,side);stroke=side*.095f;
            switch(Kind)
            {
                case YarnIconKind.Spark:
                case YarnIconKind.SparkRight:
                    var mirror=Kind==YarnIconKind.SparkRight;
                    System.Func<float,float> sx=x=>mirror?1-x:x;
                    Drop(P(sx(.3f),.88f),P(sx(.74f),.52f),stroke*1.7f,stroke*.55f);
                    Drop(P(sx(.12f),.35f),P(sx(.67f),.18f),stroke*1.7f,stroke*.4f);
                    if(SparkCount>2)Drop(P(sx(.24f),.01f),P(sx(.64f),.15f),stroke*1.4f,stroke*.4f);break;
                case YarnIconKind.Book:
                    Curve(.5f,.12f,.35f,.23f,.17f,.23f,.08f,.20f);Path(false,.08f,.20f,.08f,.84f);
                    Curve(.08f,.84f,.21f,.92f,.36f,.87f,.5f,.78f);Curve(.5f,.78f,.64f,.87f,.79f,.92f,.92f,.84f);
                    Path(false,.92f,.84f,.92f,.20f);Curve(.92f,.20f,.79f,.24f,.64f,.23f,.5f,.12f);Path(false,.5f,.12f,.5f,.78f);break;
                case YarnIconKind.Calendar:
                    Path(true,.13f,.16f,.87f,.16f,.87f,.82f,.13f,.82f);Path(false,.13f,.61f,.87f,.61f);
                    Path(false,.3f,.92f,.3f,.73f);Path(false,.7f,.92f,.7f,.73f);break;
                case YarnIconKind.Album:
                    Path(true,.1f,.13f,.9f,.13f,.9f,.87f,.1f,.87f);Path(false,.18f,.22f,.4f,.5f,.54f,.37f,.68f,.62f,.86f,.29f);
                    Disc(.3f,.68f,.065f);break;
                case YarnIconKind.Gear:
                    for(var i=0;i<64;i++)
                    {
                        var a=i*Mathf.PI/32;var b=(i+1)*Mathf.PI/32;
                        var ra=(i%8>=2&&i%8<=5)?.46f:.38f;var rb=((i+1)%8>=2&&(i+1)%8<=5)?.46f:.38f;
                        var first=mesh.currentVertCount;Add(P(.5f+Mathf.Cos(a)*.19f,.5f+Mathf.Sin(a)*.19f));Add(P(.5f+Mathf.Cos(a)*ra,.5f+Mathf.Sin(a)*ra));Add(P(.5f+Mathf.Cos(b)*rb,.5f+Mathf.Sin(b)*rb));Add(P(.5f+Mathf.Cos(b)*.19f,.5f+Mathf.Sin(b)*.19f));mesh.AddTriangle(first,first+1,first+2);mesh.AddTriangle(first,first+2,first+3);
                    }break;
                case YarnIconKind.Back: Path(false,.63f,.83f,.3f,.5f,.63f,.17f);break;
                case YarnIconKind.Play:
                    Triangle(P(.16f,.1f),P(.9f,.51f),P(.16f,.92f));
                    Path(true,.16f,.1f,.9f,.51f,.16f,.92f);break;
                case YarnIconKind.Warning:
                    Path(true,.5f,.91f,.93f,.14f,.07f,.14f);
                    Path(false,.5f,.62f,.5f,.44f);
                    Disc(.5f,.29f,.055f);
                    break;
                case YarnIconKind.Lock:
                    Path(true,.17f,.18f,.83f,.18f,.83f,.57f,.17f,.57f);
                    Curve(.29f,.56f,.29f,1f,.71f,1f,.71f,.56f);
                    break;
                case YarnIconKind.Save:
                    Path(true,.15f,.12f,.85f,.12f,.85f,.75f,.72f,.88f,.15f,.88f);Path(false,.32f,.88f,.32f,.62f,.66f,.62f,.66f,.88f);
                    break;
                case YarnIconKind.Reset:
                    for(var half=0;half<2;half++)for(var i=0;i<14;i++){var a=(25+half*180+i*9)*Mathf.Deg2Rad;var b=(25+half*180+(i+1)*9)*Mathf.Deg2Rad;Line(P(.5f+Mathf.Cos(a)*.32f,.5f+Mathf.Sin(a)*.32f),P(.5f+Mathf.Cos(b)*.32f,.5f+Mathf.Sin(b)*.32f),stroke);}
                    Path(false,.76f,.89f,.78f,.64f,.55f,.69f);Path(false,.24f,.11f,.22f,.36f,.45f,.31f);break;
                case YarnIconKind.Fit:
                    Path(false,.15f,.62f,.15f,.85f,.38f,.85f);Path(false,.62f,.85f,.85f,.85f,.85f,.62f);
                    Path(false,.85f,.38f,.85f,.15f,.62f,.15f);Path(false,.38f,.15f,.15f,.15f,.15f,.38f);break;
                case YarnIconKind.Plus:Path(false,.5f,.18f,.5f,.82f);Path(false,.18f,.5f,.82f,.5f);break;
                case YarnIconKind.Minus:Path(false,.18f,.5f,.82f,.5f);break;
                case YarnIconKind.Check:Path(false,.16f,.5f,.39f,.27f,.85f,.78f);break;
                case YarnIconKind.Yarn:
                    Disc(.43f,.53f,.36f);var original=drawColor; drawColor=Color.Lerp(drawColor,Color.white,.32f);
                    for(var i=0;i<4;i++)Path(false,.16f+i*.1f,.3f,.34f+i*.1f,.77f);
                    drawColor=original;Path(false,.51f,.19f,.69f,.13f,.91f,.24f);break;
            }
            if(FitToRect&&vh.currentVertCount>0)
            {
                var min=new Vector2(float.MaxValue,float.MaxValue);var max=new Vector2(float.MinValue,float.MinValue);var vertex=UIVertex.simpleVert;
                for(var i=0;i<vh.currentVertCount;i++){vh.PopulateUIVertex(ref vertex,i);min=Vector2.Min(min,vertex.position);max=Vector2.Max(max,vertex.position);}
                var target=rectTransform.rect;
                for(var i=0;i<vh.currentVertCount;i++)
                {
                    vh.PopulateUIVertex(ref vertex,i);
                    vertex.position=new Vector2(target.xMin+(vertex.position.x-min.x)/Mathf.Max(.001f,max.x-min.x)*target.width,target.yMin+(vertex.position.y-min.y)/Mathf.Max(.001f,max.y-min.y)*target.height);
                    vh.SetUIVertex(vertex,i);
                }
            }
        }
        private Vector2 P(float x,float y)=>new Vector2(bounds.xMin+x*bounds.width,bounds.yMin+y*bounds.height);
        private void Path(bool close,params float[] points)
        {
            for(var i=0;i<points.Length-2;i+=2)Line(P(points[i],points[i+1]),P(points[i+2],points[i+3]),stroke);
            if(close)Line(P(points[points.Length-2],points[points.Length-1]),P(points[0],points[1]),stroke);
        }
        private void Line(Vector2 a,Vector2 b,float width)
        {
            var n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;
            var i=mesh.currentVertCount;Add(a-n);Add(a+n);Add(b+n);Add(b-n);mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            Dot(a,width*.5f);Dot(b,width*.5f);
        }
        private void Drop(Vector2 a,Vector2 b,float startWidth,float endWidth)
        {
            var n=new Vector2(-(b-a).y,(b-a).x).normalized;var i=mesh.currentVertCount;
            Add(a-n*startWidth*.5f);Add(a+n*startWidth*.5f);Add(b+n*endWidth*.5f);Add(b-n*endWidth*.5f);mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);Dot(a,startWidth*.5f);Dot(b,endWidth*.5f);
        }
        private void Curve(float ax,float ay,float bx,float by,float cx,float cy,float dx,float dy)
        {
            var previous=P(ax,ay);for(var i=1;i<=16;i++){var t=i/16f;var u=1-t;var next=P(u*u*u*ax+3*u*u*t*bx+3*u*t*t*cx+t*t*t*dx,u*u*u*ay+3*u*u*t*by+3*u*t*t*cy+t*t*t*dy);Line(previous,next,stroke);previous=next;}
        }
        private void Circle(float x,float y,float r,float width)
        {
            for(var i=0;i<28;i++){var a=i*Mathf.PI*2/28;var b=(i+1)*Mathf.PI*2/28;Line(P(x+Mathf.Cos(a)*r,y+Mathf.Sin(a)*r),P(x+Mathf.Cos(b)*r,y+Mathf.Sin(b)*r),width);}
        }
        private void Disc(float x,float y,float radius)=>Dot(P(x,y),radius*Mathf.Min(bounds.width,bounds.height));
        private void Dot(Vector2 center,float radius)
        {
            var first=mesh.currentVertCount;Add(center);
            for(var i=0;i<12;i++)Add(center+new Vector2(Mathf.Cos(i*Mathf.PI/6),Mathf.Sin(i*Mathf.PI/6))*radius);
            for(var i=0;i<12;i++)mesh.AddTriangle(first,first+1+i,first+1+(i+1)%12);
        }
        private void Triangle(Vector2 a,Vector2 b,Vector2 c){var i=mesh.currentVertCount;Add(a);Add(b);Add(c);mesh.AddTriangle(i,i+1,i+2);}
        private void Add(Vector2 p){var v=UIVertex.simpleVert;v.position=p;v.color=drawColor;mesh.AddVert(v);}
    }
}
