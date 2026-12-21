Shader "Planet Harvest/Tractor Beam"
{
    // Tractor and water beams (ENTSCHEIDUNGEN.md #247): a cylinder along local y (its flow direction) with a bright core, a
    // soft halo and two strands that wind around it and run with the flow.
    //   _Tint   colour of the beam (cargo colour while something flows)
    //   _Look   x: metres per second the strands run (0 = nothing moves), y: brightness (idle beams are faint),
    //           z: 1 = jammed, the whole beam breathes, w: how much its width shimmers
    // Both are per instance (BeamStrandRenderer draws all beams of the network in batches).
    Properties
    {
        _Tint ("Tint", Color) = (.6,.4,1,1)
        _Look ("Flow, Power, Pulse, Shimmer", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+12" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            UNITY_INSTANCING_BUFFER_START(Beam)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Look)
            UNITY_INSTANCING_BUFFER_END(Beam)

            struct Input { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float along : TEXCOORD3;
                half cap : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 middle = UNITY_MATRIX_M._m03_m13_m23;
                v.p.xz *= 1 + 0.08 * UNITY_ACCESS_INSTANCED_PROP(Beam, _Look).w * sin(_Time.y * 5 + dot(middle, float3(1.3, 0.7, 2.1)));
                o.world = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.local = v.p.xyz;
                o.normal = TransformObjectToWorldNormal(v.n);
                // Metres from the start of the beam (Unity's cylinder reaches from -1 to 1).
                o.along = (v.p.y + 1) * length(UNITY_MATRIX_M._m01_m11_m21);
                o.cap = abs(v.n.y);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 tint = UNITY_ACCESS_INSTANCED_PROP(Beam, _Tint).rgb;
                float4 look = UNITY_ACCESS_INSTANCED_PROP(Beam, _Look);
                clip(0.5 - i.cap);
                float3 axis = normalize(UNITY_MATRIX_M._m01_m11_m21);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float3 flat = normalize(view - axis * dot(view, axis) + 1e-5);
                // 1 in the middle of the beam as seen, 0 at its edge.
                half facing = saturate(abs(dot(normalize(i.normal), flat)));
                half core = pow(facing, 60);
                half halo = facing * facing * 0.13 + pow(1 - facing, 3) * 0.10;
                float turn = atan2(i.local.x, i.local.z);
                float run = i.along - _Time.y * look.x;
                half strand = pow(saturate(sin(turn * 2 + run * 2.4) * 0.5 + 0.5), 9) * smoothstep(0.0, 0.25, facing);
                half spark = pow(saturate(sin(run * 1.15) * 0.5 + 0.5), 12) * facing;
                half breathe = lerp(1, 0.55 + 0.45 * sin(_Time.y * 5 - i.along * 0.6), look.z);
                half moving = saturate(look.x);
                half light = (core * 0.5 + halo + strand * (0.16 + 0.6 * moving) + spark * 0.18 * moving) * look.y * breathe;
                half3 colour = lerp(tint, half3(1, 1, 1), saturate(core * 0.45 + spark * 0.15)) * (1.15 + core * 0.4);
                half alpha = saturate(light);
                return half4(colour * alpha, alpha * 0.8);
            }
            ENDHLSL
        }
    }
}
