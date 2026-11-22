Shader "WeaveKit/UI/ArtworkReveal"
{
    Properties
    {
        [PerRendererData] _MainTex("Approved artwork",2D)="white"{}
        _ProgressTex("Logical cell progress",2D)="white"{}
        _SelectedTint("Selected unfinished cells",Color)=(.83,.97,1,1)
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
            sampler2D _MainTex, _ProgressTex;
            float4 _SelectedTint, _ClipRect;
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 world:TEXCOORD1;fixed4 color:COLOR;};
            v2f vert(appdata v) {v2f o;o.world=v.vertex;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 art=tex2D(_MainTex,i.uv);
                float2 progress=tex2D(_ProgressTex,i.uv).rg;
                float gray=dot(art.rgb,float3(.2126,.7152,.0722));
                float3 unfinished=lerp(float3(.86,.86,.86),gray.xxx,.55);
                unfinished*=lerp(float3(1,1,1),_SelectedTint.rgb,progress.g);
                fixed4 color=fixed4(lerp(unfinished,art.rgb,progress.r),art.a)*i.color;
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
