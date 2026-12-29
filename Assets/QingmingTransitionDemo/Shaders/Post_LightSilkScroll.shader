Shader "Qingming/PostLightSilkScroll"
{
    Properties
    {
        [Header(Ink Outline Depth and Normals)]
        _OutlineColor ("Ink Outline Color", Color) = (0.18, 0.14, 0.10, 1)
        _OutlineOpacity ("Outline Opacity", Range(0, 1)) = 0.72
        _OutlineThickness ("Outline Thickness (px)", Range(0.5, 3.0)) = 1.25
        _DepthSensitivity ("Depth Edge Sensitivity", Range(1, 40)) = 18.0
        _NormalSensitivity ("Normal Crease Sensitivity", Range(0, 6)) = 2.6
        _FadeDistance ("Outline Fade Distance", Range(10, 120)) = 60.0

        [Header(Gongbi Painterly Kuwahara Brush)]
        _PainterlySoften ("Painterly Brush Strength", Range(0, 1)) = 0.88
        _SoftenRadius ("Brush Radius (px)", Range(1.0, 8.0)) = 4.5
        _PigmentFlatten ("Mineral Pigment Flatten", Range(0, 1)) = 0.42
        _ToneSteps ("Soft Pigment Bands", Range(3, 16)) = 7.0

        [Header(Song Scroll Color and Silk Grain)]
        _SilkGrainTex ("Seamless Silk Grain Texture", 2D) = "white" {}
        _SilkGrainTiling ("Silk Grain Tiling", Range(1, 16)) = 5.0
        _SilkGrainStrength ("Silk Grain Texture", Range(0, 0.6)) = 0.24
        _WarmPaperTint ("Aged Silk Wash Color", Color) = (0.95, 0.89, 0.76, 1)
        _PaperWashStrength ("Warm Silk Wash Strength", Range(0, 0.6)) = 0.24
        _ShadowLiftColor ("Lifted Sepia Shadow Color", Color) = (0.20, 0.17, 0.14, 1)
        _ShadowLiftStrength ("Shadow Ink Lift", Range(0, 0.6)) = 0.20
        _ScrollDesaturate ("Scroll Desaturate", Range(0, 0.7)) = 0.34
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
                float _PigmentFlatten;
                float _ToneSteps;
                float _SilkGrainTiling;
                float _SilkGrainStrength;
                half4 _WarmPaperTint;
                float _PaperWashStrength;
                half4 _ShadowLiftColor;
                float _ShadowLiftStrength;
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

            // 4-quadrant 3x3 Kuwahara filter (9 samples per quadrant, scalable pixel radius):
            // Turns 4K photorealistic wood/stone grain into crisp flat Song-dynasty gongbi brushstrokes
            // while preserving hard edges like plank seams, railings, and cabin silhouettes.
            half3 ComputeKuwahara(float2 uv, half3 centerCol, float2 invScreen)
            {
                if (_PainterlySoften <= 0.001)
                    return centerCol;

                float2 stepUV = invScreen * (_SoftenRadius * 0.5);

                static const float2 qSign[4] = {
                    float2(-1.0, -1.0),
                    float2( 1.0, -1.0),
                    float2(-1.0,  1.0),
                    float2( 1.0,  1.0)
                };

                half minVar = 1000.0h;
                half3 bestMean = centerCol;

                [unroll]
                for (int q = 0; q < 4; q++)
                {
                    float2 s = qSign[q];
                    half3 sum = half3(0.0h, 0.0h, 0.0h);
                    half3 sq = half3(0.0h, 0.0h, 0.0h);

                    [unroll]
                    for (int iy = 0; iy < 3; iy++)
                    {
                        [unroll]
                        for (int ix = 0; ix < 3; ix++)
                        {
                            float2 o = float2(s.x * (float)ix * stepUV.x, s.y * (float)iy * stepUV.y);
                            half3 c = SampleBlit(uv + o);
                            sum += c;
                            sq += c * c;
                        }
                    }

                    half3 m = sum * (1.0h / 9.0h);
                    half3 v3 = abs(sq * (1.0h / 9.0h) - m * m);
                    half v = v3.r + v3.g + v3.b;
                    if (v < minVar)
                    {
                        minVar = v;
                        bestMean = m;
                    }
                }

                return lerp(centerCol, bestMean, (half)_PainterlySoften);
            }

            // Soft mineral-pigment tone compression:
            // Gently groups photorealistic shading into soft watercolor/gongbi tonal washes
            // without harsh cartoon cel-shading steps.
            half3 ApplyMineralPigmentBands(half3 col)
            {
                if (_PigmentFlatten <= 0.001)
                    return col;

                half luma = max(dot(col, half3(0.299h, 0.587h, 0.114h)), 0.0001h);
                half steps = max((half)_ToneSteps, 3.0h);
                half scaled = luma * steps;
                half bandBase = floor(scaled);
                half fracPart = scaled - bandBase;
                // Soft S-curve inside each band keeps transitions painterly rather than harsh anime steps
                half softBand = (bandBase + smoothstep(0.18h, 0.82h, fracPart)) / steps;
                half targetLuma = lerp(luma, softBand, (half)_PigmentFlatten);
                return col * (targetLuma / luma);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float2 invScreen = 1.0 / max(_ScreenParams.xy, float2(1.0, 1.0));
                half3 sceneCol = SampleBlit(uv);

                // 1) Kuwahara gongbi brushwork + mineral pigment tone grouping
                half3 col = ComputeKuwahara(uv, sceneCol, invScreen);
                col = ApplyMineralPigmentBands(col);

                // 2) Depth + Normal dual-edge gongbi sepia ink outline
                float2 off = invScreen * _OutlineThickness;
                float dC = SampleLinearEyeDepth(uv);
                float dL = clamp(SampleLinearEyeDepth(uv - float2(off.x, 0.0)), dC - 5.0, dC + 5.0);
                float dR = clamp(SampleLinearEyeDepth(uv + float2(off.x, 0.0)), dC - 5.0, dC + 5.0);
                float dU = clamp(SampleLinearEyeDepth(uv + float2(0.0, off.y)), dC - 5.0, dC + 5.0);
                float dD = clamp(SampleLinearEyeDepth(uv - float2(0.0, off.y)), dC - 5.0, dC + 5.0);

                float depthLap = abs(dL + dR - 2.0 * dC) + abs(dU + dD - 2.0 * dC);
                float depthMetric = depthLap / max(dC, 0.4);
                float depthEdge = smoothstep(0.028, 0.028 + (1.0 / max(_DepthSensitivity, 1.0)) * 0.95, depthMetric);

                float normalEdge = 0.0;
                if (_NormalSensitivity > 0.001)
                {
                    float3 nTL = SampleSceneNormals(saturate(uv + float2(-off.x,  off.y)));
                    float3 nBR = SampleSceneNormals(saturate(uv + float2( off.x, -off.y)));
                    float3 nTR = SampleSceneNormals(saturate(uv + float2( off.x,  off.y)));
                    float3 nBL = SampleSceneNormals(saturate(uv + float2(-off.x, -off.y)));
                    float nDiff = length(nTL - nBR) + length(nTR - nBL);
                    normalEdge = smoothstep(0.28, 0.85, nDiff * _NormalSensitivity * 0.5);
                }

                float minDepth = min(dC, min(min(dL, dR), min(dU, dD)));
                float distFade = exp(-minDepth * 0.018) * (1.0 - smoothstep(_FadeDistance * 0.65, _FadeDistance, minDepth));
                float skyMask = 1.0 - smoothstep(130.0, 165.0, dC);
                float combinedEdge = max(depthEdge, normalEdge * 0.85) * distFade * skyMask;
                half inkAlpha = saturate((half)(combinedEdge * _OutlineOpacity * _OutlineColor.a));

                // 3) Song-dynasty aged-silk pigment harmonization
                half luma = dot(col, half3(0.299h, 0.587h, 0.114h));
                col = lerp(col, half3(luma, luma, luma), (half)_ScrollDesaturate);

                col = max(col, _ShadowLiftColor.rgb * (half)_ShadowLiftStrength);
                col = lerp(col, col + _ShadowLiftColor.rgb * 0.35h, (half)_ShadowLiftStrength * (1.0h - smoothstep(0.0h, 0.38h, luma)));

                col = lerp(col, col * _WarmPaperTint.rgb + _WarmPaperTint.rgb * 0.16h, (half)_PaperWashStrength);

                // Composite crisp sepia ink outlines
                col = lerp(col, _OutlineColor.rgb, inkAlpha);

                // 4) Contrast-boosted seamless silk weft paper tooth
                if (_SilkGrainStrength > 0.001)
                {
                    float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                    float2 grainUV = float2(uv.x * aspect, uv.y) * _SilkGrainTiling;
                    half3 grainRaw = SAMPLE_TEXTURE2D(_SilkGrainTex, sampler_SilkGrainTex, grainUV).rgb;
                    half3 grainCentered = saturate(half3(0.5h, 0.5h, 0.5h) + (grainRaw - half3(0.88h, 0.85h, 0.78h)) * 5.2h);
                    half3 grainFactor = lerp(half3(1.0h, 1.0h, 1.0h), grainCentered * 1.15h + half3(0.22h, 0.20h, 0.17h), (half)_SilkGrainStrength);
                    col *= grainFactor;
                }

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
