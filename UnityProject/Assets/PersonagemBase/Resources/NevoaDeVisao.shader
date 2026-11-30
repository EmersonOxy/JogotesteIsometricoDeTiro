Shader "PersonagemBase/NevoaDeVisao"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+490" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Centro, _Nevoa; float _Forca;
            float4 vert(float4 v : POSITION) : SV_POSITION { return float4(v.xy*2, 0, 1); }
            half4 frag(float4 p : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(p);
                // Project the isometric view ray onto the horizontal map at the player's feet.
                #if UNITY_REVERSED_Z
                const float nearZ = 1.0;
                #else
                const float nearZ = UNITY_NEAR_CLIP_VALUE;
                #endif
                float3 origin = ComputeWorldSpacePosition(uv, nearZ, UNITY_MATRIX_I_VP);
                float3 ray = ComputeWorldSpacePosition(uv, 0.5, UNITY_MATRIX_I_VP) - origin;
                if (abs(ray.y) < 0.000001 || (_Centro.y - origin.y) / ray.y < 0) return half4(_Nevoa.rgb, _Forca);
                float3 world = origin + ray * ((_Centro.y - origin.y) / ray.y);
                float alpha = smoothstep(_Centro.w,_Nevoa.w,distance(world.xz,_Centro.xz));
                return half4(_Nevoa.rgb,alpha*_Forca);
            }
            ENDHLSL
        }
    }
}

