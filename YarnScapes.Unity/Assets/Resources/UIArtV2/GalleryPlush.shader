Shader "YarnScapes/UI/GalleryPlush"
{
    Properties
    {
        [PerRendererData] _MainTex("Artwork",2D)="white"{}
        _WoolTex("Rounded chenille relief",2D)="white"{}
        _WeaveGrid("Overview courses and padding",Vector)=(24,24,8,0)
        _MatColor("Mat color",Color)=(.2,.6,.8,1)
        _ArtFit("Artwork fit",Vector)=(1,1,0,0)
        _Grid("Stitch grid",Vector)=(50,30,0,0)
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
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex,_WoolTex;float4 _WeaveGrid;float4 _MatColor,_ArtFit,_Grid,_ClipRect;
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 world:TEXCOORD1;fixed4 color:COLOR;};
            v2f vert(appdata v){v2f o;o.world=v.vertex;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
            float4 Dye(float2 source)
            {
                return tex2D(_MainTex,(source*_Grid.xy+_WeaveGrid.z)/(_Grid.xy+2*_WeaveGrid.z));
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 source=(i.uv-.5)/max(_ArtFit.xy,.001)+.5;
                float4 dye=Dye(source);float2 course=source*_WeaveGrid.xy;
                float distance=(dye.a-.5)*16*_WeaveGrid.x/_Grid.x;
                // The neutral swatch has six paired columns and eight rows.
                // Foreground and background share the exact same fabric phase.
                float relief=dot(tex2D(_WoolTex,course/float2(6,8)).rgb,float3(.2126,.7152,.0722));
                float coverage=smoothstep(-.08,.10,distance);
                float3 dyed=lerp(_MatColor.rgb,dye.rgb,coverage);
                // Broad rounded lobes carry the volume; no silhouette drop
                // shadow, hard grain overlay or dark pointed stitch holes.
                float light=clamp(.25+relief*1.3,.53,1.12);
                light=lerp(1,light,lerp(.65,1,coverage));
                // Relief changes illumination only. Keep dye chroma; use the
                // remaining highlight headroom so cream yarn does not clip.
                float3 yarn=dyed*min(light,1)+(1-dyed)*max(light-1,0)*.45;
                fixed4 color=fixed4(yarn,1)*i.color;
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
