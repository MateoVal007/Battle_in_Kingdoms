Shader "Kingdoms/RastanDeathDissolve"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Dissolve ("Death Progress", Range(0, 1)) = 0
        _MinY ("Model Bottom Y", Float) = 0.0
        _MaxY ("Model Top Y", Float) = 2.0
        _EdgeWidth ("Fire Edge Width", Range(0.05, 0.5)) = 0.24
        _FireCoreColor ("Fire Core Color", Color) = (1.0, 0.98, 0.72, 1)
        _FireMidColor ("Fire Mid Color", Color) = (1.0, 0.52, 0.08, 1)
        _FireEdgeColor ("Fire Outer Color", Color) = (0.95, 0.14, 0.02, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "RastanDissolve"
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
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionOS  : TEXCOORD1;
                float3 positionWS  : TEXCOORD2;
                float3 normalWS    : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Dissolve;
                float _MinY;
                float _MaxY;
                float _EdgeWidth;
                half4 _FireCoreColor;
                half4 _FireMidColor;
                half4 _FireEdgeColor;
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
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = pos.positionCS;
                OUT.uv = IN.uv;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = nrm.normalWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                float hNorm = saturate((IN.positionWS.y - _MinY) / max(0.05, _MaxY - _MinY));

                // Rising turbulent Rastan arcade flame wave from feet upward (dissolves hero into pillar of golden-white fire!)
                float flameNoise = vnoise(float2(IN.positionWS.x * 7.5 + IN.positionWS.z * 7.5, IN.positionWS.y * 5.5 - _Time.y * 10.0));
                float fineNoise = vnoise(float2(IN.positionWS.x * 16.0, IN.positionWS.y * 14.0 - _Time.y * 15.0));
                float n = flameNoise * 0.65 + fineNoise * 0.35;

                // Cut advances upward from bottom to top as _Dissolve goes 0 -> 1
                float threshold = _Dissolve * (1.0 + _EdgeWidth * 1.45) - _EdgeWidth * 0.30;
                float mask = hNorm + n * 0.20 - threshold;
                clip(mask);

                // Intense Rastan golden-white -> molten orange -> crimson burn band along dissolve front
                float edgeT = 1.0 - saturate(mask / max(0.02, _EdgeWidth));
                half3 fireCol = lerp(_FireEdgeColor.rgb, _FireMidColor.rgb, smoothstep(0.0, 0.55, edgeT));
                fireCol = lerp(fireCol, _FireCoreColor.rgb, smoothstep(0.55, 0.95, edgeT));

                Light mainLight = GetMainLight();
                float ndotl = saturate(dot(normalize(IN.normalWS), mainLight.direction));
                half3 lit = tex.rgb * (0.55 + mainLight.color * ndotl * 0.75);

                // Keep upper body clearly readable like classic Rastan while burn band blazes gold-white!
                half3 flash = lerp(lit, _FireCoreColor.rgb * 1.35, saturate(_Dissolve * 0.25));
                half3 finalCol = lerp(flash, fireCol * 2.6, smoothstep(0.10, 0.85, edgeT));

                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
