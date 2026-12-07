Shader "BattleInKingdoms/ToadArcadeBurnDeath"
{
    Properties
    {
        _BurnProgress ("Burn Progress", Range(0, 1)) = 0.0
        _WaveFreq ("Horizontal Flame Band Freq", Float) = 20.0
        _WaveAmp ("Horizontal Melt Distortion", Float) = 0.22
        [HDR] _CoreColor ("White-Hot Core", Color) = (3.4, 3.2, 2.2, 1)
        [HDR] _MidColor  ("Molten Gold", Color)    = (2.6, 1.55, 0.12, 1)
        [HDR] _RimColor  ("Fiery Red-Orange", Color) = (2.1, 0.32, 0.04, 1)
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite On

        Pass
        {
            Name "ArcadeFlameBurn"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _BurnProgress;
                float _WaveFreq;
                float _WaveAmp;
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
            };

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 ws = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(IN.normalOS);

                // Phase 2 (0.38 -> 1.0): classic Forgotten Worlds horizontal flame-ribbon distortion!
                float melt = saturate((_BurnProgress - 0.36) / 0.64);
                float bandId = floor(ws.y * _WaveFreq);
                float bandPhase = hash11(bandId) * 6.2831;
                float wave = sin(ws.y * _WaveFreq * 1.45 + _Time.y * 28.0 + bandPhase);
                float flick = sin(_Time.y * 55.0 + ws.y * 12.0) * 0.035 * saturate(_BurnProgress * 2.5);

                // Stretch horizontally into wavy flaming streaks as the Toad evaporates!
                ws.x += (wave * _WaveAmp * melt * melt) + flick;
                ws.y += melt * 0.14 * sin(ws.x * 10.0 + _Time.y * 18.0);

                OUT.positionWS = ws;
                OUT.normalWS = nws;
                OUT.positionCS = TransformWorldToHClip(ws);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float ndotv = saturate(abs(dot(N, V)));

                // Phase 2 horizontal jagged fire-slice dissolve (matches Forgotten Worlds arcade flame evaporation!)
                float dissolvePhase = saturate((_BurnProgress - 0.38) / 0.62);
                float bandY = IN.positionWS.y * _WaveFreq;
                float rowHash = hash11(floor(bandY));
                float stripe = 0.5 + 0.5 * sin(bandY * 3.14159 + sin(IN.positionWS.x * 7.5 + _Time.y * 24.0 + rowHash * 6.28) * 1.8);
                float streakNoise = hash11(floor(bandY * 1.5) + floor(IN.positionWS.x * 6.0 + _Time.y * 16.0) * 0.37);
                float flameField = lerp(stripe, streakNoise, 0.38);

                // Cut away horizontal fire gaps progressively until completely burned away
                float cutoff = dissolvePhase * 1.18 - 0.08;
                clip(flameField - cutoff);

                // Classic 16-bit molten silhouette gradient: white-hot core -> blazing gold -> fiery orange-red rim!
                float edgeBand = saturate((flameField - cutoff) * 4.5);
                float pulse = 0.88 + 0.16 * sin(_Time.y * 46.0 + IN.positionWS.y * 14.0);
                float heat = saturate(ndotv * 1.15 * edgeBand + (1.0 - _BurnProgress) * 0.25);

                half3 col = lerp(_RimColor.rgb, _MidColor.rgb, smoothstep(0.10, 0.55, heat));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.62, 0.94, heat));
                col *= pulse;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
