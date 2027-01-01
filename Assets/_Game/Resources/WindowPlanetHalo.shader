Shader "Planet Harvest/Window Planet Halo"
{
    // The air of the planet in the station's windows where nothing solid lies behind it (Station/WindowPlanet): a blue rim that
    // turns orange where the sun sets, bright round a sun that stands just behind the planet. The shell only encloses it: what
    // a pixel shows is worked out along its line of sight, so the edge is round whatever the mesh. Its back faces are drawn:
    // the globe itself hides all that lies behind it, and the ground has its share of the air already.
    // The values come from the material of the planet (WindowPlanet.shader).
    Properties
    {
        [HideInInspector] _Air ("Air", Color) = (.485,.71,1,1)
        [HideInInspector] _Shell ("Planet, Edge, Strength, Scale", Vector) = (340,370.6,.6,.2)
    }
    SubShader
    {
        // Before all other transparent things: clouds, glass and light aboard lie in front of it.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-62" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Front
        Pass
        {
            Name "Halo"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Air, _Shell;
            CBUFFER_END
            #include "Assets/_Game/Art/Shaders/WindowPlanetLight.hlsl"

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
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float3 sun = TransformWorldToObjectDir(_MainLightPosition.xyz);
                return half4(WpAir(eye, normalize(i.local - eye), -1.0, sun, _MainLightColor.rgb, _Shell, _Air.rgb));
            }
            ENDHLSL
        }
    }
}
