Shader "Planet Harvest/Cannon Glow"
{
    // Light of the orbital cannon's shot (Logistics/CannonBlast) on a quad, additive, no texture: a soft flare (muzzle
    // flash, halo of the shell, flash in orbit) or a thin expanding ring (pressure wave).
    //   _Tint   colour times brightness (above 1 blooms)
    //   _Ring   0 = flare, 1 = ring at the edge of the quad
    Properties
    {
        [HDR] _Tint ("Tint", Color) = (1,1,1,1)
        _Ring ("Ring", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+30" "IgnoreProjector"="True" }
        Blend One One ZWrite Off Cull Off
        Pass
        {
            Name "Glow"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Ring;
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
                float r = length(i.uv);
                float open = saturate(1 - r);
                float flare = open * open * open + 0.35 * open * open * exp(-14 * min(abs(i.uv.x), abs(i.uv.y)));
                float rim = smoothstep(0.72, 0.94, r) * (1 - smoothstep(0.94, 1.0, r)) + 0.12 * smoothstep(0.2, 0.9, r) * step(r, 0.94);
                return half4(_Tint.rgb * lerp(flare, rim, _Ring), 1);
            }
            ENDHLSL
        }
    }
}
