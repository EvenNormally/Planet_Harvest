Shader "Hidden/Planet Harvest/Terrain Contour"
{
    // Stylised lines of Art/ShaderLookFeature.cs (ENTSCHEIDUNGEN #262, #263, #274).
    // Pass 0 "Contour": the diggable terrain. Reads the terrain mask (eye depth of visible terrain, 0 elsewhere) and draws a
    // line on the near side of real depth steps: between terrain and terrain (pit rims, overlapping ledges, tunnel mouths),
    // where terrain stands in front of something farther or the sky (ridges, rims against the far side), and at sharp
    // folds of the ground (facet normals from the mask depth, angle from the look). A line needs
    // visible terrain in the centre, so tools, figures, buildings, water and sky never get a terrain line, and nothing
    // nearer than the terrain (grass, a tool, a figure) can cause one on the rock beside it.
    // Pass 1 "Ink": the industrial equipment (shader "Planet Harvest/Field Finish Worn", mask pass PHInkMask). Lines on the
    // inside of its silhouette against anything farther or the sky, at depth steps between its parts, and at creases where
    // two faces meet at a sharp angle (camera normals). Figures, plants, containers, water and terrain are not in the
    // mask and never get an ink line.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        float Mask(int2 pixel) { return LOAD_TEXTURE2D_X(_BlitTexture, clamp(pixel, 0, (int2)_BlitTexture_TexelSize.zw - 1)).r; }

        // Eye depth of whatever is visible at a pixel; very large for the sky.
        float SceneEye(int2 pixel)
        {
            float raw = LoadSceneDepth((uint2)clamp(pixel, 0, (int2)_BlitTexture_TexelSize.zw - 1));
        #if UNITY_REVERSED_Z
            if (raw <= 1e-6) return 1e6;
        #else
            if (raw >= 1 - 1e-6) return 1e6;
        #endif
            return LinearEyeDepth(raw, _ZBufferParams);
        }

        // Step from the centre to a farther sample, measured against the plane through the opposite sample and the
        // centre (inverse depth is linear on a plane in screen space), so slopes and the receding ground give nothing.
        float Step(float centre, float away, float back, float threshold, float minStep)
        {
            if (away <= 0 || back <= 0) return 0;
            float planned = 2 / centre - 1 / back;
            if (planned <= 1e-5) return 0;
            // The step in metres. Close to the eye a small bump hides a large part of the distance, so the step must
            // also be a real one (minStep): pit rims, ledges and tunnel mouths, not every ripple of the ground.
            float beyond = away - 1 / planned;
            float needed = max(threshold * centre, minStep);
            return smoothstep(needed, needed * 1.8, beyond);
        }

        // The centre (in the mask) in front of a neighbour that is not in the mask: something farther or the sky.
        float Outside(int2 pixel, float centre, float threshold, float minStep)
        {
            float needed = max(threshold * centre, minStep) * 2;
            float beyond = SceneEye(pixel) - centre;
            return smoothstep(needed, needed * 1.8, beyond);
        }

        static const int2 Directions[4] = { int2(1, 0), int2(0, 1), int2(1, 1), int2(1, -1) };

        // Diagonals keep the same reach in pixels.
        int2 Offset(int k, int reach) { return Directions[k] * (k < 2 ? reach : max(1, (int)round(reach * 0.7071))); }
        ENDHLSL

        Pass
        {
            Name "Contour"
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 _PH_ContourColor;     // linear rgb, a = opacity
            float4 _PH_Contour;         // x = width in pixels at 1080 lines, y = depth step (fraction of the distance), z = fade start, w = fade end (metres)
            float4 _PH_ContourMore;     // x = smallest depth step in metres, y = cosine of the crease angle

            // View-space point of a mask pixel (the projection of the camera is still bound in this full-screen pass).
            float3 ViewPoint(int2 pixel, float eye)
            {
                float2 ndc = (pixel + 0.5) * _BlitTexture_TexelSize.xy * 2 - 1;
                return float3(ndc.x * eye / unity_CameraProjection._m00, ndc.y * eye / unity_CameraProjection._m11, eye);
            }

            // Face normal of the terrain from the mask depth itself (the terrain is faceted, so this is the facet's
            // normal); zero where a neighbour is not terrain.
            float3 FaceNormal(int2 pixel, float eye)
            {
                float ex = Mask(pixel + int2(1, 0)), ey = Mask(pixel + int2(0, 1));
                if (ex <= 0 || ey <= 0) return 0;
                float3 p = ViewPoint(pixel, eye);
                float3 n = cross(ViewPoint(pixel + int2(1, 0), ex) - p, ViewPoint(pixel + int2(0, 1), ey) - p);
                float length2 = dot(n, n);
                return length2 > 1e-12 ? n * rsqrt(length2) : 0;
            }

            float Ring(int2 pixel, float centre, float3 normal, int reach, float threshold, float minStep)
            {
                float found = 0;
                for (int k = 0; k < 4; k++)
                {
                    int2 offset = Offset(k, reach);
                    float a = Mask(pixel + offset), b = Mask(pixel - offset);
                    found = max(found, max(Step(centre, a, b, threshold, minStep), Step(centre, b, a, threshold, minStep)));
                    if (a <= 0) found = max(found, Outside(pixel + offset, centre, threshold, minStep));
                    if (b <= 0) found = max(found, Outside(pixel - offset, centre, threshold, minStep));
                    // Crease: a sharp fold of the ground (pit floor against its wall, the lip of a rim, a ledge). One side
                    // only, so the line keeps its width; both faces must be terrain at about this depth.
                    if (a > 0 && abs(a - centre) < max(centre * 0.04, 0.25) && dot(normal, normal) > 0.5)
                    {
                        float3 other = FaceNormal(pixel + offset, a);
                        if (dot(other, other) > 0.5)
                            found = max(found, 1 - smoothstep(_PH_ContourMore.y - 0.05, _PH_ContourMore.y + 0.05, dot(normal, other)));
                    }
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
                float minStep = max(_PH_ContourMore.x, 0.02);
                float3 normal = FaceNormal(pixel, centre);
                // Width between whole pixels: blend the two neighbouring rings.
                float width = max(_PH_Contour.x * _BlitTexture_TexelSize.w / 1080.0, 1);
                int inner = (int)floor(width);
                float edge = Ring(pixel, centre, normal, inner, _PH_Contour.y, minStep);
                float part = width - inner;
                if (part > 0.01) edge = max(edge, Ring(pixel, centre, normal, inner + 1, _PH_Contour.y, minStep) * part);
                return half4(_PH_ContourColor.rgb, edge * fade * _PH_ContourColor.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Ink"
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            half4 _PH_InkColor;         // linear rgb, a = opacity
            float4 _PH_Ink;             // x = width in pixels at 1080 lines, y = depth step (fraction of the distance), z = fade start, w = fade end (metres)
            float4 _PH_InkMore;         // x = cosine of the crease angle

            #define INK_MIN_STEP 0.04

            float3 Normal(int2 pixel) { return LoadSceneNormals((uint2)clamp(pixel, 0, (int2)_BlitTexture_TexelSize.zw - 1)); }

            float Ring(int2 pixel, float centre, float3 normal, int reach)
            {
                float found = 0;
                float threshold = _PH_Ink.y;
                for (int k = 0; k < 4; k++)
                {
                    int2 offset = Offset(k, reach);
                    float a = Mask(pixel + offset), b = Mask(pixel - offset);
                    // Silhouette against anything farther or the sky; nearer things (grass, a figure) give nothing.
                    if (a <= 0) found = max(found, Outside(pixel + offset, centre, threshold, INK_MIN_STEP));
                    if (b <= 0) found = max(found, Outside(pixel - offset, centre, threshold, INK_MIN_STEP));
                    // One part in front of another.
                    found = max(found, max(Step(centre, a, b, threshold, INK_MIN_STEP), Step(centre, b, a, threshold, INK_MIN_STEP)));
                    // Crease: one side only, so the line keeps its width; both faces must be equipment at about this depth.
                    if (a > 0 && abs(a - centre) < max(centre * 0.05, 0.3))
                    {
                        float turn = dot(normal, Normal(pixel + offset));
                        found = max(found, 1 - smoothstep(_PH_InkMore.x - 0.06, _PH_InkMore.x + 0.06, turn));
                    }
                }
                return found;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                int2 pixel = (int2)(input.texcoord * _BlitTexture_TexelSize.zw);
                float centre = Mask(pixel);
                clip(centre - 1e-4);
                float fade = 1 - smoothstep(_PH_Ink.z, _PH_Ink.w, centre);
                clip(fade - 1e-3);
                float3 normal = Normal(pixel);
                float width = max(_PH_Ink.x * _BlitTexture_TexelSize.w / 1080.0, 1);
                int inner = (int)floor(width);
                float edge = Ring(pixel, centre, normal, inner);
                float part = width - inner;
                if (part > 0.01) edge = max(edge, Ring(pixel, centre, normal, inner + 1) * part);
                return half4(_PH_InkColor.rgb, edge * fade * _PH_InkColor.a);
            }
            ENDHLSL
        }
    }
}
