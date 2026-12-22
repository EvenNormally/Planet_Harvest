Shader "Planet Harvest/Planet Globe"
{
    // The planet on the world map (Art/PlanetGlobe): a snapshot mesh in planet metres, filmed by the map's own camera.
    // Light comes from a fixed direction relative to that camera, so relief reads on every side of the planet; there is no
    // sun, no shadow and no fog. No ink passes either: the outlines of the shader look never touch the map.
    //   COLOR       land colour (sRGB, converted here)
    //   TEXCOORD0   xyz water colour (sRGB), w metres of water above the ground (negative on land)
    Properties
    {
        _Light ("Ambient, Direct, Edge, Shine", Vector) = (.46,.72,.5,.35)
        _Edge ("Edge", Color) = (.36,.72,.95,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Globe"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Light;
                float4 _Edge;
            CBUFFER_END

            struct Input { float4 p : POSITION; float3 n : NORMAL; half4 colour : COLOR; float4 water : TEXCOORD0; };
            struct Output
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 up : TEXCOORD2;
                half3 land : TEXCOORD3;
                float4 water : TEXCOORD4;
            };

            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.n);
                // The planet's centre is the origin of the mesh.
                o.up = TransformObjectToWorldDir(v.p.xyz);
                o.land = SRGBToLinear(v.colour.rgb);
                o.water = float4(SRGBToLinear(v.water.rgb), v.water.w);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float3 up = normalize(i.up);
                half wet = smoothstep(-0.12, 0.18, i.water.w);
                float3 n = normalize(lerp(normalize(i.normal), up, wet));
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                // From the upper left, a little in front of the camera.
                float3 light = mul(normalize(float3(-0.55, 0.62, 0.56)), (float3x3)UNITY_MATRIX_V);
                half direct = saturate(dot(n, light));
                half3 colour = lerp(i.land, i.water.rgb, wet);
                // A bright line where the water meets the land keeps small lakes readable from afar.
                half shore = wet * (1 - smoothstep(0.2, 1.4, i.water.w));
                colour = lerp(colour, half3(0.75, 0.95, 0.92), shore * 0.35);
                half3 lit = colour * (_Light.x + _Light.y * direct);
                half shine = pow(saturate(dot(n, normalize(light + view))), 48) * wet * _Light.w;
                half edge = pow(1 - saturate(dot(up, view)), 3) * _Light.z;
                return half4(lit + shine + _Edge.rgb * edge, 1);
            }
            ENDHLSL
        }
    }
}
