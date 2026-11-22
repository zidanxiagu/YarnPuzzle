Shader "YarnScapes/UI/Round7Surface"
{
 Properties
 {
  _MainTex("Reference component atlas",2D)="white"{}
  _Source("Source pixels",Vector)=(0,0,1,1)
  _Size("Control pixels",Vector)=(100,100,0,0)
  _Radius("Radius",Float)=30
  _PaperRows("Paper row samples",Float)=0
  _NavPaper("Navigation paper",Float)=0
  _NavButton("Navigation button",Float)=0
  _Mode("Panel / Coral / Utility / Logo / Spool",Float)=0
  _Dye("Yarn dye",Color)=(1,1,1,1)
  _State("Pressed disabled hover",Vector)=(0,0,0,0)
  _Amount("Progress",Float)=0.68
  _ReferenceFill("Reference fill length",Float)=228
  _StencilComp("Stencil comparison",Float)=8
  _Stencil("Stencil ID",Float)=0
  _StencilOp("Stencil operation",Float)=0
  _StencilWriteMask("Stencil write mask",Float)=255
  _StencilReadMask("Stencil read mask",Float)=255
  _ColorMask("Color mask",Float)=15
  [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Alpha clip",Float)=0
 }
 SubShader
 {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   sampler2D _MainTex;float4 _MainTex_TexelSize,_Source,_Size,_ClipRect,_State,_Dye;float _Radius,_Mode,_Amount,_ReferenceFill,_PaperRows,_NavPaper,_NavButton;int _EraseCount;float4 _Erase[64];
   struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 world:TEXCOORD1;};
   v2f vert(appdata_img v){v2f o;o.world=v.vertex;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord;return o;}
   float3 sampleAt(float2 p){return tex2D(_MainTex,float2((_Source.x+p.x)*_MainTex_TexelSize.x,1-(_Source.y+p.y)*_MainTex_TexelSize.y)).rgb;}
   float rounded(float2 p,float2 size,float r){float2 q=abs(p-size*.5)-size*.5+r;return length(max(q,0))+min(max(q.x,q.y),0)-r;}
   fixed4 frag(v2f i):SV_Target
   {
    float2 uv=float2(i.uv.x,1-i.uv.y);float2 size=max(_Size.xy,1);float2 src=_Source.zw;
    float2 p=uv*size;float2 q=uv*src;float3 rgb;float alpha=1;
    float erased=0;for(int k=0;k<_EraseCount;k++){float4 m=_Erase[k];float distance=min(min(q.x-m.x,m.z-q.x),min(q.y-m.y,m.w-q.y));erased=max(erased,smoothstep(-7,0,distance));}
    if(_Mode>6.5)
    {
     float length=min(src.x,_ReferenceFill*saturate(_Amount)/.68);float cap=src.y*.5;
     if(q.x<length&&length>1)
     {
      float sx=q.x<cap?q.x:q.x>length-cap?_ReferenceFill-(length-q.x):lerp(cap,_ReferenceFill-cap,(q.x-cap)/max(1,length-2*cap));
      rgb=sampleAt(float2(sx,q.y));
     }
     else
     {
      float sx=q.x<cap?src.x-q.x:q.x>src.x-cap?q.x:src.x-cap-3;
      rgb=sampleAt(float2(sx,q.y));
     }
    }
    else if(_Mode>5.5)
    {
     float3 left=(sampleAt(float2(6,q.y-12))+sampleAt(float2(6,q.y))+sampleAt(float2(6,q.y+12)))/3;
     float3 right=(sampleAt(float2(src.x-7,q.y-12))+sampleAt(float2(src.x-7,q.y))+sampleAt(float2(src.x-7,q.y+12)))/3;
     rgb=lerp(left,right,uv.x)+float3(.014,.006,0)*sin(saturate(uv.x)*3.14159);
     rgb=lerp(sampleAt(q),rgb,erased);
    }
    else if(_Mode>=2.5)
    {
     rgb=sampleAt(q);
     if(_Mode<3.5)
     {
      alpha=1; // Exact mark including white letter shading and reference backdrop.
     }
     else
     {
      if(q.y<48 && abs(q.x-56)<22 && rgb.r<.86 && rgb.b>rgb.r*.8)
       rgb=(sampleAt(float2(29,q.y))+sampleAt(float2(83,q.y)))*.5;
      alpha=smoothstep(.004,.022,rgb.r-rgb.b);
      if(q.x>5 && q.x<108 && q.y>52 && q.y<156)alpha=1;
      float wrap=step(55,q.y)*step(q.y,155);
      float light=dot(rgb,float3(.2126,.7152,.0722));
      rgb=lerp(rgb,_Dye.rgb*(.30+light*.83),wrap);
     }
    }
    else
    {
     float scale=size.y/src.y;
     float r=min(_Radius*scale,min(size.x,size.y)*.5);
     float d=rounded(p,size,r);
     // Preserve source corner/rim pixels instead of scaling an arbitrary skin.
     float edge=min(src.x*.46,_Radius+5);
     q.x=p.x<edge*scale?p.x/scale:p.x>size.x-edge*scale?src.x-(size.x-p.x)/scale:lerp(edge,src.x-edge,(p.x-edge*scale)/max(1,size.x-2*edge*scale));
     q.y=uv.y*src.y;
     rgb=sampleAt(q);
     float inset=min(min(p.x,size.x-p.x),min(p.y,size.y-p.y));
     if(_Mode<.5)
     {
      float3 top=sampleAt(float2(min(80,src.x*.4),8));
      float3 bottom=sampleAt(float2(min(80,src.x*.4),src.y-10));
      float3 paper=lerp(top,bottom,saturate(uv.y));
      float3 rowPaper=lerp(sampleAt(float2(23,clamp(q.y,24,src.y-25))),sampleAt(float2(src.x-23,clamp(q.y,24,src.y-25))),saturate(uv.x));
      paper=lerp(paper,sampleAt(float2(350-_Source.x,clamp(q.y,8,src.y-10))),_NavPaper);
      if(d<-5)rgb=lerp(rgb,lerp(paper,rowPaper,_PaperRows),erased);
     }
     else if(_Mode<1.5)
     {
      // The clear column precedes the play icon and retains the coral lighting.
      if(erased>.5&&d<-18)rgb=sampleAt(float2(77,q.y));
     }
     else
     {
      float3 top=sampleAt(float2(src.x*.5,9));float3 bottom=sampleAt(float2(src.x*.5,src.y-12));
      if(erased>.5&&d<-4)rgb=lerp(lerp(top,bottom,saturate((q.y-9)/(src.y-21))),sampleAt(float2(77,q.y)),_NavButton);
     }
     // Source includes the measured rim, extrusion and contact shadow.
     // The padded native component has the same position as its atlas rectangle.
     alpha=1;
     rgb*=1-_State.x*.06;alpha*=1-_State.y*.58;
    }
    #ifdef UNITY_UI_CLIP_RECT
    alpha*=UnityGet2DClipping(i.world.xy,_ClipRect);
    #endif
    #ifdef UNITY_UI_ALPHACLIP
    clip(alpha-.001);
    #endif
    return fixed4(rgb,alpha);
   }
   ENDCG
  }
 }
}
