Shader "Planet Harvest/Window Planet"
{
    // The planet as the windows of the station show it (Station/WindowPlanet): the snapshot mesh of Art/PlanetGlobe under
    // a scale, in front of the live planet. The mesh gives the shape, colour and relief come per pixel from the maps of
    // Art/PlanetSurfaceMaps (by the direction from the planet's centre), the light from Art/Shaders/WindowPlanetLight.hlsl:
    // a real day and a dark night, the sun on the sea, shadows of the clouds, the air in between. No fog, no shadow maps and
    // no outlines. The depth passes are needed: the outlines of the terrain (Art/ShaderLookFeature) compare themselves with
    // the camera depth, and without them the live planet's lines would be drawn over this one.
    // This material is the master of the look: Station/WindowPlanet hands its values on to the clouds and the air.
    Properties
    {
        // Relief: how much steeper the ground counts for the light than it is; Night: rest of light on the dark side;
        // Lights: strength of glowing biomes and of the crew's own base; Glint: sun on the sea.
        _Look ("Relief, Night, Lights, Glint", Vector) = (1.6,.035,1.6,1)
        _Grade ("Saturation, Brightness", Vector) = (1,1,0,0)
        // Cover: strength of the clouds; Streaks: share of the high streaks; Clearing: how far they thin out over the base,
        // pits and peaks; Shadow: how dark their shadows are.
        _Cover ("Cover, Streaks, Clearing, Shadow", Vector) = (.92,.35,.8,1)
        _Air ("Air", Color) = (.485,.71,1,1)
        // x radius of the planet, y outer edge of the air (planet metres, set by the script), z strength, w height scale as a share of its thickness
        _Shell ("Planet, Edge, Strength, Scale", Vector) = (340,370.6,.6,.2)
        // Set by the script: angles of the two layers of clouds, z radius of the clouds, w level of the night map for the clearing
        [HideInInspector] _Weather ("Weather", Vector) = (0,0,357,3)
        [NoScaleOffset] _AlbedoMap ("Colour", Cube) = "black" {}
        [NoScaleOffset] _NormalMap ("Normals", Cube) = "grey" {}
        [NoScaleOffset] _NightMap ("Night", Cube) = "black" {}
        [NoScaleOffset] _CloudMap ("Clouds", Cube) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Look, _Grade, _Cover, _Air, _Shell, _Weather;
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
            #include "Assets/_Game/Art/Shaders/WindowPlanetLight.hlsl"
            #include "Assets/_Game/Art/Shaders/WindowPlanetMaps.hlsl"

            TEXTURECUBE(_AlbedoMap); SAMPLER(sampler_AlbedoMap);
            TEXTURECUBE(_NormalMap); SAMPLER(sampler_NormalMap);

            struct Input { float4 p : POSITION; };
            struct Output { float4 pos : SV_POSITION; float3 local : TEXCOORD0; };

            Output Vert(Input v)
            {
                Output o;
                o.pos = TransformObjectToHClip(v.p.xyz);
                o.local = v.p.xyz;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                // Everything in planet metres, the planet's centre is the origin.
                float3 up = normalize(i.local), eye = TransformWorldToObject(GetCameraPositionWS());
                float3 along = i.local - eye;
                float reach = length(along);
                along /= reach;
                float3 sun = TransformWorldToObjectDir(_MainLightPosition.xyz);

                float4 colour = SAMPLE_TEXTURECUBE(_AlbedoMap, sampler_AlbedoMap, up);
                float4 relief = SAMPLE_TEXTURECUBE(_NormalMap, sampler_NormalMap, up);
                float3 lights = SAMPLE_TEXTURECUBE(_NightMap, sampler_NightMap, up).rgb;
                // Stored as square roots (PsStore).
                colour.rgb *= colour.rgb;
                lights *= lights;
                // Walls (coast cliffs, the sides of a pit) stand along the direction the maps are read in, so their colour
                // would run down them in streaks: they take the blurred colour of their surroundings as banded rock instead.
                float3 face = normalize(cross(ddy(i.local), ddx(i.local)));
                float wall = smoothstep(0.50, 0.80, 1.0 - abs(dot(face, up)));
                float3 around = SAMPLE_TEXTURECUBE_LOD(_AlbedoMap, sampler_AlbedoMap, up, 5).rgb;
                around *= around;
                float tone = dot(around, float3(0.2126, 0.7152, 0.0722));
                float3 rock = lerp(around, tone * float3(1.10, 0.96, 0.84), 0.75) * (0.78 + 0.16 * step(0.5, frac(length(i.local) / 2.5)));
                colour.rgb = lerp(colour.rgb, rock, wall);
                colour.a *= 1.0 - wall;
                colour.rgb = max(lerp(dot(colour.rgb, float3(0.2126, 0.7152, 0.0722)).xxx, colour.rgb, _Grade.x), 0.0) * _Grade.y;

                // The shadow of the clouds falls towards the night, the lower the sun the farther.
                float3 above = normalize(up * _Shell.x + sun * ((_Weather.z - _Shell.x) / max(dot(up, sun), 0.12)));
                float shadow = CloudDensity(above) * _Cover.x * _Cover.w;

                float3 lit = WpGround(i.local, up, -along, sun, colour, normalize(relief.xyz * 2.0 - 1.0), relief.a, lights, shadow, _MainLightColor.rgb, _Look);
                float4 air = WpAir(eye, along, reach, sun, _MainLightColor.rgb, _Shell, _Air.rgb);
                return half4(lit * (1.0 - air.a) + air.rgb, 1);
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
