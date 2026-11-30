Shader "BattleInKingdoms/HUD Enchant Orb"
{
    Properties
    {
        _MainTex ("MainTex", 2D) = "white" {}
        _Element ("Element (0=Fire, 1=Ice, 2=Protection)", Float) = 0
        _Charge ("Charge 0..1", Range(0, 1)) = 1
        _Selected ("Selected 0..1", Range(0, 1)) = 0
        _Active ("Active Pulse 0..1", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Element;
                float _Charge;
                float _Selected;
                float _Active;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = mul(UNITY_MATRIX_MVP, i.positionOS);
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
                return lerp(lerp(Hash(i), Hash(i + float2(1.0, 0.0)), f.x),
                            lerp(Hash(i + float2(0.0, 1.0)), Hash(i + float2(1.0, 1.0)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return Noise(p) * 0.56 + Noise(p * 2.05 + 7.3) * 0.29 + Noise(p * 4.13 + 19.1) * 0.15;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = (i.uv - 0.5) * 2.0; // -1..1
                float r = length(p);
                if (r > 1.0) discard;

                // Clockwise angle starting from 12 o'clock (0..1) for radial charge bezel
                float angCW = frac(atan2(p.x, p.y) / 6.2831853);
                float angle = atan2(p.y, p.x);

                // Outer metallic bronze/gold forged bezel + bold recessed circular charge gauge!
                // Inner glass orb: 0.00 .. 0.68 | Circular charge ring: 0.70 .. 0.87 | Outer bronze trim: 0.87 .. 0.99
                float outerMask = 1.0 - smoothstep(0.95, 0.995, r);
                float innerMask = 1.0 - smoothstep(0.66, 0.70, r);
                float ringTrackMask = smoothstep(0.68, 0.71, r) * (1.0 - smoothstep(0.86, 0.89, r));
                float outerRimMask = smoothstep(0.86, 0.89, r) * (1.0 - smoothstep(0.955, 0.99, r));
                float innerRimMask = smoothstep(0.65, 0.68, r) * (1.0 - smoothstep(0.70, 0.72, r));

                // Forged bronze bezel shading with 4 cardinal rivets & selection golden halo
                float bevel = sin(saturate((r - 0.86) / 0.13) * 3.14159);
                float3 bronzeDark = float3(0.22, 0.15, 0.08);
                float3 bronzeGold = lerp(float3(0.72, 0.54, 0.24), float3(1.0, 0.88, 0.40), _Selected);
                float3 bezelCol = lerp(bronzeDark, bronzeGold, bevel * (0.65 + 0.35 * saturate(-p.y * 0.5 + 0.5)));

                // Bold circular charge bar: bright remaining arc vs deep dark spent track + glowing leading spark!
                float hasCharge = step(0.005, _Charge);
                float arcFilled = step(angCW, _Charge) * hasCharge;
                float headDist = abs(angCW - _Charge);
                headDist = min(headDist, 1.0 - headDist);
                float headSpark = exp(-headDist * headDist * 900.0) * hasCharge * step(_Charge, 0.985);

                // 4 forged rivets on the outer bronze trim
                float rivet = 0.0;
                rivet += 1.0 - smoothstep(0.045, 0.07, length(p - float2(0.0, 0.92)));
                rivet += 1.0 - smoothstep(0.045, 0.07, length(p - float2(0.0, -0.92)));
                rivet += 1.0 - smoothstep(0.045, 0.07, length(p - float2(0.92, 0.0)));
                rivet += 1.0 - smoothstep(0.045, 0.07, length(p - float2(-0.92, 0.0)));

                // Inner magical shader core by element (scale p slightly so core fills the 0.68 glass cleanly!)
                float2 q = p / 0.72;
                float rq = length(q);
                float3 elemAccent = float3(1.0, 0.50, 0.10);
                float3 orbCol = float3(0.05, 0.04, 0.07);
                float live = lerp(0.14, 1.0, hasCharge * (0.40 + 0.60 * _Charge));

                if (_Element < 0.5)
                {
                    // FIRE ORB: swirling molten flames, flickering embers & incandescent golden heart
                    elemAccent = float3(1.0, 0.55, 0.12);
                    float swirl = angle + rq * 3.2 - t * 2.6;
                    float2 fp = float2(q.x * 2.2, q.y * 2.2 - t * 1.9);
                    float n1 = Fbm(fp * 2.1 + float2(cos(swirl), sin(swirl)) * 0.45);
                    float n2 = Fbm(fp * 4.3 - float2(0.0, t * 2.4));
                    float flameShape = saturate(1.18 - rq * 1.32 + (n1 - 0.42) * 0.75 + q.y * 0.18);
                    float coreGlow = exp(-rq * rq * 7.5) * (0.85 + 0.25 * n2);
                    float embers = smoothstep(0.76, 0.92, Noise(q * 9.0 - float2(0.0, t * 4.2))) * (1.0 - rq * 0.8);

                    float3 deepRed = float3(0.32, 0.04, 0.01);
                    float3 magma   = float3(0.98, 0.26, 0.03);
                    float3 goldHot = float3(1.0, 0.88, 0.34);
                    orbCol = lerp(deepRed, magma, saturate(flameShape * 1.1));
                    orbCol = lerp(orbCol, goldHot, saturate(coreGlow * 1.15 + smoothstep(0.68, 0.96, flameShape) * 0.65));
                    orbCol += float3(1.0, 0.94, 0.65) * embers * 0.85;
                }
                else if (_Element < 1.5)
                {
                    // ICE ORB: crystalline 6-pointed rotating frost star, deep glacier facets & cyan shimmer
                    elemAccent = float3(0.28, 0.90, 1.0);
                    float rot = angle + t * 0.55;
                    float2 rp = float2(cos(rot), sin(rot)) * rq;
                    float star6 = pow(abs(cos(rot * 3.0)), 6.0) * exp(-rq * 2.6);
                    float starSub = pow(abs(cos(rot * 3.0 + 1.5708)), 10.0) * exp(-rq * 3.6) * 0.55;
                    float frost = Fbm(rp * 4.6 + float2(t * 0.25, -t * 0.18));
                    float hexRing = exp(-pow((rq - 0.44 + 0.04 * cos(rot * 6.0)) * 16.0, 2.0));
                    float core = exp(-rq * rq * 10.0);

                    float3 abyssBlue = float3(0.03, 0.12, 0.28);
                    float3 glacier   = float3(0.14, 0.62, 0.92);
                    float3 frostWhite= float3(0.84, 0.98, 1.0);
                    orbCol = lerp(abyssBlue, glacier, saturate(0.35 + frost * 0.85 - rq * 0.35));
                    orbCol += frostWhite * (star6 * 0.95 + starSub + hexRing * 0.45 + core * 0.75);
                }
                else
                {
                    // PROTECTION ORB: arcane pulsing runic barrier dome, orbiting wards & emerald-violet glow
                    elemAccent = float3(0.54, 0.86, 1.0);
                    float pulse = 0.85 + 0.15 * sin(t * (4.0 + _Active * 5.0));
                    float rot1 = angle + t * 1.1;
                    float rot2 = angle - t * 1.8;
                    float ringA = exp(-pow((rq - 0.56) * 18.0, 2.0)) * (0.55 + 0.45 * sin(rot1 * 8.0));
                    float ringB = exp(-pow((rq - 0.34) * 20.0, 2.0)) * (0.55 + 0.45 * cos(rot2 * 6.0));
                    float domeFresnel = pow(saturate(rq / 0.74), 2.4) * 0.85;
                    float n = Fbm(q * 3.8 + float2(cos(t * 0.7), sin(t * 0.6)) * 0.8);
                    float shieldCross = (exp(-abs(q.x) * 14.0) * smoothstep(0.45, 0.0, abs(q.y))
                                       + exp(-abs(q.y) * 14.0) * smoothstep(0.45, 0.0, abs(q.x))) * 0.45;

                    float3 arcaneDark = float3(0.07, 0.06, 0.18);
                    float3 arcaneMid  = float3(0.24, 0.56, 0.88);
                    float3 wardGold   = float3(0.62, 0.98, 1.0);
                    orbCol = lerp(arcaneDark, arcaneMid, saturate(n * 0.65 + domeFresnel * 0.7));
                    orbCol += wardGold * (ringA * 0.85 + ringB * 0.70 + shieldCross) * pulse;
                    orbCol += float3(0.75, 0.55, 1.0) * _Active * (0.28 + 0.25 * domeFresnel);
                }

                // Dim smoothly when empty (0 charges) while keeping subtle dark glass reflection
                float3 emptyCol = float3(0.05, 0.05, 0.07) + dot(orbCol, float3(0.15, 0.15, 0.15)) * 0.18;
                orbCol = lerp(emptyCol, orbCol, live);

                // Glass dome specular highlight (top-left crescent)
                float spec = exp(-dot(q - float2(-0.26, 0.30), q - float2(-0.26, 0.30)) * 18.0) * 0.40;
                orbCol += float3(1.0, 0.98, 0.92) * spec * innerMask;

                // Bold circular gauge channel: recessed dark empty track + radiant elemental fill + leading spark!
                float ringShade = 0.72 + 0.28 * sin(saturate((r - 0.70) / 0.17) * 3.14159);
                float3 emptyTrackCol = float3(0.04, 0.03, 0.05);
                float3 filledTrackCol = elemAccent * (1.25 + 0.20 * sin(t * 5.0)) * ringShade;
                float3 gaugeCol = lerp(emptyTrackCol, filledTrackCol, arcFilled);
                gaugeCol += float3(1.0, 0.98, 0.85) * headSpark * 1.25;

                // Compose layers cleanly: Inner Orb -> Inner Bronze Rim -> Bold Circular Charge Bar -> Outer Bronze Rim
                float3 finalCol = orbCol * innerMask;
                finalCol = lerp(finalCol, bronzeGold * 0.85, innerRimMask);
                finalCol = lerp(finalCol, gaugeCol, ringTrackMask);
                float3 outerCol = lerp(bezelCol, float3(1.0, 0.94, 0.62), saturate(rivet) * 0.90);
                finalCol = lerp(finalCol, outerCol, outerRimMask);

                // Radiant outer selection shimmer ring
                float selGlow = smoothstep(0.90, 0.97, r) * (1.0 - smoothstep(0.97, 1.0, r)) * _Selected;
                finalCol += float3(1.0, 0.86, 0.38) * selGlow * (0.90 + 0.25 * sin(t * 6.0));

                return half4(finalCol, outerMask);
            }
            ENDHLSL
        }
    }
}
