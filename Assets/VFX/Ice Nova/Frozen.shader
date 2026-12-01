// Frozen enemy body for the Ice Nova. Below _FrostLine the mesh reads as ice: tinted, with a fresnel rim and crystal
// detail. Above the line the original texture shows. A bright band marks the moving frost front.
Shader "Encounter/Ice Frozen"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _IceTint ("Ice Tint", Color) = (0.55, 0.82, 1, 1)
        _RimColor ("Rim Color (HDR)", Color) = (0.7, 1.4, 2.0, 1)
        _FrostTex ("Frost Crystals", 2D) = "white" {}
        _FrostScale ("Frost Scale", Float) = 1.4
        _FrostLine ("Frost Line World Y", Float) = -10
        _FrostEdge ("Frost Edge Softness", Float) = 0.18
        _Freeze ("Freeze Amount", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
            TEXTURE2D(_FrostTex);  SAMPLER(sampler_FrostTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _IceTint;
                float4 _RimColor;
                float _FrostScale;
                float _FrostLine;
                float _FrostEdge;
                float _Freeze;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Triplanar crystal detail, so the frost has no UV seams on the skinned body.
            float FrostDetail(float3 p, float3 n)
            {
                float3 w = pow(abs(n), 4.0);
                w /= max(w.x + w.y + w.z, 0.0001);
                float r = SAMPLE_TEXTURE2D(_FrostTex, sampler_FrostTex, p.zy * _FrostScale).r * w.x;
                r += SAMPLE_TEXTURE2D(_FrostTex, sampler_FrostTex, p.xz * _FrostScale).r * w.y;
                r += SAMPLE_TEXTURE2D(_FrostTex, sampler_FrostTex, p.xy * _FrostScale).r * w.z;
                return r;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewWS = normalize(GetCameraPositionWS() - input.positionWS);
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;

                // Frost front: a noisy line that climbs the body. Below it is ice.
                float noise = FrostDetail(input.positionWS, normalWS) - 0.5;
                float front = input.positionWS.y + noise * _FrostEdge * 2.0;
                float ice = _Freeze * (1.0 - smoothstep(_FrostLine - _FrostEdge * 0.5, _FrostLine + _FrostEdge * 0.5, front));
                float bandX = (front - _FrostLine) / max(_FrostEdge * 0.6, 0.001);
                float band = exp(-bandX * bandX) * _Freeze;

                float fresnel = pow(1.0 - saturate(dot(normalWS, viewWS)), 2.6);
                float crystal = FrostDetail(input.positionWS * 1.7, normalWS);

                float3 iceColor = lerp(albedo, _IceTint.rgb, 0.92);
                iceColor += crystal * 0.22;
                iceColor += _RimColor.rgb * fresnel * 1.3;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord);
                float ndl = saturate(dot(normalWS, light.direction) * 0.5 + 0.5);
                float3 lit = light.color * light.shadowAttenuation * ndl + SampleSH(normalWS);

                float3 color = lerp(albedo * lit, iceColor * lit * 1.3, ice);
                color += _RimColor.rgb * band * 1.6;
                color += _IceTint.rgb * ice * 0.3;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 ShadowVert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_TARGET { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 DepthFrag() : SV_TARGET { return 0; }
            ENDHLSL
        }
    }
}
