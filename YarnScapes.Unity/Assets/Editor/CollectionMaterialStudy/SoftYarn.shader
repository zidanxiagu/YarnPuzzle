Shader "Hidden/YarnScapes/CollectionMaterialStudy"
{
    Properties
    {
        _MainTex("Unchanged level cells",2D)="white"{}
        _WoolTex("Neutral fuzzy wool material only",2D)="white"{}
        _MatColor("Existing ground",Color)=(.31,.67,.81,1)
        _ArtFit("Unchanged artwork fit",Vector)=(1,1,0,0)
        _Grid("Unchanged level grid",Vector)=(85,85,0,0)
        _SoftColor("Palette treatment",Range(0,1))=1
        _Fuzz("Short wool pile",Range(0,1))=1
        _Zoom("Inspection zoom only",Float)=1
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent"}
        Cull Off Lighting Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "StudyLighting.cginc"
            sampler2D _MainTex,_WoolTex;float4 _MatColor,_ArtFit,_Grid;float _SoftColor,_Fuzz,_Zoom;
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
            fixed4 frag(v2f i):SV_Target
            {
                float2 source=(i.uv-.5)/max(_ArtFit.xy*_Zoom,.001)+.5;
                float inside=step(0,source.x)*step(source.x,1)*step(0,source.y)*step(source.y,1);
                fixed4 art=tex2D(_MainTex,saturate(source));
                float2 grid=source*_Grid.xy;
                float fiber=dot(tex2D(_WoolTex,grid/8).rgb,float3(.2126,.7152,.0722));
                // The generated tile contains only neutral wool, no level artwork.
                // It affects lighting only; every cell's color and boundary still comes from _MainTex.
                return fixed4(YarnGallerySurface(art.rgb,_MatColor.rgb,art.a*inside,grid,fiber,_SoftColor,_Fuzz),1)*i.color;
            }
            ENDCG
        }
    }
}
