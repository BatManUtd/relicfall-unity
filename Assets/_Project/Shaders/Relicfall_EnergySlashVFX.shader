Shader "Relicfall/EnergySlashVFX"
{
    Properties
    {
        _MainTex("Slash Alpha Ribbon", 2D) = "white" {}
        [HDR] _CoreColor("Inner Plasma Core", Color) = (1.6, 0.95, 0.55, 1)
        [HDR] _EdgeColor("Outer Arc Energy", Color) = (0.21, 1.45, 1.85, 1)
        _ScrollSpeed("Arc Flow Speed", Float) = 3.2
        _Dissolve("Dissolve Progress", Range(0, 1)) = 0.0
        _EdgeWidth("Core Highlight Width", Range(0.05, 0.6)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend One One
        Cull Off
        ZWrite Off

        Pass
        {
            Name "EnergySlash"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4  _CoreColor;
                half4  _EdgeColor;
                float  _ScrollSpeed;
                half   _Dissolve;
                half   _EdgeWidth;
            CBUFFER_END

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 flowUV = IN.uv;
                flowUV.x -= _Time.y * _ScrollSpeed;

                half texMask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, flowUV).r;
                half radialFade = sin(saturate(IN.uv.x) * 3.14159h) * sin(saturate(IN.uv.y) * 3.14159h);
                half alpha = smoothstep(_Dissolve, _Dissolve + 0.18h, texMask * radialFade);

                half coreBand = smoothstep(1.0h - _EdgeWidth, 1.0h, radialFade);
                half3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, coreBand) * alpha * IN.color.rgb * IN.color.a;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
