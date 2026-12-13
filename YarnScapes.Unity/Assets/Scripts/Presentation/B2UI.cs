using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Positions are in the same logical pixels as the safe-area-aware WarmUI frame.
    internal static class B2UI
    {
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        internal static Color C(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex,out var result)) return result;
            throw new ArgumentException("Invalid UI color " + hex);
        }

        internal static Sprite SpriteFor(string key)
        {
            if (!Sprites.TryGetValue(key,out var sprite) || !sprite)
            {
                sprite = Resources.Load<Sprite>("B2/" + key);
                if (!sprite) throw new InvalidOperationException("Missing B2 sprite " + key);
                Sprites[key] = sprite;
            }
            return sprite;
        }

        internal static Image Skin(Transform parent, string name, string key, float x, float y, float w, float h)
        {
            var sprite = SpriteFor(key);
            // Nine-sliced cards and buttons include 5 logical pixels of shadow.
            bool sliced = sprite.border != Vector4.zero;
            float bleed = sliced ? 5 : 0;
            var rect = WarmUI.Box(parent,name,x-bleed,y-bleed,w+2*bleed,h+2*bleed);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            if (sliced) image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            return image;
        }

        internal static RectTransform Panel(Transform parent,string name,float x,float y,float w,float h,
            string color,float radius,string border=null,float borderWidth=1)
        {
            var panel = WarmUI.Box(parent,name,x,y,w,h);
            if (string.IsNullOrEmpty(border) || borderWidth<=0)
                WarmUI.Surface(panel,C(color),radius);
            else
            {
                WarmUI.Surface(panel,C(border),radius);
                var fill = WarmUI.Box(panel,"Fill",borderWidth,borderWidth,w-2*borderWidth,h-2*borderWidth);
                WarmUI.Surface(fill,C(color),Mathf.Max(0,radius-borderWidth));
            }
            return panel;
        }

        internal static string ColorCount(int count) => count == 1 ? "1 color" : count+" colors";

        internal static float Measure(string text,float size,int weight=400,float tracking=0) =>
            B2Label.Measure(text,size,weight,tracking);

        internal static Text Text(RectTransform parent,string name,string text,float x,float y,float w,float h,
            float size,int weight=400,string color="#24372D",TextAnchor align=TextAnchor.MiddleLeft,float tracking=0)
        {
            // Double the logical size to preserve half-point sizes in UGUI's integer font API.
            const float d = 2;
            // Move Rubik's baseline onto a half point where FreeType rounds down
            // the descender. The line box and hit area stay at the design height.
            if (size==21 || size==19 || size==16 || size==15.5f || size==13) y -= .5f;
            var rect = WarmUI.Box(parent,name,x,y,w*d,h*d);
            rect.localScale = Vector3.one/d;
            var label = rect.gameObject.AddComponent<B2Label>();
            label.Size = size*d;
            label.Tracking = tracking*d;
            label.Weight = weight;
            label.font = WarmLibraryFonts.PageRubik(weight);
            label.fontSize = Mathf.Max(1,Mathf.RoundToInt(size*d));
            label.alignment = align;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.color = C(color);
            label.text = text;
            return label;
        }

        internal static void Header(RectTransform parent,float width,Action settings)
        {
            var bar = WarmUI.Box(parent,"BrandHeader",0,0,width,69);
            Skin(bar,"BrandMark","mark",18,24.5f,34,34);
            Text(bar,"BrandName","YarnScapes",59,24.5f,width-125,34,21,700,"#244C38",TextAnchor.MiddleLeft,-1f);
            var button = WarmUI.Box(bar,"OpenSettings",width-55,19.5f,44,44);
            WarmUI.Hit(button,settings,Skin(button,"SettingsGear","gear",9,9,26,26));
        }
    }
}
