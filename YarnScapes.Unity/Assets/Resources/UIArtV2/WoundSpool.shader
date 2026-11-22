Shader "YarnScapes/UI/WoundSpool"
{
    Properties
    {
        [PerRendererData] _MainTex("Texture",2D)="white"{}
        _Dye("Yarn dye",Color)=(1,.3,.2,1)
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
            float4 _Dye, _ClipRect;
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 world:TEXCOORD1;fixed4 color:COLOR;};
            v2f vert(appdata v) {v2f o;o.world=v.vertex;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
            float cover(float distance) {return 1-smoothstep(-fwidth(distance),fwidth(distance),distance);}
            float ellipse(float2 p,float2 center,float2 radius) {return length((p-center)/radius)-1;}
            void layer(inout float4 dst,float3 rgb,float alpha)
            {
                float result=alpha+dst.a*(1-alpha);
                dst.rgb=(rgb*alpha+dst.rgb*dst.a*(1-alpha))/max(result,.0001);dst.a=result;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 p=i.uv;float4 c=0;
                float grain=.012*sin(p.x*170+sin(p.y*17)*2)+.007*sin(p.x*347+p.y*9);
                // The lower flange sits behind the winding; its front lip remains visible.
                float bottomSide=ellipse(p,float2(.5,.081),float2(.48,.073));
                layer(c,float3(.71,.38,.13)+.09*p.y+grain,cover(bottomSide));
                float bottomTop=ellipse(p,float2(.5,.118),float2(.48,.073));
                layer(c,float3(.99,.78,.43)+grain,cover(bottomTop));
                float shaft=max(abs(p.x-.5)-.285,max(.13-p.y,p.y-.86));
                layer(c,float3(.84,.54,.25)+.12*cos((p.x-.42)*5)+grain,cover(shaft));

                // Project a single helix onto a round cylinder. Front strands dip with
                // the cylinder depth, continue around its sides, and never cross caps.
                float x=clamp((p.x-.5)/.435,-1,1);
                float depth=sqrt(saturate(1-x*x));
                float theta=asin(x);
                float turns=(p.y+.058*depth-.050*theta/6.283185-.205)/.050;
                float strand=frac(turns+.5)-.5;
                float roundness=sqrt(saturate(1-pow(strand*1.92,2)));
                float bounds=max(abs(p.x-.5)-.435,max(-turns-.48,turns-12.48)*.05);
                float light=(.74+.26*depth-.08*x)*(.72+.30*roundness+.10*strand);
                float fibers=.017*sin(turns*42+theta*38)+.012*sin(turns*85-theta*61);
                float ply=.055*cos((strand*2.4-theta*9)*6.283185);
                float3 wool=_Dye.rgb*(light+fibers+ply);
                wool+=float3(1,.96,.88)*.028*pow(saturate(roundness),8)*pow(saturate(depth-x*.4),5);
                layer(c,wool,cover(bounds));

                // Upper flange is drawn last: it physically occludes the winding.
                float capSide=ellipse(p,float2(.5,.837),float2(.49,.120));
                layer(c,float3(.77,.46,.19)+.10*depth+grain,cover(capSide));
                float cap=ellipse(p,float2(.5,.883),float2(.49,.111));
                float bevel=smoothstep(-.14,0,cap);
                float capGrain=.009*sin(length(float2((p.x-.5)*1.4,(p.y-.883)*4))*120);
                float3 wood=lerp(float3(1,.91,.68),float3(.95,.70,.35),bevel)+capGrain;
                wood+=.035*saturate((p.y-.87)*12);
                layer(c,wood,cover(cap));
                c*=i.color;
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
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
