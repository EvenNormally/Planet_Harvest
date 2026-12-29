Shader "Planet Harvest/Character Suit"
{
    // Hard shell of the playable miners (Tools/Blender/figur_neu/spiel.py): matt, a little used.
    //   _BaseMap     painted colour with chips, scratches and dust, baked from the dense model (one per miner)
    //   _BumpMap     relief of plate edges, rivets and grooves (tangent space, baked with it)
    //   uv0          both maps
    //   vertex a     baked ambient occlusion (1 = open)
    //   uv1.x        material class + 1 of the field finish: 4 bare metal, 5 glass, everything else matt
    // Lighting from PlanetToon.hlsl; no contour lines (figures never take them).
    Properties
    {
        [NoScaleOffset] _BaseMap ("Colour", 2D) = "white" {}
        [NoScaleOffset] [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
        CBUFFER_END
        ENDHLSL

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
            #include "Assets/_Game/Art/Shaders/PlanetToon.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            struct Input
            {
                float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; half4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1;
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                float3 positionOS : TEXCOORD4;   // the dot raster travels with the figure
                half3 normalOS : TEXCOORD5;
                half3 more : TEXCOORD6;          // occlusion, class + 1, fog
                float3 objectSize : TEXCOORD7;
            };

            Output Vert(Input v)
            {
                Output o;
                o.positionWS = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.n);
                o.tangentWS = half4(TransformObjectToWorldDir(v.t.xyz), v.t.w * GetOddNegativeScale());
                o.uv = v.uv;
                o.positionOS = v.p.xyz;
                o.normalOS = v.n;
                o.objectSize = PlanetObjectSize();
                o.more = half3(v.c.a, v.uv1.x, ComputeFogFactor(o.pos.z));
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half3 relief = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                half3 across = cross(n, i.tangentWS.xyz) * i.tangentWS.w;
                half3 normalWS = normalize(relief.x * i.tangentWS.xyz + relief.y * across + relief.z * n);

                PlanetMaterial m = PlanetMatte(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Tint.rgb);
                m.occlusion = lerp(1.0h, i.more.x, 0.85h);
                int cls = (int)round(i.more.y) - 1;
                if (cls == 4) { m.specular = 0.45h; m.smoothness = 0.45h; m.metallic = 0.4h; }
                else if (cls == 5) { m.specular = 0.8h; m.smoothness = 0.85h; }
                half3 lit = PlanetToonLightAnchored(m, i.positionWS, normalWS, i.pos, PlanetDotAnchorObject(i.positionOS, i.normalOS, i.objectSize));
                lit = PlanetRim(lit, normalWS, i.positionWS, 0.10);
                return half4(MixFog(lit, i.more.z), 1);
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
