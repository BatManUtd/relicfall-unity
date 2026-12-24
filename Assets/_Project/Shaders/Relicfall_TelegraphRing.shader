Shader "Relicfall/TelegraphRing"
{
    Properties
    {
        [HDR] _RingColor("Hazard Color", Color) = (1.5, 0.22, 0.30, 1)
        _FillProgress("Charge Progress", Range(0, 1)) = 0.0
        _BorderWidth("Outer Border Width", Range(0.01, 0.15)) = 0.05
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+5"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _RingColor;
                half  _FillProgress;
                half  _BorderWidth;
            CBUFFER_END

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv * 2.0 - 1.0;
                half dist = length(centered);
                if (dist > 1.0h) discard;

                half outerRing = smoothstep(1.0h - _BorderWidth - 0.02h, 1.0h - _BorderWidth, dist);
                half innerWave = smoothstep(_FillProgress + 0.02h, _FillProgress - 0.04h, dist);
                half pulse = 0.85h + 0.15h * sin(_Time.y * 14.0h);

                half alpha = saturate(outerRing * 0.92h + innerWave * (0.18h + _FillProgress * 0.34h)) * pulse;
                return half4(_RingColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
