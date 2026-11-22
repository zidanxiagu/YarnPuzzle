using System;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Presentation
{
    // Production controls consume the same measured positions as the design workbench.
    internal static class ReferenceUI
    {
        private static UIBlueprintSpec spec;
        public static UIBlueprintSpec Spec => spec??(spec=UIBlueprintSpec.Load());
        public static UINodeSpec Node(string page,string id) => Array.Find(Spec.Page(page).nodes,n=>n.id==id);
        public static void Place(RectTransform rect,string page,string id,float dy=0,float dh=0,bool atPageRoot=false)
        {
            var node=Node(page,id);var bounds=node.Bounds;
            if(!atPageRoot&&!string.IsNullOrEmpty(node.parent))bounds.position-=Node(page,node.parent).Bounds.position;
            UIArtV2.Place(rect,bounds.x,bounds.y+dy,bounds.width,bounds.height+dh);
            Mark(rect.gameObject,page,id);
            if(node.asset=="panel"||node.asset=="nav-panel")
            {
                var image=rect.GetComponent<Image>();
                if(image!=null&&rect.GetComponent<Button>()==null)Round7Surface.Panel(image,page,id);
            }
            if(node.kind=="progress")
            {
                var fill=rect.Find("Fill")?.GetComponent<Image>();
                if(fill!=null){FrameworkUI.SetProgress(fill,fill.rectTransform.anchorMax.x);Round7Surface.Progress(rect.GetComponent<Image>(),page,id,fill);}
            }
        }
        public static void Mark(GameObject go,string page,string id)
        {
            var tag=go.GetComponent<ReferenceElement>()??go.AddComponent<ReferenceElement>();tag.Page=page;tag.Id=id;
        }
        public static void Typography(Text text,string page,string id,Rect? globalRect=null,float maxWidth=0)
        {
            var node=Node(page,id);var bounds=globalRect??node.Bounds;
            text.fontSize=node.fontSize;text.resizeTextForBestFit=false;
            if(text is ReferenceLabel label)label.Calibrate(page,id,bounds,maxWidth);
        }
        public static Text Text(Transform parent,string page,string id,string value=null,float dy=0,bool atPageRoot=false)
        {
            var node=Node(page,id);var text=FrameworkUI.Label(parent,value??node.text,node.fontSize,0,0,1,1,YarnTheme.Ink,TextAnchor.MiddleCenter,true);
            text.name=id;Place(text.rectTransform,page,id,dy,atPageRoot:atPageRoot);Typography(text,page,id);return text;
        }
        public static Image Panel(Transform parent,string page,string id,float dy=0,float dh=0)
        {
            var panel=FrameworkUI.Card(parent,id,0,0,1,1);Place(panel.rectTransform,page,id,dy,dh);return panel;
        }
        public static Button Button(Transform parent,string page,string id,string name,Action action,string caption=null,bool? selected=null,float dy=0,bool atPageRoot=false)
        {
            var node=Node(page,id);
            var button=FrameworkUI.Button(parent,name,caption??node.text,0,0,1,1,action,node.style=="coral",selected??node.style=="cyan");
            Place(button.GetComponent<RectTransform>(),page,id,dy,atPageRoot:atPageRoot);
            if(node.style!="coral"&&!(selected??node.style=="cyan")&&node.rect[2]>node.rect[3]*1.7f)
                button.GetComponentInChildren<ToySurface>().Skin=UIArtV2.UtilityPill;
            var text=button.GetComponentInChildren<Text>();
            if(text!=null)
            {
                text.fontSize=node.fontSize;
                if(node.labelRect!=null&&node.labelRect.Length==4)
                    UIArtV2.Place(text.rectTransform,node.labelRect[0]-node.rect[0],node.labelRect[1]-node.rect[1],node.labelRect[2],node.labelRect[3]);
                else UIArtV2.Place(text.rectTransform,0,0,node.rect[2],node.rect[3]);
                var labelBounds=node.labelRect!=null&&node.labelRect.Length==4?new Rect(node.labelRect[0],node.labelRect[1],node.labelRect[2],node.labelRect[3]):node.Bounds;
                Typography(text,page,id,labelBounds);
            }
            Round7Surface.Button(button,page,id,selected??node.style=="cyan");
            return button;
        }
        public static void SingleLine(Text text)
        {
            // The contract measures visible glyphs, not the font's ascender/descender line box.
            // Allow that line box to exceed the rect; reduce only for actual horizontal overflow.
            text.horizontalOverflow=HorizontalWrapMode.Overflow;text.verticalOverflow=VerticalWrapMode.Overflow;
            var width=text.rectTransform.rect.width;var preferred=text.preferredWidth;
            if(width>0&&preferred>width)text.fontSize=Mathf.Max(18,Mathf.FloorToInt(text.fontSize*width/preferred));
        }
        public static YarnIcon Icon(Transform parent,string page,string id,YarnIconKind kind,Color? color=null)
        {
            var icon=FrameworkUI.Icon(parent,kind,0,0,1,1,color);icon.FitToRect=true;icon.ReferenceKey=page+"/"+id;Place(icon.rectTransform,page,id);return icon;
        }
        public static void Brand(Transform parent,string page)
        {
            var image=FrameworkUI.Panel(parent,"YarnScapesBrand",Color.white);image.sprite=UIArtV2.Logo;image.preserveAspect=false;image.raycastTarget=false;
            Place(image.rectTransform,page,"brand");
            Round7Surface.Brand(image,page);
        }
        public static void Sparks(Transform parent,string page,Predicate<UINodeSpec> include=null,float dy=0)
        {
            foreach(var node in Spec.Page(page).nodes)
            {
                if(node.asset!="accent-sparks"||(include!=null&&!include(node)))continue;
                var icon=FrameworkUI.Icon(parent,node.text=="right"?YarnIconKind.SparkRight:YarnIconKind.Spark,0,0,1,1,YarnTheme.Honey);
                icon.FitToRect=true;
                icon.ReferenceKey=page+"/"+node.id;icon.color=YarnTheme.Hex(0xFFA000);
                icon.SparkCount=node.rect[3]>=65?3:2;
                Place(icon.rectTransform,page,node.id,dy);
            }
        }
    }
}
