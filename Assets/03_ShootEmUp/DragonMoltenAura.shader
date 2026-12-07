Shader "BattleInKingdoms/Dragon Molten Aura"
{
    Properties
    {
        _Intensity ("Intensity", Range(0, 3)) = 1.2
        _Enrage ("Enrage Phase", Range(0, 1)) = 0
        _Speed ("Swirl Speed", Float) = 3.6
        _RingMode ("Ring Shockwave Mode", Range(0, 1)) = 0
        _PrimaryColor ("Primary Fire Color", Color) = (1.0, 0.45, 0.06, 1)
        _EnrageColor ("Enrage Hellfire Color", Color) = (1.0, 0.10, 0.38, 1)
        _CoreColor ("Incandescent Core", Color) = (1.0, 0.94, 0.68, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Intensity;
            float _Enrage;
            float _Speed;
            float _RingMode;
            fixed4 _PrimaryColor;
            fixed4 _EnrageColor;
            fixed4 _CoreColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.12);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1, 0)), f.x),
                    lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x),
                    f.y
                );
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 centered = i.uv * 2.0 - 1.0;
                float r = length(centered);
                float ang = atan2(centered.y, centered.x);
                float t = _Time.y * _Speed;

                float swirl = vnoise(float2(ang * 3.0 + r * 4.0 - t, r * 6.0 - t * 1.4));
                float swirl2 = vnoise(float2(ang * 6.0 - r * 5.0 + t * 1.3, r * 10.0 - t * 2.2));
                float n = swirl * 0.6 + swirl2 * 0.4;

                // Soft orb aura vs crisp expanding shockwave ring
                float auraMask = saturate((1.0 - smoothstep(0.15, 0.98, r)) * (0.45 + 0.75 * n));
                float ringBand = exp(-pow((r - 0.74) * 7.5, 2.0)) * (0.65 + 0.55 * n);
                float mask = lerp(auraMask, ringBand, _RingMode);
                mask *= smoothstep(1.0, 0.88, r);

                float3 baseCol = lerp(_PrimaryColor.rgb, _EnrageColor.rgb, _Enrage);
                float3 col = lerp(baseCol, _CoreColor.rgb, smoothstep(0.45, 0.95, mask));
                float alpha = saturate(mask * _Intensity);
                return fixed4(col * (_Intensity * 1.4), alpha);
            }
            ENDCG
        }
    }
}
