Shader "Planet Harvest/Globe Lines"
{
    // Beam lines and masts on the world map (UI/WorldMapLines): every span is a ribbon that keeps its width in pixels at
    // any zoom, with dashes that run with the flow; masts are round dots of the same mesh. One draw call.
    //   POSITION    point on the line (planet metres)      NORMAL      direction of the span, zero for a dot
    //   COLOR       state colour (sRGB), alpha 0..1 dims lines the material filter leaves out
    //   TEXCOORD0   x metres along the line (dot: corner x), y side -1 / 1 (dot: corner y), z half width in layout pixels,
    //               w dashes per second (0 = nothing moves, the ribbon is plain)
    //   TEXCOORD1   x number of the line in the mesh
    Properties
    {
        _Clock ("Clock", Float) = 0
        _Period ("Metres per dash", Float) = 8
        _PixelScale ("Texture pixels per layout pixel", Float) = 1
        _Marked ("Marked line", Float) = -1
        _Lift ("Metres towards the camera", Float) = 6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "Lines"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Clock;
                float _Period;
                float _PixelScale;
                float _Marked;
                float _Lift;
            CBUFFER_END

            struct Input { float4 p : POSITION; float3 along : NORMAL; half4 colour : COLOR; float4 shape : TEXCOORD0; float2 number : TEXCOORD1; };
            struct Output
            {
                float4 pos : SV_POSITION;
                half4 colour : COLOR;
                float4 shape : TEXCOORD0;
                nointerpolation float2 kind : TEXCOORD1;
            };

            Output Vert(Input v)
            {
                Output o;
                float3 world = TransformObjectToWorld(v.p.xyz);
                float4 clip = TransformWorldToHClip(world);
                bool ribbon = dot(v.along, v.along) > 0.5;
                bool marked = abs(v.number.x - _Marked) < 0.5;
                // One extra pixel on each side carries the dark outline.
                float reach = (v.shape.z * (marked ? 1.7 : 1) + 1) * _PixelScale;
                float2 offset;
                if (ribbon)
                {
                    float4 ahead = TransformWorldToHClip(world + TransformObjectToWorldDir(v.along));
                    float2 run = (ahead.xy / ahead.w - clip.xy / clip.w) * _ScreenParams.xy;
                    run = dot(run, run) > 1e-8 ? normalize(run) : float2(1, 0);
                    offset = float2(-run.y, run.x) * v.shape.y;
                }
                else offset = v.shape.xy;
                // Hidden only by real relief: the coarse globe may stand a few metres above the true ground.
                float4 lifted = TransformWorldToHClip(world + GetWorldSpaceNormalizeViewDir(world) * _Lift);
                clip.z = lifted.z / lifted.w * clip.w;
                clip.xy += offset * reach * 2 / _ScreenParams.xy * clip.w;
                o.pos = clip;
                o.colour = half4(SRGBToLinear(v.colour.rgb), v.colour.a);
                o.shape = float4(v.shape.xy, reach, v.shape.w);
                o.kind = float2(ribbon ? 1 : 0, marked ? 1 : 0);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                // Pixels from the edge of the ribbon or dot.
                float away = (1 - (i.kind.x > 0.5 ? abs(i.shape.y) : length(i.shape.xy))) * i.shape.z;
                half alpha = saturate(away + 0.5);
                clip(alpha - 0.01);
                half body = saturate(away - _PixelScale + 0.5);
                half3 colour = i.colour.rgb;
                if (i.kind.x > 0.5 && i.shape.w > 0)
                {
                    float phase = frac(i.shape.x / max(_Period, 0.01) - _Clock * i.shape.w);
                    // Soft dash: dark gap, bright head in the direction of the flow.
                    half dash = smoothstep(0.0, 0.12, phase) * (1 - smoothstep(0.58, 0.7, phase));
                    colour *= lerp(0.34, 1.25, dash);
                }
                colour = lerp(colour, half3(1, 1, 1), i.kind.y * 0.35);
                colour = lerp(half3(0.012, 0.014, 0.022), colour, body);
                return half4(colour, alpha * i.colour.a);
            }
            ENDHLSL
        }
    }
}
