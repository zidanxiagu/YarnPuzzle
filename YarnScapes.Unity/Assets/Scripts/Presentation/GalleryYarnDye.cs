using System.Collections.Generic;
using UnityEngine;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    // Color comes from the original cells, relief from the visible yarn course.
    // The signed distance carries a soft pile silhouette without changing cells.
    internal static class GalleryYarnDye
    {
        public const int Padding=8;
        private sealed class Entry {public Texture2D texture;public int users;}
        private static readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>();
        public static Texture2D Acquire(LevelDefinition level)
        {
            if(entries.TryGetValue(level.levelId,out var cached)){cached.users++;return cached.texture;}
            int w=level.width+Padding*2,h=level.height+Padding*2,count=w*h;
            var solid=new bool[count];var colors=new Color[count];var near=new int[count];
            var toSolid=new float[count];var toEmpty=new float[count];
            for(var y=0;y<h;y++)for(var x=0;x<w;x++)
            {
                var i=y*w+x;int xx=x-Padding,yy=y-Padding;
                var palette=xx>=0&&yy>=0&&xx<level.width&&yy<level.height?level.cells[yy*level.width+xx]:-1;
                solid[i]=palette>=0;toSolid[i]=solid[i]?0:10000;toEmpty[i]=solid[i]?10000:0;near[i]=solid[i]?i:-1;
                if(solid[i])colors[i]=CozyYarnPalette.Soft(CozyYarnPalette.For(level,palette));
            }
            Sweep(toSolid,near,w,h);Sweep(toEmpty,null,w,h);
            var pixels=new Color[count];
            for(var y=0;y<h;y++)for(var x=0;x<w;x++)
            {
                var i=y*w+x;var color=colors[near[i]>=0?near[i]:i];
                var signed=solid[i]?toEmpty[i]-.5f:.5f-toSolid[i];
                color.a=Mathf.Clamp01(.5f+signed/16f);pixels[(h-1-y)*w+x]=color;
            }
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){name="GalleryDye_"+level.levelId,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels(pixels);texture.Apply(false,true);entries.Add(level.levelId,new Entry{texture=texture,users=1});return texture;
        }
        private static void Sweep(float[] distance,int[] nearest,int w,int h)
        {
            for(var pass=0;pass<2;pass++)
            {
                int begin=pass==0?0:distance.Length-1,end=pass==0?distance.Length:-1,step=pass==0?1:-1;
                for(var i=begin;i!=end;i+=step)
                {
                    int x=i%w,y=i/w;
                    for(var dy=-1;dy<=1;dy++)for(var dx=-1;dx<=1;dx++)
                    {
                        if(dx==0&&dy==0)continue;int xx=x+dx,yy=y+dy;
                        if(xx<0||yy<0||xx>=w||yy>=h)continue;var other=yy*w+xx;
                        if(pass==0?other>=i:other<=i)continue;
                        var value=distance[other]+(dx==0||dy==0?1:1.41421356f);
                        if(value>=distance[i])continue;distance[i]=value;if(nearest!=null)nearest[i]=nearest[other];
                    }
                }
            }
        }
        public static void Release(string id)
        {
            if(id==null||!entries.TryGetValue(id,out var value))return;
            if(--value.users>0)return;Object.Destroy(value.texture);entries.Remove(id);
        }
    }
}
