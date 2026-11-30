Shader "PersonagemBase/SangueLiquido"
{
    Properties { _Marca("Forma",Vector)=(1,0,1,0) }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass {
            Cull Off ZWrite Off Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _Marca;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V vert(float4 p:POSITION,float2 uv:TEXCOORD0) {
                V o; o.pos=TransformObjectToHClip(p.xyz); o.uv=uv; return o;
            }
            half4 frag(V i):SV_Target {
                float2 p=i.uv*2-1;
                float a=atan2(p.y,p.x), s=_Marca.x;
                float borda=.69+.10*sin(3*a+s)+.07*sin(5*a-s)+.045*sin(9*a+2*s)+.025*sin(17*a+s);
                float d=length(p)-borda;
                if(_Marca.y>.5 && _Marca.y<1.5) {
                    float gota=length((p-float2(0,.28))*float2(1.2,1.7))-borda;
                    float fio=length((p-float2(.035*sin(6*p.y+s),-.22))*float2(5,1.12))-.64;
                    d=min(gota,fio);
                }
                if(_Marca.y>1.5) {
                    float sola=length((p-float2(.04,.29))*float2(1.30,1.7))-.78;
                    float calcanhar=length((p-float2(-.07,-.52))*float2(1.6,2.8))-.73;
                    d=min(sola,calcanhar)+.025*sin(p.x*18+s);
                    d=max(d,.02-abs(sin(13*p.y+1.8*abs(p.x))));
                }
                float cobertura=saturate(-d/max(.012,fwidth(d)));
                clip(cobertura-.02);
                Light luz=GetMainLight();
                float interior=saturate(-d*2);
                half3 pigmento=lerp(half3(.23,.013,.008),half3(.088,.002,.004),interior);
                half3 ambiente=max(.14,SampleSH(float3(0,1,0))+.65*luz.color);
                return half4(pigmento*ambiente,cobertura*_Marca.z);
            }
            ENDHLSL
        }
    }
}
