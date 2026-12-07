Shader "RushHourKitchen/ChefSmoke"
{
    Properties { _Color ("Smoke tint",Color) = (1,.96,.86,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct appdata { float4 vertex:POSITION;float3 normal:NORMAL; };
            struct v2f { float4 position:SV_POSITION;float3 normal:TEXCOORD0; };
            v2f vert(appdata v) { v2f o;o.position=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);return o; }
            fixed4 frag(v2f i):SV_Target { float shade=.82+.18*saturate(dot(normalize(i.normal),normalize(float3(-.4,.8,-.4))));return fixed4(_Color.rgb*shade,_Color.a); }
            ENDCG
        }
    }
}
