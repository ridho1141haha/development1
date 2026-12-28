Shader "Raveldis/Exp/ToonFoliageWind"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.47, 0.61, 0.31, 1)
        _TipColor ("Tip Color", Color) = (0.64, 0.74, 0.38, 1)
        _ShadowColor ("Shadow Color", Color) = (0.28, 0.42, 0.26, 1)
        _WindDir ("Wind Direction (XZ)", Vector) = (0.85, 0.0, 0.52, 0)
        _WindBase ("Wind Base Strength", Range(0, 1)) = 0.25
        _WindGust ("Wind Gust Strength", Range(0, 1)) = 0.45
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1.65
        _HeightScale ("Blade Height Scale", Range(0, 5)) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float  height01   : TEXCOORD1;
                float4 shadowCoord : TEXCOORD2;
                float fogCoord : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _TipColor;
                float4 _ShadowColor;
                float4 _WindDir;
                float  _WindBase;
                float  _WindGust;
                float  _WindSpeed;
                float  _HeightScale;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float hMask = saturate(IN.positionOS.y * _HeightScale);
                float phase = posWS.x * 0.37 + posWS.z * 0.29;
                float gust = 0.5 + 0.5 * sin(_Time.y * 0.55 + posWS.x * 0.08);
                float windFactor = saturate(_WindSpeed / 1.65);
                float sway = sin(_Time.y * _WindSpeed + phase) * (_WindBase + _WindGust * gust) * windFactor;
                float2 wDir = normalize(_WindDir.xz + float2(0.001, 0.001));
                posWS.xz += wDir * (sway * hMask * hMask * 0.22);

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.height01 = hMask;
                OUT.shadowCoord = TransformWorldToShadowCoord(posWS);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                Light mainLight = GetMainLight(IN.shadowCoord);
                float ndl = saturate(dot(normalize(IN.normalWS), mainLight.direction) * 0.5 + 0.5) * mainLight.shadowAttenuation;
                float toon = smoothstep(0.32, 0.52, ndl);
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, IN.height01);
                half3 col = lerp(_ShadowColor.rgb * albedo * 1.45, albedo * 1.10, toon);
                col = MixFog(col, IN.fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
