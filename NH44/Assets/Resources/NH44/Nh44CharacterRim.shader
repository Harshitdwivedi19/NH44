Shader "NH44/Character Rim"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.35
        _Smoothness ("Smoothness", Range(0, 1)) = 0.45
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        _Wetness ("Rain Wetness", Range(0, 1)) = 0.45
        _RimColor ("Fresnel Rim Color", Color) = (0.72, 0.86, 1.0, 1)
        _RimPower ("Rim Power", Range(1, 8)) = 3.2
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.75
        _WrapSSS ("Backlight Wrap", Range(0, 1)) = 0.15
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _BaseMap_ST;
                float _BumpScale;
                float _Smoothness;
                float _Metallic;
                float _Wetness;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _WrapSSS;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float fogCoord    : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = nrm.normalWS;
                o.tangentWS = float4(nrm.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogCoord = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));

                // Optional micro-normal cloth/leather breakup
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 T = normalize(i.tangentWS.xyz);
                float3 B = normalize(cross(N, T) * i.tangentWS.w);
                N = normalize(T * nTS.x + B * nTS.y + N * nTS.z);

                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                // Subtle rain-darkening on upward-facing cloth/shoulders/hair
                float upMask = saturate(N.y * 0.75 + 0.25);
                albedo *= lerp(1.0, 0.80, _Wetness * upMask * (1.0 - _Metallic));

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                // Wrapped diffuse + soft subsurface backlight approximation for cloth/skin
                float ndlRaw = dot(N, L);
                float ndl = saturate((ndlRaw + _WrapSSS) / (1.0 + _WrapSSS));
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float3 diffuse = albedo * (1.0 - _Metallic * 0.85) * mainLight.color * ndl * atten;

                // Ambient sky/ground hemisphere
                float3 ambient = albedo * SampleSH(N) * 0.85;

                // Specular + rain-slicked clear coat highlight on top edges
                float effSmooth = saturate(_Smoothness + _Wetness * upMask * 0.22);
                float specPow = lerp(12.0, 140.0, effSmooth * effSmooth);
                float ndh = saturate(dot(N, H));
                float3 specTint = lerp(float3(1, 1, 1), albedo, _Metallic);
                float specStrength = lerp(0.08, 0.95, effSmooth) * lerp(1.0, 1.45, _Metallic);
                float3 specular = specTint * mainLight.color * pow(ndh, specPow) * specStrength * atten;

                // Fresnel rim light tracing hero silhouette against monsoon dusk
                float fresnel = pow(1.0 - saturate(dot(N, V)), _RimPower);
                float rimMask = saturate(0.35 + upMask * 0.65);
                float3 rim = _RimColor.rgb * fresnel * _RimStrength * rimMask;

                float3 color = ambient + diffuse + specular + rim;
                color = MixFog(color, i.fogCoord);
                return float4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings VertShadow(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                return o;
            }
            float4 FragShadow(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
