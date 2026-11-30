Shader "Kingdoms/SciFiHullGrid"
{
    Properties
    {
        _BaseColor ("Hull Color", Color) = (0.14, 0.19, 0.27, 1)
        _PanelColor ("Panel Accent", Color) = (0.24, 0.31, 0.42, 1)
        _GlowColor ("Circuit Glow", Color) = (0.12, 0.90, 1.0, 1)
        _RimColor ("Rim Glow", Color) = (0.22, 0.72, 1.0, 1)
        _GridScale ("Panel Scale", Float) = 0.65
        _GlowIntensity ("Glow Intensity", Float) = 1.6
        _PulseSpeed ("Pulse Speed", Float) = 1.8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _PanelColor;
                half4 _GlowColor;
                half4 _RimColor;
                float _GridScale;
                float _GlowIntensity;
                float _PulseSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = nrm.normalWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                // Tri-planar sci-fi armor panel grid
                float3 wp = IN.positionWS * _GridScale;
                float3 an = abs(N);
                float2 uv = an.z > 0.5 ? wp.xy : (an.x > 0.5 ? wp.zy : wp.xz);

                float2 cell = floor(uv);
                float2 f = frac(uv);
                float seam = step(0.94, max(f.x, f.y)) + step(min(f.x, f.y), 0.04);
                seam = saturate(seam);

                // Subtle alternate plate variation
                float hash = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
                half3 albedo = lerp(_BaseColor.rgb, _PanelColor.rgb, hash * 0.65);
                albedo *= (1.0 - seam * 0.45);

                // Animated neon energy circuit lines traveling along horizontal/vertical seams
                float wave = sin(IN.positionWS.x * 0.55 - _Time.y * _PulseSpeed + IN.positionWS.y * 0.35) * 0.5 + 0.5;
                float circuit = seam * pow(wave, 5.0) * step(0.55, hash);

                // Main URP directional light + metallic specular + Fresnel sci-fi rim
                Light mainLight = GetMainLight();
                float ndotl = saturate(dot(N, mainLight.direction));
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), 36.0) * 0.55;
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.2);

                half3 ambient = SampleSH(N) * 0.45 + half3(0.08, 0.11, 0.17);
                half3 lit = albedo * (ambient + mainLight.color * ndotl * 1.15) + mainLight.color * spec;
                half3 emission = _GlowColor.rgb * (circuit * _GlowIntensity) + _RimColor.rgb * (fresnel * 0.42);

                return half4(lit + emission, 1.0);
            }
            ENDHLSL
        }
    }
}
