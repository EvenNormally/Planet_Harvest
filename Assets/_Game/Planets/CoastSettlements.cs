using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// The three cities of the vanished coast civilisation on a baked world (ENTSCHEIDUNGEN.md #98): every structure of
    /// the bake is placed at its pose (local up = planet radial), keeps its authored collision proxies and belongs to a
    /// city group that is switched off far from every player and the camera. The observatory gets a relief generated
    /// from the shipped height map (the old coast round the spore lake, aligned with the slit), the workshop a lamp.
    /// </summary>
    public sealed class CoastSettlements : MonoBehaviour
    {
        /// <summary>Metres from a focus point within which a city is active (colliders, renderers).</summary>
        public const float ActiveDistance = 330, Hysteresis = 30;
        /// <summary>Real ground radius (m) shown by the relief and its disc radius in the observatory.</summary>
        public const float ReliefWorldRadius = 140, ReliefRadius = 1.5f, ReliefLift = .02f;
        /// <summary>The old coast: water line of the relief above today's spore lake.</summary>
        public const float OldShoreRise = 1.4f;

        private readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        private readonly List<(Transform group, Vector3 centre, float radius)> groupList = new List<(Transform, Vector3, float)>();
        private readonly List<(Vector3 centre, float radius)> reserved = new List<(Vector3, float)>();
        private readonly List<Vector3> focus = new List<Vector3>();
        private VoxelPlanet planet;
        private Mesh reliefMesh;
        public int Placed { get; private set; }
        public int Missing { get; private set; }
        public Transform Relief { get; private set; }
        public Transform Workshop { get; private set; }
        public IReadOnlyDictionary<string, Transform> Groups => groups;

        public void Build(VoxelPlanet moon, CoastModelSet models, Material finish)
        {
            planet = moon;
            var world = moon.Earth.Baked;
            transform.SetPositionAndRotation(moon.transform.position, moon.transform.rotation);
            var sums = new Dictionary<string, (Vector3 sum, int count)>();
            foreach (var s in world.Structures)
            {
                var prefab = models.Find(s.Model);
                if (!prefab) { Missing++; continue; }
                if (!groups.TryGetValue(s.Group, out var group))
                {
                    group = new GameObject(s.Group).transform;
                    group.SetParent(transform, false);
                    groups.Add(s.Group, group);
                }
                var instance = ModelLibrary.Spawn(prefab, group, finish, true);
                instance.localPosition = s.Position;
                instance.localRotation = s.Rotation;
                instance.localScale = Vector3.one * s.Scale;
                Placed++;
                sums[s.Group] = sums.TryGetValue(s.Group, out var acc) ? (acc.sum + s.Position, acc.count + 1) : (s.Position, 1);
                reserved.Add((s.Position, Mathf.Max(4, prefab.GetComponentInChildren<Renderer>() ? 6 : 4)));
            }
            foreach (var pair in groups)
            {
                var (sum, count) = sums[pair.Key];
                Vector3 centre = sum / count;
                float radius = 0;
                foreach (var s in world.Structures) if (s.Group == pair.Key) radius = Mathf.Max(radius, (s.Position - centre).magnitude);
                groupList.Add((pair.Value, centre, radius));
            }
            if (world.TryGetSite("observatory.relief", out var relief) && groups.TryGetValue("Hochstadt", out var high)) BuildRelief(moon.Earth, relief, high, finish);
            if (world.TryGetSite("workshop.boat", out var boat) && groups.TryGetValue("Schleusenstadt", out var locks))
            {
                Workshop = new GameObject("Werkstattlicht").transform;
                Workshop.SetParent(locks, false);
                Workshop.localPosition = boat.Position + boat.Rotation * new Vector3(0, 1.6f, 0);
                var lamp = Workshop.gameObject.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = 7;
                lamp.intensity = 2.2f;
                lamp.color = new Color(1f, .78f, .5f);
                lamp.shadows = LightShadows.None;
            }
        }

        /// <summary>Planet-local point near a structure (no trees or scattered props there).</summary>
        public bool IsReserved(Vector3 local)
        {
            foreach (var (centre, radius) in reserved)
                if ((centre - local).sqrMagnitude < radius * radius) return true;
            return false;
        }

        /// <summary>
        /// Relief disc: the ground within <see cref="ReliefWorldRadius"/> of the observatory, scaled into the floor
        /// socket in the same orientation, so seen from the footplate it points where the real tongue of land lies.
        /// Water below the old shore line (today's lake level + <see cref="OldShoreRise"/>) is shown as smooth bronze-green.
        /// </summary>
        private void BuildRelief(EarthPlanetField field, BakedWorld.Site site, Transform parent, Material finish)
        {
            Vector3 up = site.Position.normalized;
            Quaternion frame = site.Rotation;
            Vector3 right = frame * Vector3.right, forward = frame * Vector3.forward;
            int lake = -1;
            for (int i = 0; i < field.Lakes.Count; i++) if (field.Lakes[i].Name == CoastWorldGenerator.SporeLakeName) lake = i;
            float oldShore = (lake >= 0 ? field.LevelOf(lake) : field.WaterLevel) + OldShoreRise;
            float floorRadius = site.Position.magnitude;
            const int rings = 40, segments = 96;
            float scale = ReliefRadius / ReliefWorldRadius, vertical = scale * 3;
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();
            Color land = new Color(.66f, .6f, .72f), high = new Color(.78f, .72f, .8f), water = new Color(.42f, .62f, .55f), shore = new Color(.78f, .56f, .3f);
            vertices.Add(Point(0, 0, out var c0));
            colors.Add(c0);
            for (int r = 1; r <= rings; r++)
            for (int k = 0; k < segments; k++)
            {
                float angle = k * Mathf.PI * 2 / segments, dist = ReliefWorldRadius * r / rings;
                vertices.Add(Point(Mathf.Sin(angle) * dist, Mathf.Cos(angle) * dist, out var color));
                colors.Add(color);
            }
            for (int r = 0; r < rings; r++)
            for (int k = 0; k < segments; k++)
            {
                int a = r == 0 ? 0 : 1 + (r - 1) * segments + k, an = r == 0 ? 0 : 1 + (r - 1) * segments + (k + 1) % segments;
                int b = 1 + r * segments + k, bn = 1 + r * segments + (k + 1) % segments;
                if (r == 0) { indices.Add(0); indices.Add(b); indices.Add(bn); continue; }
                indices.Add(a); indices.Add(b); indices.Add(bn);
                indices.Add(a); indices.Add(bn); indices.Add(an);
            }
            reliefMesh = new Mesh { name = "Küstenrelief" };
            reliefMesh.SetVertices(vertices);
            reliefMesh.SetColors(colors);
            reliefMesh.SetTriangles(indices, 0);
            // Front faces up (towards the viewer standing on the floor).
            Vector3 v0 = vertices[indices[0]], v1 = vertices[indices[1]], v2 = vertices[indices[2]];
            if (Vector3.Cross(v1 - v0, v2 - v0).y < 0)
            {
                for (int k = 0; k < indices.Count; k += 3) (indices[k + 1], indices[k + 2]) = (indices[k + 2], indices[k + 1]);
                reliefMesh.SetTriangles(indices, 0);
            }
            reliefMesh.RecalculateNormals();
            reliefMesh.RecalculateBounds();
            var go = new GameObject("Küstenrelief", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = site.Position;
            go.transform.localRotation = site.Rotation;
            go.GetComponent<MeshFilter>().sharedMesh = reliefMesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = finish;
            Relief = go.transform;

            Vector3 Point(float x, float z, out Color color)
            {
                Vector3 d = (up * floorRadius + right * x + forward * z).normalized;
                float ground = field.SurfaceRadius(d);
                bool wet = ground < oldShore && (lake < 0 || field.WaterBodyAt(d) == lake);
                float h = wet ? oldShore - .6f : ground;
                float y = (h - oldShore) * vertical;
                y = Mathf.Clamp(y, -.1f, .09f) - .03f + ReliefLift;
                color = wet ? water : Mathf.Abs(ground - oldShore) < .8f ? shore : Color.Lerp(land, high, Mathf.InverseLerp(oldShore, oldShore + 20, ground));
                return new Vector3(x * scale, y, z * scale);
            }
        }

        private float nextCheck;

        private void Update()
        {
            if (Time.unscaledTime < nextCheck || !planet) return;
            nextCheck = Time.unscaledTime + .5f;
            Refresh();
        }

        /// <summary>Switches the city groups by distance to the camera and the players now.</summary>
        public void Refresh()
        {
            focus.Clear();
            var view = Camera.main;
            if (view) focus.Add(transform.InverseTransformPoint(view.transform.position));
            foreach (var player in Player.RadialPlayer.Active) if (player) focus.Add(transform.InverseTransformPoint(player.transform.position));
            foreach (var (group, centre, radius) in groupList)
            {
                float best = float.MaxValue;
                foreach (var f in focus) best = Mathf.Min(best, (f - centre).magnitude - radius);
                bool active = group.gameObject.activeSelf ? best < ActiveDistance + Hysteresis : best < ActiveDistance;
                if (focus.Count == 0) active = true;
                if (group.gameObject.activeSelf != active) group.gameObject.SetActive(active);
            }
        }

        private void OnDestroy()
        {
            if (reliefMesh) Destroy(reliefMesh);
        }
    }
}
