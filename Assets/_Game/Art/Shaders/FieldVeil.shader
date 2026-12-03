Shader "Planet Harvest/Field Veil"
{
    // See-through energy fields of the space elevator v5 (Blender slots SE_Field_*, e.g. the teleporter light rings):
    // vertex colour (sRGB), visible from both sides, more opaque at grazing angles so the bands read as rings while
    // the view through the station stays open. Unlit with a glow lift for bloom.
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Alpha ("Alpha", Range(0, 1)) = 0.3
        _Glow ("Glow", Range(0, 6)) = 1.6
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
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Alpha;
                half _Glow;
            CBUFFER_END

            struct Input
            {
                float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; half3 c : TEXCOORD2; float fog : TEXCOORD3;
            };

            Varyings Vert(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                o.w = TransformObjectToWorld(i.p.xyz);
                o.pos = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n);
                o.c = SRGBToLinear(i.c.rgb) * _Tint.rgb;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.n);
                half3 v = SafeNormalize(GetWorldSpaceViewDir(i.w));
                half rim = 1 - abs(dot(n, v));
                rim *= rim;
                half alpha = saturate(_Alpha * (0.55h + 1.6h * rim));
                half3 colour = i.c * (0.6h + _Glow * (0.4h + rim));
                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
