Shader "Kingdoms/SciFiSpaceHorizon"
{
    Properties
    {
        _TopColor ("Space Zenith", Color) = (0.02, 0.03, 0.09, 1)
        _MidColor ("Nebula Mid", Color) = (0.08, 0.11, 0.26, 1)
        _HorizonColor ("Cyber Horizon", Color) = (0.14, 0.48, 0.72, 1)
        _AccentColor ("Nebula Accent", Color) = (0.52, 0.14, 0.56, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "SpaceHorizon"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _MidColor;
                half4 _HorizonColor;
                half4 _AccentColor;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = pos.positionCS;
                OUT.uv = IN.uv;
                OUT.positionWS = pos.positionWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float h = saturate(IN.uv.y);
                half3 col = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.35, h));
                col = lerp(col, _TopColor.rgb, smoothstep(0.30, 0.85, h));

                // Drifting sci-fi nebula band
                float neb = sin(IN.positionWS.x * 0.045 + _Time.y * 0.08) * cos(IN.positionWS.y * 0.12 - 0.5);
                neb = smoothstep(0.15, 0.85, neb * 0.5 + 0.5) * smoothstep(0.10, 0.55, h) * (1.0 - smoothstep(0.55, 0.92, h));
                col += _AccentColor.rgb * neb * 0.35;

                // Subtle glowing cyber horizon scanline near bottom
                float glowBand = exp(-abs(h - 0.16) * 22.0);
                col += _HorizonColor.rgb * glowBand * 0.55;

                // Procedural twinkling stars in upper sky
                float2 starGrid = floor(float2(IN.positionWS.x * 0.9, IN.positionWS.y * 0.9));
                float2 sf = frac(float2(IN.positionWS.x * 0.9, IN.positionWS.y * 0.9)) - 0.5;
                float rnd = frac(sin(dot(starGrid, float2(127.1, 311.7))) * 43758.5453);
                float star = step(0.965, rnd) * smoothstep(0.22, 0.04, length(sf)) * smoothstep(0.25, 0.50, h);
                float twinkle = 0.65 + 0.35 * sin(_Time.y * 3.0 + rnd * 50.0);
                col += half3(0.95, 0.97, 1.0) * star * twinkle;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
