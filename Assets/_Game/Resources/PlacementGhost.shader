Shader "Planet Harvest/Placement Ghost"
{
    // Build preview: unlit, see-through tint with a brighter rim so the silhouette reads against terrain and sky.
    // Lives in Resources like the other runtime-loaded shaders (EarthSky, FieldFinish, LakeWater).
    Properties
    {
        _Color ("Color", Color) = (0.3, 1, 0.5, 0.4)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Input
            {
                float4 p : POSITION; float3 n : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1;
            };

            Varyings Vert(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                float3 world = TransformObjectToWorld(i.p.xyz);
                o.p = TransformWorldToHClip(world);
                o.n = TransformObjectToWorldNormal(i.n);
                o.v = GetWorldSpaceViewDir(world);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float rim = 1 - saturate(abs(dot(normalize(i.n), normalize(i.v))));
                half4 c = _Color;
                c.rgb = lerp(c.rgb, 1, rim * rim * .5);
                c.a = saturate(c.a + rim * rim * .45);
                return c;
            }
            ENDHLSL
        }
    }
}
