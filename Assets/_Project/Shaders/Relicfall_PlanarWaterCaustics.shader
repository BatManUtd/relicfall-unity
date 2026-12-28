Shader "Relicfall/PlanarWaterCaustics"
{
    Properties
    {
        _ShallowColor("Shallow Oasis Tint", Color) = (0.14, 0.56, 0.64, 0.82)
        _DeepColor("Deep Water Tint", Color) = (0.04, 0.16, 0.24, 0.94)
        [HDR] _CausticsColor("Voronoi Caustics Glow", Color) = (0.45, 1.35, 1.55, 1)
        _CausticsScale("Caustics Tiling", Float) = 2.6
        _CausticsSpeed("Caustics Flow Speed", Float) = 0.65
        _CausticsStrength("Caustics Intensity", Range(0, 2.5)) = 1.15
        _ReflectionDistortion("Planar Reflection Wave Distortion", Range(0, 0.08)) = 0.022
        _ReflectionStrength("Planar Reflection Strength", Range(0, 1)) = 0.78
        _FresnelPower("Water Fresnel Power", Range(1, 8)) = 4.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            Name "PlanarWater"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            TEXTURE2D(_PlanarReflectionTex); SAMPLER(sampler_PlanarReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _CausticsColor;
                float _CausticsScale;
                float _CausticsSpeed;
                half  _CausticsStrength;
                half  _ReflectionDistortion;
                half  _ReflectionStrength;
                half  _FresnelPower;
            CBUFFER_END

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // Animated Procedural Voronoi Caustics
            half VoronoiCaustic(float2 uv, float t)
            {
                float2 n = floor(uv);
                float2 f = frac(uv);
                float minDist = 8.0;
                float secondDist = 8.0;

                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j);
                        float2 o = Hash22(n + g);
                        o = 0.5 + 0.45 * sin(t + 6.2831 * o);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < minDist)
                        {
                            secondDist = minDist;
                            minDist = d;
                        }
                        else if (d < secondDist)
                        {
                            secondDist = d;
                        }
                    }
                }
                float edge = sqrt(secondDist) - sqrt(minDist);
                return pow(saturate(1.0 - edge * 2.8), 3.0);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.screenPos  = ComputeScreenPos(pos.positionCS);
                OUT.fogFactor  = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _CausticsSpeed;
                float2 wp = IN.positionWS.xz * _CausticsScale;

                // Dual-layer counter-drifting procedural water caustics
                half c1 = VoronoiCaustic(wp + float2(t * 0.25, t * 0.18), t);
                half c2 = VoronoiCaustic(wp * 1.35 - float2(t * 0.20, -t * 0.24), t * 1.15);
                half caustics = saturate((c1 + c2) * 0.65h);

                // Planar Reflection sampling with subtle ripple distortion
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float2 ripple = float2(
                    sin(IN.positionWS.x * 2.8 + t * 2.2),
                    cos(IN.positionWS.z * 2.6 - t * 1.9)
                ) * _ReflectionDistortion;
                half3 planarRefl = SAMPLE_TEXTURE2D(_PlanarReflectionTex, sampler_PlanarReflectionTex, saturate(screenUV + ripple)).rgb;

                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half fresnel = pow(1.0h - saturate(viewDir.y), _FresnelPower);

                half3 baseWater = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(0.35h + caustics * 0.5h));
                half3 col = lerp(baseWater, planarRefl, saturate(fresnel * 0.65h + _ReflectionStrength * 0.45h));
                col += _CausticsColor.rgb * caustics * _CausticsStrength;
                col = MixFog(col, IN.fogFactor);

                return half4(col, lerp(_ShallowColor.a, 0.98h, fresnel));
            }
            ENDHLSL
        }
    }
}
