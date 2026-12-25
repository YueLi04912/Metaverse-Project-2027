Shader "UI/RippleLayerSwap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _RevealProgress ("Reveal Progress", Range(0, 1)) = 0
        _CenterUV ("Ripple Center UV", Vector) = (0.5, 0.5, 0, 0)
        _RippleColor ("Ink Ripple Color", Color) = (0.36, 0.31, 0.25, 0.85)
        _RippleWidth ("Ripple Ring Width", Range(0.02, 0.3)) = 0.10
        _NoiseScale ("Noise Scale", Range(1, 20)) = 7.0
        _Softness ("Edge Softness", Range(0.01, 0.3)) = 0.08
        _PatchScrollUVRect ("Patch Scroll UV (CenterXY, SizeZW)", Vector) = (0.5, 0.5, 0.08, 0.31)
        _ScrollAspect ("Scroll Aspect (W/H)", Float) = 4.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "RippleLayerSwap"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // Global screen-space portal dissolve uniforms driven by ScrollMapViewer
            float _QingmingPortalActive;
            float _QingmingPortalProgress;
            float4 _QingmingPortalParams; // xy = originScreenUV, z = screenAspect, w = rimSoftness

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _RevealProgress;
                float4 _CenterUV;
                half4 _RippleColor;
                float _RippleWidth;
                float _NoiseScale;
                float _Softness;
                float4 _PatchScrollUVRect;
                float _ScrollAspect;
                float4 _ClipRect;
            CBUFFER_END

            float Get2DClipping(float2 position, float4 clipRect)
            {
                float2 inside = step(clipRect.xy, position.xy) * step(position.xy, clipRect.zw);
                return inside.x * inside.y;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm3(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.5;
                float2x2 rot = float2x2(0.80, 0.60, -0.60, 0.80);

                for (int i = 0; i < 3; i++)
                {
                    value += amplitude * ValueNoise(p);
                    p = mul(rot, p) * 2.05 + float2(9.2, 5.7);
                    amplitude *= 0.5;
                }
                return value;
            }

            float PortalHash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float PortalValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = PortalHash21(i);
                float b = PortalHash21(i + float2(1.0, 0.0));
                float c = PortalHash21(i + float2(0.0, 1.0));
                float d = PortalHash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float PortalFbm4(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.5;
                float2 shift = float2(17.13, 31.71);
                float2x2 rot = float2x2(0.80, 0.60, -0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    value += amplitude * PortalValueNoise(p);
                    p = mul(rot, p) * 2.03 + shift;
                    amplitude *= 0.5;
                }
                return value;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.worldPosition = input.positionOS;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.texcoord = TRANSFORM_TEX(input.texcoord, _MainTex);
                output.color = input.color * _Color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half progress = saturate(_RevealProgress);
                if (progress <= 0.0001)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                float2 uv = input.texcoord;
                float dist = length(uv - _CenterUV.xy) * 1.4142;

                float n = Fbm3(uv * _NoiseScale);
                float field = dist + (n - 0.5) * 0.22;

                float softness = max(_Softness, 0.01);
                float radius = lerp(-0.18 - softness, 1.25 + softness, progress);

                float revealMask = 1.0 - smoothstep(radius - softness, radius + softness, field);
                revealMask = lerp(revealMask, 1.0, smoothstep(0.95, 1.0, progress));

                half4 texColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * input.color;

                float ringFade = sin(progress * 3.14159265) * (1.0 - smoothstep(0.82, 1.0, progress));
                float ringWidth = max(_RippleWidth, 0.02);
                float rippleRing = exp(-pow((field - radius) / ringWidth, 2.0)) * ringFade;
                float ringAlpha = rippleRing * _RippleColor.a;

                half3 rgb = lerp(texColor.rgb, _RippleColor.rgb, saturate(ringAlpha));
                half alpha = saturate(max(texColor.a * revealMask, ringAlpha * 0.85));

                // Match UI/InkPortalDissolve screen-space portal opening precisely
                if (_QingmingPortalActive > 0.5 && _QingmingPortalProgress > 0.0001)
                {
                    float pProg = saturate(_QingmingPortalProgress);
                    float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                    float2 sOrigin = saturate(_QingmingPortalParams.xy);
                    float sAspect = max(_QingmingPortalParams.z, 0.25);
                    float rimSoft = max(_QingmingPortalParams.w, 0.08);

                    float2 sDelta = float2((screenUV.x - sOrigin.x) * sAspect, screenUV.y - sOrigin.y);
                    float2 c0 = (float2(0.0, 0.0) - sOrigin) * float2(sAspect, 1.0);
                    float2 c1 = (float2(1.0, 0.0) - sOrigin) * float2(sAspect, 1.0);
                    float2 c2 = (float2(0.0, 1.0) - sOrigin) * float2(sAspect, 1.0);
                    float2 c3 = (float2(1.0, 1.0) - sOrigin) * float2(sAspect, 1.0);
                    float maxScreenDist = max(max(length(c0), length(c1)), max(length(c2), length(c3)));

                    float creep = _Time.y * 0.14;
                    float2 pNoiseUV = sDelta * 6.5;
                    float2 pWarp = float2(
                        PortalFbm4(pNoiseUV + float2(3.1 + creep * 0.3, 7.4 - creep * 0.2)),
                        PortalFbm4(pNoiseUV + float2(11.7 - creep * 0.2, 2.3 + creep * 0.3))
                    ) - 0.5;
                    float pFbm = PortalFbm4(pNoiseUV + pWarp * 1.15);
                    float pFiber = (PortalValueNoise(float2(sDelta.x * 16.0, sDelta.y * 90.0)) - 0.5) * 0.08;
                    float pField = (length(sDelta) / max(maxScreenDist, 0.0001)) + (pFbm - 0.5) * 0.28 + pFiber;

                    float holeRadius = lerp(-rimSoft * 0.55, 1.16 + rimSoft * 0.85, pProg);
                    float survival = smoothstep(holeRadius - rimSoft * 0.65, holeRadius + rimSoft * 0.65, pField);
                    float activeBell = sin(pProg * 3.14159265);
                    float paperGlow = exp(-pow((pField - (holeRadius - rimSoft * 0.08)) / (rimSoft * 0.72), 2.0));
                    rgb = lerp(rgb, half3(0.94, 0.89, 0.78), saturate(paperGlow * 0.62 * activeBell));
                    alpha *= survival * (1.0 - smoothstep(0.92, 1.0, pProg));
                }

                half4 finalColor = half4(rgb, alpha);

                #ifdef UNITY_UI_CLIP_RECT
                    finalColor.a *= Get2DClipping(input.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                    clip(finalColor.a - 0.001);
                #endif

                return finalColor;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
