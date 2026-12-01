Shader "Encounter Forge/Dungeon Mist Volume"
{
    Properties
    {
        _DensityNoise("Density Noise", 3D) = "white" {}
        _MistColor("Mist Color", Color) = (0.61, 0.73, 0.89, 1)
        _MistSettings("Opacity, Density, Wisp Size, Drift", Vector) = (0.27, 4, 5, 0.25)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-40" "RenderType"="Transparent" }
        Pass
        {
            Name "Depth-Aware Dungeon Mist"
            Cull Front
            ZTest Always
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_DensityNoise);
            SAMPLER(sampler_DensityNoise);

            CBUFFER_START(UnityPerMaterial)
                half4 _MistColor;
                float4 _MistSettings;
            CBUFFER_END
            float4 _TorchPositions[4];

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 originWS = GetCameraPositionWS();
                float3 rayWS = normalize(input.positionWS - originWS);
                float3 originOS = TransformWorldToObject(originWS);
                float3 rayOS = TransformWorldToObjectDir(rayWS, false);
                float3 inverseRay = rcp(sign(rayOS + 1e-8) * max(abs(rayOS), 1e-5));
                float3 a = (-0.5 - originOS) * inverseRay;
                float3 b = (0.5 - originOS) * inverseRay;
                float3 lo = min(a, b);
                float3 hi = max(a, b);
                float entry = max(0.0, max(lo.x, max(lo.y, lo.z)));
                float exit = min(hi.x, min(hi.y, hi.z));

                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif
                float3 sceneWS = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                exit = min(exit, dot(sceneWS - originWS, rayWS));
                if (exit <= entry)
                    return 0;

                float stepLength = (exit - entry) / 16.0;
                float3 p = originWS + rayWS * (entry + stepLength * 0.5);
                float3 local = originOS + rayOS * (entry + stepLength * 0.5);
                float3 noiseScale = float3(0.20, 0.50, 0.20) * (5.0 / max(1.0, _MistSettings.z));
                float3 drift = _Time.y * _MistSettings.w * float3(0.08, 0.01, 0.041);
                half transmittance = 1;
                half3 scattering = 0;
                float densityScale = _MistSettings.x * _MistSettings.y * 0.42;

                [loop] for (int i = 0; i < 16; i++)
                {
                    float edge = saturate((0.5 - max(abs(local.x), abs(local.z))) * 14.0);
                    float height = saturate((0.5 - local.y) * 1.4);
                    float n = SAMPLE_TEXTURE3D_LOD(_DensityNoise, sampler_DensityNoise, p * noiseScale - drift, 0).r;
                    float wisps = smoothstep(0.32, 0.72, n);
                    half alpha = 1.0 - exp(-densityScale * edge * height * height * wisps * stepLength);
                    half warmth = 0;
                    [unroll] for (int j = 0; j < 4; j++)
                    {
                        float3 delta = p - _TorchPositions[j].xyz;
                        warmth += saturate(1.0 - dot(delta, delta) / 22.0) * _TorchPositions[j].w;
                    }
                    half3 tint = _MistColor.rgb * half3(0.60, 0.69, 0.79) +
                        half3(0.43, 0.18, 0.055) * saturate(warmth) * saturate(warmth);
                    scattering += transmittance * alpha * tint;
                    transmittance *= 1.0 - alpha;
                    local += rayOS * stepLength;
                    p += rayWS * stepLength;
                }
                return half4(scattering, 1.0 - transmittance);
            }
            ENDHLSL
        }
    }
}
