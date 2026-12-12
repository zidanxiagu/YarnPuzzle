Shader "YarnScapes/UI/CompletionNeedleAndYarn"
{
    Properties
    {
        [PerRendererData] _MainTex("Artwork and yarn colour",2D)="white"{}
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
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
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
            float2 _ThreadUV;float4 _ClipRect;
            struct appdata{float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            struct v2f{float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float2 world:TEXCOORD1;fixed4 color:COLOR;};
            v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.world=v.vertex.xy;o.uv=v.uv;o.color=v.color;return o;}
            fixed4 frag(v2f i):SV_Target
            {
                float kind=floor(i.uv.y);float v=(frac(i.uv.y)-.5)/.49,x=i.uv.x;
                float3 col=0;float alpha=1;
                if(kind<1)
                {
                    // Sample the actual yarn underneath this needle; both dyes and
                    // short-scale fibre texture therefore follow the current artwork.
                    float2 offset=float2(.0045,.0037);
                    float3 yarn=(tex2D(_MainTex,_ThreadUV).rgb*2+tex2D(_MainTex,_ThreadUV+offset).rgb+
                        tex2D(_MainTex,_ThreadUV-offset).rgb)*.25;
                    float3 luma=float3(.28,.53,.19);
                    float nearbyLight=max(dot(tex2D(_MainTex,_ThreadUV+float2(.013,-.011)).rgb,luma),
                        dot(tex2D(_MainTex,_ThreadUV+float2(-.012,.008)).rgb,luma));
                    yarn*=lerp(1.,clamp(nearbyLight/max(.025,dot(yarn,luma)),1.,1.32),.70);
                    float2 guv=_ThreadUV+float2(frac(x)*.067-.035,v*.015);
                    float grain=dot(tex2D(_MainTex,guv).rgb-tex2Dbias(_MainTex,float4(guv,0,2.5)).rgb,float3(.28,.53,.19));
                    float twist=cos(25.133*x+v*3.1+.21*sin(12.57*x));
                    float radial=abs(v)/(.89+.026*twist);
                    float hair=sin(29*v+sin(15*x+v*2.2)*1.65+75*x);
                    float dome=sqrt(saturate(1-radial*radial));
                    col=saturate(yarn*(.64+.40*dome-.095*v+.055*twist)+grain*.64+.015*hair+.037*dome);
                    alpha=saturate((1-radial)/max(.09,fwidth(radial))+.35);
                }
                else if(kind<3)
                {
                    float u=saturate(x);float radius=lerp(.84,.41,smoothstep(.10,.53,u))*(1-smoothstep(.62,1.01,u));
                    radius*=sqrt(saturate(u/.035));
                    float edge=(radius-abs(v))/max(fwidth(v),.012);alpha=saturate(.5+edge);
                    float eye=length(float2((u-.111)/.060,v/.31));alpha*=saturate(.5+(eye-1)/max(fwidth(eye),.03));
                    float cross=v/max(.01,radius);
                    float g=.48+.48*exp(-pow((cross+.38)*2.9,2))+.17*exp(-pow((cross-.95)*4,2))-.14*smoothstep(.2,.8,cross);
                    col=float3(g+.026,g+.022,g-.005);
                }
                else if(kind<5)
                {
                    float d=length(float2(2*x-1,v));col=float3(.19,.105,.063);alpha=.78*(1-smoothstep(.07,1,d));
                }
                else{col=float3(.19,.12,.083);alpha=1-smoothstep(.45,1,abs(v));}
                alpha*=i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                alpha*=UnityGet2DClipping(i.world,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha-.001);
                #endif
                return fixed4(col,alpha);
            }
            ENDCG
        }
    }
}
