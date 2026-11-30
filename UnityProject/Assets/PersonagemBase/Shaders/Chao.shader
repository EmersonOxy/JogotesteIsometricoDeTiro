// Chao do mapa (URP): mistura grama e terra (texturas repetidas a cada _Repetir metros) por uma mascara que cobre
// o mapa inteiro (_Mascara: branco = terra), com borda irregular e uma variacao grande de cor para nao parecer azulejo.
// Texturas geradas por Scripts/texturas_chao.py.
Shader "PersonagemBase/Chao"
{
    Properties
    {
        _Grama ("Grama", 2D) = "white" {}
        _Terra ("Terra", 2D) = "white" {}
        _Mascara ("Mascara do mapa (branco = terra)", 2D) = "black" {}
        _Repetir ("Repetir a cada (m)", Float) = 4
        _TamanhoMapa ("Tamanho do mapa (m)", Float) = 200
        _CentroMapa ("Centro do mapa (x, z)", Vector) = (0, 0, 0, 0)
        _Borda ("Borda irregular grama/terra", Range(0, 1)) = 0.6
        _Dureza ("Dureza da borda", Range(1, 10)) = 4
        _Macro ("Variacao grande de cor", Range(0, 0.5)) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Grama); SAMPLER(sampler_Grama);
            TEXTURE2D(_Terra); SAMPLER(sampler_Terra);
            TEXTURE2D(_Mascara); SAMPLER(sampler_Mascara);

            CBUFFER_START(UnityPerMaterial)
                float4 _Grama_ST, _Terra_ST, _Mascara_ST;
                float _Repetir, _TamanhoMapa, _Borda, _Dureza, _Macro;
                float4 _CentroMapa;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ruido(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 w = i.positionWS.xz;
                float2 uv = w / _Repetir;
                // a segunda amostra girada e em outra escala quebra a repeticao
                float2 uv2 = float2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8) * 0.37 + 0.31;
                half3 g = lerp(SAMPLE_TEXTURE2D(_Grama, sampler_Grama, uv).rgb, SAMPLE_TEXTURE2D(_Grama, sampler_Grama, uv2).rgb, 0.35);
                half3 t = lerp(SAMPLE_TEXTURE2D(_Terra, sampler_Terra, uv).rgb, SAMPLE_TEXTURE2D(_Terra, sampler_Terra, uv2).rgb, 0.3);

                float2 uvM = (w - _CentroMapa.xy) / _TamanhoMapa + 0.5;
                float m = SAMPLE_TEXTURE2D(_Mascara, sampler_Mascara, uvM).r;
                float b = ruido(w * 1.3) * 0.6 + ruido(w * 3.7) * 0.4;
                m = saturate((m - 0.5 + (b - 0.5) * _Borda) * _Dureza + 0.5);

                float macro = ruido(w * 0.04) * 0.6 + ruido(w * 0.11) * 0.4;
                g *= 1 + (macro - 0.5) * 2 * _Macro;
                t *= 1 + (macro - 0.5) * _Macro;
                half3 cor = lerp(g, t, m);

                float3 n = normalize(i.normalWS);
                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 luz = L.color * saturate(dot(n, L.direction)) * L.shadowAttenuation + SampleSH(n);
                half3 c = cor * luz;
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
