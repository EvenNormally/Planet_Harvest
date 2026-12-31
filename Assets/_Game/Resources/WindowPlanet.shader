Shader "Planet Harvest/Window Planet"
{
    // The planet as the windows of the station show it (Station/WindowPlanet): the snapshot mesh of Art/PlanetGlobe under
    // a scale, in front of the live planet. Lit by the scene's main light like the hull of the station; the night side keeps
    // a cool light of its own, because the planet must be recognised from every point of the orbit. No fog, no shadows and
    // no outlines. The depth passes are needed: the outlines of the terrain (Art/ShaderLookFeature) compare themselves with
    // the camera depth, and without them the live planet's lines would be drawn over this one.
    //   COLOR       land colour (sRGB, converted here)
    //   TEXCOORD0   xyz water colour (sRGB), w metres of water above the ground (negative on land)
    Properties
    {
        _Night ("Night light", Color) = (.62,.68,.83,1)
        _Air ("Air", Color) = (.45,.76,1,1)
        // Relief: how much steeper the ground counts for the light than in the mesh; Grain: mottling of the land;
        // Rim: brightness of the air at the limb; Glint: sun on the water.
        _Look ("Relief, Grain, Rim, Glint", Vector) = (.8,.14,.8,1.1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Night;
            float4 _Air;
            float4 _Look;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Globe"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Input { float4 p : POSITION; float3 n : NORMAL; half4 colour : COLOR; float4 water : TEXCOORD0; };
            struct Output
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 up : TEXCOORD2;
                half3 land : TEXCOORD3;
                float4 water : TEXCOORD4;
                float3 local : TEXCOORD5;
            };

            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.n);
                // The planet's centre is the origin of the mesh.
                o.up = TransformObjectToWorldDir(v.p.xyz);
                o.land = SRGBToLinear(v.colour.rgb);
                o.water = float4(SRGBToLinear(v.water.rgb), v.water.w);
                o.local = v.p.xyz;
                return o;
            }

            float Hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 Frag(Output i) : SV_Target
            {
                float3 up = normalize(i.up);
                half wet = smoothstep(-0.12, 0.18, i.water.w);
                // The slope away from the planet's up counts more than it is: craters and ridges read from far away.
                float3 ground = normalize(i.normal);
                ground = normalize(ground + (ground - up) * _Look.x);
                float3 n = normalize(lerp(ground, up, wet));
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);

                // Mottled land in planet metres (14 and 6 m): hides the straight blends between the vertices.
                half grain = (half)(Noise(i.local / 14) * 0.6 + Noise(i.local / 6) * 0.4);
                half3 land = i.land * (1 + (grain * 2 - 1) * (half)_Look.y);
                half3 colour = lerp(land, i.water.rgb, wet);
                // A bright line where the water meets the land keeps small lakes readable from afar.
                half shore = wet * (1 - smoothstep(0.2, 1.4, i.water.w));
                colour = lerp(colour, half3(0.75, 0.95, 0.92), shore * 0.35h);

                // Day: the ramp of the hull (PlanetToon.hlsl) on the ground's own normal, inside a wide soft terminator of the
                // whole ball, so no slope is lit far beyond it.
                float3 toSun = _MainLightPosition.xyz;
                half facing = (half)dot(n, toSun);
                half height = (half)dot(up, toSun);
                half dayside = smoothstep(-0.16h, 0.24h, height);
                half day = smoothstep(-0.06h, 0.34h, facing) * dayside;
                half3 sunny = colour * (0.80h + 0.30h * saturate(facing)) * _MainLightColor.rgb;

                // Night: a cool light from beside the viewer, so relief reads there too. Built on the planet's z axis, which is
                // never the line of sight: the orbit runs round it. It does not turn with the viewer's head.
                float3 toEye = normalize(GetCameraPositionWS() - TransformObjectToWorld(float3(0, 0, 0)));
                float3 axis = TransformObjectToWorldDir(float3(0, 0, 1));
                float3 fill = normalize(toEye * 0.75 + cross(toEye, axis) * 0.5 + axis * 0.45);
                half3 dark = colour * _Night.rgb * (0.68h + 0.42h * (half)saturate(dot(n, fill)));
                half3 lit = lerp(dark, sunny, day);

                // The sun on the water: a tight glint, slightly broken, in a broad sheen.
                half mirror = (half)saturate(dot(n, normalize(toSun + view)));
                half glint = pow(mirror, 140) * (0.6h + 0.8h * grain) + pow(mirror, 18) * 0.12h;
                lit += _MainLightColor.rgb * (glint * wet * dayside * (half)_Look.w);

                // Air: seen edge-on at the limb it veils the ground and shines, on the night side only faintly.
                half edge = pow(1 - (half)saturate(dot(up, view)), 3);
                half3 air = _Air.rgb * (lerp(0.30h, 1.0h, smoothstep(-0.35h, 0.35h, height)) * (half)_Look.z);
                lit = lerp(lit, air, edge * 0.6h) + air * (edge * 0.25h);
                return half4(lit, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex PlanetDepthVert
            #pragma fragment PlanetDepthFrag
            #include "Assets/_Game/Art/Shaders/PlanetDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex PlanetDepthVert
            #pragma fragment PlanetDepthNormalsFrag
            #include "Assets/_Game/Art/Shaders/PlanetDepth.hlsl"
            ENDHLSL
        }
    }
}
