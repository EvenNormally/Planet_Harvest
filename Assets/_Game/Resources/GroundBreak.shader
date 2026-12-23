Shader "Planet Harvest/Ground Break"
{
    // Lumps of mined ground in flight (Mining/GroundBreakRenderer.cs draws them instanced, up to 256 per call).
    //   _PieceColor  colour of the lump (linear), per instance
    //   _PieceGlow   light it gives off (linear, above 1 = bloom), per instance; 0 = plain rock
    // They end by shrinking: no clip and no blending (ENTSCHEIDUNGEN #440). No shadow pass: they cast none.
    Properties
    {
        _PieceColor ("Colour", Vector) = (0.4,0.3,0.3,1)
        _PieceGlow ("Glow", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Game/Art/Shaders/PlanetToon.hlsl"

            UNITY_INSTANCING_BUFFER_START(Pieces)
                UNITY_DEFINE_INSTANCED_PROP(float4, _PieceColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _PieceGlow)
            UNITY_INSTANCING_BUFFER_END(Pieces)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half3 normalOS : TEXCOORD3;
                float3 size : TEXCOORD4;
                // rgb colour, w fog.
                float4 colour : TEXCOORD5;
                half3 glow : TEXCOORD6;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.normalOS = v.normalOS;
                o.size = PlanetObjectSize();
                // Both are the same for the whole lump: read once per corner instead of per pixel.
                o.colour = float4(UNITY_ACCESS_INSTANCED_PROP(Pieces, _PieceColor).rgb, ComputeFogFactor(o.positionCS.z));
                o.glow = UNITY_ACCESS_INSTANCED_PROP(Pieces, _PieceGlow).rgb;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 normalWS = normalize(i.normalWS);
                half heat = saturate(max(i.glow.r, max(i.glow.g, i.glow.b)));
                // Hot rock is dark where it does not glow; facets give the light a little shape.
                PlanetMaterial m = PlanetMatte((half3)i.colour.rgb * (1 - 0.45h * heat));
                half3 lit = PlanetToonLightAnchored(m, i.positionWS, normalWS, i.positionCS,
                    PlanetDotAnchorObject(i.positionOS, normalize(i.normalOS), i.size));
                half facing = saturate(dot(normalWS, SafeNormalize(GetWorldSpaceViewDir(i.positionWS))));
                lit += i.glow * (0.55h + 0.45h * facing);
                lit = PlanetRim(lit, normalWS, i.positionWS, 0.08h);
                return half4(MixFog(lit, i.colour.w), 1);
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
