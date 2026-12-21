using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Draws every tractor beam between two nodes instanced (LOGISTIKNETZ_PLAN.md chapter 13): no GameObject per section.
    /// Each beam brings its matrix, its colour and its look (x flow in m/s, y brightness, z jammed, w shimmer) for the
    /// shader "Planet Harvest/Tractor Beam". Buffers are allocated once.
    /// </summary>
    public sealed class BeamStrandRenderer
    {
        public const int Batch = 256;
        public static readonly int TintId = Shader.PropertyToID("_Tint"), LookId = Shader.PropertyToID("_Look");

        private readonly Matrix4x4[] at = new Matrix4x4[Batch];
        private readonly Vector4[] tints = new Vector4[Batch], looks = new Vector4[Batch];
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Material material;
        private readonly Mesh mesh;
        private readonly Bounds world;
        private int count, drawing;

        /// <summary>Beams drawn in the last frame.</summary>
        public int Shown { get; private set; }

        public BeamStrandRenderer(Material beam, Bounds bounds)
        {
            material = beam;
            world = bounds;
            var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mesh = part.GetComponent<MeshFilter>().sharedMesh;
            part.SetActive(false);
            if (Application.isPlaying) Object.Destroy(part);
            else Object.DestroyImmediate(part);
        }

        /// <summary>Matrix of a beam of <paramref name="width"/> between two points (the mesh is a cylinder 2 m high).</summary>
        public static Matrix4x4 Span(Vector3 from, Vector3 to, float width) => Matrix4x4.TRS((from + to) * .5f,
            Quaternion.FromToRotation(Vector3.up, to - from), new Vector3(width, Vector3.Distance(from, to) * .5f, width));

        /// <summary>Adds a run of beams of one chain.</summary>
        public void Add(Matrix4x4[] matrices, Vector4[] colours, Vector4[] look, int start, int length)
        {
            while (length > 0)
            {
                if (count == Batch) Draw();
                int run = Math.Min(length, Batch - count);
                Array.Copy(matrices, start, at, count, run);
                Array.Copy(colours, start, tints, count, run);
                Array.Copy(look, start, looks, count, run);
                count += run;
                start += run;
                length -= run;
            }
        }

        public void Flush()
        {
            if (count > 0) Draw();
            Shown = drawing;
            drawing = 0;
        }

        private void Draw()
        {
            block.SetVectorArray(TintId, tints);
            block.SetVectorArray(LookId, looks);
            var parameters = new RenderParams(material)
            {
                worldBounds = world, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, matProps = block
            };
            Graphics.RenderMeshInstanced(parameters, mesh, 0, at, count);
            drawing += count;
            count = 0;
        }
    }
}
