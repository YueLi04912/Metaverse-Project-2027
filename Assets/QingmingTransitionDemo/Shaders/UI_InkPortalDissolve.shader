Shader "UI/InkPortalDissolve"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _SliceUVTransform ("Slice UV ScaleOffset", Vector) = (1, 1, 0, 0)
        _ScrollAspect ("Scroll Aspect (W/H)", Float) = 4.0
        _PortalProgress ("Portal Dissolve Progress", Range(0, 1)) = 0
        _PortalOriginUV ("Portal Origin Scroll UV", Vector) = (0.55, 0.5, 0, 0)
        _PortalMaxRadius ("Portal Max Radius (Scroll H Units)", Float) = 1.2
        _DiveWarp ("Dive Perspective & Radial Blur", Range(0, 1)) = 0

        _InkRimColor ("Wet Ink Rim Color", Color) = (0.18, 0.15, 0.13, 1)
        _TeaHaloColor ("Wet Tea Halo Color", Color) = (0.76, 0.67, 0.50, 1)
        _NoiseScale ("Ink Fiber Noise Scale", Range(2, 24)) = 9.0
        _RimSoftness ("Rim Softness", Range(0.02, 0.35)) = 0.11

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
            #pragma target 2.0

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float4 _SliceUVTransform;
                float _ScrollAspect;
                float _PortalProgress;
                float4 _PortalOriginUV;
                float _PortalMaxRadius;
                float _DiveWarp;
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
                float aspect = max(_ScrollAspect, 0.5);

                half4 texColor;
                if (diveWarp > 0.001)
                {
                    // Subtle 2.5D perspective foreshortening + 6-tap radial zoom-blur during plunge
                    float2 rel = scrollUV - origin;
                    float radialDist = length(float2(rel.x * aspect, rel.y));

                    // Slight forward-tilt perspective pinch along vertical axis
                    float perspScale = 1.0 - rel.y * diveWarp * 0.22;
                    float2 tiltedRel = rel * float2(1.0 + (1.0 - perspScale) * 0.35, perspScale);

                    // Radial directional blur outward from the focal hotspot (keeps center crisp)
                    float blurAmp = diveWarp * smoothstep(0.05, 0.65, radialDist) * 0.022;
                    half4 accum = half4(0.0, 0.0, 0.0, 0.0);
                    float weightSum = 0.0;

                    for (int s = 0; s < 6; s++)
                    {
                        float t = (float)s / 5.0;
                        float w = 1.0 - t * 0.38;
                        float2 warpedScrollUV = origin + tiltedRel * (1.0 - t * blurAmp * 3.5);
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

                // If only diving (no portal dissolve yet), return warped painting directly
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

                // Painting-anchored aspect-corrected distance so the ink hole scales naturally with the scroll
                float2 delta = float2((scrollUV.x - origin.x) * aspect, scrollUV.y - origin.y);
                float maxRadius = max(_PortalMaxRadius, 0.05);
                float normDist = length(delta) / maxRadius;

                float2 noiseUV = delta * _NoiseScale;
                float2 warp = float2(
                    Fbm4(noiseUV + float2(3.1, 7.4)),
                    Fbm4(noiseUV + float2(11.7, 2.3))
                ) - 0.5;
                float fbm = Fbm4(noiseUV + warp * 1.12);
                float fiberStreak = (ValueNoise(float2(delta.x * 16.0, delta.y * 88.0)) - 0.5) * 0.10;

                float field = normDist + (fbm - 0.5) * 0.34 + fiberStreak;
                float softness = max(_RimSoftness, 0.02);
                float holeRadius = lerp(-0.24 - softness, 1.24 + softness, portalProgress);

                // Survival alpha: 0 inside dissolved hole (live 3D shines straight through!), 1 outside
                float survivalMask = smoothstep(holeRadius - softness * 0.45, holeRadius + softness * 0.45, field);

                // Wet Xuan-paper cut rim: dark sumi stain right along edge + warm tea halo fading into untouched silk
                float edgeFadeActive = sin(portalProgress * 3.14159265);
                float sumiRim = exp(-pow((field - (holeRadius + softness * 0.12)) / (softness * 0.42), 2.0));
                float teaHalo = (1.0 - smoothstep(holeRadius, holeRadius + softness * 2.1, field))
                    * smoothstep(holeRadius - softness * 0.35, holeRadius + softness * 0.15, field);

                half3 rgb = texColor.rgb;
                rgb = lerp(rgb, _TeaHaloColor.rgb, saturate(teaHalo * 0.62 * edgeFadeActive));
                rgb = lerp(rgb, _InkRimColor.rgb, saturate(sumiRim * 0.80 * (0.35 + 0.65 * edgeFadeActive)));

                // Guarantee 100% transparent screen when _PortalProgress == 1.0
                float clearAll = 1.0 - smoothstep(0.96, 1.0, portalProgress);
                half finalAlpha = texColor.a * survivalMask * clearAll;

                // Subtle soft outer translucent rim feather inside the cut lip for silky blending over 3D
                float softRimLip = sumiRim * 0.24 * edgeFadeActive * clearAll;
                finalAlpha = saturate(max(finalAlpha, softRimLip));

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
