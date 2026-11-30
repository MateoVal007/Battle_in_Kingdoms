Shader "BattleInKingdoms/SciFiDeathDissolve"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _DissolveY ("Dissolve World Y", Float) = -10.0
        _NoiseScale ("Noise Scale", Float) = 6.5
        _NoiseAmp ("Noise Amplitude", Float) = 0.24
        _EdgeWidth ("Plasma Edge Width", Float) = 0.22
        [HDR] _EdgeColor ("Plasma Edge Color", Color) = (0.15, 2.5, 2.0, 1)
        [HDR] _CoreColor ("Plasma Core Color", Color) = (2.8, 3.5, 3.8, 1)
        _OverloadGlow ("Overload Tint", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite On

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _DissolveY;
                float _NoiseScale;
                float _NoiseAmp;
                float _EdgeWidth;
                float4 _EdgeColor;
                float4 _CoreColor;
                float _OverloadGlow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = hash31(i + float3(0,0,0));
                float n100 = hash31(i + float3(1,0,0));
                float n010 = hash31(i + float3(0,1,0));
                float n110 = hash31(i + float3(1,1,0));
                float n001 = hash31(i + float3(0,0,1));
                float n101 = hash31(i + float3(1,0,1));
                float n011 = hash31(i + float3(0,1,1));
                float n111 = hash31(i + float3(1,1,1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            float fbm(float3 p)
            {
                float v = 0.0;
                v += 0.60 * noise3D(p);
                v += 0.30 * noise3D(p * 2.13 + 7.1);
                v += 0.10 * noise3D(p * 4.27 + 13.7);
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float n = fbm(IN.positionWS * _NoiseScale + float3(0.0, -_Time.y * 2.4, 0.0));
                float heightNoise = (n - 0.5) * _NoiseAmp;
                float diff = (IN.positionWS.y + heightNoise) - _DissolveY;
                clip(diff);

                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;

                Light mainLight = GetMainLight();
                float3 N = normalize(IN.normalWS);
                float ndotl = saturate(dot(N, mainLight.direction)) * 0.65 + 0.35;
                float3 lit = albedo.rgb * (mainLight.color * ndotl + half3(0.18, 0.22, 0.28));

                // Electric Fresnel overload shimmer across surviving body
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float fresnel = pow(1.0 - saturate(dot(N, V)), 2.4);
                lit += _EdgeColor.rgb * fresnel * _OverloadGlow * 0.55;

                // Blazing bottom-up plasma disintegration edge band
                float edgeMask = 1.0 - smoothstep(0.0, max(0.01, _EdgeWidth), diff);
                float coreMask = 1.0 - smoothstep(0.0, max(0.01, _EdgeWidth * 0.35), diff);
                float3 plasma = lerp(_EdgeColor.rgb, _CoreColor.rgb, coreMask);
                float3 finalCol = lerp(lit, plasma, saturate(edgeMask * 1.15));

                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
