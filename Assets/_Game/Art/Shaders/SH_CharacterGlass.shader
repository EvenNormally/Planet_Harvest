Shader "Planet Harvest/Character Glass"
{
    // Windows of a miner's backpack: dark tinted glass with a soft highlight and a brighter rim at grazing angles,
    // so the ore inside stays readable. Transparent, no depth write, no shadows.
    Properties
    {
        _Tint ("Tint", Color) = (0.06, 0.14, 0.17, 0.32)
        _Edge ("Grazing brightness", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Edge;
            CBUFFER_END
            struct Input { float4 p : POSITION; float3 n : NORMAL; };
            struct Output { float4 pos : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half fog : TEXCOORD2; };
            Output Vert(Input v)
            {
                Output o;
                o.positionWS = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.n);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Output i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.normalWS) * (front ? 1 : -1);
                half3 view = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                Light sun = GetMainLight();
                half3 h = SafeNormalize(sun.direction + view);
                half spec = pow(saturate(dot(n, h)), 90) * 1.4h;
                half grazing = pow(1 - saturate(dot(n, view)), 3) * _Edge;
                half3 color = _Tint.rgb + sun.color * spec + grazing;
                half alpha = saturate(_Tint.a + spec + grazing * 0.8h);
                return half4(MixFog(color, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
