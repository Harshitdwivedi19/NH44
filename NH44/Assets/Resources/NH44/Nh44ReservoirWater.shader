Shader "NH44/Reservoir Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.08, 0.28, 0.36, 0.86)
        _DeepColor ("Deep Color", Color) = (0.02, 0.08, 0.14, 0.96)
        _SkyColor ("Sky Reflection Color", Color) = (0.62, 0.70, 0.80, 1.0)
        _AnomalyColor ("Anomaly Glow Color", Color) = (0.62, 0.24, 1.0, 1.0)
        _AnomalyPos ("Anomaly World Pos", Vector) = (44, 0.4, 822, 1)
        _WaveScale ("Wave Scale", Float) = 0.28
        _WaveSpeed ("Wave Speed", Float) = 0.85
        _CausticStrength ("Caustic Strength", Range(0, 2)) = 0.75
        _RippleStrength ("Rain Ripple Strength", Range(0, 2)) = 0.65
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _SkyColor;
                float4 _AnomalyColor;
                float4 _AnomalyPos;
                float _WaveScale;
                float _WaveSpeed;
                float _CausticStrength;
                float _RippleStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogCoord    : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float RainRipples(float2 uv, float t)
            {
                float2 cell = floor(uv);
                float2 f = frac(uv) - 0.5;
                float rnd = Hash21(cell);
                float phase = frac(t * 0.65 + rnd);
                float d = length(f);
                float ring = sin((d - phase * 0.48) * 44.0) * exp(-d * 7.0) * (1.0 - phase);
                return ring * smoothstep(0.0, 0.08, phase);
            }

            float Caustics(float2 p, float t)
            {
                float2 a = p * 1.1 + float2(t * 0.35, -t * 0.22);
                float2 b = p * 1.65 + float2(-t * 0.28, t * 0.31);
                float v = abs(sin(a.x + sin(a.y)) * cos(a.y + cos(a.x)));
                float w = abs(sin(b.x + cos(b.y)) * sin(b.y + sin(b.x)));
                return pow(saturate(1.0 - min(v, w)), 4.0);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                posWS.y += sin(posWS.x * 0.45 + _Time.y * 1.6) * 0.025 + cos(posWS.z * 0.38 + _Time.y * 1.3) * 0.025;
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.fogCoord = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 wp = i.positionWS.xz * _WaveScale;

                // Dual-layer moving wave slope + raindrop ripple rings
                float wx = cos(wp.x * 2.2 + t) * 0.08 + sin(wp.y * 3.1 - t * 1.2) * 0.06;
                float wz = sin(wp.y * 2.0 + t * 0.9) * 0.08 + cos(wp.x * 2.8 + t * 1.1) * 0.06;
                float rip = RainRipples(i.positionWS.xz * 0.55, _Time.y) * _RippleStrength;
                float3 N = normalize(float3(wx + rip * 0.32, 1.0, wz + rip * 0.32));

                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.2);

                // Depth tint + animated submerged caustics
                float distToCenter = length(i.positionWS.xz - _AnomalyPos.xz);
                float edgeMask = saturate(distToCenter / 22.0);
                float3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, edgeMask);
                float c = Caustics(wp * 0.95 + N.xz * 0.8, t) * _CausticStrength * (0.45 + 0.55 * edgeMask);
                waterCol += float3(0.28, 0.58, 0.68) * c;

                // Fresnel sky reflection + main sun specular sparkle
                Light mainLight = GetMainLight();
                float3 H = normalize(normalize(mainLight.direction) + V);
                float spec = pow(saturate(dot(N, H)), 140.0) * 1.4;
                float3 col = lerp(waterCol, _SkyColor.rgb, fresnel * 0.78) + mainLight.color * spec;

                // Violet supernatural anomaly shimmer radiating across reservoir surface
                float anomFalloff = exp(-distToCenter * 0.09);
                float pulse = 0.75 + 0.25 * sin(_Time.y * 2.2 - distToCenter * 0.6);
                col += _AnomalyColor.rgb * anomFalloff * pulse * (0.55 + fresnel * 0.85);

                col = MixFog(col, i.fogCoord);
                float alpha = lerp(_ShallowColor.a, 0.98, fresnel);
                return float4(col, alpha);
            }
            ENDHLSL
        }
    }
}
