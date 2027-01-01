Shader "Hidden/Planet Harvest/Planet Surface Bake"
{
    // Bakes the maps of the planet in the windows of the station (Art/PlanetSurfaceMaps.cs), one face of a cube map per draw:
    // colour, normals, lights of the night and clouds. All the maths is in Art/Shaders/PlanetSurface.hlsl.
    //   _Target  x face (order of CubemapFace), y texels per edge, z metres a texel covers
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Game/Art/Shaders/PlanetSurface.hlsl"

        float4 _Target;

        struct Texel { float4 pos : SV_POSITION; };

        // One triangle over the whole target.
        Texel Vert(uint id : SV_VertexID)
        {
            Texel o;
            o.pos = float4(id == 1 ? 3.0 : -1.0, id == 2 ? 3.0 : -1.0, UNITY_NEAR_CLIP_VALUE, 1.0);
            return o;
        }

        // The pixel position counts the texels as the memory holds them, whichever way round the API draws.
        float3 Direction(Texel i) { return PsCubeDirection(int(_Target.x + 0.5), i.pos.xy / _Target.y); }
        ENDHLSL

        Pass
        {
            Name "Albedo"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Texel i) : SV_Target { return PsStore(PsBakeAlbedo(Direction(i), _Target.z)); }
            ENDHLSL
        }
        Pass
        {
            Name "Normal"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Texel i) : SV_Target { return PsBakeNormal(Direction(i), _Target.z); }
            ENDHLSL
        }
        Pass
        {
            Name "Night"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Texel i) : SV_Target { return PsStore(PsBakeNight(Direction(i))); }
            ENDHLSL
        }
        Pass
        {
            Name "Clouds"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Texel i) : SV_Target { return PsBakeClouds(Direction(i)); }
            ENDHLSL
        }
        // The two passes of the read-back test (PlanetSurfaceMaps.Probe): a cube that holds the direction of every texel, and
        // what a list of directions finds in it (xyz) and in the height map (w, metres over the radius).
        Pass
        {
            Name "Direction"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Texel i) : SV_Target { return float4(Direction(i), 1); }
            ENDHLSL
        }
        Pass
        {
            Name "Probe"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURECUBE(_ProbeCube); SAMPLER(sampler_ProbeCube);
            float4 _ProbeAt[64];
            float4 Frag(Texel i) : SV_Target
            {
                float3 n = _ProbeAt[min(int(i.pos.x), 63)].xyz;
                return float4(SAMPLE_TEXTURECUBE_LOD(_ProbeCube, sampler_ProbeCube, n, 0).xyz, PsHeight(n));
            }
            ENDHLSL
        }
    }
}
