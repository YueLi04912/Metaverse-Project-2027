Shader "Qingming/CameraInkOutline"
{
    Properties
    {
        _OutlineColor ("Ink Outline Color", Color) = (0.23, 0.19, 0.15, 1)
        _OutlineOpacity ("Outline Opacity", Range(0, 1)) = 0.42
        _OutlineThickness ("Outline Thickness (px)", Range(0.5, 2.5)) = 0.95
        _DepthSensitivity ("Depth Sensitivity", Range(1, 40)) = 14.0
        _FadeDistance ("Distance Fade", Range(15, 120)) = 55.0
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
            Name "CameraInkOutline"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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
                if (_OutlineOpacity <= 0.001)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float2 texel = _OutlineThickness / max(_ScreenParams.xy, float2(1.0, 1.0));

                float dC = SampleLinearDepthClamped(screenUV);
                float dL = clamp(SampleLinearDepthClamped(screenUV - float2(texel.x, 0.0)), dC - 6.0, dC + 6.0);
                float dR = clamp(SampleLinearDepthClamped(screenUV + float2(texel.x, 0.0)), dC - 6.0, dC + 6.0);
                float dU = clamp(SampleLinearDepthClamped(screenUV + float2(0.0, texel.y)), dC - 6.0, dC + 6.0);
                float dD = clamp(SampleLinearDepthClamped(screenUV - float2(0.0, texel.y)), dC - 6.0, dC + 6.0);

                // Second-order depth Laplacian: ignores flat angled ground/bridge slopes, highlights true silhouettes
                float laplacian = abs(dL + dR - 2.0 * dC) + abs(dU + dD - 2.0 * dC);
                float edgeMetric = laplacian / max(dC, 0.5);
                float edgeMask = smoothstep(0.045, 0.045 + (1.0 / max(_DepthSensitivity, 1.0)) * 1.15, edgeMetric);

                // Exponential ink fade with distance so far silk fog stays clean and painterly
                float minDepth = min(dC, min(min(dL, dR), min(dU, dD)));
                float distFade = exp(-minDepth * 0.026) * (1.0 - smoothstep(_FadeDistance * 0.65, _FadeDistance, minDepth));

                half alpha = saturate(edgeMask * distFade * _OutlineOpacity * _OutlineColor.a);
                return half4(_OutlineColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
