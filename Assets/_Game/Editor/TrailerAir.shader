// Rim of air round the stand-in planet of the trailer (Editor/TrailerPlanet): the light scattered along the way of the view
// through a thin shell, lit by the sun. The way ends at whatever stands in the picture (depth of the scene), so a tower that
// reaches out of the air has no line where it leaves it. Film only; the game itself has no view from outside that needs it.
Shader "Hidden/PlanetHarvest/TrailerAir"
{
    Properties
    {
        _Color ("Colour", Color) = (.52, .6, 1, 1)
        _Inner ("Planet radius", Float) = 340
        _Outer ("Air radius", Float) = 382
        _Density ("Density", Float) = .35
        _Falloff ("Falloff with height", Float) = 3.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Air"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Inner, _Outer, _Density, _Falloff;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 centreWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.centreWS = TransformObjectToWorld(float3(0, 0, 0));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 origin = _WorldSpaceCameraPos - input.centreWS;
                float3 ray = normalize(input.positionWS - _WorldSpaceCameraPos);
                float b = dot(origin, ray), c = dot(origin, origin);
                float outer = b * b - (c - _Outer * _Outer);
                clip(outer);
                outer = sqrt(outer);
                float from = max(-b - outer, 0), to = -b + outer;
                // Whatever is drawn ends the way: ground, cloud, cannon, station.
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                bool drawn = raw > 0;
            #else
                bool drawn = raw < 1;
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                if (drawn) to = min(to, length(ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos));
                clip(to - from);
                // The air lies above the old surface only. A way that dips below it (into a crater, or through a rim of the
                // planet that has been dug away) counts before and behind the dip: with a ball in place of the ground the air
                // behind was missing, an arc of thin air over every crater on the rim.
                float inner = b * b - (c - _Inner * _Inner);
                float dipFrom = to, dipTo = to;
                if (inner > 0)
                {
                    inner = sqrt(inner);
                    dipFrom = clamp(-b - inner, from, to);
                    dipTo = clamp(-b + inner, from, to);
                }
                float3 sun = normalize(_MainLightPosition.xyz);
                float thickness = _Outer - _Inner, amount = 0, lit = 0;
                const int steps = 8;
                for (int stretch = 0; stretch < 2; stretch++)
                {
                    float start = stretch == 0 ? from : dipTo, end = stretch == 0 ? dipFrom : to;
                    float part = max(0, end - start) / steps;
                    for (int i = 0; i < steps; i++)
                    {
                        float3 p = origin + ray * (start + (i + .5) * part);
                        float radius = length(p);
                        float density = exp(-saturate((radius - _Inner) / thickness) * _Falloff) * part / thickness;
                        // Day side bright, a soft edge into the night.
                        float day = smoothstep(-.25, .35, dot(p / radius, sun));
                        amount += density;
                        lit += density * day;
                    }
                }
                float alpha = 1 - exp(-amount * _Density);
                half3 colour = _Color.rgb * (.04 + .96 * lit / max(amount, 1e-5));
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
