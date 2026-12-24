Shader "Planet Harvest/Water Beam"
{
    // Jet of water out of the orbital cannon (Logistics/WaterShot): an open tube of radius 1 along local y (0 … 1), scaled to
    // the jet's radius and height. The surface swells and twists with the flow, streaks of foam run along it, and it only
    // exists between tail and front, so the jet can shoot up and break off without a new mesh.
    //   _Tint  colour of the water            _Foam  colour of the foam
    //   _Size  x radius (m), y height (m), z speed of the flow (m/s), w widening towards the top
    //   _Span  x tail, y front (share of the height), z opacity, w 1 = the dense white core inside the jet
    Properties
    {
        _Tint ("Water", Color) = (.35,.72,.95,1)
        _Foam ("Foam", Color) = (.95,.99,1,1)
        _Size ("Radius, Height, Flow, Widening", Vector) = (4,300,90,.6)
        _Span ("Tail, Front, Opacity, Core", Vector) = (0,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Foam, _Size, _Span;
            CBUFFER_END

            struct Input { float4 p : POSITION; float3 n : NORMAL; };
            struct Output { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float4 local : TEXCOORD2; };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            // Value noise that closes round the tube: x wraps after "around" cells.
            float Noise(float2 p, float around)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float l = fmod(i.x + around * 64, around), r = fmod(l + 1, around);
                float row = fmod(i.y, 512);
                return lerp(lerp(Hash(float2(l, row)), Hash(float2(r, row)), f.x), lerp(Hash(float2(l, row + 1)), Hash(float2(r, row + 1)), f.x), f.y);
            }

            Output Vert(Input v)
            {
                Output o;
                float y = v.p.y, metres = y * _Size.y, run = _Time.y * _Size.z;
                float turn = atan2(v.p.x, v.p.z);
                float wide = lerp(.55, 1, smoothstep(0, _Size.x * 3, metres)) * (1 + _Size.w * y);
                wide *= 1 + .10 * sin((metres - run) * .10) + .07 * sin(turn * 3 + (metres - run * .8) * .17);
                // Pointed where the jet begins and ends.
                wide *= 1 - smoothstep(_Span.y - .07, _Span.y, y);
                wide *= lerp(1, smoothstep(_Span.x, _Span.x + .06, y), step(.0001, _Span.x));
                o.world = TransformObjectToWorld(float3(v.p.x * wide, y, v.p.z * wide));
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.n);
                o.local = float4(v.p.x, v.p.z, y, metres);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float y = i.local.z, metres = i.local.w;
                clip(min(y - _Span.x, _Span.y - y));
                float run = metres - _Time.y * _Size.z, turn = atan2(i.local.x, i.local.y) / TWO_PI + .5;
                // Long streaks, twisted round the jet, and torn foam between them.
                float twist = turn + metres * .0035;
                float streak = Noise(float2(twist * 14, run * .05), 14) * .6 + Noise(float2(twist * 30, run * .13), 30) * .4;
                streak = smoothstep(.42, .78, streak);
                float3 axis = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float3 flat = normalize(view - axis * dot(view, axis) + 1e-5);
                half facing = saturate(abs(dot(normalize(i.normal), flat)));
                half soft = smoothstep(.05, .5, facing);
                half foam = saturate(streak + pow(1 - facing, 3) * .5 + smoothstep(.35, 1, y) * .5);
                half opacity = lerp(.30 + .55 * streak, .55 + .4 * facing, _Span.w);
                half3 colour = lerp(_Tint.rgb, _Foam.rgb, lerp(foam, .75 + .25 * streak, _Span.w)) * 1.15;
                // The top dissolves into spray, and so does what the far plane would cut off.
                half high = 1 - smoothstep(.5, 1, y);
                half fade = 1 - smoothstep(700, 960, distance(i.world, GetCameraPositionWS()));
                return half4(colour, saturate(opacity * soft * high * fade * _Span.z));
            }
            ENDHLSL
        }
    }
}
