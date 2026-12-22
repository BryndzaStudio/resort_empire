Shader "Resort/Coastal Water"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [NoScaleOffset] _Lagoon ("Lagoon", 2D) = "white" {}
        [NoScaleOffset] _Shore ("Shore distance", 2D) = "black" {}
        [Toggle] _Island ("Painted shallows", Float) = 0
        _Speed ("Wave speed", Range(0,2)) = 1
        _Foam ("Foam", Range(0,1)) = 0.48
        _Drift ("Surface motion", Range(0,2)) = 1
        _Ripples ("Ripple strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_Lagoon);
            SAMPLER(sampler_Lagoon);
            TEXTURE2D(_Shore);
            SAMPLER(sampler_Shore);
            CBUFFER_START(UnityPerMaterial)
                float _Island, _Speed, _Foam, _Drift, _Ripples;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(world);
                o.world = world.xy;
                o.uv = uv;
                o.color = color;
                return o;
            }

            // Smooth random fields keep neighbouring pieces of a crest moving together.
            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f*f*(3.0-2.0*f);
                float4 x = cell.x + float4(0,1,0,1);
                float4 y = cell.y + float4(0,0,1,1);
                float4 h = frac(x*0.1031 + y*0.11369);
                h *= h + 33.33;
                h = frac(h*(h+h));
                float2 row = lerp(h.xz,h.yw,f.x);
                return lerp(row.x,row.y,f.y);
            }

            // A short curved crest with equal light and dark slopes. Both ends
            // vanish inside the cell so neighbouring wavelets move seamlessly.
            float Ripple(float2 uv, float t)
            {
                float3 seed = frac(floor(uv).xyx * float3(0.1031,0.11369,0.13787));
                seed += dot(seed, seed.yzx + 33.33);
                float3 rnd = frac((seed.xxy + seed.yzz) * seed.zyx);
                float2 d = frac(uv) - 0.5 - (rnd.xy - 0.5)*float2(0.22,0.48);
                float x = d.x * (2.65 + 1.8*rnd.z);
                float y = (d.y + (rnd.y-0.5)*0.12*x*x) * 6.2;
                float taper = saturate(1.0-x*x);
                float band = saturate(1.0-y*y);
                float pulse = 0.5 + 0.5*sin(t*(1.15+0.65*rnd.x) + 6.283*rnd.z);
                return 3.49*y*band*band*taper*taper*pulse;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world;
                float2 mapUV = 0.5 + p * 20.0 / float2(1152,760);
                float3 coast = SAMPLE_TEXTURE2D(_Shore,sampler_Shore,mapUV).rgb;
                float depth = coast.r * 6.375;
                float edge = coast.g * 1.59375;
                float t = _Time.y * _Speed;

                // Long, shallow swells. Drift the envelope more slowly than the crest.
                float2 q = float2(p.x + 0.14*p.y, p.y - 0.14*p.x);
                float wind = Noise(q*float2(0.33,0.65) + t*float2(0.047,-0.092));
                float bend = Noise(q*float2(0.61,1.12) - float2(0.08,0.21)*t + 13.7);
                float2 chopUV = float2(q.x*0.80, q.y*3.35 + bend*1.35);
                float chop = Noise(chopUV - float2(0.12,0.83)*t);
                float swell = sin(q.y*3.05 + wind*3.4 + bend - t*1.08);
                float2 flow = float2(0.16*(wind-0.5)+0.048*swell,
                                     0.098*swell+0.052*(chop-0.5))*_Drift;

                // Phase increases with distance and time, so surf travels landward.
                float phase = depth*7.4 + t*1.46 + 2.8*wind + 1.5*bend + 0.48*chop;
                float wave = cos(phase);
                float water = coast.b * smoothstep(0.02,0.22,edge);
                // World coordinates keep the two water renderers in phase.
                // Fade before the painted beach, rocks and pier.
                float ripple = 0.0;
                if (water > 0.0 && _Ripples > 0.0)
                {
                    float2 surface = p + float2(0.26*wind, 0.18*bend + 0.05*swell);
                    float2 a = float2(surface.x, surface.y - 0.07*surface.x);
                    float2 b = float2(surface.x, surface.y + 0.11*surface.x);
                    float longWave = Ripple(a*float2(0.35,1.04) - t*float2(0.042,0.29), t);
                    float shortWave = Ripple(b*float2(0.53,1.48) + t*float2(0.036,0.31) + 5.7, t);
                    ripple = (longWave + 0.68*shortWave) * smoothstep(0.14,0.65,edge) * _Ripples;
                    flow.y += 0.052*ripple*_Drift;
                }
                float2 extent = float2(44.8,25.2);
                float2 uv = 0.5 + (p + flow*water*0.52)/extent;
                // The JPG already contains the reef and sea. Continue only the
                // outer band of open water, never the pier, beyond the image.
                float2 outside = max(abs(uv-0.5)-0.5,0.0);
                float2 sampleUV = uv - sign(uv-0.5)*(outside + min(outside,0.022));
                half4 col = SAMPLE_TEXTURE2D(_Lagoon,sampler_Lagoon,sampleUV);
                float slope = 0.036*swell + 0.11*(chop-0.5) + 0.07*(wind-0.5);
                slope += 0.21*ripple;
                col.rgb *= 1.0 + slope*_Drift*water;
                if (_Island < 0.5)
                {
                    float2 uvA = (p + flow + t*_Drift*float2(0.064,-0.083))/10.24;
                    half3 detail = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uvA).rgb;
                    float blend = smoothstep(0.0,2.4,length(outside*extent));
                    col.rgb = lerp(col.rgb,col.rgb*(0.78+0.43*detail.g),blend);
                }
                else
                {
                    // Same background sample on both sides of the sprite boundary.
                    float2 border = min(i.uv,1.0-i.uv)*extent;
                    col.a = smoothstep(0.0,0.45,min(border.x,border.y));
                }

                float patches = smoothstep(0.32,0.82,bend*0.65 + wind*0.23 + chop*0.25);
                float breaker = smoothstep(0.62,0.99,wave)*(1.0-smoothstep(0.18,0.72,depth));
                float runup = 0.135 + 0.08*wave + 0.07*(chop-0.5);
                float fringe = 1.0-smoothstep(0.015,0.105,abs(edge-runup));
                float foam = (0.53*breaker*patches + fringe*(0.14+0.52*chop))
                           * coast.b * smoothstep(0.015,0.09,edge);
                col.rgb = lerp(col.rgb,half3(0.86,1,0.97),saturate(water*foam*_Foam));
                return col * i.color;
            }
            ENDHLSL
        }
    }
}
