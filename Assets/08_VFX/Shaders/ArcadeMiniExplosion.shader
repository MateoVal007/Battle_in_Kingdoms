Shader "BattleInKingdoms/ArcadeMiniExplosion"
{
    Properties
    {
        _Progress ("Explosion Progress", Range(0, 1)) = 0.0
        [HDR] _CoreColor ("Core Flash", Color) = (3.6, 3.2, 1.8, 1)
        [HDR] _MidColor  ("Fireball Orange", Color) = (2.8, 1.15, 0.12, 1)
        [HDR] _RimColor  ("Outer Crimson", Color) = (1.6, 0.18, 0.04, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+50" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        Cull Off
        ZWrite Off

        Pass
        {
            Name "MiniExplosion"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Progress;
                float4 _CoreColor;
                float4 _MidColor;
                float4 _RimColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 posOS      : TEXCOORD2;
            };

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float noise3(float3 p)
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
                return lerp(
                    lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                    lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y),
                    f.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float n = noise3(IN.positionOS.xyz * 5.0 + float3(0, _Time.y * 8.0, 0));
                float3 displaced = IN.positionOS.xyz + IN.normalOS * ((n - 0.45) * 0.28 * _Progress);
                OUT.posOS = IN.positionOS.xyz;
                OUT.positionWS = TransformObjectToWorld(displaced);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float ndotv = saturate(abs(dot(N, V)));

                float n = noise3(IN.posOS * 6.5 + float3(_Progress * 4.0, _Time.y * 10.0, 0.0));
                float breakup = n - _Progress * 0.88;
                float alpha = saturate(breakup * 3.2) * (1.0 - _Progress * _Progress);
                if (alpha <= 0.01) discard;

                float heat = saturate(ndotv * 1.15 + (1.0 - _Progress) * 0.45 + (n - 0.5) * 0.35);
                half3 col = lerp(_RimColor.rgb, _MidColor.rgb, smoothstep(0.15, 0.55, heat));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.65, 0.95, heat));

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
