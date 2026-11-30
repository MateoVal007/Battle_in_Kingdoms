Shader "BattleInKingdoms/SciFiCoreExplosion"
{
    Properties
    {
        _Progress ("Explosion Progress", Range(0, 1)) = 0.0
        _NoiseScale ("Noise Scale", Float) = 3.2
        _DisplaceAmp ("Displacement Amplitude", Float) = 0.32
        [HDR] _CoreColor ("Core Flash Color", Color) = (3.6, 3.8, 4.0, 1)
        [HDR] _MidColor ("Plasma Fire Color", Color) = (2.8, 1.45, 0.25, 1)
        [HDR] _OuterColor ("Outer Ember Color", Color) = (1.8, 0.22, 0.42, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+50" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ExplosionForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Progress;
                float _NoiseScale;
                float _DisplaceAmp;
                float4 _CoreColor;
                float4 _MidColor;
                float4 _OuterColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float  noiseVal   : TEXCOORD3;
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
                v += 0.55 * noise3D(p);
                v += 0.30 * noise3D(p * 2.07 + 4.3);
                v += 0.15 * noise3D(p * 4.19 + 9.7);
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float t = _Time.y * 2.8 + _Progress * 4.0;
                float n = fbm(IN.positionOS.xyz * _NoiseScale + float3(0.0, -t * 0.7, t * 0.5));
                float3 displaced = IN.positionOS.xyz + IN.normalOS * ((n - 0.35) * _DisplaceAmp * (0.4 + _Progress));

                VertexPositionInputs posInputs = GetVertexPositionInputs(displaced);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.positionOS = displaced;
                OUT.noiseVal = n;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * 3.5;
                float n = fbm(IN.positionOS * (_NoiseScale * 1.4) + float3(t * 0.4, -t * 0.9, 0.0));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float ndotv = saturate(abs(dot(normalize(IN.normalWS), V)));

                // Boiling heat field: hotter in center early, cooling & eroding into embers late
                float heat = saturate(n * 0.75 + ndotv * 0.55 - _Progress * 0.82);

                float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, smoothstep(0.08, 0.52, heat));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.50, 0.86, heat));

                // Smooth noisy dissolve fade-out as explosion completes
                float erode = smoothstep(_Progress * 1.05 - 0.15, _Progress * 1.05 + 0.18, n + ndotv * 0.35);
                float endFade = 1.0 - smoothstep(0.72, 1.0, _Progress);
                float alpha = saturate(erode * endFade * 1.15);
                clip(alpha - 0.02);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
