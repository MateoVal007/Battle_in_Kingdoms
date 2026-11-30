Shader "Kingdoms/RastanFirePillar"
{
    Properties
    {
        _Opacity ("Opacity", Range(0, 1)) = 0.85
        _FillHeight ("Fill Height (0..1)", Range(0, 1.2)) = 1.0
        _CoreColor ("Core Color", Color) = (1.0, 0.98, 0.68, 1)
        _MidColor ("Mid Color", Color) = (1.0, 0.62, 0.08, 1)
        _OuterColor ("Outer Color", Color) = (0.98, 0.20, 0.02, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "RastanPillar"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float  localY01    : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float _Opacity;
                float _FillHeight;
                half4 _CoreColor;
                half4 _MidColor;
                half4 _OuterColor;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                // Unity primitive Cylinder spans local Y = [-1, +1] -> normalize to [0, 1]
                OUT.localY01 = saturate(IN.positionOS.y * 0.5 + 0.5);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = pos.positionCS;
                OUT.uv = IN.uv;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = nrm.normalWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 viewDir = normalize(GetCameraPositionWS() - IN.positionWS);
                float ndotv = abs(dot(normalize(IN.normalWS), viewDir));
                float softEdge = pow(saturate(ndotv * 1.15), 1.15);

                // Turbulent rising Rastan arcade flame streaks
                float n1 = vnoise(float2(IN.uv.x * 14.0, IN.localY01 * 5.0 - _Time.y * 5.8));
                float n2 = vnoise(float2(IN.uv.x * 26.0 + 3.1, IN.localY01 * 9.5 - _Time.y * 9.2));
                float flame = n1 * 0.65 + n2 * 0.35;

                // Jagged animated flame top controlled by _FillHeight
                float topLine = _FillHeight + (flame - 0.5) * 0.14;
                float topMask = smoothstep(topLine + 0.06, topLine - 0.10, IN.localY01);

                // Soft base glow
                float baseMask = smoothstep(0.0, 0.08, IN.localY01);

                // Golden-white core -> rich orange -> blazing red rim
                half3 col = lerp(_OuterColor.rgb, _MidColor.rgb, smoothstep(0.22, 0.55, flame * 0.75 + softEdge * 0.45));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.55, 0.88, flame * 0.65 + softEdge * 0.55));

                float alpha = saturate(softEdge * topMask * baseMask * _Opacity * (0.72 + flame * 0.42));
                if (alpha < 0.01) discard;
                return half4(col * 1.45, alpha);
            }
            ENDHLSL
        }
    }
}
