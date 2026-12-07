Shader "BattleInKingdoms/ShootEmUp Hex Shield"
{
    Properties
    {
        _PrimaryColor ("Shield Cyan", Color) = (0.14, 0.86, 1.0, 1)
        _SecondaryColor ("Shield Gold/Core", Color) = (1.0, 0.82, 0.28, 1)
        _ModeBlend ("Combo Gold Blend", Range(0, 1)) = 0
        _Intensity ("Intensity", Range(0, 2.5)) = 1.2
        _HexScale ("Hex Density", Float) = 9.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+18" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        Cull Back
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _PrimaryColor;
            fixed4 _SecondaryColor;
            float _ModeBlend;
            float _Intensity;
            float _HexScale;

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
                float3 normalW : TEXCOORD1;
                float3 viewDirW : TEXCOORD2;
                float3 localPos : TEXCOORD3;
            };

            // Crisp procedural hexagonal distance field
            float hexDist(float2 p)
            {
                p = abs(p);
                float c = dot(p, normalize(float2(1.0, 1.7320508)));
                return max(c, p.x);
            }

            float hexEdge(float2 uv)
            {
                float2 r = float2(1.0, 1.7320508);
                float2 h = r * 0.5;
                float2 a = fmod(abs(uv), r) - h;
                float2 b = fmod(abs(uv - h), r) - h;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;
                float d = 0.5 - hexDist(gv);
                return smoothstep(0.06, 0.01, d);
            }

            v2f vert(appdata v)
            {
                v2f o;
                float pulse = 1.0 + sin(_Time.y * 4.5 + v.vertex.y * 5.0) * 0.018;
                float3 p = v.vertex.xyz * pulse;
                o.pos = UnityObjectToClipPos(float4(p, 1.0));
                o.uv = v.uv;
                o.localPos = v.vertex.xyz;
                float3 wp = mul(unity_ObjectToWorld, float4(p, 1.0)).xyz;
                o.normalW = UnityObjectToWorldNormal(v.normal);
                o.viewDirW = normalize(_WorldSpaceCameraPos - wp);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normalW);
                float3 v = normalize(i.viewDirW);
                float fresnel = pow(1.0 - saturate(abs(dot(n, v))), 2.2);

                float2 hexUv = i.uv * float2(_HexScale * 1.6, _HexScale) + float2(_Time.y * 0.15, -_Time.y * 0.25);
                float grid = hexEdge(hexUv);

                // Vertical energy scanline sweep
                float scan = exp(-pow(frac(i.localPos.y * 0.85 - _Time.y * 0.75) - 0.5, 2.0) * 42.0);

                float3 baseCol = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, _ModeBlend);
                float3 rimCol = lerp(float3(0.75, 0.98, 1.0), float3(1.0, 0.96, 0.72), _ModeBlend);

                float energy = fresnel * 1.35 + grid * (0.28 + fresnel * 0.95) + scan * 0.45;
                float3 col = lerp(baseCol, rimCol, saturate(fresnel * 0.8 + scan * 0.4));
                float alpha = saturate(energy * 0.72 * _Intensity);
                return fixed4(col * (_Intensity * 1.25), alpha);
            }
            ENDCG
        }
    }
}
