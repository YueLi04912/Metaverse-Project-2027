Shader "Qingming/PostLightSilkScroll"
{
    Properties
    {
        [Header(Ink Outline Depth and Normals)]
        _OutlineColor ("Ink Outline Color", Color) = (0.24, 0.19, 0.15, 1)
        _OutlineOpacity ("Outline Opacity", Range(0, 1)) = 0.45
        _OutlineThickness ("Outline Thickness (px)", Range(0.5, 2.5)) = 1.05
        _DepthSensitivity ("Depth Edge Sensitivity", Range(1, 40)) = 14.0
        _NormalSensitivity ("Normal Crease Sensitivity", Range(0, 6)) = 1.85
        _FadeDistance ("Outline Fade Distance", Range(10, 120)) = 52.0

        [Header(Painterly Pigment Softening)]
        _PainterlySoften ("Painterly Brush Soften", Range(0, 1)) = 0.38
        _SoftenRadius ("Soften Radius (px)", Range(0.5, 3.0)) = 1.45

        [Header(Song Scroll Color and Silk Grain)]
        _SilkGrainTex ("Seamless Silk Grain Texture", 2D) = "white" {}
        _SilkGrainTiling ("Silk Grain Tiling", Range(1, 16)) = 6.5
        _SilkGrainStrength ("Silk Grain Multiply", Range(0, 0.25)) = 0.08
        _WarmPaperTint ("Aged Silk Warm Tint", Color) = (1.02, 0.98, 0.90, 1)
        _ShadowCeladonTint ("Shadow Celadon Tint", Color) = (0.90, 0.94, 0.92, 1)
        _ScrollDesaturate ("Scroll Desaturate", Range(0, 0.5)) = 0.14
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "LightSilkScrollPost"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            TEXTURE2D(_SilkGrainTex);
            SAMPLER(sampler_SilkGrainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineOpacity;
                float _OutlineThickness;
                float _DepthSensitivity;
                float _NormalSensitivity;
                float _FadeDistance;
                float _PainterlySoften;
                float _SoftenRadius;
                float _SilkGrainTiling;
                float _SilkGrainStrength;
                half4 _WarmPaperTint;
                half4 _ShadowCeladonTint;
                float _ScrollDesaturate;
            CBUFFER_END

            float SampleLinearEyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(saturate(uv)), _ZBufferParams);
            }

            half3 SampleBlit(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv)).rgb;
            }

            // Edge-preserving bilateral-like 5-tap painterly soften:
            // smooths harsh 4K photo noise into matte Song mineral pigment while keeping plank seams & edges crisp.
            half3 ComputePainterlySoften(float2 uv, half3 centerCol, float2 texel)
            {
                if (_PainterlySoften <= 0.001)
                    return centerCol;

                float2 stepUV = texel * _SoftenRadius;
                half3 cL = SampleBlit(uv - float2(stepUV.x, 0.0));
                half3 cR = SampleBlit(uv + float2(stepUV.x, 0.0));
                half3 cU = SampleBlit(uv + float2(0.0, stepUV.y));
                half3 cD = SampleBlit(uv - float2(0.0, stepUV.y));

                half wL = exp(-dot(cL - centerCol, cL - centerCol) * 28.0h);
                half wR = exp(-dot(cR - centerCol, cR - centerCol) * 28.0h);
                half wU = exp(-dot(cU - centerCol, cU - centerCol) * 28.0h);
                half wD = exp(-dot(cD - centerCol, cD - centerCol) * 28.0h);

                half3 softened = (centerCol + cL * wL + cR * wR + cU * wU + cD * wD) / (1.0h + wL + wR + wU + wD);
                return lerp(centerCol, softened, (half)_PainterlySoften);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float2 invScreen = 1.0 / max(_ScreenParams.xy, float2(1.0, 1.0));
                half3 sceneCol = SampleBlit(uv);

                // 1) Edge-preserving painterly pigment softening
                half3 col = ComputePainterlySoften(uv, sceneCol, invScreen);

                // 2) Depth + Normal dual-edge ultra-fine sepia ink outline
                float2 off = invScreen * _OutlineThickness;
                float dC = SampleLinearEyeDepth(uv);
                float dL = clamp(SampleLinearEyeDepth(uv - float2(off.x, 0.0)), dC - 5.0, dC + 5.0);
                float dR = clamp(SampleLinearEyeDepth(uv + float2(off.x, 0.0)), dC - 5.0, dC + 5.0);
                float dU = clamp(SampleLinearEyeDepth(uv + float2(0.0, off.y)), dC - 5.0, dC + 5.0);
                float dD = clamp(SampleLinearEyeDepth(uv - float2(0.0, off.y)), dC - 5.0, dC + 5.0);

                float depthLap = abs(dL + dR - 2.0 * dC) + abs(dU + dD - 2.0 * dC);
                float depthMetric = depthLap / max(dC, 0.45);
                float depthEdge = smoothstep(0.04, 0.04 + (1.0 / max(_DepthSensitivity, 1.0)) * 1.15, depthMetric);

                float normalEdge = 0.0;
                if (_NormalSensitivity > 0.001)
                {
                    float3 nL = SampleSceneNormals(saturate(uv - float2(off.x, 0.0)));
                    float3 nR = SampleSceneNormals(saturate(uv + float2(off.x, 0.0)));
                    float3 nU = SampleSceneNormals(saturate(uv + float2(0.0, off.y)));
                    float3 nD = SampleSceneNormals(saturate(uv - float2(0.0, off.y)));
                    float nDiff = length(nL - nR) + length(nU - nD);
                    normalEdge = smoothstep(0.42, 1.25, nDiff * _NormalSensitivity * 0.55);
                }

                float minDepth = min(dC, min(min(dL, dR), min(dU, dD)));
                float distFade = exp(-minDepth * 0.022) * (1.0 - smoothstep(_FadeDistance * 0.65, _FadeDistance, minDepth));
                // Do not outline distant sky dome
                float skyMask = 1.0 - smoothstep(130.0, 165.0, dC);
                float combinedEdge = max(depthEdge, normalEdge * 0.72) * distFade * skyMask;
                half inkAlpha = saturate((half)(combinedEdge * _OutlineOpacity * _OutlineColor.a));

                // 3) Song-dynasty warm paper / celadon shadow color harmonization
                half luma = dot(col, half3(0.299h, 0.587h, 0.114h));
                col = lerp(col, half3(luma, luma, luma), (half)_ScrollDesaturate);
                half3 paperGrade = lerp(_ShadowCeladonTint.rgb, _WarmPaperTint.rgb, smoothstep(0.12h, 0.78h, luma));
                col *= paperGrade;

                // Composite ultra-fine sepia ink outlines
                col = lerp(col, _OutlineColor.rgb, inkAlpha);

                // 4) Screen-space seamless aged silk grain multiply (visible in BOTH Scene View & Game View)
                if (_SilkGrainStrength > 0.001)
                {
                    float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                    float2 grainUV = float2(uv.x * aspect, uv.y) * _SilkGrainTiling;
                    half3 grain = SAMPLE_TEXTURE2D(_SilkGrainTex, sampler_SilkGrainTex, grainUV).rgb;
                    half3 mult = lerp(half3(1.0h, 1.0h, 1.0h), grain, (half)_SilkGrainStrength);
                    col *= mult;
                }

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
