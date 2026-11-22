Shader "YarnScapes/UI/NativeGallery"
{
    Properties
    {
        [PerRendererData] _MainTex("Artwork",2D)="white"{}
        _WoolTex("Approved neutral wool texture",2D)="white"{}
        _SoftColor("Soft palette",Range(0,1))=1
        _Fuzz("Fuzzy wool",Range(0,1))=1
        _MatColor("Mat color",Color)=(.2,.6,.8,1)
        _ArtFit("Artwork fit",Vector)=(1,1,0,0)
        _Grid("Stitch grid",Vector)=(50,30,0,0)
        _StitchPitch("Source cells per visible stitch",Float)=1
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
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True"}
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
            #include "SoftYarnLighting.cginc"
            sampler2D _MainTex,_WoolTex;float4 _MatColor,_ArtFit,_Grid,_ClipRect;float _SoftColor,_Fuzz,_StitchPitch;
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 world:TEXCOORD1;fixed4 color:COLOR;};
            v2f vert(appdata v){v2f o;o.world=v.vertex;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
            fixed4 frag(v2f i):SV_Target
            {
                float2 source=(i.uv-.5)/max(_ArtFit.xy,.001)+.5;
                fixed4 art=tex2D(_MainTex,saturate(source));
                float inside=step(0,source.x)*step(source.x,1)*step(0,source.y)*step(source.y,1);
                // Native capture is premultiplied RGBA. Do not multiply edge coverage twice.
                float light=dot(tex2D(_WoolTex,source*_Grid.xy/8).rgb,float3(.2126,.7152,.0722));
                float3 ground=_MatColor.rgb*clamp(light,.64,1.06);
                float3 rgb=art.rgb*inside+ground*(1-art.a*inside);
                fixed4 color=fixed4(rgb,1)*i.color;
                #ifdef UNITY_UI_CLIP_RECT
                color.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a-.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
