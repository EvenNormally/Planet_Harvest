using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// The ruins of the vanished coast civilisation on a baked world (ENTSCHEIDUNGEN.md #98): three cities and the lone
    /// ruins of the wilds. Every structure of the bake stands at its pose (local up = planet radial) on the layer
    /// <see cref="PhysicsLayers.Structure"/> and keeps its authored collision proxies. A city, or a lone ruin, is built a few
    /// pieces per frame when somebody comes near and switched off again far from every player and the camera. The
    /// observatory gets a relief generated from the shipped height map (the old coast round the spore lake, aligned with
    /// the slit), the workshop a lamp. The id of a site is the index of its structure in <see cref="BakedWorld.Structures"/>.
    /// </summary>
    public sealed class CoastSettlements : MonoBehaviour
    {
        /// <summary>Metres from a focus point within which a city is active (colliders, renderers).</summary>
        public const float ActiveDistance = 330, Hysteresis = 30;
        /// <summary>Structures instantiated per frame while a city is being built up.</summary>
        public const int SpawnsPerFrame = 2;
        /// <summary>Metres kept free of plants and props round every footprint.</summary>
        public const float ReservedMargin = 1.5f;
        /// <summary>Real ground radius (m) shown by the relief and its disc radius in the observatory.</summary>
        public const float ReliefWorldRadius = 140, ReliefRadius = 1.5f, ReliefLift = .02f;
        /// <summary>The old coast: water line of the relief above today's spore lake.</summary>
        public const float OldShoreRise = 1.4f;

        /// <summary>Ground plan of one structure in planet-local metres (pure, usable from worker threads).</summary>
        public readonly struct Footprint
        {
            /// <summary>Index in <see cref="BakedWorld.Structures"/>.</summary>
            public readonly int Structure;
            public readonly Vector3 Centre;
            public readonly StructureSpec Spec;
            private readonly Quaternion rotation;
            private readonly float reach;

            internal Footprint(int structure, in BakedWorld.Structure placed, in StructureSpec spec)
            {
                Structure = structure;
                Centre = placed.Position;
                Spec = spec;
                rotation = placed.Rotation;
                reach = Mathf.Sqrt(spec.HalfX * spec.HalfX + spec.HalfZ * spec.HalfZ) + spec.Height;
            }

            /// <summary>True if the point lies on the footprint or closer than <paramref name="margin"/> to it (height ignored).</summary>
            public bool Contains(Vector3 local, float margin)
            {
                float far = reach + margin;
                return (local - Centre).sqrMagnitude < far * far && StructureSiting.Distance(Spec, Centre, rotation, local) < margin;
            }
        }

        private sealed class Group
        {
            public Transform Root;
            public Vector3 Centre;
            public float Radius;
            public readonly List<int> Structures = new List<int>();
            /// <summary>Number of <see cref="Structures"/> that are instantiated (in order).</summary>
            public int Built;
        }

        private readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        private readonly List<Group> groupList = new List<Group>();
        private readonly List<Vector3> focus = new List<Vector3>();
        private Transform[] instances = Array.Empty<Transform>();
        private Footprint[] footprints = Array.Empty<Footprint>();
        private VoxelPlanet planet;
        private BakedWorld world;
        private CoastModelSet models;
        private Material finish;
        private Mesh reliefMesh;
        /// <summary>Structures standing in the scene now, and structures without a model.</summary>
        public int Placed { get; private set; }
        public int Missing { get; private set; }
        public Transform Relief { get; private set; }
        public Transform Workshop { get; private set; }
        /// <summary>Roots of the cities by name (the lone ruins have a root each and are not listed).</summary>
        public IReadOnlyDictionary<string, Transform> Groups => groups;

        /// <summary>
        /// Raised once per structure, right after it was instantiated (index in <see cref="BakedWorld.Structures"/>). Later the
        /// instance is only switched on and off with its city. Subscribers that come late ask <see cref="InstanceOf"/>.
        /// </summary>
        public event Action<int, GameObject> StructureSpawned;

        /// <summary>The instance of a structure, or null while nobody has come near it yet (or without a model).</summary>
        public Transform InstanceOf(int structureIndex) =>
            structureIndex >= 0 && structureIndex < instances.Length && instances[structureIndex] ? instances[structureIndex] : null;

        public void Build(VoxelPlanet moon, CoastModelSet models, Material finish)
        {
            planet = moon;
            this.models = models;
            this.finish = finish;
            world = moon.Earth.Baked;
            transform.SetPositionAndRotation(moon.transform.position, moon.transform.rotation);
            instances = new Transform[world.Structures.Count];
            footprints = Footprints(world);
            var byName = new Dictionary<string, Group>();
            for (int i = 0; i < world.Structures.Count; i++)
            {
                var s = world.Structures[i];
                if (!models.Find(s.Model)) Missing++;
                bool alone = s.Group == CoastWorldGenerator.Wilds;
                if (alone || !byName.TryGetValue(s.Group, out var group))
                {
                    group = new Group { Root = new GameObject(alone ? s.Group + " " + i : s.Group).transform };
                    group.Root.SetParent(transform, false);
                    group.Root.gameObject.SetActive(false);
                    groupList.Add(group);
                    if (!alone)
                    {
                        byName.Add(s.Group, group);
                        groups.Add(s.Group, group.Root);
                    }
                }
                group.Structures.Add(i);
                group.Centre += s.Position;
            }
            foreach (var group in groupList)
            {
                group.Centre /= group.Structures.Count;
                foreach (int i in group.Structures) group.Radius = Mathf.Max(group.Radius, (world.Structures[i].Position - group.Centre).magnitude);
            }
            if (world.TryGetSite("observatory.relief", out var relief) && groups.TryGetValue(CoastWorldGenerator.HighTown, out var high)) BuildRelief(moon.Earth, relief, high, finish);
            if (world.TryGetSite("workshop.boat", out var boat) && groups.TryGetValue(CoastWorldGenerator.LockCity, out var locks))
            {
                Workshop = new GameObject("Werkstattlicht").transform;
                Workshop.SetParent(locks, false);
                Workshop.localPosition = boat.Position + boat.Rotation * new Vector3(0, .8f, 0);
                var lamp = Workshop.gameObject.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = 7;
                lamp.intensity = 2.2f;
                lamp.color = new Color(1f, .78f, .5f);
                lamp.shadows = LightShadows.None;
            }
        }

        private void Spawn(int index, Transform parent)
        {
            var s = world.Structures[index];
            var prefab = models.Find(s.Model);
            if (!prefab) return;
            var instance = ModelLibrary.Spawn(prefab, parent, finish, true);
            instance.localPosition = s.Position;
            instance.localRotation = s.Rotation;
            instance.localScale = Vector3.one * s.Scale;
            foreach (var part in instance.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = PhysicsLayers.Structure;
            instances[index] = instance;
            Placed++;
            StructureSpawned?.Invoke(index, instance.gameObject);
        }

        /// <summary>
        /// Ground plans of all structures of a world, in the order of <see cref="BakedWorld.Structures"/> (structures without
        /// measures are left out). Needs no scene, so plants and props can be kept away before the cities are built.
        /// </summary>
        public static Footprint[] Footprints(BakedWorld world)
        {
            var list = new List<Footprint>();
            for (int i = 0; world != null && i < world.Structures.Count; i++)
                if (StructureSpecs.TryGet(world.Structures[i].Model, out var spec)) list.Add(new Footprint(i, world.Structures[i], spec));
            return list.ToArray();
        }

        /// <summary>Planet-local point on or next to a structure (no trees or scattered props there).</summary>
        public static bool IsReserved(Footprint[] footprints, Vector3 local, float margin = ReservedMargin)
        {
            for (int i = 0; i < footprints.Length; i++) if (footprints[i].Contains(local, margin)) return true;
            return false;
        }

        /// <summary>Planet-local point on or next to a structure of this world.</summary>
        public bool IsReserved(Vector3 local) => IsReserved(footprints, local);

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
            if (!planet) return;
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + .5f;
                Switch();
            }
            SpawnSome(SpawnsPerFrame);
        }

        /// <summary>Switches the cities by distance to the camera and the players and builds the near ones completely now.</summary>
        public void Refresh()
        {
            Switch();
            SpawnSome(int.MaxValue);
        }

        private void SpawnSome(int budget)
        {
            foreach (var group in groupList)
            {
                if (group.Built >= group.Structures.Count || !group.Root.gameObject.activeSelf) continue;
                for (; group.Built < group.Structures.Count && budget > 0; budget--) Spawn(group.Structures[group.Built++], group.Root);
                if (budget <= 0) return;
            }
        }

        private void Switch()
        {
            focus.Clear();
            var view = Camera.main;
            if (view) focus.Add(transform.InverseTransformPoint(view.transform.position));
            foreach (var player in Player.RadialPlayer.Active) if (player) focus.Add(transform.InverseTransformPoint(player.transform.position));
            foreach (var group in groupList)
            {
                float best = float.MaxValue;
                foreach (var f in focus) best = Mathf.Min(best, (f - group.Centre).magnitude - group.Radius);
                bool active = best < (group.Root.gameObject.activeSelf ? ActiveDistance + Hysteresis : ActiveDistance);
                if (group.Root.gameObject.activeSelf != active) group.Root.gameObject.SetActive(active);
            }
        }

        private void OnDestroy()
        {
            if (reliefMesh) Destroy(reliefMesh);
        }
    }
}
