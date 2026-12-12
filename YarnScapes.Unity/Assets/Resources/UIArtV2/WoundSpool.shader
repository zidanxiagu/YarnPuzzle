Shader "YarnScapes/UI/WoundSpool"
{
    Properties
    {
        [PerRendererData] _MainTex("Texture",2D)="white"{}
        [HideInInspector] _SrcBlend("Source blend", Float)=5
        [HideInInspector] _DstBlend("Destination blend", Float)=10
        _Dye("Yarn dye",Color)=(1,.3,.2,1)
        _Winding("Yarn radius, height, spindle turns, remaining fraction",Vector)=(.435,1,0,1)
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
        Blend [_SrcBlend] [_DstBlend] ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ SPOOL_BAKE SPOOL_LIVE
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex;
            float4 _Dye, _ClipRect, _Winding;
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
                #if defined(SPOOL_BAKE) || defined(SPOOL_LIVE)
                float2 p=i.uv;float4 c=0;
                float grain=.012*sin(p.x*170+sin(p.y*17)*2)+.007*sin(p.x*347+p.y*9);
                // The lower flange sits behind the winding; its front lip remains visible.
                float bottomSide=ellipse(p,float2(.5,.081),float2(.48,.073));
                layer(c,float3(.71,.38,.13)+.09*p.y+grain,cover(bottomSide));
                float bottomTop=ellipse(p,float2(.5,.118),float2(.48,.073));
                layer(c,float3(.99,.78,.43)+grain,cover(bottomTop));
                const float tau=6.2831853;
                float spin=_Winding.z*tau;
                float shaftX=clamp((p.x-.5)/.235,-1,1);
                float shaftDepth=sqrt(saturate(1-shaftX*shaftX));
                float shaftGrain=.014*sin(18*(asin(shaftX)-spin)+sin(p.y*11));
                float shaft=max(abs(p.x-.5)-.235,max(.11-p.y,p.y-.86));
                float3 shaftWood=float3(.91,.65,.35)*(.71+.32*shaftDepth-.08*shaftX)+shaftGrain;
                layer(c,shaftWood,cover(shaft));

                // Project a single helix onto a round cylinder. Front strands dip with
                // the cylinder depth, continue around its sides, and never cross caps.
                float radius=_Winding.x;
                float x=clamp((p.x-.5)/radius,-1,1);
                float depth=sqrt(saturate(1-x*x));
                float theta=asin(x);
                float course=(p.y+.058*(radius/.435)*depth-.050*theta/tau-.205)/.050;
                float turns=course+_Winding.z;
                float strand=frac(turns+.5)-.5;
                float arc=strand*1.92;
                float roundness=sqrt(saturate(1-arc*arc));
                float topCourse=13*_Winding.y-.52;
                float bounds=max(abs(p.x-.5)-radius,max(-course-.48,course-topCourse)*.05);
                float light=(.74+.26*depth-.08*x)*(.72+.30*roundness+.10*strand);
                float surfaceAngle=theta-spin;
                float fibers=.017*sin(turns*42+surfaceAngle*38)+.012*sin(turns*85-surfaceAngle*61);
                float ply=.055*cos((strand*2.4-surfaceAngle*9)*tau);
                float3 wool=_Dye.rgb*(light+fibers+ply);
                wool+=float3(1,.96,.88)*.028*pow(saturate(roundness),8)*pow(saturate(depth-x*.4),5);
                layer(c,wool,cover(bounds)*saturate(_Winding.y*130));

                // Upper flange is drawn last: it physically occludes the winding.
                float capSide=ellipse(p,float2(.5,.837),float2(.49,.120));
                float flangeX=(p.x-.5)/.49;
                float flangeDepth=sqrt(saturate(1-flangeX*flangeX));
                layer(c,float3(.77,.46,.19)+.10*flangeDepth+grain,cover(capSide));
                float cap=ellipse(p,float2(.5,.883),float2(.49,.111));
                float bevel=smoothstep(-.14,0,cap);
                float2 capPoint=(p-float2(.5,.883))/float2(.49,.111);
                float s=sin(spin),cs=cos(spin);
                float2 rotatingWood=float2(cs*capPoint.x+s*capPoint.y,-s*capPoint.x+cs*capPoint.y);
                float capGrain=.014*sin(length((rotatingWood-float2(.16,.05))*float2(.88,1.13))*63);
                float3 wood=lerp(float3(1,.91,.68),float3(.95,.70,.35),bevel)+capGrain;
                wood+=.035*saturate((p.y-.87)*12);
                // An off-centre groove in the upper rim turns with the spindle. The
                // yarn number sits on a separate UI layer and remains upright.
                float groove=ellipse(rotatingWood,float2(.74,.08),float2(.09,.19));
                wood*=1-.24*cover(groove);
                layer(c,wood,cover(cap));
                // Store premultiplied colors so filtering the yarn and transparent edge
                // together preserves the hue of the wooden rims.
                #ifdef SPOOL_BAKE
                return float4(c.rgb*c.a,c.a);
                #endif
                #else
                float4 c=tex2D(_MainTex,i.uv);
                c.rgb/=max(c.a,1.0/255.0);
                #endif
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
