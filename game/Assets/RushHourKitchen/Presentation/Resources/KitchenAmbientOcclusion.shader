Shader "Hidden/RHK/KitchenAmbientOcclusion"
{
 Properties { _MainTex("Source",2D)="white" {} }
 SubShader
 {
  Cull Off ZWrite Off ZTest Always
  CGINCLUDE
  #include "UnityCG.cginc"
  sampler2D _MainTex,_CameraDepthNormalsTexture,_AO;
  float4 _MainTex_TexelSize,_ViewRect,_ViewSize,_AOTexel;
  float _Strength;
  float2 depthUV(float2 uv){
   uv=(uv-_ViewRect.xy)/_ViewRect.zw;
   #if UNITY_UV_STARTS_AT_TOP
   if(_MainTex_TexelSize.y<0)uv.y=1-uv.y;
   #endif
   return uv;
  }
  void surface(float2 uv,out float depth,out float3 normal){DecodeDepthNormal(tex2D(_CameraDepthNormalsTexture,depthUV(uv)),depth,normal);depth*=_ViewSize.z;}
  float3 position(float2 uv,float depth){return float3(((uv-_ViewRect.xy)/_ViewRect.zw*2-1)*_ViewSize.xy*.5,-depth);}
  float inside(float2 uv){float2 p=(uv-_ViewRect.xy)/_ViewRect.zw;return step(0,p.x)*step(p.x,1)*step(0,p.y)*step(p.y,1);}
  float contribution(float2 uv,float2 direction,float radius,float3 p,float3 n){
   float2 sampleUV=uv+direction*radius*_ViewRect.zw/_ViewSize.xy;
   float d;float3 other;surface(sampleUV,d,other);float3 delta=position(sampleUV,d)-p;float distance=length(delta);
   return inside(sampleUV)*saturate((dot(n,delta)-.025)/max(.001,distance))*saturate(1-distance/.4);
  }
  fixed4 ao(v2f_img i):SV_Target{
   float depth;float3 n;surface(i.uv,depth,n);if(inside(i.uv)==0||depth<.001||depth>_ViewSize.z*.99)return 1;
   float3 p=position(i.uv,depth);float total=0;
   [unroll]for(int k=0;k<8;k++){float angle=k*.785398;float2 direction=float2(cos(angle),sin(angle));total+=contribution(i.uv,direction,.12,p,n);total+=contribution(i.uv,direction,.28,p,n);}
   return saturate(1-_Strength*total/8);
  }
  fixed4 composite(v2f_img i):SV_Target{
   fixed4 color=tex2D(_MainTex,i.uv);if(inside(i.uv)==0)return color;float depth;float3 n;surface(i.uv,depth,n);if(depth<.001||depth>_ViewSize.z*.99)return color;float weight=0,total=0;
   [unroll]for(int k=0;k<4;k++){float2 offset=float2((k%2)*2-1,(k/2)*2-1)*_AOTexel.xy*.5;float2 uv=i.uv+offset;float d;float3 other;surface(uv,d,other);float w=saturate(1-abs(d-depth)*20);total+=tex2D(_AO,uv).r*w;weight+=w;}
   float factor=weight>.001?total/weight:tex2D(_AO,i.uv).r;color.rgb*=factor;return color;
  }
  ENDCG
  Pass { CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert_img
   #pragma fragment ao
   ENDCG }
  Pass { CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert_img
   #pragma fragment composite
   ENDCG }
 }
}
