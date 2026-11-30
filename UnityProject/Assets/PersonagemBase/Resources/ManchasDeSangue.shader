Shader "PersonagemBase/ManchasDeSangue"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest+5" }
  Pass
  {
   ZWrite Off
   Offset -1,-1
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _Manchas[8];
   struct V {float4 pos:SV_POSITION; float3 mundo:TEXCOORD0;};
   V vert(float4 v:POSITION) { V o; o.mundo=TransformObjectToWorld(v.xyz); o.pos=TransformWorldToHClip(o.mundo); return o; }
   half4 frag(V i):SV_Target
   {
    float perto=-1;
    [unroll] for(int n=0;n<8;n++) {
     float3 delta=i.mundo-_Manchas[n].xyz;
     float borda=.86+.10*sin(delta.x*126+delta.y*65)*cos(delta.z*140-delta.y*101);
     perto=max(perto,_Manchas[n].w*borda-length(delta));
    }
    clip(perto-.0005);
    return half4(lerp(float3(.19,.011,.009),float3(.085,.004,.005),saturate(perto*30)),1);
   }
   ENDHLSL
  }
 }
}
