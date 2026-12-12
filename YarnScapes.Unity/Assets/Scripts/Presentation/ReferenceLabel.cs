using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    [Serializable] public sealed class ReferenceTypeEntry
    {
        public string page,id,text,align,foreground,captionGlyph;
        public int weight;
        public float[] inkRect,rasterInset;
        public int[] glyphRuns;
    }
    [Serializable] internal sealed class ReferenceTypeTable
    {
        public ReferenceTypeEntry[] entries;
    }
    // AI reference font sizes are not point sizes. Calibrate actual glyph geometry and
    // baseline against a measured reference caption; dynamic values keep that same style.
    public sealed class ReferenceLabel : Text
    {
        private static ReferenceTypeTable table;
        public static int ProbeWeight;
        private int lastProbeWeight;
        private bool fixedCaption;
        private bool lastSourceCaption;
        private ToySurface feedback;
        private Texture2D referenceAtlas,coverage;
        private Material inkMaterial;
        private ReferenceTypeEntry entry;
        private Rect canonical,ink;
        private Vector2 glyphScale=Vector2.one;
        private float maxWidth;
        private string calibrationPage,calibrationId;
        private Rect calibrationRect;
        private float calibrationWidth,lastPixelsPerUnit;
        public Rect VisibleGlyphBounds { get; private set; }
        public string DisplayText { get; private set; }
        private bool SourceCaption => fixedCaption&&entry!=null&&referenceAtlas!=null&&
            ((entry.foreground=="ivory")== (color.r>.65f))&&
            (feedback==null||(!feedback.Pressed&&!feedback.Disabled));
        public override Texture mainTexture => SourceCaption?referenceAtlas:fixedCaption?Texture2D.whiteTexture:base.mainTexture;
        public override Material defaultMaterial => SourceCaption&&inkMaterial!=null?inkMaterial:fixedCaption?defaultGraphicMaterial:base.defaultMaterial;
        public static ReferenceTypeEntry Style(string page,string id)
        {
            if(table==null)table=JsonUtility.FromJson<ReferenceTypeTable>(Resources.Load<TextAsset>("UIBlueprint/typography-v2").text);
            return table.entries.FirstOrDefault(e=>e.page==page&&e.id==id);
        }
        public void Calibrate(string page,string id,Rect globalRect,float availableWidth=0)
        {
            calibrationPage=page;calibrationId=id;calibrationRect=globalRect;calibrationWidth=availableWidth;lastPixelsPerUnit=pixelsPerUnit;
            entry=Style(page,id);if(entry==null)return;
            referenceAtlas=Resources.Load<Texture2D>("UIArtV2/Round7/"+page);
            var button=GetComponentInParent<Button>();feedback=button==null?null:button.GetComponentInChildren<ToySurface>(true);
            lastProbeWeight=ProbeWeight;
            fixedCaption=ProbeWeight==0&&text==entry.text&&entry.glyphRuns!=null;
            font=YarnTheme.Weight(ProbeWeight>0?ProbeWeight:entry.weight>0?entry.weight:600);
            fontSize=ReferenceUI.Node(page,id).fontSize;
            resizeTextForBestFit=false;horizontalOverflow=HorizontalWrapMode.Overflow;verticalOverflow=VerticalWrapMode.Overflow;
            var r=rectTransform.rect;var b=entry.inkRect;
            var inset=fixedCaption?new float[4]:entry.rasterInset??new float[4];
            ink=new Rect(r.xMin+b[0]-globalRect.x-inset[0],r.yMax-(b[1]-globalRect.y)-b[3]-inset[3],b[2]+inset[0]+inset[2],b[3]+inset[1]+inset[3]);
            maxWidth=availableWidth>0?availableWidth:r.width;
            if(inkMaterial!=null)Destroy(inkMaterial);if(coverage!=null)Destroy(coverage);
            if(fixedCaption)inkMaterial=ReferenceInk.Create(globalRect,new Rect(b[0],b[1],b[2],b[3]),entry.glyphRuns,out coverage);
            SetMaterialDirty();
            if(fixedCaption){SetVerticesDirty();return;}
            using(var generator=new TextGenerator())
            {
                generator.Populate(entry.text,GetGenerationSettings(r.size));
                var verts=generator.verts;
                var min=new Vector2(float.MaxValue,float.MaxValue);var max=new Vector2(float.MinValue,float.MinValue);
                for(var i=0;i+3<verts.Count;i+=4)
                {
                    if(Mathf.Abs(verts[i].position.x-verts[i+2].position.x)<.01f||Mathf.Abs(verts[i].position.y-verts[i+2].position.y)<.01f)continue;
                    for(var j=0;j<4;j++){var p=(Vector2)verts[i+j].position/pixelsPerUnit;min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
                }
                if(min.x==float.MaxValue)return;
                canonical=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            }
            glyphScale=new Vector2(ink.width/canonical.width,ink.height/canonical.height);SetVerticesDirty();
        }
        private void LateUpdate()
        {
            EnsureCurrentMetrics();
            if(lastSourceCaption!=SourceCaption){lastSourceCaption=SourceCaption;SetMaterialDirty();SetVerticesDirty();}
            var shadow=GetComponent<Shadow>();if(shadow!=null&&shadow.enabled==SourceCaption)shadow.enabled=!SourceCaption;
        }
        public void EnsureCurrentMetrics()
        {
            if(entry!=null&&(!Mathf.Approximately(lastPixelsPerUnit,pixelsPerUnit)||lastProbeWeight!=ProbeWeight||fixedCaption!=(ProbeWeight==0&&text==entry.text&&entry.glyphRuns!=null)))Calibrate(calibrationPage,calibrationId,calibrationRect,calibrationWidth);
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            DisplayText=text;
            if(fixedCaption&&entry!=null&&text==entry.text)
            {
                if(SourceCaption)
                {
                    vh.Clear();var r=rectTransform.rect;var atlasVertices=new UIVertex[4];
                    for(var j=0;j<4;j++)
                    {
                        var right=j>=2;var top=j==1||j==2;atlasVertices[j]=UIVertex.simpleVert;atlasVertices[j].color=Color.white;
                        atlasVertices[j].position=new Vector2(right?r.xMax:r.xMin,top?r.yMax:r.yMin);
                        atlasVertices[j].uv0=new Vector2((calibrationRect.x+(right?calibrationRect.width:0))/941f,1-(calibrationRect.y+(top?0:calibrationRect.height))/1672f);
                    }
                    vh.AddUIVertexQuad(atlasVertices);VisibleGlyphBounds=ink;return;
                }
                vh.Clear();var runs=entry.glyphRuns;var vertices=new UIVertex[4];
                for(var i=0;i+3<runs.Length;i+=4)
                {
                    var x0=ink.xMin+runs[i+1];var x1=ink.xMin+runs[i+2];var top=ink.yMax-runs[i];
                    var tint=color;tint.a*=runs[i+3]/255f;
                    for(var j=0;j<4;j++){vertices[j]=UIVertex.simpleVert;vertices[j].color=tint;}
                    vertices[0].position=new Vector2(x0,top-1);vertices[1].position=new Vector2(x0,top);vertices[2].position=new Vector2(x1,top);vertices[3].position=new Vector2(x1,top-1);vh.AddUIVertexQuad(vertices);
                }
                VisibleGlyphBounds=ink;return;
            }
            base.OnPopulateMesh(vh);
            if(entry==null)
            {
                VisibleGlyphBounds=vh.currentVertCount==0?Rect.zero:MeshBounds(vh);
                return;
            }
            if(vh.currentVertCount==0||canonical.width<=0)return;
            var raw=MeshBounds(vh);
            if(raw.width*glyphScale.x>maxWidth+.01f)
            {
                var original=m_Text;var display=original;
                var settings=GetGenerationSettings(Vector2.zero);
                while(display.Length>1&&cachedTextGeneratorForLayout.GetPreferredWidth(display+"…",settings)/pixelsPerUnit*glyphScale.x>maxWidth)
                    display=display.Substring(0,display.Length-1);
                m_Text=display.TrimEnd()+"…";DisplayText=m_Text;base.OnPopulateMesh(vh);m_Text=original;raw=MeshBounds(vh);
            }
            var left=entry.align=="left"?ink.xMin:ink.center.x-raw.width*glyphScale.x*.5f;
            var v=UIVertex.simpleVert;
            for(var i=0;i<vh.currentVertCount;i++)
            {
                vh.PopulateUIVertex(ref v,i);
                v.position=new Vector3(left+(v.position.x-raw.xMin)*glyphScale.x,ink.yMin+(v.position.y-canonical.yMin)*glyphScale.y,v.position.z);
                vh.SetUIVertex(v,i);
            }
            VisibleGlyphBounds=MeshBounds(vh);
        }
        protected override void OnDestroy(){base.OnDestroy();if(inkMaterial!=null)Destroy(inkMaterial);if(coverage!=null)Destroy(coverage);}
        private static Rect MeshBounds(VertexHelper vh)
        {
            var min=new Vector2(float.MaxValue,float.MaxValue);var max=new Vector2(float.MinValue,float.MinValue);var v=UIVertex.simpleVert;
            for(var i=0;i+3<vh.currentVertCount;i+=4)
            {
                vh.PopulateUIVertex(ref v,i);var a=v.position;vh.PopulateUIVertex(ref v,i+2);
                if(Mathf.Abs(a.x-v.position.x)<.01f||Mathf.Abs(a.y-v.position.y)<.01f)continue;
                for(var j=0;j<4;j++){vh.PopulateUIVertex(ref v,i+j);min=Vector2.Min(min,v.position);max=Vector2.Max(max,v.position);}
            }
            return min.x==float.MaxValue?Rect.zero:Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
    }
}
