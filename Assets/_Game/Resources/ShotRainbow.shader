Shader "Planet Harvest/Shot Rainbow"
{
    // Rainbow in the rain after a large water shot (Logistics/WaterShot): an arc on a quad that faces the viewer, additive,
    // no texture. The ground hides its lower half, towards the feet it fades.
    //   _Tint  rgb brightness of the arc
    Properties { [HDR] _Tint ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" "IgnoreProjector"="True" }
        Blend One OneMinusSrcColor ZWrite Off Cull Off
        Pass
        {
            Name "Rainbow"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
            CBUFFER_END

            struct Input { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Output Vert(Input v)
            {
                Output o;
                o.pos = TransformObjectToHClip(v.p.xyz);
                o.uv = v.uv * 2 - 1;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float r = length(i.uv), h = (r - .84) / .13;
                // Violet inside, red outside; a little light inside the arc.
                half3 bow = saturate(1.35 - abs(h * 4 - float3(3.3, 2.1, .9)));
                bow *= smoothstep(-.05, .15, h) * (1 - smoothstep(.9, 1.1, h));
                half glow = .10 * smoothstep(.2, .84, r) * (1 - smoothstep(.84, .9, r));
                return half4((bow + glow) * _Tint.rgb * saturate(i.uv.y * 2.2 + .25), 1);
            }
            ENDHLSL
        }
    }
}
