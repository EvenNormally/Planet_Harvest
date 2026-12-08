Shader "Planet Harvest/Water Mote"
{
    // Drifting motes and bubbles of the underwater view: a soft round dot per particle, additive, no texture.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Blend SrcAlpha One ZWrite Off Cull Off
        Pass
        {
            Name "Mote"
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
                o.uv = v.uv * 2 - 1;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                half r = dot(i.uv, i.uv);
                // Bright rim like a bubble, soft centre like a mote.
                half dot1 = saturate(1 - r);
                half rim = smoothstep(0.55, 0.9, r) * (1 - smoothstep(0.9, 1.0, r));
                return half4(i.color.rgb, i.color.a * (dot1 * dot1 * 0.7 + rim * 0.5));
            }
            ENDHLSL
        }
    }
}
