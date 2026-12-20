Shader "Hidden/Planet Harvest/Terrain Contour"
{
    // Stylised contours of the diggable terrain (Art/ShaderLookFeature.cs). Reads the terrain mask (eye depth of visible
    // terrain, 0 elsewhere) and draws a thin line on the near side of real depth steps between terrain and terrain:
    // pit rims, overlapping ledges, tunnel mouths. A line needs three visible terrain samples in a row (far side, centre,
    // near side), so tools, figures, buildings, water and sky neither get a line nor cause one on the rock beside them.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Contour"
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 _PH_ContourColor;     // linear rgb, a = opacity
            float4 _PH_Contour;         // x = width in pixels at 1080 lines, y = depth step (fraction of the distance), z = fade start, w = fade end (metres)

            #define MIN_STEP 0.8

            float Mask(int2 pixel) { return LOAD_TEXTURE2D_X(_BlitTexture, clamp(pixel, 0, (int2)_BlitTexture_TexelSize.zw - 1)).r; }

            // Step from the centre to a farther sample, measured against the plane through the opposite sample and the
            // centre (inverse depth is linear on a plane in screen space), so slopes and the receding ground give nothing.
            float Step(float centre, float away, float back, float threshold)
            {
                if (away <= 0 || back <= 0) return 0;
                float planned = 2 / centre - 1 / back;
                if (planned <= 1e-5) return 0;
                // The step in metres. Close to the eye a small bump hides a large part of the distance, so the step must
                // also be a real one (MIN_STEP): pit rims, ledges and tunnel mouths, not every ripple of the ground.
                float beyond = away - 1 / planned;
                float needed = max(threshold * centre, MIN_STEP);
                return smoothstep(needed, needed * 1.8, beyond);
            }

            float Ring(int2 pixel, float centre, int reach, float threshold)
            {
                static const int2 directions[4] = { int2(1, 0), int2(0, 1), int2(1, 1), int2(1, -1) };
                float found = 0;
                for (int k = 0; k < 4; k++)
                {
                    // Diagonals keep the same reach in pixels.
                    int2 offset = directions[k] * (k < 2 ? reach : max(1, (int)round(reach * 0.7071)));
                    float a = Mask(pixel + offset), b = Mask(pixel - offset);
                    found = max(found, max(Step(centre, a, b, threshold), Step(centre, b, a, threshold)));
                }
                return found;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                int2 pixel = (int2)(input.texcoord * _BlitTexture_TexelSize.zw);
                float centre = Mask(pixel);
                clip(centre - 1e-4);
                float fade = 1 - smoothstep(_PH_Contour.z, _PH_Contour.w, centre);
                clip(fade - 1e-3);
                // Width between whole pixels: blend the two neighbouring rings.
                float width = max(_PH_Contour.x * _BlitTexture_TexelSize.w / 1080.0, 1);
                int inner = (int)floor(width);
                float edge = Ring(pixel, centre, inner, _PH_Contour.y);
                float part = width - inner;
                if (part > 0.01) edge = max(edge, Ring(pixel, centre, inner + 1, _PH_Contour.y) * part);
                return half4(_PH_ContourColor.rgb, edge * fade * _PH_ContourColor.a);
            }
            ENDHLSL
        }
    }
}
