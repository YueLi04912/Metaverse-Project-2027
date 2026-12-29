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
        _PainterlySoften ("Painterly Brush Strength", Range(0, 1)) = 0.65
        _SoftenRadius ("Brush Radius (px)", Range(1.0, 4.0)) = 2.2

        [Header(Song Scroll Color and Silk Grain)]
        _SilkGrainTex ("Seamless Silk Grain Texture", 2D) = "white" {}
        _SilkGrainTiling ("Silk Grain Tiling", Range(1, 16)) = 5.5
        _SilkGrainStrength ("Silk Grain Texture", Range(0, 0.5)) = 0.18
        _WarmPaperTint ("Aged Silk Wash Color", Color) = (0.94, 0.88, 0.75, 1)
        _PaperWashStrength ("Warm Silk Wash Strength", Range(0, 0.5)) = 0.16
        _ShadowLiftColor ("Lifted Sepia Shadow Color", Color) = (0.16, 0.14, 0.11, 1)
        _ShadowLiftStrength ("Shadow Ink Lift", Range(0, 0.5)) = 0.14
        _ScrollDesaturate ("Scroll Desaturate", Range(0, 0.7)) = 0.28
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

            // Compact 4-quadrant Kuwahara painterly filter:
            // Converts photorealistic 4K surface noise into flat, crisp Song-dynasty gongbi brushstrokes
            // while preserving sharp plank seams, railings, and architectural silhouettes.
            half3 ComputeKuwahara(float2 uv, half3 centerCol, float2 invScreen)
            {
                if (_PainterlySoften <= 0.001)
                    return centerCol;

                float2 r = invScreen * _SoftenRadius;

                half3 mean[4];
                half3 sqSum[4];
                [unroll]
                for (int q = 0; q < 4; q++)
                {
                    mean[q] = half3(0.0h, 0.0h, 0.0h);
                    sqSum[q] = half3(0.0h, 0.0h, 0.0h);
                }

                static const float2 qSign[4] = {
                    float2(-1.0, -1.0),
                    float2( 1.0, -1.0),
                    float2(-1.0,  1.0),
                    float2( 1.0,  1.0)
                };

                [unroll]
                for (int q = 0; q < 4; q++)
                {
                    float2 s = qSign[q];
                    half3 c0 = SampleBlit(uv + float2(0.0, 0.0));
                    half3 c1 = SampleBlit(uv + float2(s.x * r.x * 0.5, 0.0));
                    half3 c2 = SampleBlit(uv + float2(0.0, s.y * r.y * 0.5));
                    half3 c3 = SampleBlit(uv + float2(s.x * r.x, s.y * r.y * 0.5));
                    half3 c4 = SampleBlit(uv + float2(s.x * r.x * 0.5, s.y * r.y));
                    half3 c5 = SampleBlit(uv + float2(s.x * r.x, s.y * r.y));

                    half3 m = (c0 + c1 + c2 + c3 + c4 + c5) * (1.0h / 6.0h);
                    half3 sq = (c0 * c0 + c1 * c1 + c2 * c2 + c3 * c3 + c4 * c4 + c5 * c5) * (1.0h / 6.0h);
                    mean[q] = m;
                    sqSum[q] = abs(sq - m * m);
                }

                half minVar = 1000.0h;
                half3 bestMean = centerCol;
                [unroll]
                for (int q = 0; q < 4; q++)
                {
                    half v = sqSum[q].r + sqSum[q].g + sqSum[q].b;
                    if (v < minVar)
                    {
                        minVar = v;
                        bestMean = mean[q];
                    }
                }

                return lerp(centerCol, bestMean, (half)_PainterlySoften);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float2 invScreen = 1.0 / max(_ScreenParams.xy, float2(1.0, 1.0));
                half3 sceneCol = SampleBlit(uv);

                // 1) Kuwahara painterly brushwork pass
                half3 col = ComputeKuwahara(uv, sceneCol, invScreen);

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

                // 3) Song-dynasty aged-silk pigment harmonization (desaturate + lifted sepia shadows + warm paper wash)
                half luma = dot(col, half3(0.299h, 0.587h, 0.114h));
                col = lerp(col, half3(luma, luma, luma), (half)_ScrollDesaturate);

                // Lift harsh PBR blacks slightly into warm ink-sepia
                col = max(col, _ShadowLiftColor.rgb * (half)_ShadowLiftStrength);
                col = lerp(col, col + _ShadowLiftColor.rgb * 0.35h, (half)_ShadowLiftStrength * (1.0h - smoothstep(0.0h, 0.35h, luma)));

                // Gentle warm aged-silk wash across highlights & midtones
                col = lerp(col, col * _WarmPaperTint.rgb + _WarmPaperTint.rgb * 0.12h, (half)_PaperWashStrength);

                // Composite crisp sepia ink outlines
                col = lerp(col, _OutlineColor.rgb, inkAlpha);

                // 4) Contrast-normalized silk weft grain (clearly visible paper tooth in Scene & Game view)
                if (_SilkGrainStrength > 0.001)
                {
                    float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                    float2 grainUV = float2(uv.x * aspect, uv.y) * _SilkGrainTiling;
                    half3 grainRaw = SAMPLE_TEXTURE2D(_SilkGrainTex, sampler_SilkGrainTex, grainUV).rgb;
                    // Amplify subtle silk-weft variation around neutral paper brightness
                    half3 grainCentered = saturate(half3(0.5h, 0.5h, 0.5h) + (grainRaw - half3(0.88h, 0.85h, 0.78h)) * 4.2h);
                    half3 grainFactor = lerp(half3(1.0h, 1.0h, 1.0h), grainCentered * 1.15h + half3(0.25h, 0.23h, 0.19h), (half)_SilkGrainStrength);
                    col *= grainFactor;
                }

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
