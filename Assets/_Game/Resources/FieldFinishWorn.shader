Shader "Planet Harvest/Field Finish Worn"
{
    // Worn metal of the industrial equipment (ENTSCHEIDUNGEN #275–#277): buildings, space elevator, machines, vehicles,
    // robots, masts, tools. Same data and classes as "Planet Harvest/Field Finish"; the forward pass (FieldFinish.hlsl,
    // PH_WORN) repaints the vertex colours through the palette table of Art/IndustrialPalette and wears them down with
    // the texture of Art/WearTextures. Given out by Art/ModelLibrary.Spawn only.
    // Only this shader has the pass "PHInkMask": the ink lines of Art/ShaderLookFeature find the equipment through it, so
    // figures, plants, containers and terrain can never get an ink line.
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow", Range(0, 6)) = 0
        _WearTile ("Wear tiles per pattern tile", Range(0.25, 8)) = 1
        _WorksPaint ("Keeps the works colours (0 = building palette)", Range(0, 1)) = 0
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
            half _WearTile;
            half _WorksPaint;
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
            #pragma target 3.5
            #define PH_WORN 1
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

        // Ink mask: eye depth where this equipment is the visible surface, nothing elsewhere (Art/ShaderLookFeature).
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
