Shader "Planet Harvest/Window Planet Clouds"
{
    // The clouds of the planet in the station's windows (Station/WindowPlanet): a sphere a little over the ground, its mesh in
    // planet metres. Premultiplied, after the air of the rim (WindowPlanetHalo.shader) and before all other transparent things.
    // The values come from the material of the planet (WindowPlanet.shader).
    Properties
    {
        [HideInInspector] _Cover ("Cover, Streaks, Clearing, Shadow", Vector) = (.92,.35,.8,1)
        [HideInInspector] _Air ("Air", Color) = (.485,.71,1,1)
        [HideInInspector] _Shell ("Planet, Edge, Strength, Scale", Vector) = (340,370.6,.6,.2)
        [HideInInspector] _Weather ("Weather", Vector) = (0,0,357,3)
        [NoScaleOffset] _NightMap ("Night", Cube) = "black" {}
        [NoScaleOffset] _CloudMap ("Clouds", Cube) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-60" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Back
        Pass
        {
            Name "Clouds"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Cover, _Air, _Shell, _Weather;
            CBUFFER_END
            #include "Assets/_Game/Art/Shaders/WindowPlanetLight.hlsl"
            #include "Assets/_Game/Art/Shaders/WindowPlanetMaps.hlsl"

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
                float3 up = normalize(i.local), eye = TransformWorldToObject(GetCameraPositionWS());
                float3 along = i.local - eye;
                float reach = length(along);
                along /= reach;
                float3 sun = TransformWorldToObjectDir(_MainLightPosition.xyz);
                float here = CloudDensity(up), ahead = CloudDensity(normalize(up + (sun - up * dot(up, sun)) * 0.018));
                float4 cloud = WpClouds(up, -along, sun, here, ahead, _MainLightColor.rgb, _Cover.x);
                // The air in front of them.
                float4 air = WpAir(eye, along, reach, sun, _MainLightColor.rgb, _Shell, _Air.rgb);
                return half4(cloud.rgb * (1.0 - air.a) + air.rgb * cloud.a, cloud.a);
            }
            ENDHLSL
        }
    }
}
