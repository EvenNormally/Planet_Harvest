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
    // Lighting from Assets/_Game/Art/Shaders/PlanetToon.hlsl.
    // _Glow lifts colours for crystals and status lights (bloom).
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow", Range(0, 6)) = 0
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Assets/_Game/Art/Shaders/PlanetToon.hlsl"

            struct Input
            {
                float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                half4 color : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
                float3 positionOS : TEXCOORD4;
                half2 surface : TEXCOORD5;   // class, edge
            };

            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                o.positionWS = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.n);
                // Blender vertex colours are authored in sRGB; the project renders in linear space.
                o.color = half4(SRGBToLinear(v.c.rgb) * _Tint.rgb, v.c.a);
                o.fog = ComputeFogFactor(o.pos.z);
                o.positionOS = v.p.xyz;
                o.surface = half2(v.uv1.x, v.uv1.y);
                return o;
            }

            float Hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float Noise(float3 p)
            {
                float3 i = floor(p); float3 f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 Frag(Output i) : SV_Target
            {
                half3 normalWS = normalize(i.normalWS);
                int cls = (int)round(i.surface.x) - 1;
                half edge = saturate(i.surface.y);
                PlanetMaterial m = PlanetMatte(i.color.rgb);
                // Older models export alpha 1 or nothing; occlusion only darkens where Blender baked it.
                m.occlusion = lerp(1.0h, i.color.a, 0.85h);
                // Glowing parts (displays, status lights, crystals) take no dot raster.
                m.raster = saturate(1 - _Glow);
                float grain = Noise(i.positionOS * 3.1) * 0.6 + Noise(i.positionOS * 9.3) * 0.4;
                if (cls < 0) m.albedo *= 0.95h + 0.1h * grain;
                else if (cls == 0 || cls == 9)
                {
                    // Matte and wet stone: chisel grain, lighter worn edges.
                    m.albedo *= 0.9h + 0.2h * grain;
                    m.albedo *= 1 + edge * 0.25h;
                    if (cls == 9) { m.albedo *= 0.72h; m.specular = 0.45h; m.smoothness = 0.75h; }
                }
                else if (cls == 1) { m.albedo *= (0.88h + 0.24h * grain) * (0.92h + 0.08h * step(0.5, frac(i.positionOS.y * 0.9 + grain * 0.3))); }
                else if (cls == 2) { m.specular = 0.42h; m.smoothness = 0.55h; m.metallic = 0.12h; m.albedo *= 1 + edge * 0.18h; }
                else if (cls == 3) { m.specular = 0.22h; m.smoothness = 0.35h; m.albedo = max(m.albedo, 0.035h); }
                else if (cls == 4) { m.specular = 1.0h; m.smoothness = 0.72h; m.metallic = 1.0h; m.albedo *= 0.9h + 0.2h * edge; }
                else if (cls == 5) { m.specular = 1.0h; m.smoothness = 0.9h; m.metallic = 0.0h; }
                else if (cls == 6) { m.specular = 0.85h; m.smoothness = 0.8h; }
                else if (cls == 7) { m.albedo *= 0.88h + 0.24h * Noise(i.positionOS * float3(1.5, 14, 1.5)); }
                else if (cls == 8) { m.specular = 0.08h; m.smoothness = 0.4h; }
                else if (cls == 11)
                {
                    // Worn satin paint (space elevator v5): chips only where the mask beats the grunge.
                    half grunge = Noise(i.positionOS * 5.5) * 0.65h + Noise(i.positionOS * 17.0) * 0.35h;
                    half chip = saturate((edge * 0.45h - grunge) / 0.06h);
                    m.albedo = lerp(m.albedo * (0.96h + 0.08h * grain), half3(0.34h, 0.36h, 0.39h), chip);
                    m.specular = lerp(0.5h, 1.0h, chip);
                    m.smoothness = lerp(0.6h, 0.68h, chip);
                    m.metallic = chip;
                }
                else if (cls == 12)
                {
                    // Anti-slip deck: diamond tread breaks up the highlight, worn paths turn lighter and smoother.
                    float2 t = frac(i.positionOS.xz * 2.2);
                    half tread = step(abs(t.x - 0.5) + abs(t.y - 0.5) * 3.5, 0.45);
                    m.albedo *= (0.9h + 0.12h * grain + 0.06h * tread) * (1 + edge * 0.35h);
                    m.specular = 0.18h + 0.1h * tread;
                    m.smoothness = lerp(0.16h, 0.45h, edge);
                }
                half3 lit = PlanetToonLightFull(m, i.positionWS, normalWS, i.pos);
                if (cls == 8)
                {
                    // Foliage: light shining through from behind.
                    Light sun = GetMainLight();
                    half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                    lit += m.albedo * sun.color * 0.3h * saturate(dot(-viewDir, sun.direction));
                }
                lit = PlanetRim(lit, normalWS, i.positionWS, cls == 3 ? 0.05 : 0.14);
                lit += i.color.rgb * _Glow;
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
