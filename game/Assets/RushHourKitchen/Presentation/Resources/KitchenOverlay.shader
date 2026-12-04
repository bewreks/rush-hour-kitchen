Shader "RushHourKitchen/WorldOverlay"
{
    Properties { _Color ("Overlay tint", Color) = (1,1,1,0.3) _MainTex ("Overlay pattern",2D)="white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION;float2 uv:TEXCOORD0; };
            struct v2f { float4 position : SV_POSITION;float2 uv:TEXCOORD0; };
            v2f vert(appdata input) { v2f output; output.position=UnityObjectToClipPos(input.vertex);output.uv=input.uv; return output; }
            fixed4 frag(v2f input) : SV_Target { return _Color*tex2D(_MainTex,input.uv); }
            ENDCG
        }
    }
}
