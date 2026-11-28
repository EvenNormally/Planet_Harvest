using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Scatters the Blender decoration set (grass tufts, mushrooms, rocks, crystals) over the surface. Purely visual:
    /// no colliders, no resources. Every prop stands on one terrain cell and disappears when that cell is mined,
    /// and returns when a load restores it. Placement is deterministic, so host and guest see the same planet.
    /// </summary>
    public sealed class PlanetDecoration : MonoBehaviour
    {
        /// <summary>How many props of each kind are attempted; rejected spots (base, lake, steep) are skipped.</summary>
        private static readonly (PropModel model, int attempts, float minScale, float maxScale)[] Plan =
        {
            // Final Blender props are authored at reference size (tall mushroom ~3 m, tuft 0.4 m).
            (PropModel.GrassTuft, 520, 2.4f, 4f),
            (PropModel.Bush, 90, .9f, 1.6f),
            (PropModel.MushroomOrange, 40, .9f, 1.7f),
            (PropModel.MushroomRed, 22, .6f, 1.1f),
            (PropModel.MushroomCluster, 24, .8f, 1.3f),
            (PropModel.Rock, 46, .7f, 1.5f),
            (PropModel.RockCluster, 24, .7f, 1.3f),
            (PropModel.Boulder, 8, .6f, 1f),
            (PropModel.CrystalMagenta, 10, .6f, 1.1f),
            (PropModel.CrystalCyan, 10, .6f, 1.1f),
        };

        private readonly Dictionary<Vector3Int, List<GameObject>> byCell = new Dictionary<Vector3Int, List<GameObject>>();
        private VoxelPlanet planet;
        private Material finish;
        public int Count { get; private set; }

        public void Scatter(VoxelPlanet moon, ModelLibrary models, System.Func<Vector3, bool> reserved)
        {
            planet = moon;
            if (!models) return;
            finish = FieldProps.Finish();
            finish.name = "Dekoration";
            finish.enableInstancing = true;
            transform.SetPositionAndRotation(moon.transform.position, moon.transform.rotation);
            var field = moon.Earth;
            Physics.SyncTransforms();
            int seedOffset = 0;
            foreach (var (model, attempts, minScale, maxScale) in Plan)
            {
                var mesh = models.PropMesh(model);
                seedOffset += 7919;
                if (!mesh) continue;
                for (int i = 0; i < attempts; i++)
                {
                    float y = 1 - 2 * (i + Hash(i, seedOffset, 1)) / attempts;
                    float ring = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
                    float angle = i * 2.399963f + Hash(i, seedOffset, 2) * 6.2832f;
                    var normal = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle)).normalized;
                    Vector3 surface = normal * field.SurfaceRadius(normal);
                    if (reserved(surface)) continue;
                    var ray = new Ray(transform.TransformPoint(normal * (field.Extent + 3)), transform.TransformDirection(-normal));
                    if (!Physics.Raycast(ray, out var hit, field.Extent, ~0, QueryTriggerInteraction.Ignore)
                        || hit.collider.GetComponentInParent<VoxelPlanet>() != moon
                        || Vector3.Dot(hit.normal, -ray.direction) < .78f) continue;
                    Vector3Int cell = moon.CellAt(hit);
                    var prop = new GameObject(model.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
                    prop.transform.SetParent(transform, false);
                    prop.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = prop.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = finish;
                    // Small props do not need to cast shadows; mushrooms and rocks do.
                    renderer.shadowCastingMode = model == PropModel.GrassTuft || model == PropModel.Bush
                        ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                    Vector3 up = hit.normal;
                    prop.transform.SetPositionAndRotation(hit.point - up * .06f,
                        Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, Hash(i, seedOffset, 3) * 360, 0));
                    prop.transform.localScale = Vector3.one * Mathf.Lerp(minScale, maxScale, Hash(i, seedOffset, 4));
                    if (!byCell.TryGetValue(cell, out var list)) byCell.Add(cell, list = new List<GameObject>(2));
                    list.Add(prop);
                    Count++;
                }
            }
            moon.CellMined += Hide;
            moon.CellRestored += Show;
        }

        /// <summary>True if any prop stands on the cell (used by tests).</summary>
        public bool StandsOn(Vector3Int cell) => byCell.ContainsKey(cell);

        public int VisibleOn(Vector3Int cell)
        {
            if (!byCell.TryGetValue(cell, out var list)) return 0;
            int visible = 0;
            foreach (var prop in list) if (prop.activeSelf) visible++;
            return visible;
        }

        public IEnumerable<Vector3Int> Cells => byCell.Keys;

        private void Hide(Vector3Int cell)
        {
            if (byCell.TryGetValue(cell, out var list)) foreach (var prop in list) prop.SetActive(false);
        }

        private void Show(Vector3Int cell)
        {
            if (byCell.TryGetValue(cell, out var list)) foreach (var prop in list) prop.SetActive(true);
        }

        private void OnDestroy()
        {
            if (planet) { planet.CellMined -= Hide; planet.CellRestored -= Show; }
            if (finish) Destroy(finish);
        }

        private static float Hash(int i, int salt, int channel)
        {
            unchecked
            {
                uint h = (uint)i * 0x9E3779B1u ^ (uint)salt * 0x85EBCA77u ^ (uint)channel * 0xC2B2AE3Du;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
