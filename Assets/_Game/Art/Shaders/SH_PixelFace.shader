Shader "Planet Harvest/Character Pixel Face"
{
    // Visor of the playable miners (Tools/Blender/charaktere): glossy black glass with a pixel display inside.
    //   uv0          visor coordinates (u from the miner's right to its left, v up), 0..1 over the whole visor
    //   _FaceRect    the display inside the visor (uMin, vMin, uMax, vMax), square pixels (manifest "faceRect")
    //   _FaceSize    pixels of the display (PixelFace.Width, Height), set with the texture
    //   _FaceTex     one texel per face pixel (PixelFace.Width x Height, point, no mips, alpha 0 = off), set per
    //                player through a MaterialPropertyBlock (Characters/CharacterRig)
    // Pixels are read with Load (no filtering): hard square LEDs with a thin dark gap, antialiased by screen-space
    // derivatives so they stay crisp near and calm far away. Lighting from PlanetToon.hlsl.
    Properties
    {
        _FaceTex ("Face", 2D) = "black" {}
        _FaceRect ("Display rect", Vector) = (0.15, 0.12, 0.85, 0.92)
        _FaceSize ("Face pixels", Vector) = (16, 10, 0, 0)
        _FaceGlow ("Face glow", Range(0, 8)) = 2.6
        _Gap ("LED gap", Range(0, 0.4)) = 0.12
        _VisorColor ("Visor", Color) = (0.012, 0.013, 0.016, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _FaceRect;
            float4 _FaceSize;
            half _FaceGlow;
            half _Gap;
            half4 _VisorColor;
        CBUFFER_END
        TEXTURE2D(_FaceTex);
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
            #pragma multi_compile_fog
            #include "Assets/_Game/Art/Shaders/PlanetToon.hlsl"

            struct Input { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Output Vert(Input v)
            {
                Output o;
                o.positionWS = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.n);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                half3 normalWS = normalize(i.normalWS);
                PlanetMaterial m = PlanetMatte(_VisorColor.rgb);
                m.specular = 1.0h;
                m.smoothness = 0.88h;
                m.raster = 0;   // the display stays free of the dot raster
                half3 lit = PlanetToonLightFull(m, i.positionWS, normalWS, i.pos);
                lit = PlanetRim(lit, normalWS, i.positionWS, 0.08);

                float2 size = _FaceSize.xy;
                float2 face = (i.uv - _FaceRect.xy) / max(_FaceRect.zw - _FaceRect.xy, 1e-4);
                if (all(face >= 0) && all(face < 1) && size.x > 1)
                {
                    float2 px = face * size;
                    int2 cell = (int2)floor(px);
                    half4 led = LOAD_TEXTURE2D(_FaceTex, cell);
                    // distance to the cell border in cells; the gap leaves a dark grid between the LEDs
                    float2 f = frac(px);
                    float2 edge = min(f, 1 - f);
                    float2 w = max(fwidth(px), 1e-4);
                    float2 inside = saturate((edge - _Gap * 0.5) / w + 0.5);
                    half mask = inside.x * inside.y * led.a;
                    // unlit LEDs show a faint grid so the visor reads as a display
                    lit += led.rgb * mask * _FaceGlow + (1 - led.a) * inside.x * inside.y * half3(0.006, 0.008, 0.01);
                }
                return half4(MixFog(lit, i.fog), 1);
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
