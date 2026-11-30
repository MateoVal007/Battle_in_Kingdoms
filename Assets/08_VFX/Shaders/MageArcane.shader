Shader "BattleInKingdoms/Mage Arcane"
{
    Properties
    {
        _Facing ("Facing", Float) = 1
        _Seed ("Seed", Float) = 0
        _PreviewTime ("Preview time (-1 = live)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "ArcaneBolt"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Facing, _Seed, _PreviewTime;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return Noise(p) * 0.58 + Noise(p * 2.07 + 11.3) * 0.28 + Noise(p * 4.19 + 5.7) * 0.14;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = (_PreviewTime >= 0.0 ? _PreviewTime : _Time.y) + _Seed;
                float2 p = (i.uv - 0.5) * float2(2.6, 1.25);
                p.x *= (_Facing < 0.0 ? -1.0 : 1.0);

                float n = Fbm(p * 6.5 + float2(-t * 5.4, t * 0.6));
                float2 h = p;
                h.y += sin(t * 11.0) * 0.008;
                float r = length(h);

                // Spinning arcane star-core (violet-magenta outer + emerald-cyan inner + bright star)
                float radius = 0.255;
                float body = 1.0 - smoothstep(radius - 0.045, radius + 0.025 + (n - 0.5) * 0.03, r);
                float ang = atan2(h.y, h.x) + t * 5.2;
                float starRays = pow(abs(cos(ang * 2.0)), 6.0) * exp(-r * 8.5) * 0.85;
                float ring = exp(-pow((r - 0.21) * 18.0, 2.0)) * (0.6 + 0.4 * sin(ang * 4.0));

                // Braided double-helix arcane comet ribbons trailing behind!
                float behind = saturate(-p.x / 1.25);
                float ribbonA = sin(p.x * 14.0 + t * 13.0) * 0.055 * (1.0 - behind * 0.4);
                float ribbonB = -sin(p.x * 14.0 + t * 13.0 + 1.1) * 0.055 * (1.0 - behind * 0.4);
                float wMain = lerp(0.15, 0.035, behind);
                float trailA = saturate(1.0 - abs(p.y - ribbonA + (n - 0.5) * 0.06) / (wMain * 0.65));
                float trailB = saturate(1.0 - abs(p.y - ribbonB - (n - 0.5) * 0.06) / (wMain * 0.65));
                float maskBehind = step(p.x, 0.04) * smoothstep(1.24, 0.08, -p.x);
                float trail = saturate((trailA + trailB * 0.85) * maskBehind * smoothstep(0.18, 0.62, n + (0.75 - behind) * 0.35));
                trail *= (1.0 - body * 0.75);

                float halo = exp(-r * r * 14.0) * 0.34 + trail * 0.16;

                float3 violet   = float3(0.68, 0.18, 1.15);
                float3 emerald  = float3(0.18, 1.05, 0.82);
                float3 starCore = float3(0.95, 0.92, 1.35);

                float3 coreCol = lerp(violet, emerald, saturate(0.55 - r * 1.4 + n * 0.35));
                coreCol += starCore * (exp(-r * r * 70.0) * 0.95 + starRays) + emerald * ring * 0.75;

                float3 tailCol = lerp(violet * 1.15, emerald * 1.10, saturate(trailB / (trailA + trailB + 0.001)));
                float a = saturate(body + trail + halo + starRays * 0.6);
                float3 rgb = (coreCol * (body + starRays * 0.5) + tailCol * trail + violet * halo) / (body + trail + halo + starRays * 0.5 + 0.001);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
