Shader "Planet Harvest/Tractor Beam"
{
    // Tractor and water beams (ENTSCHEIDUNGEN.md #247): a cylinder along local y (its flow direction) with a bright core, a
    // soft halo and two strands that wind around it and run with the flow.
    //   _Tint   colour of the beam (cargo colour while something flows)
    //   _Flow   metres per second the strands run (0 = nothing moves)
    //   _Power  brightness (idle beams are faint)
    //   _Pulse  1 = jammed: the whole beam breathes
    Properties
    {
        _Tint ("Tint", Color) = (.6,.4,1,1)
        _Flow ("Flow", Float) = 0
        _Power ("Power", Range(0, 2)) = 1
        _Pulse ("Pulse", Range(0, 1)) = 0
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Flow;
                half _Power;
                half _Pulse;
            CBUFFER_END

            struct Input { float4 p : POSITION; float3 n : NORMAL; };
            struct Output
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float along : TEXCOORD3;
                half cap : TEXCOORD4;
            };

            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.local = v.p.xyz;
                o.normal = TransformObjectToWorldNormal(v.n);
                // Metres from the start of the beam (Unity's cylinder reaches from -1 to 1).
                o.along = (v.p.y + 1) * length(unity_ObjectToWorld._m01_m11_m21);
                o.cap = abs(v.n.y);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                clip(0.5 - i.cap);
                float3 axis = normalize(unity_ObjectToWorld._m01_m11_m21);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float3 flat = normalize(view - axis * dot(view, axis) + 1e-5);
                // 1 in the middle of the beam as seen, 0 at its edge.
                half facing = saturate(abs(dot(normalize(i.normal), flat)));
                half core = pow(facing, 60);
                half halo = facing * facing * 0.13 + pow(1 - facing, 3) * 0.10;
                float turn = atan2(i.local.x, i.local.z);
                float run = i.along - _Time.y * _Flow;
                half strand = pow(saturate(sin(turn * 2 + run * 2.4) * 0.5 + 0.5), 9) * smoothstep(0.0, 0.25, facing);
                half spark = pow(saturate(sin(run * 1.15) * 0.5 + 0.5), 12) * facing;
                half breathe = lerp(1, 0.55 + 0.45 * sin(_Time.y * 5 - i.along * 0.6), _Pulse);
                half moving = saturate(_Flow);
                half light = (core * 0.5 + halo + strand * (0.16 + 0.6 * moving) + spark * 0.18 * moving) * _Power * breathe;
                half3 colour = lerp(_Tint.rgb, half3(1, 1, 1), saturate(core * 0.45 + spark * 0.15)) * (1.15 + core * 0.4);
                half alpha = saturate(light);
                return half4(colour * alpha, alpha * 0.8);
            }
            ENDHLSL
        }
    }
}
