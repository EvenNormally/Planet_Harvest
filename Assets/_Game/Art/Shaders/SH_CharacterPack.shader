Shader "Planet Harvest/Character Pack"
{
    // Contents of a miner's backpack (Tools/Blender/charaktere): the ore lumps behind the windows and the fill gauge.
    //   uv0.y = 0   ore lump, uv0.x = (index + 0.5) / 12, index 0 = bottom: shown while _Fill * 12 > index,
    //               coloured by _LumpColors[index] (the materials actually in the pack, Characters/PackDisplay)
    //   uv0.y = 1   gauge segment, uv0.x = (segment + 0.5) / 3: glows by _Fill
    //   vertex colour rgb = authored colour (sRGB), a = baked AO
    // _Fill and _LumpColors come per player through a MaterialPropertyBlock; nothing is computed per frame on the CPU.
    Properties
    {
        _Fill ("Fill", Range(0, 1)) = 0
        _GaugeOn ("Gauge lit", Color) = (0.22, 0.91, 0.95, 1)
        _GaugeOff ("Gauge off", Color) = (0.05, 0.12, 0.14, 1)
        _GaugeGlow ("Gauge glow", Range(0, 6)) = 2.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half _Fill;
            half4 _GaugeOn;
            half4 _GaugeOff;
            half _GaugeGlow;
        CBUFFER_END
        float4 _LumpColors[12];

        #define LUMPS 12
        #define SEGMENTS 3

        // 1 = drawn, clip below 0 for lumps that are not in the pack
        float LumpShown(float2 uv)
        {
            if (uv.y > 0.5) return 1;
            float index = floor(uv.x * LUMPS);
            return _Fill * LUMPS - index - 0.15;
        }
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

            struct Input { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct Output
            {
                float4 pos : SV_POSITION;
                half4 color : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
                half fog : TEXCOORD4;
                float3 positionOS : TEXCOORD5;   // the dot raster travels with the pack
                half3 normalOS : TEXCOORD6;
                float3 objectSize : TEXCOORD7;
            };

            Output Vert(Input v)
            {
                Output o;
                o.positionOS = v.p.xyz;
                o.normalOS = v.n;
                o.objectSize = PlanetObjectSize();
                o.positionWS = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.n);
                o.color = half4(SRGBToLinear(v.c.rgb), v.c.a);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                clip(LumpShown(i.uv));
                half3 normalWS = normalize(i.normalWS);
                half3 lit;
                if (i.uv.y > 0.5)
                {
                    float segment = floor(i.uv.x * SEGMENTS);
                    half level = saturate(_Fill * SEGMENTS - segment);
                    PlanetMaterial m = PlanetMatte(_GaugeOff.rgb);
                    m.raster = 0;   // display
                    lit = PlanetToonLightFull(m, i.positionWS, normalWS, i.pos);
                    lit = lerp(lit, _GaugeOn.rgb * _GaugeGlow, level);
                }
                else
                {
                    int index = (int)floor(i.uv.x * LUMPS);
                    half3 tint = SRGBToLinear(_LumpColors[index].rgb);
                    // an unset array (no player data yet) shows the authored rock colour
                    half3 albedo = _LumpColors[index].a > 0 ? tint * 0.85h : i.color.rgb;
                    PlanetMaterial m = PlanetMatte(albedo);
                    m.occlusion = lerp(1.0h, i.color.a, 0.85h);
                    m.specular = 0.25h;
                    m.smoothness = 0.35h;
                    lit = PlanetToonLightAnchored(m, i.positionWS, normalWS, i.pos, PlanetDotAnchorObject(i.positionOS, i.normalOS, i.objectSize));
                    lit = PlanetRim(lit, normalWS, i.positionWS, 0.12);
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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V ShadowVert(A v)
            {
                V o;
                float3 positionWS = TransformObjectToWorld(v.p.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.n);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                o.pos = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
            #if UNITY_REVERSED_Z
                o.pos.z = min(o.pos.z, UNITY_NEAR_CLIP_VALUE);
            #else
                o.pos.z = max(o.pos.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.uv = v.uv;
                return o;
            }
            half4 ShadowFrag(V i) : SV_Target { clip(LumpShown(i.uv)); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V DepthVert(A v) { V o; o.pos = TransformObjectToHClip(v.p.xyz); o.uv = v.uv; return o; }
            half4 DepthFrag(V i) : SV_Target { clip(LumpShown(i.uv)); return i.pos.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 normalWS : TEXCOORD1; };
            V DepthVert(A v)
            {
                V o; o.pos = TransformObjectToHClip(v.p.xyz); o.uv = v.uv; o.normalWS = TransformObjectToWorldNormal(v.n); return o;
            }
            half4 DepthFrag(V i) : SV_Target { clip(LumpShown(i.uv)); return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
