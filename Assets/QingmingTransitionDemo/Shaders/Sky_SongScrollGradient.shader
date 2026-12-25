Shader "Qingming/SongScrollSkyDome"
{
    Properties
    {
        _ZenithColor ("Celadon Zenith Color", Color) = (0.69, 0.75, 0.73, 1)
        _HorizonColor ("Warm Silk Horizon Color", Color) = (0.91, 0.85, 0.72, 1)
        _GroundColor ("Warm Fog Base Color", Color) = (0.83, 0.77, 0.65, 1)
        _SunGlowColor ("Afternoon Sun Glow", Color) = (1.0, 0.93, 0.78, 1)
        _SunDirection ("Sun Direction", Vector) = (0.58, 0.42, 0.69, 0)
        _CloudColor ("Soft Ink Cloud Color", Color) = (0.94, 0.90, 0.82, 1)
        _CloudOpacity ("Cloud Opacity", Range(0, 0.6)) = 0.28
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background+10"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Front
        ZWrite Off

        Pass
        {
            Name "SongScrollSkyDome"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunGlowColor;
                float4 _SunDirection;
                half4 _CloudColor;
                float _CloudOpacity;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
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

            float CloudFbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    v += a * Noise(p);
                    p = p * 2.07 + float2(5.2, 1.3);
                    a *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.dirOS = input.positionOS.xyz;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dirOS);
                float h = dir.y;

                // Soft Song-dynasty celadon zenith blending smoothly into luminous aged-silk horizon
                half3 sky = h >= 0.0
                    ? lerp(_HorizonColor.rgb, _ZenithColor.rgb, smoothstep(0.0, 0.55, h))
                    : lerp(_HorizonColor.rgb, _GroundColor.rgb, smoothstep(0.0, -0.25, h));

                // Subtle low afternoon sun halo for volumetric atmospheric depth
                float3 sunDir = normalize(_SunDirection.xyz);
                float sunDot = saturate(dot(dir, sunDir));
                float sunHalo = pow(sunDot, 12.0) * 0.42 + pow(sunDot, 96.0) * 0.35;
                sky = lerp(sky, _SunGlowColor.rgb, saturate(sunHalo));

                // Delicate horizontal silk-scroll cloud wisps drifting softly across upper sky
                if (h > 0.03)
                {
                    float2 cloudUV = dir.xz / (h + 0.24) * 1.45 + float2(_Time.y * 0.008, _Time.y * 0.003);
                    float c = CloudFbm(cloudUV);
                    float mask = smoothstep(0.46, 0.78, c) * smoothstep(0.03, 0.24, h) * (1.0 - smoothstep(0.75, 1.0, h));
                    sky = lerp(sky, _CloudColor.rgb, saturate(mask * _CloudOpacity));
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
