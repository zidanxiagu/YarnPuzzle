Shader "YarnScapes/UI/B2GameShadow"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite",2D)="white"{}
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
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _ClipRect;
            struct appdata {float4 position:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            struct v2f {float4 position:SV_POSITION;float2 uv:TEXCOORD0;float2 world:TEXCOORD1;fixed4 color:COLOR;};
            v2f vert(appdata v) { v2f o;o.world=v.position.xy;o.position=UnityObjectToClipPos(v.position);o.uv=v.uv;o.color=v.color;return o; }
            fixed4 frag(v2f i):SV_Target
            {
                // At fit the footprint is ~3 of 362 logical points. Four bilinear
                // samples from the matching mip approximate a soft yarn silhouette.
                float2 spread=max(.0065,1.5*_MainTex_TexelSize.xy);
                float lod=log2(max(2.,_MainTex_TexelSize.z*.016));
                float alpha=tex2Dlod(_MainTex,float4(i.uv+spread,0,lod)).a
                          + tex2Dlod(_MainTex,float4(i.uv-spread,0,lod)).a
                          + tex2Dlod(_MainTex,float4(i.uv+float2(spread.x,-spread.y),0,lod)).a
                          + tex2Dlod(_MainTex,float4(i.uv+float2(-spread.x,spread.y),0,lod)).a;
                fixed4 c=i.color;
                c.a*=.25*alpha;
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.world,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
