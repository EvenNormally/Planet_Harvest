Shader "Planet Harvest/Water Beam"
{
    // Hand-over of a pump to its ball tank: a jet of water along a line (uv.x along, uv.y across) with running streaks.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Input { float4 p : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Output { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Output Vert(Input v)
            {
                Output o;
                o.pos = TransformObjectToHClip(v.p.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                half across = abs(i.uv.y * 2 - 1);
                half body = 1 - smoothstep(0.55, 1.0, across);
                half core = 1 - smoothstep(0.0, 0.45, across);
                // Two trains of streaks run from the pump to the tank.
                float run = i.uv.x * 14 - _Time.y * 5;
                half streak = smoothstep(0.55, 1.0, sin(run * 2.0 + i.uv.y * 3) * 0.5 + 0.5) * 0.6
                            + smoothstep(0.7, 1.0, sin(run * 3.7 - i.uv.y * 5) * 0.5 + 0.5) * 0.4;
                half3 colour = lerp(i.color.rgb, half3(1, 1, 1), saturate(core * 0.45 + streak * 0.5));
                return half4(colour, i.color.a * body * (0.75 + 0.25 * streak));
            }
            ENDHLSL
        }
    }
}
