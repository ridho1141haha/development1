Shader "Raveldis/Exp/ToonHybridBE"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.80, 0.73, 0.60, 1)
        _BaseMap ("Detail Albedo (Optional)", 2D) = "white" {}
        _ShadowColor ("Shadow Tint", Color) = (0.36, 0.43, 0.56, 1)
        _MidColor ("Midtone Tint", Color) = (0.78, 0.76, 0.74, 1)
        _SpecColor ("Specular Color", Color) = (1.0, 0.94, 0.80, 1)
        _SpecIntensity ("Specular Intensity", Range(0, 1)) = 0.22
        _RimColor ("Rim Color", Color) = (1.0, 0.92, 0.74, 1)
        _RimIntensity ("Rim Intensity", Range(0, 1)) = 0.18
        _DetailStrength ("Semi-Real Grain Strength", Range(0, 1)) = 0.28
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogCoord : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
                half4 _ShadowColor;
                half4 _MidColor;
                half4 _SpecColor;
                half _SpecIntensity;
                half4 _RimColor;
                half _RimIntensity;
                half _DetailStrength;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half3 H = normalize(mainLight.direction + V);

                // Subtle procedural grain for 20% semi-realistic B+E material feel (zero extra texture fetch cost)
                half grain = sin(IN.uv.x * 113.0 + IN.uv.y * 71.0) * cos(IN.uv.y * 97.0) * 0.5 + 0.5;
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                half3 albedo = _BaseColor.rgb * tex * lerp(1.0, 0.88 + 0.24 * grain, _DetailStrength);

                half ndotl = saturate(dot(N, mainLight.direction) * 0.5 + 0.5) * mainLight.shadowAttenuation;
                half b1 = smoothstep(0.28, 0.38, ndotl);
                half b2 = smoothstep(0.60, 0.72, ndotl);
                half3 shade = lerp(_ShadowColor.rgb, _MidColor.rgb, b1);
                shade = lerp(shade, mainLight.color, b2);

                half spec = pow(saturate(dot(N, H)), 24.0) * mainLight.shadowAttenuation;
                spec = smoothstep(0.35, 0.65, spec) * _SpecIntensity;
                half rim = pow(1.0 - saturate(dot(N, V)), 3.2) * _RimIntensity;

                half3 col = albedo * shade + _SpecColor.rgb * spec + _RimColor.rgb * rim;
                col = MixFog(col, IN.fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
