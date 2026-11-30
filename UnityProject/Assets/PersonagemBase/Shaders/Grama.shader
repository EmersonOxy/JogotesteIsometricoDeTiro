// Grama/capim (URP): as folhas balancam com o vento e sao empurradas/achatadas pelos personagens.
// UV.y = altura ao longo da folha (0 raiz, 1 ponta); UV.x = numero aleatorio da folha (cor e fase).
// Os personagens que empurram vem do script CampoGrama: _GramaEmpurra[i] = (x, y, z, raio), _GramaEmpurraQtd.
// A mesma conta esta em Scripts/modelar_grama.py (previa no Blender).
Shader "PersonagemBase/Grama"
{
    Properties
    {
        _CorBase ("Cor da base", Color) = (0.16, 0.30, 0.08, 1)
        _CorPonta ("Cor da ponta", Color) = (0.58, 0.74, 0.28, 1)
        _Variacao ("Variacao de cor entre folhas", Range(0, 0.5)) = 0.18
        _VentoForca ("Forca do vento", Float) = 0.045
        _VentoVelocidade ("Velocidade do vento", Float) = 1.3
        _VentoEscala ("Tamanho das ondas de vento (1/m)", Float) = 0.15
        _VentoDirecao ("Direcao do vento (x, z)", Vector) = (1, 0, 0.3, 0)
        _Rajada ("Rajadas", Float) = 0.025
        _Empurrao ("Quanto os personagens empurram", Float) = 0.45
        _Achatar ("Quanto achata embaixo do personagem", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CorBase, _CorPonta;
                float _Variacao, _VentoForca, _VentoVelocidade, _VentoEscala, _Rajada, _Empurrao, _Achatar;
                float4 _VentoDirecao;
            CBUFFER_END

            #define MAX_EMPURRA 16
            float4 _GramaEmpurra[MAX_EMPURRA];
            int _GramaEmpurraQtd;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 raiz = TransformObjectToWorld(float3(0, 0, 0));
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float h = saturate(v.uv.y);
                float alt = max(p.y - raiz.y, 0.001);
                float2 dv = normalize(_VentoDirecao.xz + float2(1e-4, 0));
                // vento: ondas que passam pelo campo + rajadas lentas (mais forte na ponta)
                float fase = dot(p.xz, dv) * _VentoEscala * 6.2831 - _Time.y * _VentoVelocidade + v.uv.x * 6.2831 * 0.3;
                float onda = sin(fase) * 0.6 + sin(fase * 2.3 + 1.7) * 0.25 + 0.15;
                float rajada = (sin(_Time.y * 0.37 + p.x * 0.05 + p.z * 0.03) * 0.5 + 0.5) * _Rajada;
                float2 desl = dv * ((onda * _VentoForca + rajada) * h * h * alt);
                // personagens: empurram as folhas para longe e achatam embaixo deles
                float achata = 0;
                for (int i = 0; i < _GramaEmpurraQtd; i++)
                {
                    float4 e = _GramaEmpurra[i];
                    float2 d = p.xz - e.xz;
                    float dist = length(d);
                    float f = saturate(1 - dist / max(e.w, 1e-3));
                    f = f * f * (3 - 2 * f);
                    if (abs(p.y - e.y) < 2.5)
                    {
                        float2 dirn = dist > 1e-4 ? d / dist : float2(1, 0);
                        desl += dirn * (f * _Empurrao * min(e.w, alt * 0.8) * h);
                        achata = max(achata, f);
                    }
                }
                p.xz += desl;
                // a folha nao estica: quando inclina, a ponta desce
                float inc = length(desl);
                p.y -= alt - sqrt(max(alt * alt - min(inc * inc, alt * alt * 0.95), 0));
                p.y = lerp(p.y, raiz.y + (p.y - raiz.y) * (1 - _Achatar), achata * h);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE frente : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                n = IS_FRONT_VFACE(frente, n, -n);
                half3 cor = lerp(_CorBase.rgb, _CorPonta.rgb, i.uv.y) * (1 + (i.uv.x - 0.5) * 2 * _Variacao);
                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half luzDireta = saturate(dot(n, L.direction)) * 0.6 + 0.4;          // luz "embrulhada": folha fina
                half3 luz = L.color * luzDireta * L.shadowAttenuation + SampleSH(n);
                return half4(cor * luz, 1);
            }
            ENDHLSL
        }
    }
}
