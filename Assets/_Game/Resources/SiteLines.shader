Shader "Planet Harvest/Site Lines"
{
    // The three old water lines on a ruin of the coast (<Model>_Lines). Asleep they are plain inlays with the shared field
    // finish; when the site is dug free the light climbs from the ground line to the top (Planets/SiteReveal.cs).
    //   _Origin   foot of the ruin (world), _Up its up axis (world, unit length)
    //   _Level    height (m above the foot) up to which the lines are lit, _Front softness of that edge (m)
    //   _Power    glow of lit lines, _Sleep glow of the others, _Flare extra light right at the climbing edge
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow", Range(0, 6)) = 0
        _Origin ("Foot", Vector) = (0,0,0,0)
        _Up ("Up", Vector) = (0,1,0,0)
        _Level ("Level", Float) = -1000
        _Front ("Front", Float) = 0.35
        _Power ("Power", Range(0, 6)) = 2.4
        _Sleep ("Sleep", Range(0, 1)) = 0.05
        _Flare ("Flare", Range(0, 8)) = 0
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
            float4 _Origin;
            float4 _Up;
            float _Level;
            float _Front;
            half _Power;
            half _Sleep;
            half _Flare;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex FieldVert
            #pragma fragment LinesFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Assets/_Game/Art/Shaders/FieldFinish.hlsl"

            half4 LinesFrag(FieldOutput i) : SV_Target
            {
                float height = dot(i.positionWS - _Origin.xyz, _Up.xyz);
                float front = max(_Front, 0.01);
                half lit = 1 - smoothstep(_Level - front, _Level, height);
                half edge = exp(-abs(height - _Level) / front);
                half3 light = i.color.rgb * (lerp(_Sleep, _Power, lit) + _Flare * edge);
                half4 surface = FieldFrag(i);
                return half4(surface.rgb + light, 1);
            }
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
