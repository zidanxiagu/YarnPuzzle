Shader "YarnScapes/UI/ArtworkThumbnail"
{
    Properties
    {
        [PerRendererData] _MainTex("Approved artwork",2D)="white"{}
        _ArtFit("Centered complete artwork size",Vector)=(.55,.94,0,0)
        _Saturation("Artwork saturation",Range(0,1))=1
        _EdgeBand("Border fabric sampling width",Range(.005,.1))=.035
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
            sampler2D _MainTex;
            float4 _ArtFit, _ClipRect;
            float _EdgeBand, _Saturation;
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 world:TEXCOORD1;fixed4 color:COLOR;};
            v2f vert(appdata v) {v2f o;o.world=v.vertex;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
            float3 Chroma(float3 color)
            {
                return color/max(.05,max(color.r,max(color.g,color.b)));
            }
            float FabricBand(float2 boundary,float2 inward)
            {
                float3 edge=Chroma(tex2D(_MainTex,boundary).rgb);
                float3 middle=Chroma(tex2D(_MainTex,boundary+inward*_EdgeBand*.5).rgb);
                float3 inner=Chroma(tex2D(_MainTex,boundary+inward*_EdgeBand).rgb);
                // Avoid repeating a petal or outline that comes close to the image edge.
                float difference=max(length(edge-middle),length(edge-inner));
                return _EdgeBand*lerp(1,.25,smoothstep(.16,.26,difference));
            }
            float BorderCoordinate(float position,float band)
            {
                if(position>=0&&position<=1)return position;
                // Reflect just the outer fabric strip, not the full illustration.
                // Preserve stitch scale and meet the untouched image at its exact edge.
                float distance=max(-position,position-1);
                float fold=band*(1-abs(frac(distance/(2*band))*2-1));
                return position<0?fold:1-fold;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 source=(i.uv-.5)/max(_ArtFit.xy,.001)+.5;
                float2 band=_EdgeBand.xx;
                if(source.x<0||source.x>1)band.x=FabricBand(saturate(source),float2(source.x<0?1:-1,0));
                if(source.y<0||source.y>1)band.y=FabricBand(saturate(source),float2(0,source.y<0?1:-1));
                source=float2(BorderCoordinate(source.x,band.x),BorderCoordinate(source.y,band.y));
                fixed4 color=tex2D(_MainTex,source)*i.color;
                float gray=dot(color.rgb,float3(.299,.587,.114));
                color.rgb=lerp(gray.xxx,color.rgb,_Saturation);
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
