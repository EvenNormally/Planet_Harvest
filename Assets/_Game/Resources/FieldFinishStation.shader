Shader "Planet Harvest/Field Finish Station"
{
    // White paint of the orbital station (Tools/Blender/station, Station/SpaceStationHub): the field finish plus panel
    // joints, treads, cloth, screens and hazard stripes (Art/StationTextures), light wear on edges and in corners, and ink
    // lines like the equipment on the ground. A shader of its own, because the worn finish turns white paint into steel
    // (Art/IndustrialPalette) and the plain one must not draw lines round containers and alien parts.
    // Mesh data and classes as in FieldFinish.shader; shading in Art/Shaders/FieldFinish.hlsl (PH_STATION_FINISH).
    // Keyword _PH_ROOM: inside, lit by the lamps of the rooms (Art/Shaders/RoomLight.hlsl); _PH_STATION: outside in the sun.
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow", Range(0, 6)) = 0
        // Set at run time (Art/StationTextures.Apply).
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
            // Compiled always: the materials are made at run time, a shader_feature would be stripped from the build.
            #pragma multi_compile_local_fragment _PH_ROOM _PH_STATION
            #define PH_STATION_FINISH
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

        // Ink mask: eye depth where the station is the visible surface, nothing elsewhere (Art/ShaderLookFeature).
        Pass
        {
            Name "InkMask"
            Tags { "LightMode"="PHInkMask" }
            ZWrite Off ZTest Always Cull Back
            HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct MaskAttributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct MaskVaryings { float4 positionCS : SV_POSITION; };

            MaskVaryings MaskVert(MaskAttributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                MaskVaryings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            float MaskFrag(MaskVaryings i) : SV_Target
            {
                float eye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float scene = LinearEyeDepth(LoadSceneDepth((uint2)i.positionCS.xy), _ZBufferParams);
                // Hidden behind anything (grass, a figure, terrain, another part): not marked.
                clip(scene * 1.002 + 0.01 - eye);
                return eye;
            }
            ENDHLSL
        }
    }
}
