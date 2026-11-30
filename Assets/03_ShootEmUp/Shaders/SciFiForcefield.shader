Shader "Kingdoms/SciFiForcefield"
{
    Properties
    {
        _BaseColor ("Field Color", Color) = (0.14, 0.88, 1.0, 0.38)
        _RimColor ("Rim Color", Color) = (0.45, 0.96, 1.0, 1.0)
        _ScanDensity ("Scan Density", Float) = 12.0
        _Speed ("Scroll Speed", Float) = 2.6
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Forcefield"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                float _ScanDensity;
                float _Speed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = nrm.normalWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float fresnel = pow(1.0 - abs(dot(N, V)), 2.0);

                // Scrolling sci-fi holographic scanlines + diamond lattice
                float scan = sin(IN.positionWS.y * _ScanDensity - _Time.y * _Speed * 3.0) * 0.5 + 0.5;
                float diag1 = abs(frac((IN.positionWS.x + IN.positionWS.y) * 1.4) - 0.5);
                float diag2 = abs(frac((IN.positionWS.x - IN.positionWS.y) * 1.4) - 0.5);
                float grid = smoothstep(0.42, 0.49, max(diag1, diag2));

                float pulse = 0.8 + 0.2 * sin(_Time.y * 4.0);
                half3 col = lerp(_BaseColor.rgb, _RimColor.rgb, saturate(fresnel + grid * 0.55)) * (1.25 * pulse);
                float alpha = saturate(_BaseColor.a * (0.55 + scan * 0.45) + fresnel * 0.55 + grid * 0.35);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
