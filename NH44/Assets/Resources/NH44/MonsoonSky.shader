Shader "NH44/Monsoon Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float3 _SunDir;
            float4 _Climate; // daylight, golden hour, cloud cover, dust
            float3 _Horizon;
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
            struct Varyings { float4 clip : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(float3 p : POSITION)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(p);
                o.dir = p;
                return o;
            }

            float skyNoise(float2 p)
            {
                return SAMPLE_TEXTURE2D(_Weather, sampler_Weather, p).r;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = max(d.y, 0);
                float day = _Climate.x, gold = _Climate.y, cover = _Climate.z;
                float3 zenith = lerp(float3(.004,.009,.033),float3(.055,.245,.64),day);
                zenith = lerp(zenith, float3(.22,.24,.29)*(.12+day),cover*.65);
                float3 horizon = lerp(_Horizon, float3(.72,.44,.23)*(.06+day), _Climate.w);
                float3 sky = lerp(horizon,zenith,1-exp(-3.2*h));
                float2 uv = d.xz / (h + .095);
                float2 wind = _Time.y * float2(.00062,.00019);
                float2 p = uv*.029 + wind;
                float f = .54*skyNoise(p) + .27*skyNoise(p*2.1 + wind)
                        + .13*skyNoise(p*5.4) + .06*skyNoise(p*13.0);
                float clouds = smoothstep(.57-.29*cover,.72-.22*cover,f)*smoothstep(.0,.16,h);

                float mu = saturate(dot(d, _SunDir));
                float3 sunTint = lerp(float3(1,.91,.72),float3(1,.39,.096),gold);
                sky += sunTint * day * (.34*pow(mu,9) + 1.7*pow(mu,240) + 16*smoothstep(.99992,.999985,mu));
                float3 moon = normalize(float3(-.47,.52,-.71));
                float m = saturate(dot(d,moon));
                float stars = smoothstep(.963,.999,skyNoise(uv*.84)) * smoothstep(.12,.48,h);
                sky += (1-day)*float3(.55,.72,1)*(.13*pow(m,72) + 2.5*smoothstep(.9998,.99994,m) + stars);
                float3 lit = lerp(float3(.55,.66,.79), float3(1.5,1.48,1.39), saturate(2.7-3*f));
                lit = lerp(lit, sunTint*1.35, gold*.75);
                float3 cloud = lerp(float3(.027,.039,.072),lit*(1-.56*cover),day);
                sky = lerp(sky,cloud,clouds*.95);
                return float4(lerp(horizon,sky,smoothstep(-.015,.055,d.y)),1);
            }
            ENDHLSL
        }
    }
}
