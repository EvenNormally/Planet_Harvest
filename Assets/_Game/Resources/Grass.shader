Shader "Planet Harvest/Grass"
{
    // Instanced 3D grass clumps (Planets/GrassRenderer). Mesh: curved blades 1 m high, vertex colour r = height along
    // the blade, g = blade random. The instance matrix carries foot point, growth direction (planet radial blended with
    // the slope), yaw and size. Wind bends blades by height squared across the local tangent plane; the viewer pushes
    // blades aside; clumps shrink into the ground between the _Fade distances, so the two layers cross-fade without
    // popping. Lighting from Art/Shaders/PlanetToon.hlsl.
    Properties
    {
        _Base ("Base (sRGB)", Color) = (0.28, 0.46, 0.10, 1)
        _Tip ("Tip (sRGB)", Color) = (0.74, 0.86, 0.28, 1)
        _Fade ("Fade in start/end, out start/end (m)", Vector) = (-2, -1, 12, 16)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Base, _Tip;
            float4 _Fade;
        CBUFFER_END
        float4 _PH_GrassPush;

        struct GrassInput
        {
            float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float GrassHash(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }

        // Deformed world position of a blade vertex; also returns the clump origin, up and the height along the blade.
        float3 GrassWorld(GrassInput v, out float3 origin, out float3 up, out float h)
        {
            float4x4 m = GetObjectToWorldMatrix();
            origin = float3(m._m03, m._m13, m._m23);
            up = normalize(float3(m._m01, m._m11, m._m21));
            float height = length(float3(m._m01, m._m11, m._m21));
            h = v.color.r;
            float distance = length(origin - _WorldSpaceCameraPos);
            float fade = smoothstep(_Fade.x, _Fade.y, distance) * (1 - smoothstep(_Fade.z, _Fade.w, distance));
            float3 p = v.positionOS.xyz;
            p.y *= fade;
            p.xz *= lerp(.6, 1, fade);
            float3 world = mul(m, float4(p, 1)).xyz;
            float bend = h * h * height * fade;
            // Wind: two gusts across the local tangent plane.
            float3 wind = normalize(cross(up, float3(0.31, 0.83, 0.47)));
            float3 cross2 = cross(up, wind);
            float t = _Time.y;
            float phase = dot(origin, float3(0.21, 0.13, 0.17));
            float sway = sin(t * 1.7 + phase) * 0.6 + sin(t * 3.1 + phase * 2.3) * 0.25 + sin(t * 0.6 + phase * 0.4) * 0.5;
            world += (wind * sway + cross2 * sin(t * 2.3 + phase * 1.7) * 0.3) * 0.16 * bend;
            // The viewer walks through: blades lean away from the eye's foot point.
            float3 away = world - _PH_GrassPush.xyz;
            away -= up * dot(away, up);
            float reach = length(away);
            float push = saturate(1 - reach / max(_PH_GrassPush.w, 0.01)) * step(dot(_PH_GrassPush.xyz - origin, up), 2.6);
            world += (away / max(reach, 1e-3)) * push * 0.45 * bend - up * push * 0.3 * bend;
            return world;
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Assets/_Game/Art/Shaders/PlanetToon.hlsl"

            struct Output
            {
                float4 pos : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 upWS : TEXCOORD2;
                half3 tint : TEXCOORD3;   // height, blade random, clump random
                half fog : TEXCOORD4;
            };

            Output Vert(GrassInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float3 origin, up;
                float h;
                o.positionWS = GrassWorld(v, origin, up, h);
                o.pos = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.upWS = up;
                o.tint = half3(h, v.color.g, GrassHash(origin));
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 Frag(Output i, bool front : SV_IsFrontFace) : SV_Target
            {
                half h = saturate(i.tint.x);
                half3 baseColour = SRGBToLinear(_Base.rgb), tip = SRGBToLinear(_Tip.rgb);
                half3 albedo = lerp(baseColour, tip, pow(h, 1.1));
                // Clump-to-clump and blade-to-blade variation between yellow-green and fresh green.
                albedo *= 0.86h + 0.26h * i.tint.z;
                albedo = lerp(albedo, albedo * half3(1.08, 1.0, 0.78), i.tint.y * 0.5);
                half3 blade = normalize(i.normalWS) * (front ? 1 : -1);
                // Lit mostly like the ground below, so the meadow reads as one soft surface.
                half3 normalWS = normalize(lerp(i.upWS, blade, 0.3h));
                PlanetMaterial m = PlanetMatte(albedo);
                m.occlusion = lerp(0.45h, 1.0h, saturate(h * 1.6));
                half3 lit = PlanetToonLightFull(m, i.positionWS, normalWS, i.pos);
                // Light through the blades when looking towards the sun.
                Light sun = GetMainLight();
                half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                lit += albedo * sun.color * 0.35h * h * pow(saturate(dot(-viewDir, sun.direction)), 2);
                return half4(MixFog(lit, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Output { float4 pos : SV_POSITION; };
            Output Vert(GrassInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float3 origin, up; float h;
                o.pos = TransformWorldToHClip(GrassWorld(v, origin, up, h));
                return o;
            }
            half Frag(Output i) : SV_Target { return i.pos.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Output { float4 pos : SV_POSITION; half3 up : TEXCOORD0; };
            Output Vert(GrassInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float3 origin, up; float h;
                o.pos = TransformWorldToHClip(GrassWorld(v, origin, up, h));
                o.up = up;
                return o;
            }
            half4 Frag(Output i) : SV_Target { return half4(normalize(i.up), 0); }
            ENDHLSL
        }
    }
}
