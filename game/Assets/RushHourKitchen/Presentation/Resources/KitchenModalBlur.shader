Shader "Hidden/RHK/KitchenModalBlur"
{
    Properties { _MainTex ("Source",2D)="white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float2 _BlurStep;
            fixed4 frag(v2f_img i):SV_Target
            {
                fixed4 color=tex2D(_MainTex,i.uv)*.40262;
                color+=(tex2D(_MainTex,i.uv+_BlurStep)+tex2D(_MainTex,i.uv-_BlurStep))*.2442;
                color+=(tex2D(_MainTex,i.uv+2*_BlurStep)+tex2D(_MainTex,i.uv-2*_BlurStep))*.05449;
                return color;
            }
            ENDCG
        }
    }
}
