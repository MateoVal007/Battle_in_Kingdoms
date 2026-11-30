Shader "BattleInKingdoms/Mage Protection Shield"
{
    Properties
    {
        _CoreColor ("Core Color", Color) = (0.18, 0.72, 1.0, 0.08)
        _RimColor  ("Rim Color", Color)  = (0.38, 0.92, 1.0, 0.62)
        _FresnelPower ("Fresnel Power", Range(1.0, 6.0)) = 2.6
        _PulseSpeed ("Pulse Speed", Float) = 2.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "ProtectionShield"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _RimColor;
                float _FresnelPower;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
                float3 posOS      : TEXCOORD2;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS   = TransformObjectToWorldNormal(i.normalOS);
                o.viewDirWS  = GetWorldSpaceNormalizeViewDir(posWS);
                o.posOS      = i.positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.viewDirWS);
                float ndotv = saturate(dot(n, v));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                // Soft scrolling arcane energy bands (unlit -> never washes out solid blue from scene lights!)
                float t = _Time.y;
                float wave1 = sin(i.posOS.y * 16.0 - t * 3.2) * 0.5 + 0.5;
                float wave2 = sin((i.posOS.x + i.posOS.z) * 14.0 + t * 2.1) * 0.5 + 0.5;
                float shimmer = (wave1 * 0.65 + wave2 * 0.35) * 0.14 * fresnel;
                float pulse = 0.90 + 0.10 * sin(t * _PulseSpeed);

                half3 rgb = lerp(_CoreColor.rgb, _RimColor.rgb, fresnel) * pulse + half3(0.25, 0.85, 1.0) * shimmer;
                half alpha = saturate(lerp(_CoreColor.a, _RimColor.a, fresnel) + shimmer * 0.55);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
