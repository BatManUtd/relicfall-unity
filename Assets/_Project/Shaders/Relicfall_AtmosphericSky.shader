Shader "Relicfall/AtmosphericSky"
{
    Properties
    {
        _TopColor("Zenith Sky Color", Color) = (0.18, 0.39, 0.64, 1)
        _HorizonColor("Horizon Haze Color", Color) = (0.96, 0.69, 0.42, 1)
        [HDR] _SunColor("Sun Halo Color", Color) = (1.8, 1.38, 0.88, 1)
        _SunDirection("Sun Direction", Vector) = (0.45, 0.28, 0.84, 0)
        _Exponent("Horizon Falloff", Range(0.2, 2.5)) = 0.62
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dirWS : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _SunColor;
                float4 _SunDirection;
                half _Exponent;
            CBUFFER_END

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirWS = normalize(IN.positionOS.xyz);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.dirWS);
                half h = saturate(dir.y * 1.15h + 0.12h);
                half3 col = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(h, _Exponent));
                float sunDot = max(dot(dir, normalize(_SunDirection.xyz)), 0.0);
                half halo = (half)pow(sunDot, 10.0) * 0.48h + (half)pow(sunDot, 120.0) * 1.25h;
                col += _SunColor.rgb * halo;
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
