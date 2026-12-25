Shader "UI/InkWashTransition"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _Progress ("Transition Progress", Range(0, 1)) = 0
        _OriginUV ("Origin UV", Vector) = (0.5, 0.5, 0, 0)
        _InkColor ("Ink Color", Color) = (0.1686, 0.1569, 0.1490, 1)
        _EdgeColor ("Edge Color", Color) = (0.7216, 0.6392, 0.4941, 1)
        _NoiseScale ("Noise Scale", Range(1, 20)) = 6.5
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.4)) = 0.12
        _AspectRatio ("Aspect Ratio (W/H)", Float) = 1.7778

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
            Name "InkWashTransition"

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
                float _Progress;
                float4 _OriginUV;
                half4 _InkColor;
                half4 _EdgeColor;
                float _NoiseScale;
                float _EdgeSoftness;
                float _AspectRatio;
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
                half progress = saturate(_Progress);
                if (progress <= 0.0001)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                float2 uv = input.texcoord;
                float aspect = max(_AspectRatio, 0.25);
                float2 origin = saturate(_OriginUV.xy);

                float2 delta = uv - origin;
                delta.x *= aspect;
                float dist = length(delta);

                float2 c0 = (float2(0.0, 0.0) - origin) * float2(aspect, 1.0);
                float2 c1 = (float2(1.0, 0.0) - origin) * float2(aspect, 1.0);
                float2 c2 = (float2(0.0, 1.0) - origin) * float2(aspect, 1.0);
                float2 c3 = (float2(1.0, 1.0) - origin) * float2(aspect, 1.0);
                float maxDist = max(max(length(c0), length(c1)), max(length(c2), length(c3)));
                float normDist = dist / max(maxDist, 0.0001);

                // Domain-warped 4-octave fBm for organic sumi-ink seepage on silk
                float2 noiseUV = float2(uv.x * aspect, uv.y) * _NoiseScale;
                float2 warp = float2(
                    Fbm4(noiseUV + float2(3.1, 7.4)),
                    Fbm4(noiseUV + float2(11.7, 2.3))
                ) - 0.5;
                float n = Fbm4(noiseUV + warp * 1.15);
                float fineGrain = ValueNoise(noiseUV * 5.2 + warp * 2.0);

                float field = normDist + (n - 0.5) * 0.36 + (fineGrain - 0.5) * 0.06;

                float softness = max(_EdgeSoftness, 0.01);
                float threshold = lerp(-0.22 - softness, 1.22 + softness, progress);

                // Inside the expanding ink boundary
                float inkAlpha = 1.0 - smoothstep(threshold - softness, threshold + softness, field);

                // Tea-sepia wet-ink bleed halo along the advancing perimeter
                float edgeBand = 1.0 - smoothstep(0.0, softness * 2.1, abs(field - threshold));
                float coreInk = 1.0 - smoothstep(threshold - softness * 1.65, threshold - softness * 0.05, field);

                // Subtle aged-paper mottling inside opaque ink so it feels painted, not flat
                half3 mottleTint = lerp(_InkColor.rgb * 0.88, _InkColor.rgb * 1.18, saturate(n * 0.85 + fineGrain * 0.25));
                half3 rgb = lerp(_EdgeColor.rgb, mottleTint, saturate(coreInk));
                rgb = lerp(rgb, _EdgeColor.rgb * 0.96, edgeBand * 0.28 * (1.0 - smoothstep(0.92, 1.0, progress)));

                // Guarantee 100% opaque coverage at _Progress == 1 with zero light leak
                float fullCover = smoothstep(0.96, 1.0, progress);
                inkAlpha = lerp(inkAlpha, 1.0, fullCover);
                rgb = lerp(rgb, mottleTint, fullCover);

                half4 texColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                half4 finalColor = half4(rgb * input.color.rgb * texColor.rgb, inkAlpha * input.color.a);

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
