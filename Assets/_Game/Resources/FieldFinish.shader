Shader "Planet Harvest/Field Finish"
{
    // Shared finish for every Blender model and prop (visual overhaul 2026-12, Docs/Art/ART_BIBLE.md):
    //   vertex colour rgb  base colour (sRGB, from the Blender palette)
    //   vertex colour a    baked ambient occlusion (1 = open)
    //   uv1.x              material class + 1 (0 = legacy model without classes)
    //   uv1.y              edge / curvature mask (0..1)
    // Classes: 1 matte stone, 2 layered rock, 3 painted metal, 4 joint/rubber, 5 brass/gold, 6 glass (opaque fallback),
    // 7 crystal, 8 wood, 9 foliage, 10 wet stone, 11 alien shell (iridescent thin film, Art Bible "Alien-Tech"),
    // 12 worn satin paint (chips to bare metal where the edge / wear mask beats a procedural grunge),
    // 13 anti-slip walking surface (rough tread; uv1.y = walkway wear: lighter and smoother on the paths).
    // Forward pass in Assets/_Game/Art/Shaders/FieldFinish.hlsl (shared with Field Finish Worn), lighting from
    // Assets/_Game/Art/Shaders/PlanetToon.hlsl.
    // _Glow lifts colours for crystals and status lights (bloom).
    // Classes 13-18 of the shader (uv1.x = 14-19) are the surfaces of the station: panel, floor, fabric, solar cells, foil,
    // screen. Without a station keyword they look like painted metal (foil: bare metal).
    // Keyword _PH_ROOM: a room with its own lamps (inside the station) instead of the sun; _PH_STATION: the outside of the
    // station in the sun. Both show the surface textures of Art/StationTextures, see FieldFinish.hlsl.
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow", Range(0, 6)) = 0
        // Set at run time (Art/StationTextures.Apply), read only with a station keyword.
        [NoScaleOffset] _StationTex ("Station surfaces", 2DArray) = "" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Glow;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex FieldVert
            #pragma fragment FieldFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            // Texture arrays need shader model 3.5 (like the worn finish).
            #pragma target 3.5
            // The station inside (_PH_ROOM: room light) and outside (_PH_STATION), Station/SpaceStationHub: compiled
            // always, because the materials that switch them on are made at run time and a shader_feature would be
            // stripped from the build.
            #pragma multi_compile_local_fragment _ _PH_ROOM _PH_STATION
            #include "Assets/_Game/Art/Shaders/FieldFinish.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex PlanetShadowVert
            #pragma fragment PlanetShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Assets/_Game/Art/Shaders/PlanetShadowCaster.hlsl"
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
            #include "Assets/_Game/Art/Shaders/PlanetDepth.hlsl"
            ENDHLSL
        }
    }
}
