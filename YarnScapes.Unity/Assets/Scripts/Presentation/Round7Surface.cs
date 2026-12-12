using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Reference pixels supply the rims/highlights of individual controls. The
    // shader removes their captions; labels, input, state and artwork stay live.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Round7Surface : MaskableGraphic
    {
        private Material owned;
        private ToySurface feedback;
        private RectTransform progressFill;
        private Vector4 source;
        private float radius, mode;
        private Vector2 previous;
        public override Texture mainTexture => owned != null ? owned.mainTexture : base.mainTexture;
        public static Round7Surface Add(Transform parent,string page,Rect rect,float corner,int kind,ToySurface state=null)
        {
            var go=new GameObject("ReferenceSurface",typeof(RectTransform),typeof(CanvasRenderer),typeof(Round7Surface));
            go.transform.SetParent(parent,false);go.transform.SetAsFirstSibling();
            var view=go.GetComponent<Round7Surface>();
            FrameworkUI.Place(view.rectTransform,0,0,1,1);
            view.raycastTarget=false;view.feedback=state;view.radius=corner;view.mode=kind;
            view.source=new Vector4(rect.x,rect.y,rect.width,rect.height);
            view.owned=new Material(Resources.Load<Shader>("UIArtV2/Round7Surface"));
            view.owned.mainTexture=Resources.Load<Texture2D>("UIArtV2/Round7/"+page);
            view.owned.SetVector("_Source",view.source);view.owned.SetFloat("_Radius",corner);view.owned.SetFloat("_Mode",kind);
            view.material=view.owned;view.Sync();return view;
        }
        public static void Panel(Image image,string page,string id)
        {
            if(image.transform.Find("ReferenceSurface")!=null)return;
            var node=ReferenceUI.Node(page,id);
            var corner=id=="album-panel"?48:id=="resume-panel"?43:id=="board-mat"?37:id=="nav"?43:32;
            image.color=Color.clear;
            var shadow=image.GetComponent<PanelSoftShadow>();if(shadow!=null)shadow.enabled=false;
            var view=Add(image.transform,page,node.Bounds,corner,0);view.EraseChildren(page,id,true);
            view.owned.SetFloat("_PaperRows",id=="resume-panel"||id=="album-panel"?1:0);
            view.owned.SetFloat("_NavPaper",id=="nav"?1:0);
        }
        public static void Button(Button button,string page,string id,bool selected)
        {
            var node=ReferenceUI.Node(page,id);if(node.style=="bare"&&!selected)return;
            var old=button.GetComponentInChildren<ToySurface>();if(old==null)return;
            old.enabled=false;
            if(id=="zoom-in"||id=="zoom-out")foreach(var icon in button.GetComponentsInChildren<YarnIcon>())icon.enabled=false;
            Rect sourceRect;string sourcePage;float corner;int kind;
            if(node.style=="coral") {sourcePage=page;sourceRect=node.Bounds;corner=node.rect[3]*.48f;kind=1;}
            else if(selected==(node.style=="cyan")){sourcePage=page;sourceRect=node.Bounds;corner=node.rect[3]*.48f;kind=2;}
            else if(selected){sourcePage="home";sourceRect=new Rect(49,224,201,66);corner=33;kind=2;}
            else if(node.rect[2]>node.rect[3]*1.7f)
            {sourcePage="home";sourceRect=new Rect(269,224,205,66);corner=33;kind=2;}
            else {sourcePage="gameplay";sourceRect=new Rect(33,34,100,92);corner=29;kind=2;}
            if(page=="gameplay"&&kind==2&&!selected){sourcePage=page;sourceRect=node.Bounds;corner=29;}
            // Tall navigation selections use a less pill-like corner.
            if(id.StartsWith("nav-")&&selected&&node.style!="cyan"){sourcePage="home";sourceRect=new Rect(32,1532,286,112);corner=45;}
            if(page=="collection"&&id=="resume")sourceRect=new Rect(124,1348,692,135);
            var view=Add(button.transform,sourcePage,sourceRect,corner,kind,old);
            view.owned.SetFloat("_NavButton",id.StartsWith("nav-")?1:0);
            if(page=="collection"&&id=="resume")view.rectTransform.offsetMin=new Vector2(-4,0);
            var templateId=sourcePage==page&&sourceRect==node.Bounds?id:sourceRect.width==286?"nav-home":sourceRect.width==201?"category-all":sourceRect.width==205?"category-animals":id;
            view.EraseChildren(sourcePage,templateId,false);
        }
        public static void Brand(Image image,string page)
        {
            image.enabled=false;Add(image.transform,page,ReferenceUI.Node(page,"brand").Bounds,0,3);
        }
        public static void Backdrop(Image image,string page="home")
        {
            image.color=Color.clear;var view=Add(image.transform,page,new Rect(0,0,941,1672),0,6);view.EraseChildren(page,"background",true);
        }
        public static WoundSpoolGraphic Spool(RectTransform parent,Color dye)
        {
            return WoundSpoolGraphic.Create(parent,dye);
        }
        public static void Progress(Image track,string page,string id,Image fill)
        {
            if(track.transform.Find("ReferenceSurface")!=null)return;
            track.color=Color.clear;fill.color=Color.clear;
            var view=Add(track.transform,page,ReferenceUI.Node(page,id).Bounds,0,7);
            view.progressFill=fill.rectTransform;
            view.owned.SetFloat("_ReferenceFill",page=="home"?228f:512f);
        }
        private void EraseChildren(string page,string id,bool panel)
        {
            var own=ReferenceUI.Node(page,id);if(own==null)return;
            var bounds=own.Bounds;
            var regions=new System.Collections.Generic.List<Rect>();
            foreach(var node in ReferenceUI.Spec.Page(page).nodes)
            {
                if(node.id==id||node.id=="background")continue;
                var b=node.Bounds;
                if(!bounds.Contains(b.center)||b.width>bounds.width||b.height>bounds.height)continue;
                if(!panel&&node.parent!=id)continue;
                if(!panel)
                {
                    var type=ReferenceLabel.Style(page,node.id);
                    if(type!=null)b=new Rect(type.inkRect[0],type.inkRect[1],type.inkRect[2],type.inkRect[3]);
                }
                regions.Add(new Rect(b.x-3,b.y-3,b.width+6,b.height+6));
            }
            if(id=="palette")regions.Add(new Rect(bounds.x+820,bounds.y+25,78,195));
            var caption=ReferenceLabel.Style(page,id);
            if(caption!=null){var b=caption.inkRect;regions.Add(new Rect(b[0]-4,b[1]-4,b[2]+8,b[3]+8));}
            var masks=regions.Where((r,i)=>!regions.Where((other,j)=>j!=i).Any(other=>other.Contains(r.min)&&other.Contains(r.max)&&other!=r)).Distinct().Take(64).Select(r=>new Vector4(r.x-source.x,r.y-source.y,r.xMax-source.x,r.yMax-source.y)).ToArray();
            var data=new Vector4[64];masks.CopyTo(data,0);owned.SetVectorArray("_Erase",data);owned.SetInt("_EraseCount",masks.Length);
        }
        private void LateUpdate(){Sync();}
        private void Sync()
        {
            if(owned==null)return;
            var size=rectTransform.rect.size;
            if(size!=previous){previous=size;owned.SetVector("_Size",new Vector4(size.x,size.y,0,0));SetVerticesDirty();}
            var state=feedback==null?Vector4.zero:new Vector4(feedback.Pressed?1:0,feedback.Disabled?1:0,feedback.Hovered?1:0,0);
            owned.SetVector("_State",state);
            if(progressFill!=null)owned.SetFloat("_Amount",progressFill.anchorMax.x);
            var rendered=materialForRendering;if(rendered!=owned){rendered.SetVector("_Size",new Vector4(size.x,size.y,0,0));rendered.SetVector("_State",state);if(progressFill!=null)rendered.SetFloat("_Amount",progressFill.anchorMax.x);}
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;const float pad=12;
            var p=mode>=3?0:pad;
            for(var i=0;i<4;i++)
            {
                var right=i==1||i==2;var top=i>=2;var v=UIVertex.simpleVert;
                v.position=new Vector2(right?r.xMax+p:r.xMin-p,top?r.yMax+p:r.yMin-p);
                v.uv0=new Vector2(right?1+p/Mathf.Max(1,r.width):-p/Mathf.Max(1,r.width),top?1+p/Mathf.Max(1,r.height):-p/Mathf.Max(1,r.height));
                v.color=Color.white;vh.AddVert(v);
            }
            vh.AddTriangle(0,1,2);vh.AddTriangle(0,2,3);
        }
        protected override void OnDestroy(){base.OnDestroy();if(owned!=null)Destroy(owned);}
    }
}
