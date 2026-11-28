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
                float h = saturate(dot(d, _LocalUp));
                // Art bible: deep indigo zenith, lavender-pink horizon.
                float3 sky = lerp(float3(.86,.66,.94), float3(.24,.20,.66), pow(h, .6));
                sky = lerp(sky, float3(.12,.10,.40), smoothstep(.55, 1, h) * .55);
                float sun = saturate(dot(d, _SunDirection));
                sky += float3(.55,.38,.15) * pow(sun,80);
                sky = lerp(sky,float3(1.8,1.45,.88),smoothstep(.9984,.9989,sun));
                // Stars only high above the horizon.
                float3 starCell = floor(d * 260);
                float star = step(.9965, hash(starCell)) * smoothstep(.35, .8, h);
                sky += star * float3(.9,.9,1);
                // Striped gas giant with rings of pink and violet bands, plus a small grey moon.
                float3 giantAxis = normalize(float3(.62, .42, .66));
                float4 giant = Body(d, giantAxis, .30, _SunDirection);
                if (giant.a > 0)
                {
                    float lat = dot(giant.xyz, normalize(float3(.25, 1, -.1)));
                    float swirl = noise(giant.xyz * 4) * .9;
                    float bands = sin(lat * 15 + swirl * 3.2);
                    float3 tone = lerp(float3(.98,.55,.86), float3(.55,.38,.92), smoothstep(-.4, .4, bands));
                    tone = lerp(tone, float3(.46,.78,.98), smoothstep(.75, .95, sin(lat * 7 + swirl * 5)) * .6);
                    sky = lerp(sky, tone * (.45 + .75 * giant.a), saturate(giant.a * 4));
                }
                float4 moon = Body(d, normalize(float3(.30, .50, .82)), .035, _SunDirection);
                if (moon.a > 0) sky = lerp(sky, float3(.80,.76,.90) * (.5 + .6 * moon.a), saturate(moon.a * 4));
                float3 p = d * 5.4 / (.58 + .55*h) + _LocalUp*h*2.8 + float3(_Time.y*.017,0,0);
                float cloud = noise(p)*.52 + noise(p*2.1)*.27 + noise(p*4.4)*.14 + noise(p*9)*.07;
                float cover = smoothstep(.53,.58,cloud)*smoothstep(.01,.16,h)*(1 - smoothstep(.5,.9,h));
                float3 cloudColor = lerp(float3(.62,.48,.90), float3(.98,.86,.98), smoothstep(.54,.66,cloud));
                // Palette above is authored in sRGB; the project renders in linear space.
                return half4(SRGBToLinear(saturate(lerp(sky, cloudColor, cover))) + max(0, sky - 1),1);
            }
            ENDHLSL
        }
    }
}
