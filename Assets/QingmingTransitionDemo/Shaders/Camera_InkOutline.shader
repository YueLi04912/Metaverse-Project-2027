Shader "Qingming/CameraInkOutline"
{
    Properties
    {
        _OutlineColor ("Ink Outline Color", Color) = (0.23, 0.19, 0.15, 1)
        _OutlineOpacity ("Outline Opacity", Range(0, 1)) = 0.42
        _OutlineThickness ("Outline Thickness (px)", Range(0.5, 2.5)) = 0.95
        _DepthSensitivity ("Depth Sensitivity", Range(1, 40)) = 14.0
        _FadeDistance ("Distance Fade", Range(15, 120)) = 55.0

        // AAA Optical Transition Bridge uniforms (driven by ScrollTransitionController)
        _TransitionBlur ("3D Radial Speed Blur", Range(0, 1)) = 0
        _TransitionVeil ("Golden Xuan-Paper Mist Veil", Range(0, 1)) = 0
        _OutlineEmphasis ("Painterly Brush Emphasis", Range(0, 1)) = 0
        _VeilColor ("Transition Veil Color", Color) = (0.92, 0.87, 0.76, 1)
        _BlurCenterUV ("Radial Blur Center UV", Vector) = (0.5, 0.5, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+100"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "CameraInkOutlineAndOpticalBridge"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineOpacity;
                float _OutlineThickness;
                float _DepthSensitivity;
                float _FadeDistance;
                float _TransitionBlur;
                float _TransitionVeil;
                float _OutlineEmphasis;
                half4 _VeilColor;
                float4 _BlurCenterUV;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            float SampleLinearDepthClamped(float2 uv)
            {
                float raw = SampleSceneDepth(saturate(uv));
                return LinearEyeDepth(raw, _ZBufferParams);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float blur = saturate(_TransitionBlur);
                float veil = saturate(_TransitionVeil);
                float emphasis = saturate(_OutlineEmphasis);

                // Dynamic brush thickness: bolder painterly strokes when emerging from the scroll,
                // relaxing gracefully down to ultra-fine Light-Silk lines once landed.
                float activeThickness = _OutlineThickness * lerp(1.0, 1.85, emphasis);
                float activeOpacity = _OutlineOpacity * lerp(1.0, 1.75, emphasis);

                float2 texel = activeThickness / max(_ScreenParams.xy, float2(1.0, 1.0));
                float dC = SampleLinearDepthClamped(screenUV);
                float dL = clamp(SampleLinearDepthClamped(screenUV - float2(texel.x, 0.0)), dC - 6.0, dC + 6.0);
                float dR = clamp(SampleLinearDepthClamped(screenUV + float2(texel.x, 0.0)), dC - 6.0, dC + 6.0);
                float dU = clamp(SampleLinearDepthClamped(screenUV + float2(0.0, texel.y)), dC - 6.0, dC + 6.0);
                float dD = clamp(SampleLinearDepthClamped(screenUV - float2(0.0, texel.y)), dC - 6.0, dC + 6.0);

                float laplacian = abs(dL + dR - 2.0 * dC) + abs(dU + dD - 2.0 * dC);
                float edgeMetric = laplacian / max(dC, 0.5);
                float edgeMask = smoothstep(0.042, 0.042 + (1.0 / max(_DepthSensitivity, 1.0)) * 1.12, edgeMetric);

                float minDepth = min(dC, min(min(dL, dR), min(dU, dD)));
                float distFade = exp(-minDepth * 0.025) * (1.0 - smoothstep(_FadeDistance * 0.65, _FadeDistance, minDepth));
                half inkAlpha = saturate(edgeMask * distFade * activeOpacity * _OutlineColor.a);

                // Fast path during regular 3D exploration: pure ultra-fine ink outline only
                if (blur <= 0.002 && veil <= 0.002)
                {
                    return half4(_OutlineColor.rgb, inkAlpha);
                }

                // Transition Optical Bridge:
                // 1) Synchronized 6-tap radial zoom-blur on opaque 3D scene matching the 2D dive momentum
                half3 sceneRgb;
                if (blur > 0.002)
                {
                    float2 center = saturate(_BlurCenterUV.xy);
                    float2 dir = screenUV - center;
                    float dist = length(dir);
                    float stepStrength = blur * smoothstep(0.04, 0.65, dist) * 0.055;
                    half3 accum = half3(0.0, 0.0, 0.0);
                    float wSum = 0.0;
                    for (int s = 0; s < 6; s++)
                    {
                        float t = (float)s / 5.0;
                        float w = 1.0 - t * 0.42;
                        float2 sampleUV = saturate(center + dir * (1.0 - t * stepStrength));
                        accum += SampleSceneColor(sampleUV) * w;
                        wSum += w;
                    }
                    sceneRgb = accum / max(wSum, 0.0001);
                }
                else
                {
                    sceneRgb = SampleSceneColor(screenUV);
                }

                // 2) Composite painterly ink outlines & luminous golden Xuan-paper mist veil
                half3 composited = lerp(sceneRgb, _OutlineColor.rgb, inkAlpha);
                float veilAlpha = smoothstep(0.0, 1.0, veil) * 0.86;
                composited = lerp(composited, _VeilColor.rgb, veilAlpha);

                // Subtle soft radial edge vignette focusing attention toward the emerging landmark
                float edgeVig = smoothstep(0.28, 0.90, length(screenUV - 0.5)) * (blur * 0.28);
                composited = lerp(composited, _OutlineColor.rgb * 1.15, saturate(edgeVig));

                half outAlpha = saturate(max(inkAlpha, max(smoothstep(0.0, 0.18, blur) * 0.96, smoothstep(0.0, 0.18, veil) * 0.96)));
                return half4(composited, outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
