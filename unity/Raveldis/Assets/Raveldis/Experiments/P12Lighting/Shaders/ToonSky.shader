Shader "Raveldis/Exp/ToonSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.404, 0.612, 0.816, 1)
        _UpperColor ("Upper Sky Color", Color) = (0.525, 0.725, 0.890, 1)
        _LowerColor ("Lower Sky Color", Color) = (0.733, 0.851, 0.929, 1)
        _HorizonColor ("Horizon Color", Color) = (0.961, 0.851, 0.671, 1)
        _SunColor ("Sun Glow Color", Color) = (1.0, 0.894, 0.675, 1)
        _SunDir ("Sun Direction", Vector) = (0.45, 0.52, 0.72, 0)
        _CloudLight ("Cloud Highlight", Color) = (1.0, 0.953, 0.855, 1)
        _CloudShadow ("Cloud Shadow", Color) = (0.718, 0.780, 0.843, 1)
        _CloudSpeed ("Cloud Drift Speed", Range(0, 0.2)) = 0.012
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS      : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _UpperColor;
                float4 _LowerColor;
                float4 _HorizonColor;
                float4 _SunColor;
                float4 _SunDir;
                float4 _CloudLight;
                float4 _CloudShadow;
                float  _CloudSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirWS = normalize(IN.positionOS.xyz);
                return OUT;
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
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirWS);
                float h = saturate(d.y);

                // 4-band anime sky gradient
                half3 sky = lerp(_HorizonColor.rgb, _LowerColor.rgb, smoothstep(0.0, 0.18, h));
                sky = lerp(sky, _UpperColor.rgb, smoothstep(0.16, 0.48, h));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.45, 0.92, h));

                // Soft stylized sun disc + warm halo
                float3 sDir = normalize(_SunDir.xyz);
                float sunDot = saturate(dot(d, sDir));
                float halo = pow(sunDot, 12.0) * 0.42;
                float disc = smoothstep(0.9965, 0.9985, sunDot);
                sky = lerp(sky, _SunColor.rgb, saturate(halo));
                sky = lerp(sky, half3(1.0, 0.98, 0.90), disc);

                // Stylized drifting anime clouds (above horizon)
                if (d.y > 0.03)
                {
                    float2 cuv = (d.xz / (d.y + 0.22)) * 1.4 + float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.35);
                    float n = ValueNoise(cuv) * 0.65 + ValueNoise(cuv * 2.3 + 4.1) * 0.35;
                    float cloudMask = smoothstep(0.54, 0.62, n) * smoothstep(0.03, 0.20, d.y);
                    float cloudLit = smoothstep(0.56, 0.72, n + sunDot * 0.14);
                    half3 cCol = lerp(_CloudShadow.rgb, _CloudLight.rgb, cloudLit);
                    sky = lerp(sky, cCol, cloudMask * 0.88);
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
