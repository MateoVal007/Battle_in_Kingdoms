Shader "BattleInKingdoms/Dragon Inferno Breath"
{
    Properties
    {
        _Intensity ("Intensity", Range(0, 3)) = 1.4
        _Enrage ("Enrage Phase", Range(0, 1)) = 0
        _Speed ("Scroll Speed", Float) = 6.5
        _CoreColor ("Core Color", Color) = (1.0, 0.96, 0.72, 1)
        _MidColor ("Mid Flame Color", Color) = (1.0, 0.38, 0.04, 1)
        _OuterColor ("Outer Flame Color", Color) = (0.85, 0.06, 0.08, 1)
        _EnrageColor ("Enrage Plasma Color", Color) = (1.0, 0.14, 0.48, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            fixed4 _CoreColor;
            fixed4 _MidColor;
            fixed4 _OuterColor;
            fixed4 _EnrageColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 viewDirW : TEXCOORD1;
                float3 normalW : TEXCOORD2;
            };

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
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * vnoise(p);
                    p = p * 2.08 + float2(1.7, 3.1);
                    a *= 0.5;
                }
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                // Dynamic flame roar displacement along the cone!
                float t = _Time.y * _Speed;
                float wave = sin(v.uv.y * 12.0 - t * 2.4 + v.uv.x * 6.28318) * 0.09 * v.uv.y * saturate(_Intensity);
                float3 displaced = v.vertex.xyz + v.normal * wave;
                o.pos = UnityObjectToClipPos(float4(displaced, 1.0));
                o.uv = v.uv;
                float3 worldPos = mul(unity_ObjectToWorld, float4(displaced, 1.0)).xyz;
                o.viewDirW = normalize(_WorldSpaceCameraPos - worldPos);
                o.normalW = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                // Seamless cylindrical UV scroll from mouth (uv.y=0) to flame tip (uv.y=1)
                float2 uvA = float2(i.uv.x * 4.0 + sin(i.uv.y * 5.0 - t) * 0.25, i.uv.y * 2.6 - t * 0.85);
                float2 uvB = float2(i.uv.x * 7.0 - t * 0.35, i.uv.y * 4.5 - t * 1.45);
                float n1 = fbm(uvA);
                float n2 = fbm(uvB);
                float flame = saturate(n1 * 0.65 + n2 * 0.55);

                // Soft tip dissolve + mouth hot-start
                float tipFade = 1.0 - smoothstep(0.45, 1.0, i.uv.y);
                float mouthBoost = 1.0 - smoothstep(0.0, 0.32, i.uv.y);
                float edgeSoft = pow(abs(dot(normalize(i.normalW), normalize(i.viewDirW))), 0.65);

                float mask = saturate((flame * 1.35 + mouthBoost * 0.65 - i.uv.y * 0.72) * tipFade * (0.45 + 0.55 * edgeSoft));

                // Hot sparks streaking through the breath
                float sparks = smoothstep(0.76, 0.92, vnoise(float2(i.uv.x * 22.0, i.uv.y * 14.0 - t * 3.2))) * tipFade;

                float3 outerC = lerp(_OuterColor.rgb, _EnrageColor.rgb, _Enrage * 0.75);
                float3 col = lerp(outerC, _MidColor.rgb, smoothstep(0.18, 0.58, mask));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.55, 0.92, mask + mouthBoost * 0.35));
                col += _CoreColor.rgb * sparks * 1.6;

                float alpha = saturate(mask * 1.35 * saturate(_Intensity));
                return fixed4(col * (_Intensity * 1.35), alpha);
            }
            ENDCG
        }
    }
}
