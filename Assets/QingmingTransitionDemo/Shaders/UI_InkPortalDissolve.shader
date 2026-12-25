Shader "UI/InkPortalDissolve"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _SliceUVTransform ("Slice UV ScaleOffset", Vector) = (1, 1, 0, 0)
        _ScrollAspect ("Scroll Aspect (W/H)", Float) = 4.0
        _ScreenAspect ("Screen Aspect (W/H)", Float) = 1.7778
        _PortalProgress ("Portal Dissolve Progress", Range(0, 1)) = 0
        _PortalOriginUV ("Portal Origin Scroll UV", Vector) = (0.55, 0.5, 0, 0)
        _PortalOriginScreenUV ("Portal Origin Screen UV", Vector) = (0.5, 0.5, 0, 0)
        _DiveWarp ("Dive Perspective & Radial Blur", Range(0, 1)) = 0

        _MistVeilColor ("Inner Xuan-Paper Glow", Color) = (0.94, 0.89, 0.78, 1)
        _InkRimColor ("Wet Ink Rim Color", Color) = (0.20, 0.16, 0.13, 1)
        _TeaHaloColor ("Wet Tea Halo Color", Color) = (0.76, 0.66, 0.48, 1)
        _NoiseScale ("Ink Fiber Noise Scale", Range(2, 24)) = 6.5
        _RimSoftness ("Rim Feather Softness", Range(0.08, 0.55)) = 0.28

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
            Name "InkPortalDissolve"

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

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float4 _SliceUVTransform;
                float _ScrollAspect;
                float _ScreenAspect;
                float _PortalProgress;
                float4 _PortalOriginUV;
                float4 _PortalOriginScreenUV;
                float _DiveWarp;
                half4 _MistVeilColor;
                half4 _InkRimColor;
                half4 _TeaHaloColor;
                float _NoiseScale;
                float _RimSoftness;
                float4 _ClipRect;
            CBUFFER_END

            float Get2DClipping(float2 position, float4 clipRect)
            {
                float2 inside = step(clipRect.xy, position.xy) * step(position.xy, clipRect.zw);
                return inside.x * inside.y;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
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

            float Fbm4(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.5;
                float2 shift = float2(17.13, 31.71);
                float2x2 rot = float2x2(0.80, 0.60, -0.60, 0.80);

                for (int i = 0; i < 4; i++)
                {
                    value += amplitude * ValueNoise(p);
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
                half portalProgress = saturate(_PortalProgress);
                half diveWarp = saturate(_DiveWarp);

                // Fast path during idle 2D browsing: single sample, zero extra cost
                if (portalProgress <= 0.0001 && diveWarp <= 0.001)
                {
                    half4 idleColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.texcoord) * input.color;
                    #ifdef UNITY_UI_CLIP_RECT
                        idleColor.a *= Get2DClipping(input.worldPosition.xy, _ClipRect);
                    #endif
                    #ifdef UNITY_UI_ALPHACLIP
                        clip(idleColor.a - 0.001);
                    #endif
                    return idleColor;
                }

                float2 sliceScale = max(_SliceUVTransform.xy, float2(0.0001, 0.0001));
                float2 sliceOffset = _SliceUVTransform.zw;
                float2 scrollUV = input.texcoord * sliceScale + sliceOffset;
                float2 origin = _PortalOriginUV.xy;
                float scrollAspect = max(_ScrollAspect, 0.5);
                float screenAspect = max(_ScreenAspect, 0.25);

                half4 texColor;
                if (diveWarp > 0.001)
                {
                    // Subtle 2.5D forward tilt + 8-tap radial motion blur synced with 3D camera rush
                    float2 rel = scrollUV - origin;
                    float radialDist = length(float2(rel.x * scrollAspect, rel.y));

                    float perspScale = 1.0 - rel.y * diveWarp * 0.24;
                    float2 tiltedRel = rel * float2(1.0 + (1.0 - perspScale) * 0.36, perspScale);

                    float blurAmp = diveWarp * smoothstep(0.03, 0.60, radialDist) * 0.032;
                    half4 accum = half4(0.0, 0.0, 0.0, 0.0);
                    float weightSum = 0.0;

                    for (int s = 0; s < 8; s++)
                    {
                        float t = (float)s / 7.0;
                        float w = 1.0 - t * 0.42;
                        float2 warpedScrollUV = origin + tiltedRel * (1.0 - t * blurAmp * 3.6);
                        float2 localUV = saturate((warpedScrollUV - sliceOffset) / sliceScale);
                        accum += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, localUV) * w;
                        weightSum += w;
                    }
                    texColor = (accum / max(weightSum, 0.0001)) * input.color;
                }
                else
                {
                    texColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.texcoord) * input.color;
                }

                if (portalProgress <= 0.0001)
                {
                    #ifdef UNITY_UI_CLIP_RECT
                        texColor.a *= Get2DClipping(input.worldPosition.xy, _ClipRect);
                    #endif
                    #ifdef UNITY_UI_ALPHACLIP
                        clip(texColor.a - 0.001);
                    #endif
                    return texColor;
                }

                // SCREEN-SPACE normalized distance (constant speed regardless of scroll zoom — zero jump-cut snap!)
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float2 sOrigin = saturate(_PortalOriginScreenUV.xy);
                float2 sDelta = float2((screenUV.x - sOrigin.x) * screenAspect, screenUV.y - sOrigin.y);
                float2 c0 = (float2(0.0, 0.0) - sOrigin) * float2(screenAspect, 1.0);
                float2 c1 = (float2(1.0, 0.0) - sOrigin) * float2(screenAspect, 1.0);
                float2 c2 = (float2(0.0, 1.0) - sOrigin) * float2(screenAspect, 1.0);
                float2 c3 = (float2(1.0, 1.0) - sOrigin) * float2(screenAspect, 1.0);
                float maxScreenDist = max(max(length(c0), length(c1)), max(length(c2), length(c3)));
                float normDist = length(sDelta) / max(maxScreenDist, 0.0001);

                // Organic silk-fiber noise anchored to screen-aspect space with gentle capillary creep
                float creep = _Time.y * 0.14;
                float2 noiseUV = sDelta * _NoiseScale;
                float2 warp = float2(
                    Fbm4(noiseUV + float2(3.1 + creep * 0.3, 7.4 - creep * 0.2)),
                    Fbm4(noiseUV + float2(11.7 - creep * 0.2, 2.3 + creep * 0.3))
                ) - 0.5;
                float fbm = Fbm4(noiseUV + warp * 1.15);
                float fiberStreak = (ValueNoise(float2(sDelta.x * 16.0, sDelta.y * 90.0)) - 0.5) * 0.08;

                float field = normDist + (fbm - 0.5) * 0.28 + fiberStreak;
                float softness = max(_RimSoftness, 0.08);

                // Linear perceived screen-radius sweep with zero dead-zone stall!
                float holeRadius = lerp(-softness * 0.55, 1.16 + softness * 0.85, portalProgress);

                // Wide painterly feathered dissolve (never a hard binary hole!)
                float survivalMask = smoothstep(holeRadius - softness * 0.65, holeRadius + softness * 0.65, field);

                // Multi-layer chromatic optical bridge along the dissolving perimeter:
                // 1) Warm sunlit Xuan-paper mist glow right inside the opening lip
                // 2) Subtle tea-soaked silk halo bleeding outward into the untouched 2D scroll
                // 3) Restrained dark sumi water-stain line right on the transition ridge
                float activeBell = sin(portalProgress * 3.14159265);
                float paperGlow = exp(-pow((field - (holeRadius - softness * 0.08)) / (softness * 0.72), 2.0));
                float sumiLine = exp(-pow((field - (holeRadius + softness * 0.22)) / (softness * 0.30), 2.0));
                float teaHalo = (1.0 - smoothstep(holeRadius, holeRadius + softness * 1.85, field))
                    * smoothstep(holeRadius - softness * 0.35, holeRadius + softness * 0.25, field);

                half3 rgb = texColor.rgb;
                rgb = lerp(rgb, _TeaHaloColor.rgb, saturate(teaHalo * 0.58 * activeBell));
                rgb = lerp(rgb, _InkRimColor.rgb, saturate(sumiLine * 0.56 * activeBell));
                rgb = lerp(rgb, _MistVeilColor.rgb, saturate(paperGlow * 0.68 * activeBell));

                // Guarantee 100% transparent screen as progress reaches 1.0
                float clearAll = 1.0 - smoothstep(0.92, 1.0, portalProgress);
                half glowLipAlpha = paperGlow * 0.42 * activeBell * clearAll;
                half finalAlpha = saturate(max(texColor.a * survivalMask * clearAll, glowLipAlpha));

                half4 finalColor = half4(rgb, finalAlpha);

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
