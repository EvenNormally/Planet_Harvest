Shader "Planet Harvest/Earth Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            float3 _LocalUp, _SunDirection;
            struct Output { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            Output Vert(float4 p : POSITION)
            {
                Output o;
                o.pos = TransformObjectToHClip(p.xyz);
                o.ray = p.xyz;
                return o;
            }
            float hash(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            float noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                float4 a = float4(hash(i), hash(i+float3(0,1,0)), hash(i+float3(0,0,1)), hash(i+float3(0,1,1)));
                float4 b = float4(hash(i+float3(1,0,0)),hash(i+float3(1,1,0)),hash(i+float3(1,0,1)),hash(i+1));
                float4 x = lerp(a,b,f.x);
                return lerp(lerp(x.x,x.y,f.y),lerp(x.z,x.w,f.y),f.z);
            }
            // A celestial body as a disc in a fixed world direction, shaded by the sun.
            // Returns rgb plus coverage in alpha.
            float4 Body(float3 d, float3 axis, float angularRadius, float3 sun)
            {
                float c = dot(d, axis);
                float edge = cos(angularRadius);
                if (c < edge - 0.002) return 0;
                float3 side = normalize(cross(axis, float3(0.12, 1, 0.07)));
                float3 up = cross(side, axis);
                float2 disc = float2(dot(d, side), dot(d, up)) / sin(angularRadius);
                float z = sqrt(saturate(1 - dot(disc, disc)));
                float3 normal = normalize(disc.x * side + disc.y * up - z * axis);
                float light = saturate(dot(normal, sun) * 0.8 + 0.35);
                return float4(normal, smoothstep(edge - 0.002, edge + 0.0015, c) * light);
            }

            half4 Frag(Output i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float hs = dot(d, _LocalUp);
                float h = saturate(hs);
                // References: clear periwinkle zenith, bright lavender-white horizon haze (sRGB).
                float3 sky = lerp(float3(.78,.78,.97), float3(.42,.46,.90), pow(h, .55));
                sky = lerp(sky, float3(.30,.33,.82), smoothstep(.6, 1, h) * .5);
                // Below the horizon (seen from heights): the haze continues, slightly darker.
                sky = lerp(sky, float3(.62,.62,.86), saturate(-hs * 3));
                float sun = saturate(dot(d, _SunDirection));
                sky += float3(.30,.24,.10) * pow(sun, 24) + float3(.5,.4,.2) * pow(sun, 200);
                sky = lerp(sky, float3(1.9,1.7,1.2), smoothstep(.9986,.9991,sun));
                // A few stars only straight overhead (the station view of the planet keeps its night sky elsewhere).
                float3 starCell = floor(d * 260);
                float star = step(.9985, hash(starCell)) * smoothstep(.9, 1, h) * .35;
                sky += star * float3(.9,.9,1);
                // Banded gas giant (smaller than before) and a small moon, fixed in the planet's sky.
                float3 giantAxis = normalize(float3(.62, .42, .66));
                float4 giant = Body(d, giantAxis, .17, _SunDirection);
                if (giant.a > 0)
                {
                    float lat = dot(giant.xyz, normalize(float3(.25, 1, -.1)));
                    float swirl = noise(giant.xyz * 4) * .9;
                    float bands = sin(lat * 15 + swirl * 3.2);
                    float3 tone = lerp(float3(.96,.62,.86), float3(.60,.48,.92), smoothstep(-.4, .4, bands));
                    tone = lerp(tone, float3(.50,.76,.98), smoothstep(.75, .95, sin(lat * 7 + swirl * 5)) * .5);
                    // Haze in front of the giant near the horizon.
                    tone = lerp(tone, sky, .35 * (1 - smoothstep(.1, .5, h)));
                    sky = lerp(sky, tone * (.55 + .6 * giant.a), saturate(giant.a * 4));
                }
                float4 moon = Body(d, normalize(float3(.30, .50, .82)), .03, _SunDirection);
                if (moon.a > 0) sky = lerp(sky, float3(.84,.80,.94) * (.55 + .55 * moon.a), saturate(moon.a * 4));
                // Cumulus: bright tops facing the sun, soft lavender undersides, flat-ish bases near the horizon.
                float3 p = d * 4.6 / (.45 + .6*h) + _LocalUp*h*2.4 + float3(_Time.y*.012,0,0);
                float cloud = noise(p)*.5 + noise(p*2.1)*.27 + noise(p*4.4)*.15 + noise(p*9)*.08;
                float cover = smoothstep(.55,.6,cloud)*smoothstep(.02,.14,h)*(1 - smoothstep(.45,.85,h));
                float top = saturate((cloud - .55) * 6);
                float3 cloudColor = lerp(float3(.70,.70,.93), float3(1,.99,1), top);
                cloudColor = lerp(cloudColor, float3(1,.96,.92), pow(sun, 6) * .4);
                // Palette above is authored in sRGB; the project renders in linear space.
                return half4(SRGBToLinear(saturate(lerp(sky, cloudColor, cover))) + max(0, sky - 1),1);
            }
            ENDHLSL
        }
    }
}
