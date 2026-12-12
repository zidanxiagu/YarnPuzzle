Shader "YarnScapes/UI/CompletionCloth"
{
    Properties
    {
        [PerRendererData] _MainTex("Finished artwork",2D)="white"{}
        _Shape("Contour distance",2D)="white"{}
        _Backing("Existing backdrop",2D)="white"{}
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
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode] Blend One OneMinusSrcAlpha ColorMask [_ColorMask]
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
            sampler2D _MainTex,_Shape,_Backing;
            float4 _Art,_Crop,_Motion,_Panel,_BackingUV,_ClipRect;
            float2 _Focus;
            float _HasShape,_Refract,_HasBacking;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 panel:TEXCOORD0; float2 world:TEXCOORD1; fixed4 color:COLOR; };
            v2f vert(appdata v)
            {
                v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.panel=float2(v.uv.x,1-v.uv.y)*_Panel.xy;
                o.world=v.vertex.xy;o.color=v.color;return o;
            }
            float ease5(float u){u=saturate(u);return u*u*u*(u*(u*6-15)+10);}
            float pulse(float age){return age<=0?ease5(1+age/.245):1-ease5(age/.221);}
            float pulseSlope(float age)
            {
                float t=saturate(age<=0 ? 1+age/.245 : age/.221);
                return 30*t*t*(1-t)*(1-t)*(age<=0 ? 1/.245 : -1/.221);
            }
            float2 texUV(float2 u) {return float2(_Crop.x+saturate(u.x)*_Crop.z,1-_Crop.y-saturate(u.y)*_Crop.w);}
            float inside(float2 u)
            {
                // Transparent beyond the original crop even for an opaque source image.
                float2 aa=saturate((.5-abs(u-.5))*_Art.zw/max(fwidth(u)*_Art.zw,.001)+.5);
                return aa.x*aa.y;
            }
            float4 artwork(float2 u)
            {
                float4 c=tex2D(_MainTex,texUV(u));c.a*=inside(u);return c;
            }
            float alphaSoft(float2 u,float bias){return tex2Dbias(_MainTex,float4(texUV(u),0,bias)).a*inside(u);}
            float heightScale(){float s=min(_Art.z,_Art.w);return min(18.,.0435*(.77*s+.23*sqrt(_Art.z*_Art.w)));}
            float edgeWeight(float2 u)
            {
                float d=_HasShape>.5 ? tex2D(_Shape,float2(saturate(u.x),1-saturate(u.y))).r :
                    min(min(u.x,1-u.x)*_Art.z,min(u.y,1-u.y)*_Art.w)/(.23*min(_Art.z,_Art.w));
                return 1-ease5(d);
            }
            float ageAt(float2 u)
            {
                float s=dot(u*_Art.zw,float2(1,.92))/dot(_Art.zw,float2(1,.92));
                return _Motion.x-(.25+.50*saturate((s-_Motion.y)/max(.001,_Motion.z-_Motion.y)));
            }
            float2 displacement(float2 u,float amp)
            {
                float age=ageAt(u),raised=pulse(age),z=amp*raised;
                float trail=(pulse(age-.024)-raised)*amp*.17;
                return z*float2(-.205,-.595)+trail*float2(.69,.73)+(u-.5)*_Art.zw*(z/(4.1*max(_Art.z,_Art.w)));
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 dest=(i.panel-_Art.xy)/_Art.zw,src=dest;
                float play=_Motion.w,p=_Motion.x,shade=1,shadow=0,air=0;
                float3 behind=0;float2 raySpread=0;
                bool wave=p>0 && p<1;
                float pad=wave?heightScale()*2+2:1;
                clip(min(min(dest.x*_Art.z,(1-dest.x)*_Art.z),min(dest.y*_Art.w,(1-dest.y)*_Art.w))+pad);
                if(wave)
                {
                    // Invert the photographed sheet's single-valued projected surface.
                    // Two fixed-point updates retain the silhouette without a GPU readback.
                    float lift=heightScale(),amp=lift*(1+.47*edgeWeight(dest));
                    src=dest-displacement(dest,amp)/_Art.zw;
                    src=dest-displacement(src,amp)/_Art.zw;
                    float age=ageAt(src),raised=pulse(age);
                    float deriv=-.5*amp*pulseSlope(age)/(max(.001,_Motion.z-_Motion.y)*dot(_Art.zw,float2(1,.92)));
                    float3 norm=normalize(float3(-deriv,-.92*deriv,1));
                    shade=clamp(1+.46*(dot(norm,float3(-.46,-.47,.75))-.75),.968,1.027);
                    float2 shadowUV=src-lift*float2(.48,.87)/_Art.zw;
                    // A local projected penumbra. Mip filtering supplies a soft silhouette
                    // with one lookup in the low tier; transparent holes cast their own edges.
                    shadow=.135*raised*alphaSoft(shadowUV,2.1);
                    if(_Refract>.5)
                    {
                        float bend=clamp((-norm.x-norm.y)*.94,-.21,.21)*min(1,lift/6);
                        float2 ray=float2(.71,.70)*bend/_Art.zw;
                        src+=ray;
                        // Full quality integrates nearby rays through the local air
                        // gradient; low quality retains the central refracted sample.
                        if(_Refract>1.5)raySpread=ray*.64;
                        if(_HasBacking>.5)
                        {
                            float2 haloUV=src-lift*float2(.12,.075)/_Art.zw;
                            air=.44*raised*alphaSoft(haloUV,2.);
                            float2 lens=i.panel/_Panel.xy-float2(.88,.47)*min(1.25,lift*.13)/_Panel.xy;
                            behind=tex2D(_Backing,_BackingUV.xy+float2(lens.x,1-lens.y)*_BackingUV.zw).rgb;
                        }
                    }
                }
                else if(play>.93 && play<2.05)
                {
                    float pull=smoothstep(.93,1.36,play)*(1-smoothstep(1.4,1.76,play));
                    float dt=max(0.,play-1.345),bounce=sin(dt*27)*exp(-dt*8.8);
                    float2 rel=(src-_Focus)*_Art.zw;
                    float cameraZoom=1+2.62*smoothstep(.045,.64,play)*(1-smoothstep(1.60,2.34,play));
                    float weight=1-smoothstep(.07,.17,length(rel)/_Art.z);
                    float2 deformation=rel*float2(-.055*pull+.031*bounce,.033*pull-.026*bounce)
                        +cameraZoom*float2(1.25*pull+.40*bounce,-.76*pull);
                    src-=deformation*weight/_Art.zw;
                }
                float4 ink=artwork(src);
                if(wave && _Refract>1.5)
                {
                    float4 a=artwork(src-raySpread),b=artwork(src+raySpread);
                    float total=.60*ink.a+.20*(a.a+b.a);
                    ink.rgb=(.60*ink.rgb*ink.a+.20*(a.rgb*a.a+b.rgb*b.a))/max(total,.0001);
                    ink.a=total;
                }
                float4 under=float4(behind*air,air);
                under=under*(1-shadow)+float4(float3(.314,.231,.184)*shadow,shadow);
                float4 result=float4(ink.rgb*shade*ink.a,ink.a)+under*(1-ink.a);
                result.rgb*=i.color.rgb;result*=i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                result*=UnityGet2DClipping(i.world,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a-.001);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
