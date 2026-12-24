Shader "Planet Harvest/Shot Veil"
{
    // Thin shell of light or mist on a sphere (Logistics/WaterShot, UI/FinaleStage): fog bell of a water shot, fireball and
    // blast wave of the bursting heart, the glow round it. Bright at the rim, or filled, with rolling clouds in it.
    //   _Tint  colour times brightness, a = opacity where it covers
    //   _Veil  x sharpness of the rim, y filling, z share of rolling clouds, w 0 = adds light, 1 = covers what is behind
    Properties
    {
        [HDR] _Tint ("Tint", Color) = (1,1,1,1)
        _Veil ("Edge, Fill, Churn, Cover", Vector) = (3,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Name "Veil"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Veil;
            CBUFFER_END

            struct Input { float4 p : POSITION; float3 n : NORMAL; };
            struct Output { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float3 local : TEXCOORD2; };

            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.n);
                o.local = v.n;
                return o;
            }

            float Hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 Frag(Output i) : SV_Target
            {
                half facing = saturate(abs(dot(normalize(i.normal), GetWorldSpaceNormalizeViewDir(i.world))));
                float3 p = normalize(i.local) * 3.2;
                float cloud = Noise(p + _Time.y * .35) * .6 + Noise(p * 2.7 + 9 - _Time.y * .5) * .4;
                half light = pow(1 - facing, max(.01, _Veil.x)) + _Veil.y * facing;
                light *= lerp(1, smoothstep(.25, .75, cloud) * 1.5, _Veil.z);
                // Soft at the very silhouette, so a filled ball has no hard edge.
                light *= lerp(1, smoothstep(0, .8, facing), saturate(_Veil.y));
                half cover = saturate(light * _Tint.a) * _Veil.w;
                return half4(_Tint.rgb * light * lerp(1, _Tint.a, _Veil.w), cover);
            }
            ENDHLSL
        }
    }
}
