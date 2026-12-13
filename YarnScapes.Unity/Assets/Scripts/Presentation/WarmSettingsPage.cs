using System;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    internal static class WarmSettingsPage
    {
        internal sealed class Option
        {
            public readonly string Id, Caption;
            public readonly Func<bool> Read;
            public readonly Action Toggle;
            public Option(string id,string caption,Func<bool> read,Action toggle)
            {
                Id=id; Caption=caption; Read=read; Toggle=toggle;
            }
        }

        internal static void Build(RectTransform content,Vector2 logical,Action back,string backName,
            Option[] options,string message=null,string backCaption="Library",Func<string> latestError=null,
            Action findStitch=null,Action fitBoard=null)
        {
            var body = WarmUI.Scroll(content,"SettingsScroll",out _);
            float pad = WarmUI.Padding(logical.x);
            float width = content.rect.width - 2*pad;
            float y = WarmUI.Mast(body,logical.x,logical.y,null,back,backName,backCaption)+4;
            y += WarmUI.Title(body,"Settings",logical.x,pad,y,width) + (logical.y<=710 ? 5 : 12);
            if (findStitch != null && fitBoard != null)
            {
                float half = (width-10)*.5f;
                void BoardAction(string name,string caption,string icon,float x,Action action)
                {
                    var button=B2UI.Panel(body,name,x,y,half,44,"#FFFFFF",14,"#DCE2D7");
                    float start=(half-26-B2UI.Measure(caption,14,500))*.5f;
                    B2UI.Skin(button,"Icon",icon,start,12,20,20);
                    var text=B2UI.Text(button,"Caption",caption,start+26,0,half-start-26,44,14,500,"#236E4B");
                    WarmUI.Hit(button,()=>{ back(); action(); },text);
                }
                BoardAction("FindStitch","Find a stitch","target",pad,findStitch);
                BoardAction("FitBoard","Fit to screen","fit",pad+half+10,fitBoard);
                y+=54;
            }
            Text error = null;
            foreach (var option in options)
            {
                var row = WarmUI.Box(body,option.Id,pad,y,width,70);
                WarmUI.Label(row,"SettingName",option.Caption,0,0,width-49,69,16,new Color32(52,68,60,255));
                var box = WarmUI.Box(row,"Switch",width-25,23,22,22);
                var outline = WarmUI.Surface(box,WarmUI.Green,4);
                var middle = WarmUI.Surface(WarmUI.Box(box,"Face",1.5f,1.5f,19,19),Color.white,3);
                var tick = WarmUI.Box(box,"Checked",0,0,22,22);
                WarmUI.Stroke(tick,new Vector2(5,11),new Vector2(9,15),Color.white,2);
                WarmUI.Stroke(tick,new Vector2(9,15),new Vector2(17,6),Color.white,2);
                WarmUI.Surface(WarmUI.Box(row,"Divider",0,69,width,1),WarmUI.Line);
                void Refresh()
                {
                    bool on = option.Read();
                    tick.gameObject.SetActive(on);
                    middle.color = on ? (Color)WarmUI.Green : Color.white;
                    outline.color = on ? WarmUI.Green : WarmUI.Muted;
                }
                WarmUI.Hit(row,() => {
                    option.Toggle();
                    Refresh();
                    if (error && latestError!=null) error.text = latestError() ?? "";
                },outline);
                Refresh();
                y+=70;
            }
            error = WarmUI.Label(body,"SettingsMessage",message ?? "",pad,y+10,width,44,14,WarmUI.Muted);
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(content.rect.height,y+62));
        }
    }
}
