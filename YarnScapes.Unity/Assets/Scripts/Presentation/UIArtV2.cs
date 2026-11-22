using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    public static class UIArtV2
    {
        private static readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();
        private static Sprite paper,backdrop,cyan,progressTrack,progressFill,utilityPill;
        private static Material coralMaterial;
        private static Texture2D numberedCell;
        public static Texture2D NumberedCell
        {
            get
            {
                if(numberedCell!=null)return numberedCell;
                const int size=64;numberedCell=new Texture2D(size,size,TextureFormat.RGBA32,false);
                var pixels=new Color[size*size];
                for(var y=0;y<size;y++)for(var x=0;x<size;x++)
                {
                    var edge=Mathf.Min(Mathf.Min(x,size-1-x),Mathf.Min(y,size-1-y));
                    pixels[y*size+x]=edge<2?YarnTheme.Hex(0xD8D3C2):YarnTheme.Hex(0xFBF8EE);
                }
                numberedCell.SetPixels(pixels);numberedCell.Apply(false,true);numberedCell.filterMode=FilterMode.Bilinear;return numberedCell;
            }
        }
        public static Material CoralMaterial => coralMaterial!=null?coralMaterial:coralMaterial=new Material(Resources.Load<Shader>("UIArtV2/Round7Coral"));
        public const float DesignHeight=1672;
        public static Sprite Logo => Load("logo-v1",new Rect(56,83,2040,538));
        // Measure the opaque button body, excluding the generated PNG's diffuse shadow.
        // Otherwise a correct 122 px control renders an approximately 110 px button.
        public static Sprite Coral => Load("coral-button-v1",new Rect(93,187,1984,348),new Vector4(300,28,300,64));
        public static Sprite Honey => Load("honey-button-v1",new Rect(216,155,1732,416),new Vector4(300,46,300,68));
        public static Sprite Cyan => cyan!=null?cyan:cyan=Pill(false,false);
        public static Sprite ProgressTrack => progressTrack!=null?progressTrack:progressTrack=Pill(true,false);
        public static Sprite ProgressFill => progressFill!=null?progressFill:progressFill=Pill(false,true);
        public static Sprite UtilityPill => utilityPill!=null?utilityPill:utilityPill=Pill(false,false,true);
        private static Sprite Pill(bool track,bool progress,bool utility=false)
        {
            const int w=256,h=96;var texture=new Texture2D(w,h,TextureFormat.RGBA32,false);var pixels=new Color[w*h];
            for(var y=0;y<h;y++)for(var x=0;x<w;x++)
            {
                var d=RoundedDistance(new Vector2(x+.5f-w*.5f,y+.5f-h*.5f),new Vector2(w*.5f-1,h*.5f-1),46);
                var t=y/(float)h;var body=track?Color.Lerp(YarnTheme.Hex(0xC3E2F8),YarnTheme.Hex(0xB8DCF4),t):progress?Color.Lerp(YarnTheme.Hex(0x00AFC8),YarnTheme.Hex(0x03C1D4),t):Color.Lerp(YarnTheme.Hex(0x00A9D5),YarnTheme.Hex(0x00B7E3),t);
                var rim=track?Color.white:Color.Lerp(YarnTheme.SelectedBase,YarnTheme.Hex(0x89EBF5),t*t);
                if(utility){body=Color.Lerp(YarnTheme.Hex(0xECF7FF),YarnTheme.Hex(0xF7FCFF),t);rim=Color.Lerp(YarnTheme.Hex(0x59B3E5),Color.white,t);}
                var color=Color.Lerp(rim,body,Mathf.Clamp01((-d-1)/(track?4:2)));
                if(!track&&y<5)color=utility?YarnTheme.Hex(0x59B3E5):YarnTheme.SelectedBase;
                color.a=Mathf.Clamp01(.5f-d);pixels[y*w+x]=color;
            }
            texture.SetPixels(pixels);texture.Apply(false,true);texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
            return Sprite.Create(texture,new Rect(0,0,w,h),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(48,10,48,10));
        }
        private static Sprite Load(string name,Rect topRect,Vector4 border=default)
        {
            if(sprites.TryGetValue(name,out var sprite))return sprite;
            var texture=Resources.Load<Texture2D>("UIArtV2/"+name);if(texture==null)return null;
            var rect=new Rect(topRect.x,texture.height-topRect.y-topRect.height,topRect.width,topRect.height);
            sprite=Sprite.Create(texture,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,border);
            sprites[name]=sprite;return sprite;
        }
        public static Sprite Paper
        {
            get
            {
                if(paper!=null)return paper;
                const int size=256;var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);var pixels=new Color[size*size];
                for(var y=0;y<size;y++)for(var x=0;x<size;x++)
                {
                    var p=new Vector2(x+.5f,y+.5f);
                    var d=RoundedDistance(p-new Vector2(128,132),new Vector2(118,116),38);
                    var color=Color.clear;
                    if(d<1)
                    {
                        var body=Color.Lerp(new Color(.91f,.96f,.99f),new Color(.955f,.985f,1),.05f+.90f*y/size);
                        var rim=Color.Lerp(new Color(.52f,.78f,.94f),Color.white,y/(float)size);
                        var face=Color.Lerp(rim,body,Mathf.Clamp01((-d-1)/2.5f));
                        face.a=Mathf.Clamp01(1-d);color=face;
                    }
                    pixels[y*size+x]=color;
                }
                texture.SetPixels(pixels);texture.Apply(false,true);texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;
                paper=Sprite.Create(texture,new Rect(9,15,238,234),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(46,40,46,48));return paper;
            }
        }
        public static void Backdrop(Image image,string page="home")
        {
            if(backdrop==null)
            {
                const int w=256,h=512;var texture=new Texture2D(w,h,TextureFormat.RGB24,false);var pixels=new Color[w*h];
                for(var y=0;y<h;y++)for(var x=0;x<w;x++)
                {
                    var nx=x/(float)(w-1);var ny=y/(float)(h-1);
                    var center=Mathf.Pow(Mathf.Clamp01(1-Mathf.Abs(nx-.5f)*1.5f),2);
                    var amount=.34f+.4f*center+.1f*Mathf.Sin(ny*8);
                    var color=Color.Lerp(new Color(.79f,.92f,.985f),new Color(.925f,.98f,1),amount);
                    var grain=((x*131+y*197)%31-15)*.00035f;color.r+=grain;color.g+=grain;color.b+=grain;
                    pixels[y*w+x]=color;
                }
                texture.SetPixels(pixels);texture.Apply(false,true);texture.filterMode=FilterMode.Bilinear;
                backdrop=Sprite.Create(texture,new Rect(0,0,w,h),new Vector2(.5f,.5f),100);
            }
            image.sprite=backdrop;image.color=Color.white;
            Round7Surface.Backdrop(image,page);
        }
        private static float RoundedDistance(Vector2 p,Vector2 half,float radius)
        {
            var q=new Vector2(Mathf.Abs(p.x),Mathf.Abs(p.y))-half+Vector2.one*radius;
            return new Vector2(Mathf.Max(q.x,0),Mathf.Max(q.y,0)).magnitude+Mathf.Min(Mathf.Max(q.x,q.y),0)-radius;
        }
        public static void Place(RectTransform rect,float x,float top,float width,float height)
        {
            rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);
            rect.anchoredPosition=new Vector2(x,-top);rect.sizeDelta=new Vector2(width,height);
        }
    }
}
