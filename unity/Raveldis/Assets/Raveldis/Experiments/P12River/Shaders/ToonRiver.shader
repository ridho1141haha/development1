Shader "Raveldis/Exp/ToonRiver"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.396, 0.780, 0.694, 0.90)
        _MidColor ("Mid-Depth Color", Color) = (0.208, 0.616, 0.635, 0.94)
        _DeepColor ("Deep Color", Color) = (0.145, 0.435, 0.525, 0.96)
        _HighlightColor ("Surface Highlight", Color) = (0.725, 0.906, 0.847, 1.0)
        _FoamColor ("Foam Color", Color) = (0.898, 0.957, 0.910, 1.0)
        _FlowDir ("Flow Direction (XZ)", Vector) = (1.0, 0.0, 0.0, 0.0)
        _FlowSpeed ("Flow Speed", Range(0, 2)) = 0.35
        _WaveAmp ("Wave Amplitude (m)", Range(0, 0.1)) = 0.015
        _FoamIntensity ("Foam Intensity", Range(0, 1)) = 0.35
        _DetailStrength ("Surface Detail Strength", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            Name "ForwardRiver"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                float fogCoord    : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _MidColor;
                float4 _DeepColor;
                float4 _HighlightColor;
                float4 _FoamColor;
                float4 _FlowDir;
                float  _FlowSpeed;
                float  _WaveAmp;
                float  _FoamIntensity;
                float  _DetailStrength;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 ws = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * 1.4;
                ws.y += (sin(ws.x * 0.9 - t) * cos(ws.z * 1.3 + t * 0.7)) * _WaveAmp;
                OUT.posWS = ws;
                OUT.uv = IN.uv;
                OUT.positionCS = TransformWorldToHClip(ws);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 flow = normalize(_FlowDir.xz + float2(0.0001, 0.0)) * (_Time.y * _FlowSpeed);
                float2 p = IN.posWS.xz;

                // Dual-layer procedural stylized ripple waves (zero texture fetch dependency!)
                float w1 = sin((p.x - flow.x * 4.5) * 1.45 + sin(p.y * 2.1 + _Time.y * 0.8));
                float w2 = sin((p.x - flow.x * 6.8) * 2.85 - p.y * 1.85 + _Time.y * 1.1);
                float ripple = saturate((w1 * 0.5 + w2 * 0.5) * 0.5 + 0.5);

                // Depth gradient from shoreline UV edges (0 = bank, 0.5 = center channel)
                float edgeDist = min(IN.uv.y, 1.0 - IN.uv.y) * 2.0;
                half3 waterCol = lerp(_ShallowColor.rgb, _MidColor.rgb, smoothstep(0.05, 0.42, edgeDist));
                waterCol = lerp(waterCol, _DeepColor.rgb, smoothstep(0.42, 0.90, edgeDist));

                // Stylized anime surface glint ribbons
                float glint = smoothstep(0.84, 0.94, ripple) * _DetailStrength * 2.2;
                waterCol = lerp(waterCol, _HighlightColor.rgb, saturate(glint));

                // Organic shoreline foam band
                float shoreMask = 1.0 - smoothstep(0.02, 0.14, edgeDist);
                float foamBreak = smoothstep(0.35, 0.72, sin((p.x - flow.x * 2.2) * 3.1 + p.y * 4.0) * 0.5 + 0.5);
                float foam = saturate(shoreMask * (0.65 + foamBreak * 0.55) * (_FoamIntensity * 2.1));
                waterCol = lerp(waterCol, _FoamColor.rgb, foam);

                // Simple Fresnel sky tint
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.posWS);
                float fres = pow(1.0 - saturate(viewDir.y), 3.0) * 0.28;
                waterCol = lerp(waterCol, _HighlightColor.rgb, fres);
                waterCol = MixFog(waterCol, IN.fogCoord);

                float alpha = lerp(_ShallowColor.a, _DeepColor.a, edgeDist);
                alpha = max(alpha, foam * 0.95);
                return half4(waterCol, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
