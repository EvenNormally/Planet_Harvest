Shader "Planet Harvest/Window Planet Halo"
{
    // Thin glow of air just outside the limb of the planet in the station's windows (Station/WindowPlanet), additive. The
    // shell only encloses it: how bright a pixel is follows from how close its line of sight passes to the planet's centre,
    // so the edge is round whatever the mesh. Its back faces are drawn: the globe itself hides all that lies behind it.
    //   _Radii  x radius of the planet, y radius where the glow has faded out (planet metres, like the mesh)
    Properties
    {
        _Air ("Air", Color) = (.45,.76,1,1)
        _Radii ("Planet, Outer edge", Vector) = (340,358.7,0,0)
        _Glow ("Glow", Range(0, 2)) = .5
    }
    SubShader
    {
        // Before all other transparent things: glass and light aboard lie in front of it.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-60" "IgnoreProjector"="True" }
        Blend One One ZWrite Off ZTest LEqual Cull Front
        Pass
        {
            Name "Halo"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Air, _Radii;
                float _Glow;
            CBUFFER_END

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
                float3 along = normalize(i.local - eye);
                // The point of the line of sight nearest to the planet's centre.
                float3 closest = eye - along * dot(eye, along);
                float height = length(closest);
                half thin = (half)saturate((height - _Radii.x) / max(_Radii.y - _Radii.x, 1e-3));
                half glow = (1 - thin) * (1 - thin) * (1 - thin);
                // Bright over the day side, a trace over the night side.
                half sun = (half)dot(TransformObjectToWorldDir(closest / max(height, 1e-3)), _MainLightPosition.xyz);
                glow *= lerp(0.25h, 1.0h, smoothstep(-0.35h, 0.35h, sun)) * (half)_Glow;
                return half4(_Air.rgb * glow, 0);
            }
            ENDHLSL
        }
    }
}
