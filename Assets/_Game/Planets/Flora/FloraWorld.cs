using System.Collections.Generic;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// The living vegetation of the planet: <see cref="FloraField"/> says what grows, <see cref="FloraState"/> what was
    /// felled, the voxel data which ground is still there. Finds plants for tools (computed, no physics), keeps a pool of
    /// capsule colliders round the local players and shows plants falling. Drawing is <see cref="FloraRenderer"/>. There is
    /// no GameObject per plant.
    /// </summary>
    public sealed class FloraWorld : MonoBehaviour
    {
        /// <summary>
        /// Metres round a body within which trunks and thickets are solid, and big undergrowth (only for walkers, who are
        /// slow; there is a lot of it).
        /// </summary>
        public const float SolidRadius = 12, UnderSolidRadius = 8;
        private const int FirstColliders = 192, MostColliders = 640;
        /// <summary>Half the straight part and girth of a body when a new capsule asks whether somebody stands in it (m).</summary>
        private const float BodyHalf = .8f, WalkerGirth = .35f, MachineGirth = 1.2f;
        private const float CollisionInterval = .1f, KeepSeconds = FloraRange.KeepSeconds;
        /// <summary>Way of a body (m) after which its trunks are looked up again, and seconds after which it is done anyway
        /// (well below <see cref="KeepSeconds"/>, so the sectors round a resting body stay in memory).</summary>
        private const float CollisionStep = .5f, RestInterval = 2;
        /// <summary>
        /// Plants farther from the camera than this fall unseen (metres): felled by hand, and swallowed or left without
        /// ground by a machine, whose rider looks on from much farther away (the Leviathan's eye is about 110 m from its maw).
        /// </summary>
        private const float ShowFalls = 90, ShowMachineFalls = 190;
        /// <summary>
        /// Plants that burst into leaves in one frame because their ground was dug away, and beside the falling ones of one
        /// <see cref="Swallow"/>; the others go unseen in the cloud.
        /// </summary>
        private const int GroundBursts = 6, SwallowBursts = 10;

        private VoxelPlanet planet;
        private Camera view;
        private readonly Dictionary<int, FloraSector> loaded = new Dictionary<int, FloraSector>();
        private readonly Stack<FloraSector> spare = new Stack<FloraSector>();
        private const int MostSpare = 300;
        private readonly List<int> around = new List<int>(16), old = new List<int>(16);
        private float nextCollision, nextTidy, nextRest;
        /// <summary>A plant or the ground below one changed since the capsules were last placed.</summary>
        private bool disturbed = true;
        /// <summary>The bodies, their places and whether undergrowth was solid for them when the capsules were last placed.</summary>
        private readonly List<(Transform body, Vector3 at, bool under)> placed = new List<(Transform, Vector3, bool)>(16);
        /// <summary>Plants that lost their ground since the last frame (<see cref="FloraSector.Refresh"/>); fixed size.</summary>
        private readonly List<PlantInfo> lost = new List<PlantInfo>(64);
        private FloraFalls falls;

        public FloraState State { get; } = new FloraState();
        /// <summary>The untouched vegetation (null before <see cref="Initialize"/>).</summary>
        public FloraMap Map { get; private set; }
        public FloraCatalog Catalog { get; private set; }
        public FloraRenderer Renderer { get; private set; }
        /// <summary>Sectors in memory and solid capsules in use (diagnostics).</summary>
        public int LoadedSectors => loaded.Count;
        public int SolidCapsules => solid.Count;
        /// <summary>Capsules held back at the last placing because somebody stands in them.</summary>
        public int WaitingCapsules { get; private set; }
        internal Dictionary<int, FloraSector>.ValueCollection Sectors => loaded.Values;
        /// <summary>Sectors generated since the start, and those of them that had been in memory before (diagnostics).</summary>
        public int GeneratedSectors { get; private set; }
        public int RegeneratedSectors { get; private set; }
        private bool[] generatedOnce;

        /// <param name="reserved">Planet-local ground point → stays free of plants. Must be the same for host and guests.</param>
        public void Initialize(VoxelPlanet owner, Camera camera, FloraCatalog catalog, System.Func<Vector3, bool> reserved)
        {
            planet = owner;
            view = camera;
            Catalog = catalog;
            transform.SetPositionAndRotation(owner.transform.position, owner.transform.rotation);
            FloraTraits[] traits;
            if (catalog && catalog.IsReady) traits = catalog.CreateTraits();
            else
            {
                Debug.LogWarning("Flora: Katalog fehlt oder ist leer (Planet Harvest → Modelle → Flora importieren). Es wachsen keine Pflanzen.");
                traits = FloraTraits.Defaults();
                for (int i = 0; i < traits.Length; i++) traits[i].Available = false;
            }
            Map = new FloraMap(owner.Earth, OreDistribution.ScatterKey(owner.WorldKey), traits, reserved);
            generatedOnce = new bool[Map.SectorCount];
            State.Removed += OnRemoved;
            State.Restored += OnRestored;
            owner.CellMined += OnCellChanged;
            owner.CellRestored += OnCellChanged;
            var pool = new GameObject("Stämme").transform;
            pool.SetParent(transform, false);
            capsules = pool;
            for (int i = 0; i < FirstColliders; i++) AddCollider();
            falls = gameObject.AddComponent<FloraFalls>();
            falls.Prepare(owner, catalog);
            Renderer = gameObject.AddComponent<FloraRenderer>();
            Renderer.Initialize(this, owner, camera);
        }

        private void OnDestroy()
        {
            State.Removed -= OnRemoved;
            State.Restored -= OnRestored;
            if (!planet) return;
            planet.CellMined -= OnCellChanged;
            planet.CellRestored -= OnCellChanged;
        }

        // ------------------------------------------------------------------ sectors

        internal bool TryLoaded(int id, out FloraSector sector) => loaded.TryGetValue(id, out sector);

        /// <summary>The sector, generated now if it is not in memory (about a millisecond).</summary>
        internal FloraSector Load(int id)
        {
            if (!loaded.TryGetValue(id, out var sector))
            {
                sector = spare.Count > 0 ? spare.Pop() : new FloraSector(lost);
                sector.Load(Map, id, planet, State);
                loaded.Add(id, sector);
                GeneratedSectors++;
                if (generatedOnce[id]) RegeneratedSectors++;
                generatedOnce[id] = true;
            }
            else if (sector.Recheck) sector.Refresh(planet, State);
            sector.LastUsed = Time.unscaledTime;
            return sector;
        }

        /// <summary>
        /// Drops what the setting does not keep: sectors that were neither in the drawing range nor asked for by a query for
        /// <see cref="KeepSeconds"/> and are outside the kept range for longer than <see cref="FloraRange.KeptFor"/>. Sectors
        /// that stay but are not drawn give their instance matrices back.
        /// </summary>
        private void Tidy()
        {
            nextTidy = Time.unscaledTime + 1;
            old.Clear();
            float now = Time.unscaledTime, keptFor = FloraRange.KeptFor(FloraQuality.Preload);
            foreach (var pair in loaded)
            {
                var sector = pair.Value;
                if (now - sector.LastUsed <= KeepSeconds) continue;
                if (now - Mathf.Max(sector.LastUsed, sector.LastKept) > keptFor) old.Add(pair.Key);
                else if (sector.HasPoses) sector.Release();
            }
            foreach (int id in old)
            {
                var sector = loaded[id];
                sector.Release();
                // More than a ride ever needs again is left to the collector (preloading switched off).
                if (spare.Count < MostSpare) spare.Push(sector);
                loaded.Remove(id);
            }
        }

        private void OnRemoved(PlantId id)
        {
            Disturb();
            if (!loaded.TryGetValue(id.Sector, out var sector)) return;
            int at = sector.IndexOf(id.Index);
            if (at < 0) return;
            sector.Standing[at] = false;
            sector.Stale = true;
        }

        private void Disturb()
        {
            nextCollision = 0;
            disturbed = true;
        }

        private void OnRestored()
        {
            Disturb();
            // A loaded save replaces the ground as well: what is missing now did not fall before anybody's eyes.
            foreach (var sector in loaded.Values) sector.Recheck = sector.Quiet = true;
        }

        /// <summary>
        /// Mined or restored ground: the sectors a plant on this cell can belong to are compared again before they are used
        /// next. Called for every cell of a blast, so it only marks.
        /// </summary>
        private void OnCellChanged(Vector3Int cell)
        {
            Vector3 p = ((Vector3)cell + Vector3.one * .5f) * planet.CellSize;
            BakedWorld.Project(p.normalized, Map.Edge, out int face, out float x, out float y);
            int column = Mathf.Min((int)x, Map.Edge - 1), row = Mathf.Min((int)y, Map.Edge - 1);
            Mark((face * Map.Edge + row) * Map.Edge + column, p);
            // Close to the rim of a sector the plant may count for the neighbour.
            const float rim = .06f;
            float fx = x - column, fy = y - row;
            int dx = fx < rim ? -1 : fx > 1 - rim ? 1 : 0, dy = fy < rim ? -1 : fy > 1 - rim ? 1 : 0;
            if (dx != 0) Mark(Map.SectorOf(FloraField.Direction(face, (x + dx * rim * 2) / Map.Edge, y / Map.Edge)), p);
            if (dy != 0) Mark(Map.SectorOf(FloraField.Direction(face, x / Map.Edge, (y + dy * rim * 2) / Map.Edge)), p);
        }

        private void Mark(int id, Vector3 p)
        {
            if (!loaded.TryGetValue(id, out var sector) || sector.Recheck) return;
            float height = p.magnitude;
            if (height < sector.Lowest - 3 || height > sector.Highest) return;
            sector.Recheck = true;
            // A sector that is only kept in memory is far away: what loses its ground there goes unseen, as if the sector were
            // generated anew when somebody comes.
            if (Time.unscaledTime - sector.LastUsed > KeepSeconds) sector.Quiet = true;
            Disturb();
        }

        // ------------------------------------------------------------------ queries

        /// <summary>
        /// The nearest standing plant along a view ray within <paramref name="reach"/> metres; <paramref name="radius"/>
        /// widens the ray. Bushes are met by their foliage, trees by their trunk. Works anywhere on the planet, also far
        /// from the camera (host checks). Terrain and buildings in between are the caller's business.
        /// </summary>
        public bool TryFindPlant(Ray worldRay, float reach, float radius, out PlantInfo plant)
        {
            plant = default;
            if (Map == null || reach <= 0) return false;
            Vector3 origin = transform.InverseTransformPoint(worldRay.origin);
            Vector3 direction = transform.InverseTransformDirection(worldRay.direction).normalized;
            if (!NearGround(origin, reach + 20)) return false;
            around.Clear();
            Map.SectorsAround(origin + direction * (reach * .5f), reach * .5f + 3, around);
            float best = float.MaxValue;
            for (int s = 0; s < around.Count; s++)
            {
                var sector = Load(around[s]);
                for (int i = 0; i < sector.Plants.Count; i++)
                {
                    if (!sector.Standing[i]) continue;
                    var candidate = sector.Plants[i];
                    float far = reach + candidate.Height + 3;
                    if ((candidate.Position - origin).sqrMagnitude > far * far) continue;
                    ref readonly var traits = ref Map.Row(candidate.Species);
                    int count = FloraShape.CapsuleCount(traits, candidate);
                    for (int c = 0; c < count; c++)
                    {
                        FloraShape.Capsule(traits, candidate, c, out var a, out var b, out float body);
                        if (!traits.IsTree) body = Mathf.Max(body, traits.CrownRadius * candidate.Scale * .5f);
                        if (!FloraShape.RayHits(origin, direction, reach, a, b, body + radius, out float along) || along >= best) continue;
                        best = along;
                        plant = candidate;
                    }
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>A standing plant by id; false if nothing grows in that slot, it was felled or its ground is gone.</summary>
        public bool TryGet(PlantId id, out PlantInfo plant)
        {
            if (!TryGetGrown(id, out plant, out bool standing)) return false;
            return standing;
        }

        /// <summary>A plant of the untouched world by id, felled or not.</summary>
        private bool TryGetGrown(PlantId id, out PlantInfo plant, out bool standing)
        {
            plant = default;
            standing = false;
            if (Map == null || id.Sector < 0 || id.Sector >= Map.SectorCount) return false;
            var sector = Load(id.Sector);
            int at = sector.IndexOf(id.Index);
            if (at < 0) return false;
            plant = sector.Plants[at];
            standing = sector.Standing[at];
            return true;
        }

        /// <summary>
        /// Adds the ids of all standing plants whose foot (plus trunk) lies within <paramref name="radius"/> metres of a
        /// world point. Returns the number added.
        /// </summary>
        public int Collect(Vector3 worldCentre, float radius, bool onlyUndergrowth, List<PlantId> into)
        {
            if (Map == null || radius <= 0) return 0;
            Vector3 centre = transform.InverseTransformPoint(worldCentre);
            if (!NearGround(centre, radius + 10)) return 0;
            around.Clear();
            Map.SectorsAround(centre, radius + 1, around);
            Vector3 up = centre.normalized;
            int before = into.Count;
            for (int s = 0; s < around.Count; s++)
            {
                var sector = Load(around[s]);
                for (int i = 0; i < sector.Plants.Count; i++)
                {
                    if (!sector.Standing[i]) continue;
                    var plant = sector.Plants[i];
                    if (onlyUndergrowth && FloraSector.IsTree(plant.Species)) continue;
                    Vector3 offset = plant.Position - centre;
                    float height = Vector3.Dot(offset, up), reach = radius + plant.Radius;
                    // A cylinder along the radial: sloping ground under a hall counts, another storey of a cliff does not.
                    if (Mathf.Abs(height) > radius + 6 || (offset - up * height).sqrMagnitude > reach * reach) continue;
                    into.Add(plant.Id);
                }
            }
            return into.Count - before;
        }

        private readonly List<PlantId> clearing = new List<PlantId>(64);

        /// <summary>
        /// Removes the plants round a point without yield (building sites, vehicles; undergrowth = everything but trees,
        /// giant mushrooms, vines and logs). Changes <see cref="State"/>, so only solo and host call it. Returns the number.
        /// </summary>
        public int Clear(Vector3 worldCentre, float radius, bool onlyUndergrowth)
        {
            clearing.Clear();
            Collect(worldCentre, radius, onlyUndergrowth, clearing);
            int removed = 0;
            foreach (var id in clearing)
            {
                if (!State.Remove(id)) continue;
                // A few of them burst into leaves; a whole building site must not start dozens of effects.
                if (removed < 3 && TryGetGrown(id, out var plant, out _)) falls.Vanish(plant);
                removed++;
            }
            return removed;
        }

        /// <summary>
        /// Removes only the plants of the sea floor round a point, without yield and without an effect: equipment of a save
        /// from before the sea bed carried plants stands on bare ground (<see cref="FloraField.OfTheSeabed"/>). Changes
        /// <see cref="State"/>, so only solo and host call it. Returns the number.
        /// </summary>
        public int ClearSeabed(Vector3 worldCentre, float radius)
        {
            clearing.Clear();
            Collect(worldCentre, radius, false, clearing);
            int removed = 0;
            foreach (var id in clearing)
                if (TryGet(id, out var plant) && FloraField.OfTheSeabed(plant.Species) && State.Remove(id)) removed++;
            return removed;
        }

        /// <summary>
        /// Shows a plant falling: it shakes, tips over away from the cutter and goes up in leaves (small ones only burst).
        /// Visual only; call it together with <see cref="FloraState.Remove"/>, in any order.
        /// </summary>
        public void Fell(PlantId id, Vector3 worldAwayDirection)
        {
            if (!TryGetGrown(id, out var plant, out _) || !InSight(plant, ShowFalls)) return;
            falls.Fell(plant, FloraSector.IsTree(plant.Species), worldAwayDirection);
        }

        /// <summary>
        /// Removes every plant, trees too, whose foot lies in the ball round a point (the bite of a digging machine; what
        /// grows on another storey of the ground stays) without yield. Trees near the camera fall towards
        /// <paramref name="worldTowards"/>, some of the rest burst into leaves. Changes <see cref="State"/>, so only solo and
        /// host call it. Returns the number.
        /// </summary>
        public int Swallow(Vector3 worldCentre, float radius, Vector3 worldTowards)
        {
            if (Map == null || radius <= 0) return 0;
            Vector3 centre = transform.InverseTransformPoint(worldCentre);
            if (!NearGround(centre, radius + 10)) return 0;
            around.Clear();
            Map.SectorsAround(centre, radius + 1, around);
            clearing.Clear();
            for (int s = 0; s < around.Count; s++)
            {
                var sector = Load(around[s]);
                for (int i = 0; i < sector.Plants.Count; i++)
                    if (sector.Standing[i] && (sector.Plants[i].Position - centre).sqrMagnitude <= radius * radius) clearing.Add(sector.Plants[i].Id);
            }
            int removed = 0, falling = 0, bursts = 0;
            // The trees first: they get the places for falling plants, bushes only what is left.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < clearing.Count; i++)
                {
                    var id = clearing[i];
                    bool tree = id.Index < FloraField.TreeSlots * FloraField.TreeSlots;
                    if (tree != (pass == 0) || !State.Remove(id)) continue;
                    removed++;
                    if ((falling >= FloraFalls.Places && bursts >= SwallowBursts) || !TryGetGrown(id, out var plant, out _) || !InSight(plant, ShowMachineFalls)) continue;
                    if (falling < FloraFalls.Places && (tree || falls.Free > 0))
                    {
                        falling++;
                        falls.Fell(plant, FloraSector.IsTree(plant.Species), worldTowards - transform.TransformPoint(plant.Position));
                    }
                    else if (bursts < SwallowBursts)
                    {
                        bursts++;
                        falls.Vanish(plant);
                    }
                }
            return removed;
        }

        private bool InSight(in PlantInfo plant, float limit) =>
            view && (view.transform.position - transform.TransformPoint(plant.Position)).sqrMagnitude <= limit * limit;

        /// <summary>Plants whose ground was dug away burst into leaves, a few per frame; the trees of a sector come first in the list.</summary>
        private void ShowLost()
        {
            int shown = 0;
            for (int i = 0; i < lost.Count && shown < GroundBursts; i++)
            {
                if (!InSight(lost[i], ShowMachineFalls)) continue;
                falls.Vanish(lost[i]);
                shown++;
            }
            lost.Clear();
        }

        private bool NearGround(Vector3 local, float slack)
        {
            float height = local.magnitude;
            return height > 1 && Mathf.Abs(height - planet.Earth.SurfaceRadius(local / height)) < slack;
        }

        // ------------------------------------------------------------------ collision

        private static readonly List<Transform> bodies = new List<Transform>();
        private Transform capsules;
        private readonly List<CapsuleCollider> pool = new List<CapsuleCollider>(FirstColliders);
        private readonly Stack<int> free = new Stack<int>(FirstColliders);
        private readonly Dictionary<long, int> solid = new Dictionary<long, int>(FirstColliders);
        private readonly List<long> owner = new List<long>(FirstColliders);
        private readonly List<int> stamps = new List<int>(FirstColliders);
        private int stamp;

        // Without a domain reload on entering play mode the list would outlive the session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetBodies() => bodies.Clear();

        /// <summary>Trunks round this body are solid as well (vehicles without a player on board).</summary>
        public static void AddBody(Transform body) { if (body && !bodies.Contains(body)) bodies.Add(body); }
        public static void RemoveBody(Transform body) => bodies.Remove(body);

        private void AddCollider()
        {
            var item = new GameObject("Stamm");
            // Ignore Raycast: carries and stops bodies, but aiming, drilling, build previews, placement overlap and the
            // cover test of the grass look through it (PhysicsLayers).
            item.layer = PhysicsLayers.IgnoreRaycast;
            item.transform.SetParent(capsules, false);
            var capsule = item.AddComponent<CapsuleCollider>();
            capsule.enabled = false;
            free.Push(pool.Count);
            pool.Add(capsule);
            owner.Add(0);
            stamps.Add(0);
        }

        private void Update()
        {
            if (Map == null) return;
            if (lost.Count > 0) ShowLost();
            if (Time.unscaledTime >= nextTidy) Tidy();
            if (Time.time < nextCollision) return;
            if (!disturbed && Time.time < nextRest && BodiesRest())
            {
                nextCollision = Time.time + CollisionInterval;
                return;
            }
            RefreshColliders();
        }

        /// <summary>
        /// Undergrowth stands in the way of walkers only: a ridden vehicle flattens it (<c>VehicleBay.CrushPlants</c>), a
        /// moment after it got there.
        /// </summary>
        private static bool Walks(RadialPlayer player) => !player.Seated && Mathf.Approximately(player.SpeedFactor, 1);

        /// <summary>The same bodies as at the last placing, none of them more than <see cref="CollisionStep"/> away.</summary>
        private bool BodiesRest()
        {
            int n = 0;
            foreach (var player in RadialPlayer.Active) if (player && !Rests(player.transform, Walks(player), n++)) return false;
            foreach (var body in bodies) if (body && !Rests(body, false, n++)) return false;
            return n == placed.Count;
        }

        private bool Rests(Transform body, bool under, int index) => index < placed.Count && ReferenceEquals(placed[index].body, body) &&
            placed[index].under == under && (placed[index].at - body.position).sqrMagnitude < CollisionStep * CollisionStep;

        /// <summary>Moves the capsule pool to the plants round the local bodies now (after a teleport; tests).</summary>
        public void RefreshColliders()
        {
            nextCollision = Time.time + CollisionInterval;
            nextRest = Time.time + RestInterval;
            disturbed = false;
            placed.Clear();
            WaitingCapsules = 0;
            stamp++;
            int walkers = 0;
            foreach (var player in RadialPlayer.Active)
            {
                if (!player) continue;
                Solidify(player.transform, Walks(player));
                walkers++;
            }
            foreach (var body in bodies) if (body) Solidify(body, false);
            for (int i = 0; i < pool.Count; i++)
            {
                if (stamps[i] == stamp || !pool[i].enabled) continue;
                pool[i].enabled = false;
                solid.Remove(owner[i]);
                free.Push(i);
            }
            // New ones last, so that the capsules just freed are available.
            for (int i = 0; i < missing.Count; i++) Place(missing[i].plant, missing[i].capsule, walkers);
            missing.Clear();
        }

        private readonly List<(PlantInfo plant, int capsule)> missing = new List<(PlantInfo, int)>(256);

        private static long Key(PlantId id, int capsule) => ((long)id.Sector << 24) | ((long)id.Index << 8) | (uint)capsule;

        private void Solidify(Transform body, bool under)
        {
            Vector3 world = body.position;
            placed.Add((body, world, under));
            Vector3 local = transform.InverseTransformPoint(world);
            if (!NearGround(local, 30)) return;
            around.Clear();
            Map.SectorsAround(local, SolidRadius, around);
            for (int s = 0; s < around.Count; s++)
            {
                var sector = Load(around[s]);
                for (int i = 0; i < sector.Plants.Count; i++)
                {
                    if (!sector.Standing[i]) continue;
                    var plant = sector.Plants[i];
                    if (!plant.Solid || !(plant.Blocks || under)) continue;
                    float reach = plant.Blocks ? SolidRadius : UnderSolidRadius;
                    if ((plant.Position - local).sqrMagnitude > reach * reach) continue;
                    int count = FloraShape.SolidCount(Map.Row(plant.Species), plant);
                    for (int c = 0; c < count; c++)
                    {
                        if (solid.TryGetValue(Key(plant.Id, c), out int at)) stamps[at] = stamp;
                        else missing.Add((plant, c));
                    }
                }
            }
        }

        /// <summary>
        /// A new capsule never closes round somebody (load, respawn, joining, teleport into a thicket): it is asked for again
        /// at every later placing, after <see cref="RestInterval"/> at the latest, until the body has left.
        /// </summary>
        private bool Occupied(Vector3 a, Vector3 b, float radius, int walkers)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                Vector3 middle = transform.InverseTransformPoint(placed[i].at), half = middle.normalized * BodyHalf;
                if (FloraShape.Touches(a, b, radius, middle - half, middle + half, i < walkers ? WalkerGirth : MachineGirth)) return true;
            }
            return false;
        }

        /// <param name="walkers">So many of the bodies in <see cref="placed"/> are players; they come first.</param>
        private void Place(in PlantInfo plant, int index, int walkers)
        {
            long key = Key(plant.Id, index);
            if (solid.ContainsKey(key)) return;     // two bodies side by side ask for the same trunk
            FloraShape.Solid(Map.Row(plant.Species), plant, index, out var a, out var b, out float radius);
            if (Occupied(a, b, radius, walkers))
            {
                WaitingCapsules++;
                return;
            }
            if (free.Count == 0)
            {
                if (pool.Count >= MostColliders) return;
                AddCollider();
            }
            int at = free.Pop();
            Vector3 axis = b - a;
            float length = axis.magnitude;
            var capsule = pool[at];
            capsule.transform.localPosition = a + axis * .5f;
            capsule.transform.localRotation = length > .01f ? Quaternion.FromToRotation(Vector3.up, axis) : Quaternion.identity;
            capsule.direction = 1;
            capsule.radius = Mathf.Max(.08f, radius);
            capsule.height = Mathf.Max(length, capsule.radius * 2);
            capsule.enabled = true;
            solid.Add(key, at);
            owner[at] = key;
            stamps[at] = stamp;
        }
    }
}
