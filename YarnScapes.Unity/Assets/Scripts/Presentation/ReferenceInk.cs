using UnityEngine;

namespace YarnScapes.Presentation
{
    // Keep source shading around glyphs, without copying rectangular pieces of
    // the old panel behind them. Coverage is derived from measured glyph runs.
    internal static class ReferenceInk
    {
        public static Material Create(Rect rect,Rect ink,int[] runs,out Texture2D coverage)
        {
            int width=Mathf.CeilToInt(rect.width),height=Mathf.CeilToInt(rect.height);
            var mask=new byte[width*height];
            for(var i=0;i+3<runs.Length;i+=4)
            {
                var y=Mathf.RoundToInt(ink.y-rect.y)+runs[i];
                var left=Mathf.RoundToInt(ink.x-rect.x)+runs[i+1];var right=Mathf.RoundToInt(ink.x-rect.x)+runs[i+2];
                for(var dy=-3;dy<=5;dy++)for(var dx=-3;dx<=3;dx++)
                {
                    var row=y+dy;if(row<0||row>=height)continue;
                    var alpha=(byte)(Mathf.Abs(dx)==3||dy==-3||dy==5?90:255);
                    for(var x=Mathf.Max(0,left+dx);x<Mathf.Min(width,right+dx);x++)mask[row*width+x]=(byte)Mathf.Max(mask[row*width+x],alpha);
                }
            }
            var pixels=new Color32[mask.Length];
            for(var y=0;y<height;y++)for(var x=0;x<width;x++)pixels[(height-1-y)*width+x]=new Color32(255,255,255,mask[y*width+x]);
            coverage=new Texture2D(width,height,TextureFormat.RGBA32,false);coverage.name="ReferenceInkCoverage";
            coverage.SetPixels32(pixels);coverage.Apply(false,true);coverage.filterMode=FilterMode.Bilinear;coverage.wrapMode=TextureWrapMode.Clamp;
            var material=new Material(Resources.Load<Shader>("UIArtV2/ReferenceInk"));material.SetTexture("_Coverage",coverage);material.SetVector("_Source",new Vector4(rect.x,rect.y,rect.width,rect.height));return material;
        }
    }
}
