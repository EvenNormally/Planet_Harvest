using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// Holographic globe of the live planet above the station's pedestal. Built from the same voxel data as the
    /// terrain in 4 m blocks (one sample per block), rebuilt at most every few seconds and only after mining changed
    /// the planet, so craters and tunnels show up without drawing the full terrain twice.
    /// </summary>
    public sealed class StationHologram : MonoBehaviour
    {
        /// <summary>Cells per hologram block: 3 on small planets, coarser on large ones (about 35³ blocks at most).</summary>
        public int Block { get; private set; } = 3;
        /// <summary>Small enough to leave the view of the real planet in the panes behind it, and how far it floats over the pedestal.</summary>
        public const float GlobeRadius = .32f, Hover = .05f;
        private MeshRenderer shown;
        private float size = 1;
        private VoxelData data;
        private Mesh mesh;
        private Material material;
        private int builtSolid = -1;
        private float nextCheck;
        private readonly List<Vector3> vertices = new List<Vector3>(16384);
        private readonly List<Color32> colors = new List<Color32>(16384);
        private readonly List<int> indices = new List<int>(24576);
        public int Faces { get; private set; }

        public void Initialize(VoxelData terrain)
        {
            data = terrain;
            mesh = new Mesh { name = "Planet-Hologramm", indexFormat = IndexFormat.UInt32 };
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Resources.Load<Shader>("FieldFinish")) { name = "Hologramm" };
            material.SetFloat("_Glow", .45f);
            var renderer = shown = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Block = Mathf.Max(3, Mathf.CeilToInt(data.Radius / 18f));
            transform.localScale = Vector3.one * (GlobeRadius / Mathf.Max(1, data.Radius));
            Rebuild();
        }

        /// <summary>Lets the globe grow out of nothing (0) to its size (1), while the planet itself is unveiled (<see cref="PlanetReveal"/>).</summary>
        public void SetSize(float share)
        {
            share = Mathf.Clamp01(share);
            if (share == size || !shown) return;
            size = share;
            shown.enabled = share > 0;
            transform.localScale = Vector3.one * (Mathf.Max(share, .001f) * GlobeRadius / Mathf.Max(1, data.Radius));
        }

        private void Update()
        {
            transform.localRotation = Quaternion.Euler(0, Time.time * 9, 0);
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 3;
            if (data.SolidCount != builtSolid) Rebuild();
        }

        private bool Solid(int bx, int by, int bz, int half) =>
            data.IsSolid(new Vector3Int(bx * Block + half, by * Block + half, bz * Block + half));

        public void Rebuild()
        {
            builtSolid = data.SolidCount;
            vertices.Clear(); colors.Clear(); indices.Clear();
            int half = Block / 2;
            int min = Mathf.FloorToInt(-data.Radius / (float)Block) - 1, max = Mathf.CeilToInt(data.Radius / (float)Block);
            for (int x = min; x <= max; x++)
            for (int y = min; y <= max; y++)
            for (int z = min; z <= max; z++)
            {
                if (!Solid(x, y, z, half)) continue;
                var cell = new Vector3Int(x * Block + half, y * Block + half, z * Block + half);
                Color32 tint = Tint(data.MaterialAt(cell), cell);
                if (!Solid(x + 1, y, z, half)) Face(x, y, z, Vector3.right, tint);
                if (!Solid(x - 1, y, z, half)) Face(x, y, z, Vector3.left, tint);
                if (!Solid(x, y + 1, z, half)) Face(x, y, z, Vector3.up, tint);
                if (!Solid(x, y - 1, z, half)) Face(x, y, z, Vector3.down, tint);
                if (!Solid(x, y, z + 1, half)) Face(x, y, z, Vector3.forward, tint);
                if (!Solid(x, y, z - 1, half)) Face(x, y, z, Vector3.back, tint);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Faces = indices.Count / 6;
        }

        private static Color32 Tint(MaterialId material, Vector3Int cell) => material switch
        {
            MaterialId.Soil => new Color32(110, 220, 150, 255),
            MaterialId.Stone => new Color32(150, 170, 235, 255),
            MaterialId.IronOre => new Color32(255, 150, 90, 255),
            MaterialId.CopperOre => new Color32(90, 230, 230, 255),
            MaterialId.Quartz or MaterialId.Crystal => new Color32(255, 120, 225, 255),
            MaterialId.Gold => new Color32(255, 205, 60, 255),
            MaterialId.Titanium => new Color32(205, 220, 245, 255),
            MaterialId.AlienAlloy => new Color32(110, 255, 205, 255),
            MaterialId.CoreMaterial => new Color32(255, 115, 30, 255),
            _ => new Color32(230, 210, 120, 255)
        };

        private void Face(int x, int y, int z, Vector3 normal, Color32 tint)
        {
            Vector3 centre = (new Vector3(x, y, z) + Vector3.one * .5f + normal * .5f) * Block;
            Vector3 u = Mathf.Abs(normal.y) > .5f ? Vector3.right : Vector3.up;
            Vector3 v = Vector3.Cross(normal, u);
            float s = Block * .5f;
            int i = vertices.Count;
            vertices.Add(centre - u * s - v * s);
            vertices.Add(centre + u * s - v * s);
            vertices.Add(centre + u * s + v * s);
            vertices.Add(centre - u * s + v * s);
            for (int k = 0; k < 4; k++) colors.Add(tint);
            indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
            indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }
    }
}
