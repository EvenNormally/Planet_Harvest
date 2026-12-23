using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Designs the coast planet (Küstenplanet, ENTSCHEIDUNGEN.md #95-#99) and bakes it into a <see cref="BakedWorld"/>.
    /// Only the editor bake command and tests call this; the game reads the baked file. Everything depends on the seed
    /// and position only, so a re-bake with the same generator version produces the same bytes.
    ///
    /// Layout (planet-local, +Y = landing pole, longitude 0 = +Z, 90 = +X):
    /// * Landing plateau at the pole (spawn, elevator, base), the harbour city 178 m away towards longitude 180 where the
    ///   sea begins. The sea covers a third of the surface on the -Z side; its coast has a long sickle bay, cliffs,
    ///   beaches and two islands off the lower quay.
    /// * Land belt: the great circle in the plane z = 0 (through both poles and ±X). Nothing wet lies within 55 m of it,
    ///   its relief is damped, and the baked route follows it (with a detour round the base) for the walk round the planet.
    /// * +Z side: the deep mountain lake between basalt walls (lock city in the valley at its narrow outlet, aqueduct,
    ///   workshop at the foot of the third lock), the watershed ridge, and the broad spore lake with copper mushroom
    ///   groves, glow marsh shores, a tongue of land and the high town with the observatory above it.
    /// * Lone ruins (watchtowers, shrines, waystones ...) all over the land.
    /// No ruin has a height of its own: <see cref="StructureSiting"/> puts every one on the ground, and the height map is
    /// then heaped up over them, so about half of each lies under earth until somebody digs it out.
    /// </summary>
    public static class CoastWorldGenerator
    {
        /// <summary>
        /// 2: twice the galleries, the underworld tiers and the indestructible planet heart (generator 7).
        /// 3: heart 20 m, core shell 61 m, the heart-view chamber moved out with them (generator 8).
        /// 4: new cities and lone ruins, sited on the ground and half buried; overgrown biomes (generator 9).
        /// </summary>
        public const int Version = 4;
        public const int DefaultSeed = 7219, DefaultRadius = 340, DefaultFaceSize = 640;
        public const string SeaName = "Meer", MountainLakeName = "Bergsee", SporeLakeName = "Sporensee";
        /// <summary>Groups of <see cref="BakedWorld.Structure.Group"/>: the three cities and the lone ruins (not a city).</summary>
        public const string HarbourCity = "Hafenstadt", LockCity = "Schleusenstadt", HighTown = "Hochstadt", Wilds = "Wildnis";

        public static BakedWorld Generate(int seed = DefaultSeed, int radius = DefaultRadius, int faceSize = DefaultFaceSize,
            bool countSolid = true, Action<string, float> progress = null)
        {
            var design = new CoastDesign(seed, radius);
            var world = new BakedWorld
            {
                Name = "kueste", GeneratorVersion = Version, Seed = seed, Radius = radius, FaceSize = faceSize
            };
            int perFace = (faceSize + 1) * (faceSize + 1);
            world.Heights = new ushort[6 * perFace];
            world.Biomes = new byte[6 * perFace];
            world.WaterMap = new byte[6 * perFace];
            progress?.Invoke("Höhenkarte", 0);
            System.Threading.Tasks.Parallel.For(0, 6 * (faceSize + 1), row =>
            {
                int face = row / (faceSize + 1), j = row % (faceSize + 1);
                for (int i = 0; i <= faceSize; i++)
                {
                    Vector3 n = BakedWorld.SampleDirection(face, i, j, faceSize);
                    design.Sample(n, out float height, out byte biome, out byte water);
                    int index = face * perFace + j * (faceSize + 1) + i;
                    world.Heights[index] = BakedWorld.EncodeHeight(height);
                    world.Biomes[index] = biome;
                    world.WaterMap[index] = water;
                }
            });
            progress?.Invoke("Strukturen", .4f);
            design.Fill(world);
            if (countSolid)
            {
                progress?.Invoke("Volumen", .5f);
                var field = new EarthPlanetField(world);
                world.SolidCells = Voxel.EarthVoxelGrid.CountSolid(field, 16);
            }
            progress?.Invoke("Fertig", 1);
            return world;
        }
    }

    /// <summary>The hand-designed shapes of the coast planet as signed distances and height profiles.</summary>
    internal sealed class CoastDesign
    {
        private readonly int seed;
        private readonly float R;

        // ---------------------------------------------------------------- key places
        public readonly Vector3 Pole = Vector3.up;
        public readonly Vector3 SeaCentre, Harbour, BeltNormal = Vector3.forward;
        private readonly Vector3 harbourForward, harbourRight;
        private readonly Vector3[] bay, mountainLake, mountainArm, sporeLake, spit, ridge;
        private readonly (Vector3 centre, float radius, float height)[] islands;
        private readonly Vector3 lockOrigin, lockForward, lockRight;
        private readonly Vector3 highTown, highForward, highRight;
        private float seaRadius;

        public const float SeaLevel = 0, MountainLevel = 14, SporeLevel = 5;
        public const float PlateauHeight = 10, PlateauRadius = 92, PlateauBlend = 140;
        public const float BeltDryMargin = 55;
        public const float MountainHalfWidth = 26, ArmHalfWidth = 7, SporeHalfWidth = 38;
        /// <summary>The hill of the high town rises to about this height above the radius.</summary>
        public const float HighTownHeight = 14.4f;
        /// <summary>
        /// Landform of the lock valley: height above the radius along the outlet of the mountain lake (z, height), three
        /// terraces with a ramp below each. Only the ground; the locks stand on it like every other ruin.
        /// </summary>
        private static readonly Vector2[] ValleyProfile =
        {
            new Vector2(-5, 15), new Vector2(37, 15), new Vector2(47, 10.5f), new Vector2(74, 10.5f), new Vector2(84, 6),
            new Vector2(111, 6), new Vector2(121, 1.5f), new Vector2(157, 1.5f), new Vector2(217, 12)
        };
        public const float ValleyHalfWidth = 30, ValleyWall = 24, ValleyExit = 157, ValleyEnd = 217;

        public CoastDesign(int seed, float radius)
        {
            this.seed = seed;
            R = radius;
            SeaCentre = Dir(-12, 180);
            Harbour = Dir(58, 180);
            harbourForward = Tangent(Harbour, Dir(40, 180));
            harbourRight = Vector3.Cross(Harbour, harbourForward).normalized;
            // Sickle bay: a long curved inlet west of the harbour, opening to the sea in the south.
            bay = new[] { Dir(40, 205), Dir(47, 211), Dir(53, 214), Dir(58, 212), Dir(61.5f, 206) };
            islands = new[] { (Dir(44.5f, 174), 21f, 11f), (Dir(42f, 190), 15f, 8f) };
            mountainLake = new[] { Dir(30, 27), Dir(17, 35), Dir(3, 37), Dir(-8, 33) };
            mountainArm = new[] { Dir(-8, 33), Dir(-13.2f, 30.2f) };
            sporeLake = new[] { Dir(30, -34), Dir(17, -44), Dir(3, -46), Dir(-10, -40) };
            spit = new[] { Dir(9.5f, -36.5f), Dir(7.2f, -40), Dir(4.6f, -42.4f) };
            ridge = new[] { Dir(46, 4), Dir(25, 2), Dir(5, 5), Dir(-15, 2), Dir(-38, 6) };
            lockOrigin = mountainArm[1];
            lockForward = Tangent(lockOrigin, Dir(-20, 27));
            lockRight = Vector3.Cross(lockOrigin, lockForward).normalized;
            highTown = Dir(12.5f, -26.5f);
            highForward = Tangent(highTown, spit[1]);
            highRight = Vector3.Cross(highTown, highForward).normalized;
            seaRadius = TuneSea();
        }

        // ---------------------------------------------------------------- spherical helpers

        public static Vector3 Dir(float lat, float lon)
        {
            float a = lat * Mathf.Deg2Rad, o = lon * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * Mathf.Sin(o), Mathf.Sin(a), Mathf.Cos(a) * Mathf.Cos(o));
        }

        /// <summary>Unit tangent at <paramref name="at"/> pointing along the great circle towards <paramref name="to"/>.</summary>
        public static Vector3 Tangent(Vector3 at, Vector3 to) => Vector3.ProjectOnPlane(to - at, at).normalized;

        private float Arc(Vector3 a, Vector3 b) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(a, b), -1, 1)) * R;

        /// <summary>Exponential map: the direction reached from <paramref name="o"/> by x metres right and z metres forward.</summary>
        public Vector3 Along(Vector3 o, Vector3 forward, Vector3 right, float x, float z)
        {
            Vector3 v = forward * z + right * x;
            float d = v.magnitude;
            if (d < 1e-5f) return o;
            float a = d / R;
            return (o * Mathf.Cos(a) + v / d * Mathf.Sin(a)).normalized;
        }

        /// <summary>Inverse of <see cref="Along"/>: local (x, z) metres of a direction in the frame of o.</summary>
        public Vector2 Local(Vector3 o, Vector3 forward, Vector3 right, Vector3 n)
        {
            float c = Vector3.Dot(n, o);
            Vector3 t = n - o * c;
            float s = t.magnitude;
            // At the antipode every direction is equally far: report it as far away (not as the origin).
            if (s < 1e-7f) return c > 0 ? Vector2.zero : new Vector2(0, -Mathf.PI * R);
            float d = Mathf.Atan2(s, c) * R;
            t /= s;
            return new Vector2(Vector3.Dot(t, right) * d, Vector3.Dot(t, forward) * d);
        }

        /// <summary>Distance in metres to a polyline of directions, and the position along it (0..1).</summary>
        private float PolyDistance(Vector3[] line, Vector3 n, out float along)
        {
            float best = float.MaxValue, total = 0, bestAt = 0;
            for (int i = 1; i < line.Length; i++)
            {
                Vector3 a = line[i - 1], b = line[i];
                float start = total, length = Arc(a, b);
                total += length;
                Vector3 c = Vector3.Cross(a, b).normalized;
                Vector3 q = (n - c * Vector3.Dot(n, c));
                float d, at;
                if (q.sqrMagnitude > 1e-8f && Vector3.Dot(Vector3.Cross(a, q), c) >= 0 && Vector3.Dot(Vector3.Cross(q, b), c) >= 0)
                {
                    q.Normalize();
                    d = Mathf.Asin(Mathf.Clamp(Mathf.Abs(Vector3.Dot(n, c)), 0, 1)) * R;
                    at = start + Arc(a, q);
                }
                else
                {
                    float da = Arc(n, a), db = Arc(n, b);
                    d = Mathf.Min(da, db);
                    at = da < db ? start : start + length;
                }
                if (d < best) { best = d; bestAt = at; }
            }
            along = total > 0 ? bestAt / total : 0;
            return best;
        }

        public float PolyLength(Vector3[] line)
        {
            float total = 0;
            for (int i = 1; i < line.Length; i++) total += Arc(line[i - 1], line[i]);
            return total;
        }

        /// <summary>Distance in metres from the great circle of the land belt.</summary>
        public float BeltDistance(Vector3 n) => Mathf.Asin(Mathf.Clamp(Mathf.Abs(Vector3.Dot(n, BeltNormal)), 0, 1)) * R;

        // ---------------------------------------------------------------- noise

        private float Hash(int x, int y, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)seed ^ (uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u ^ (uint)z * 0xcb1ab31fu ^ (uint)salt * 0x165667b1u;
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu;
                return (h ^ (h >> 16)) % 16777216u / 16777216f;
            }
        }

        /// <summary>Smooth value noise in -1..1 at a point in metres scaled by 1/size.</summary>
        private float Noise(Vector3 p, int salt)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float Lerp(float a, float b, float t) => a + (b - a) * t;
            float c000 = Hash(x, y, z, salt), c100 = Hash(x + 1, y, z, salt), c010 = Hash(x, y + 1, z, salt), c110 = Hash(x + 1, y + 1, z, salt);
            float c001 = Hash(x, y, z + 1, salt), c101 = Hash(x + 1, y, z + 1, salt), c011 = Hash(x, y + 1, z + 1, salt), c111 = Hash(x + 1, y + 1, z + 1, salt);
            float v = Lerp(Lerp(Lerp(c000, c100, fx), Lerp(c010, c110, fx), fy), Lerp(Lerp(c001, c101, fx), Lerp(c011, c111, fx), fy), fz);
            return v * 2 - 1;
        }

        private float Fbm(Vector3 n, float size, int salt, int octaves = 3)
        {
            float sum = 0, amp = 1, norm = 0;
            Vector3 p = n * (R / size);
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise(p, salt + o * 17) * amp;
                norm += amp;
                amp *= .5f;
                p *= 2.03f;
            }
            return sum / norm;
        }

        private static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        // ---------------------------------------------------------------- signed regions (metres, negative = inside)

        /// <summary>Sea signed distance (negative in the sea) before islands; tuned so the sea covers a third.</summary>
        private float SeaRaw(Vector3 n, float radiusMetres)
        {
            float s = Arc(n, SeaCentre) - radiusMetres - 46 * Fbm(n, 260, 101) - 16 * Fbm(n, 70, 103);
            // The harbour: a round basin in front of the lower quay so the coast passes exactly at the quay.
            // (Only on the harbour's hemisphere: the local frame is meaningless near its antipode.)
            bool nearHarbour = Vector3.Dot(n, Harbour) > .2f;
            Vector2 h = Local(Harbour, harbourForward, harbourRight, n);
            if (nearHarbour) s = Mathf.Min(s, Mathf.Max(-h.y, Mathf.Abs(h.x) - 40));
            // The long sickle bay.
            float d = PolyDistance(bay, n, out float t);
            s = Mathf.Min(s, d - Mathf.Lerp(30, 9, t));
            // Dry land: landing plateau, harbour terraces and the land belt.
            s = Mathf.Max(s, 150 - Arc(n, Pole));
            if (nearHarbour && h.y < 0 && Mathf.Abs(h.x) < 60) s = Mathf.Max(s, -h.y + .5f);
            s = Mathf.Max(s, BeltDryMargin - BeltDistance(n));
            return s;
        }

        private float TuneSea()
        {
            // Bisection on the base radius so wet directions cover a third of the sphere (fixed sample set).
            float low = 250, high = 700;
            for (int iteration = 0; iteration < 18; iteration++)
            {
                float mid = (low + high) * .5f;
                int wet = 0, total = 0;
                const int samples = 6000;
                for (int i = 0; i < samples; i++)
                {
                    float y = 1 - 2 * (i + .5f) / samples, ring = Mathf.Sqrt(1 - y * y), angle = i * 2.399963f;
                    var n = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle));
                    total++;
                    if (SeaSigned(n, mid) < 0) wet++;
                }
                if (wet / (float)total < 1f / 3) low = mid; else high = mid;
            }
            return (low + high) * .5f;
        }

        private float SeaSigned(Vector3 n, float radiusMetres)
        {
            float s = SeaRaw(n, radiusMetres);
            foreach (var (centre, radius, _) in islands) s = Mathf.Max(s, radius - Arc(n, centre));
            return s;
        }

        public float Sea(Vector3 n) => SeaSigned(n, seaRadius);

        private float MountainLake(Vector3 n)
        {
            float main = PolyDistance(mountainLake, n, out _) - MountainHalfWidth * (1 + .18f * Fbm(n, 40, 201));
            float arm = PolyDistance(mountainArm, n, out _) - ArmHalfWidth;
            // Coves cut into the basalt walls on both sides; headlands stay between them.
            foreach (var (centre, radius) in MountainCoves) main = Mathf.Min(main, Arc(n, centre) - radius);
            return Mathf.Min(main, arm);
        }

        private (Vector3 centre, float radius)[] mountainCoves;
        private (Vector3 centre, float radius)[] MountainCoves => mountainCoves ??= new[]
        {
            (Along(mountainLake[1], Tangent(mountainLake[1], mountainLake[2]), Vector3.Cross(mountainLake[1], Tangent(mountainLake[1], mountainLake[2])).normalized, 30, 22), 15f),
            (Along(mountainLake[1], Tangent(mountainLake[1], mountainLake[2]), Vector3.Cross(mountainLake[1], Tangent(mountainLake[1], mountainLake[2])).normalized, -31, -24), 13f),
            (Along(mountainLake[2], Tangent(mountainLake[2], mountainLake[3]), Vector3.Cross(mountainLake[2], Tangent(mountainLake[2], mountainLake[3])).normalized, -30, 18), 14f),
            (Along(mountainLake[0], Tangent(mountainLake[0], mountainLake[1]), Vector3.Cross(mountainLake[0], Tangent(mountainLake[0], mountainLake[1])).normalized, 28, 14), 12f),
        };

        private float SporeLake(Vector3 n)
        {
            float d = PolyDistance(sporeLake, n, out _) - SporeHalfWidth * (1 + .22f * Fbm(n, 55, 211));
            foreach (var (centre, radius) in SporeCoves) d = Mathf.Min(d, Arc(n, centre) - radius);
            return d;
        }

        private (Vector3 centre, float radius)[] sporeCoves;
        /// <summary>Shallow coves on the west shore (the tongue of land is the headland on the east shore).</summary>
        private (Vector3 centre, float radius)[] SporeCoves => sporeCoves ??= new[]
        {
            (Along(sporeLake[1], Tangent(sporeLake[1], sporeLake[2]), Vector3.Cross(sporeLake[1], Tangent(sporeLake[1], sporeLake[2])).normalized, -44, 20), 17f),
            (Along(sporeLake[2], Tangent(sporeLake[2], sporeLake[3]), Vector3.Cross(sporeLake[2], Tangent(sporeLake[2], sporeLake[3])).normalized, -42, 26), 15f),
            (Along(sporeLake[0], Tangent(sporeLake[0], sporeLake[1]), Vector3.Cross(sporeLake[0], Tangent(sporeLake[0], sporeLake[1])).normalized, -38, 30), 14f),
        };

        private float Spit(Vector3 n) => PolyDistance(spit, n, out float t) - Mathf.Lerp(6.5f, 3.2f, t);

        // ---------------------------------------------------------------- pads, ruins and their mounds

        /// <summary>A levelled patch of ground: the landing plateau, and the footprint of a ruin on ground too steep for it.</summary>
        private readonly struct Pad
        {
            public readonly Vector3 O, F, Rt;
            public readonly float HalfX, HalfZ, Height, Margin, MinDot;
            public readonly bool Round;

            public Pad(float radius, Vector3 o, Vector3 f, Vector3 r, float halfX, float halfZ, float height, float margin, bool round = false)
            {
                O = o; F = f; Rt = r; HalfX = halfX; HalfZ = halfZ; Height = height; Margin = margin; Round = round;
                float reach = (round ? halfX : Mathf.Sqrt(halfX * halfX + halfZ * halfZ)) + margin + 1;
                MinDot = Mathf.Cos(Mathf.Min(Mathf.PI, reach / radius));
            }
        }

        /// <summary>One ruin of the design: where it is meant to stand, and after the siting its pose on the ground.</summary>
        private struct Ruin
        {
            public string Group;
            public StructureSpec Spec;
            public Vector3 Direction, Forward, Position;
            public Quaternion Rotation;
            /// <summary>Metres the mound runs out beyond the footprint, and the smallest dot product it can reach.</summary>
            public float Run, MinDot;
        }

        /// <summary>Run of a mound per metre of height: slopes stay below <see cref="EarthPlanetField.SteepRock"/>.</summary>
        private const float MoundRun = 1.65f;
        /// <summary>Metres of level ground round a levelled footprint.</summary>
        private const float PadBorder = 1;
        /// <summary>Lone ruins: how many, their distance to each other, to the cities and to the landing pole (m).</summary>
        private const int WildCount = 14;
        private const float WildSpacing = 130, WildCityDistance = 170, WildPoleDistance = 165;
        /// <summary>No gallery starts this close (m) to a ruin; it can run 63 m from its entrance.</summary>
        private const float CaveDistance = 80;

        // Published once, fully built: Sample runs on worker threads (parallel chunk sampling), and the first callers race
        // to build the lists. Publishing the half-built list let other threads enumerate it while it was still filled
        // ("Collection was modified", BUGS_2026-12-02 B-22).
        private volatile Ruin[] ruins;
        private List<Pad> pads;
        private readonly object planLock = new object();

        private void EnsurePlan()
        {
            if (ruins != null) return;
            lock (planLock)
            {
                if (ruins != null) return;
                var ground = new List<Pad>
                {
                    new Pad(R, Pole, Vector3.forward, Vector3.right, PlateauRadius, PlateauRadius, PlateauHeight, PlateauBlend - PlateauRadius, true)
                };
                var plan = new List<Ruin>();
                PlanHarbour(plan);
                PlanLocks(plan);
                PlanHighTown(plan);
                Level(plan, ground);
                PlanWilds(plan, ground);
                var built = plan.ToArray();
                Func<Vector3, float> surface = n => R + Ground(n, ground);
                System.Threading.Tasks.Parallel.For(0, built.Length, i =>
                {
                    var pose = StructureSiting.Place(built[i].Spec, built[i].Direction, built[i].Forward, surface);
                    built[i].Position = pose.Position;
                    built[i].Rotation = pose.Rotation;
                    built[i].Run = built[i].Spec.Bury * MoundRun;
                    float reach = new Vector2(built[i].Spec.HalfX, built[i].Spec.HalfZ).magnitude + Mathf.Max(built[i].Run, CapReach) + 1;
                    built[i].MinDot = Mathf.Cos(reach / R);
                });
                pads = ground;
                ruins = built;
            }
        }

        private void Add(List<Ruin> plan, string group, string model, Vector3 o, Vector3 f, Vector3 r, float x, float z, float yaw)
        {
            Vector3 d = Along(o, f, r, x, z);
            plan.Add(new Ruin
            {
                Group = group, Spec = SpecOf(model), Direction = d, Forward = Vector3.ProjectOnPlane(Quaternion.AngleAxis(yaw, o) * f, d).normalized
            });
        }

        private static StructureSpec SpecOf(string model) =>
            StructureSpecs.TryGet(model, out var spec) ? spec : throw new InvalidOperationException("No measures for the ruin " + model);

        /// <summary>Distance (m) between the pieces of a closed row of one model.</summary>
        private static float Row(string model) => 2 * SpecOf(model).HalfX + .15f;

        /// <summary>
        /// Harbour city on the slope between the landing plateau and the sea (z towards the sea, 0 = water line): quays with
        /// crane and warehouse, the main street from the land gate down to the water, the market and the twin tower houses
        /// half-way, dwellings behind, the lighthouse at the eastern end and a stranded ship outside the walls.
        /// </summary>
        private void PlanHarbour(List<Ruin> plan)
        {
            void Put(string model, float x, float z, float yaw) =>
                Add(plan, CoastWorldGenerator.HarbourCity, model, Harbour, harbourForward, harbourRight, x, z, yaw);
            for (int i = -2; i <= 2; i++) Put("Harbor_Quay", i * Row("Harbor_Quay"), -3.4f, 0);
            Put("Harbor_Crane", 11, -14, 0);
            Put("Harbor_Warehouse", -16, -16, 0);
            Put("Harbor_Lighthouse", 33, -23, 0);
            Put("Harbor_MarketHall", -17, -37, 90);
            Put("Harbor_TowerHouse", 12, -29, -90);
            Put("Harbor_TowerHouse", -12, -56, 90);
            Put("Harbor_Warehouse", 25, -45, -90);
            Put("Harbor_House_A", 11, -43, -90);
            Put("Harbor_House_B", 11, -56, -90);
            Put("Harbor_House_A", -26, -57, 90);
            Put("Harbor_House_B", -13, -70, 90);
            Put("Harbor_House_A", 24, -61, -90);
            Put("Harbor_House_B", 13, -70, -90);
            Put("Harbor_ShipHull", -36, -36, 78);
            Put("Harbor_Gate", 0, -80, 180);
        }

        /// <summary>
        /// Lock city in the valley below the outlet of the mountain lake (z downstream): on each of three terraces a chamber
        /// with its gate, stairs beside every ramp, houses on both sides; the pump house and the control tower at the head,
        /// the basin, the workshop and a row of aqueduct arches across the valley floor. Stairs climb away from their front.
        /// </summary>
        private void PlanLocks(List<Ruin> plan)
        {
            void Put(string model, float x, float z, float yaw) =>
                Add(plan, CoastWorldGenerator.LockCity, model, lockOrigin, lockForward, lockRight, x, z, yaw);
            Put("Lock_Portal", 0, 7, 180);
            for (int k = 0; k < 3; k++)
            {
                float z = LockTerrace * k;
                Put("Lock_Chamber", 0, z + 21.5f, 90);
                Put("Lock_Gate", 0, z + 21.5f + SpecOf("Lock_Chamber").HalfX + SpecOf("Lock_Gate").HalfZ + .7f, 0);
                Put("Lock_Stairs", 10.5f, z + 42, 0);
                Put("Lock_Wall", 21, z + 35, 0);
                Put("Lock_Wall", -21, z + 35, 0);
            }
            Put("Lock_PumpHouse", -16, 12, 90);
            Put("Lock_ControlTower", -14, 27, 90);
            Put("Lock_TerraceHouse_B", 17, 21, -90);
            Put("Lock_TerraceHouse_A", 16, 54, -90);
            Put("Lock_TerraceHouse_B", -16, 54, 90);
            Put("Lock_TerraceHouse_A", -16, 65, 90);
            Put("Lock_TerraceHouse_B", 17, 93, -90);
            Put("Lock_TerraceHouse_A", 16, 103, -90);
            Put("Lock_Basin", -16, 96, 0);
            Put("Lock_Basin", 0, 130, 0);
            Put("Harbor_Workshop", -16, 125, 0);
            Put("Lock_TerraceHouse_A", 16, 129, -90);
            // The arches stand in line on their own frame: the grid of the valley narrows with the distance on the sphere.
            Vector3 row = Along(lockOrigin, lockForward, lockRight, 0, 148);
            Vector3 along = -Tangent(row, lockOrigin);
            for (int i = 0; i < 4; i++)
                Add(plan, CoastWorldGenerator.LockCity, "Lock_Aqueduct", row, along, Vector3.Cross(row, along).normalized, (i - 1.5f) * Row("Lock_Aqueduct"), 0, 0);
        }

        /// <summary>Distance (m) between two terraces of the lock valley.</summary>
        private const float LockTerrace = 37;
        /// <summary>Observatory position in the high town (x right, z towards the tongue of land).</summary>
        private const float ObservatoryX = 3, ObservatoryZ = 18, HighWallRadius = 37;

        /// <summary>
        /// High town on its hill above the spore lake (z towards the tongue of land): the sundial square in the middle, the
        /// observatory in front looking exactly at the tongue, temple and archive on both sides, dwellings behind, a broken
        /// ring wall with the gate towards the land, and the stair alley down to the shore.
        /// </summary>
        private void PlanHighTown(List<Ruin> plan)
        {
            void Put(string model, float x, float z, float yaw) =>
                Add(plan, CoastWorldGenerator.HighTown, model, highTown, highForward, highRight, x, z, yaw);
            Put("High_Observatory", ObservatoryX, ObservatoryZ, 0);
            // The slit looks exactly at the tongue of land.
            var observatory = plan[plan.Count - 1];
            observatory.Forward = Tangent(observatory.Direction, spit[1]);
            plan[plan.Count - 1] = observatory;
            Put("High_Plaza", 0, -3, 0);
            Put("High_Temple", -20, -2, 90);
            Put("High_Archive", 20, -4, -90);
            Put("High_Tower", -17, 17, 90);
            Put("High_House_A", 20, 9, -90);
            Put("High_House_B", 9, -20, 0);
            Put("High_House_A", -9, -20, 0);
            Put("High_House_B", -21, -19, 90);
            Put("High_House_A", 20, -19, -90);
            // Neighbours stand 20 degrees apart: the ring is wide enough that their inner corners just miss each other.
            var wall = SpecOf("High_RingWall");
            float ring = Mathf.Max(HighWallRadius, wall.HalfX / Mathf.Tan(10 * Mathf.Deg2Rad) + wall.HalfZ + .3f);
            foreach (float angle in HighWallAngles)
                Put("High_RingWall", Mathf.Sin(angle * Mathf.Deg2Rad) * ring, Mathf.Cos(angle * Mathf.Deg2Rad) * ring, angle);
            Put("High_Gate", 0, -ring, 180);
            for (int i = 0; i < 3; i++) Put("High_Stair", -8, 40 + 11 * i, 0);
        }

        /// <summary>Standing pieces of the ring wall (degrees from the view towards the lake); the rest has fallen.</summary>
        private static readonly float[] HighWallAngles = { 14, 34, 54, 74, 114, 134, 158, -34, -54, -96, -116, -158 };

        private static readonly string[] WildModels =
            { "Wild_Watchtower", "Wild_Shrine", "Wild_AqueductRuin", "Wild_Waystone", "Wild_SignalTower", "Wild_Cistern" };

        /// <summary>
        /// Lone ruins, spread by the seed: dry land away from the shores, the pole, the cities, each other, the walking route
        /// and the crystal shaft, and only where the foundation bridges the ground as it is.
        /// </summary>
        private void PlanWilds(List<Ruin> plan, List<Pad> ground)
        {
            int cities = plan.Count;
            Vector3 crystal = CrystalPlace;
            Func<Vector3, float> surface = n => R + Ground(n, ground);
            for (int attempt = 0, placed = 0; placed < WildCount && attempt < 4000; attempt++)
            {
                Vector3 d = RandomDirection(attempt, 141);
                var spec = SpecOf(WildModels[placed % WildModels.Length]);
                float reach = new Vector2(spec.HalfX, spec.HalfZ).magnitude + spec.Bury * MoundRun;
                if (Arc(d, Pole) < WildPoleDistance || BeltDistance(d) < reach + 8 || Arc(d, crystal) < 60) continue;
                if (Sea(d) < reach + 12 || MountainLake(d) < reach + 12 || SporeLake(d) < reach + 12 || InValley(d)) continue;
                bool free = true;
                for (int i = 0; i < plan.Count && free; i++) free = Arc(d, plan[i].Direction) > (i < cities ? WildCityDistance : WildSpacing);
                if (!free) continue;
                Vector3 forward = Quaternion.AngleAxis(Hash(attempt, 0, 0, 143) * 360, d) * Vector3.Cross(d, RandomDirection(attempt, 142)).normalized;
                var pose = StructureSiting.Place(spec, d, forward, surface);
                if (pose.Relief > AllowedRelief(spec)) continue;
                plan.Add(new Ruin { Group = CoastWorldGenerator.Wilds, Spec = spec, Direction = d, Forward = forward });
                placed++;
            }
        }

        /// <summary>
        /// Relief (m) a ruin may stand on: what the foundation bridges and what leaves about half of it above the earth.
        /// Stairs follow the slope they climb.
        /// </summary>
        private static float AllowedRelief(in StructureSpec spec) =>
            IsStair(spec) ? spec.Height : Mathf.Min(StructureSiting.MaxRelief(spec), .55f * spec.Bury);

        private static bool IsStair(in StructureSpec spec) => spec.Model.Contains("Stair");

        /// <summary>
        /// Levels the footprints of the ruins on too steep ground to its mean height. A pad can disturb its neighbour, so
        /// the check runs again with the new pads.
        /// </summary>
        private void Level(List<Ruin> plan, List<Pad> ground)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                Func<Vector3, float> surface = n => R + Ground(n, ground);
                var added = new List<Pad>();
                foreach (var ruin in plan)
                {
                    var pose = StructureSiting.Place(ruin.Spec, ruin.Direction, ruin.Forward, surface);
                    if (pose.Relief <= AllowedRelief(ruin.Spec)) continue;
                    added.Add(new Pad(R, ruin.Direction, ruin.Forward, Vector3.Cross(ruin.Direction, ruin.Forward).normalized,
                        ruin.Spec.HalfX + PadBorder, ruin.Spec.HalfZ + PadBorder, pose.Position.magnitude + pose.Mean - R, Mathf.Clamp(pose.Relief * 1.6f, 3, 12)));
                }
                if (added.Count == 0) return;
                ground.AddRange(added);
            }
        }

        private float ApplyPads(Vector3 n, float h, List<Pad> pads)
        {
            foreach (var pad in pads)
            {
                if (Vector3.Dot(n, pad.O) < pad.MinDot) continue;
                Vector2 l = Local(pad.O, pad.F, pad.Rt, n);
                float dx = Mathf.Max(Mathf.Abs(l.x) - pad.HalfX, 0), dz = Mathf.Max(Mathf.Abs(l.y) - pad.HalfZ, 0);
                float outside = pad.Round ? Mathf.Max(0, l.magnitude - pad.HalfX) : Mathf.Sqrt(dx * dx + dz * dz);
                if (outside > pad.Margin) continue;
                h = Mathf.Lerp(h, pad.Height, 1 - Smooth(0, pad.Margin, outside));
            }
            return h;
        }

        /// <summary>The valley of the lock city, cut from the outlet of the mountain lake into the basalt.</summary>
        private float Valley(Vector3 n, float h)
        {
            if (Vector3.Dot(n, lockOrigin) < .7f) return h;
            Vector2 l = Local(lockOrigin, lockForward, lockRight, n);
            float side = Mathf.Abs(l.x);
            if (l.y < ValleyProfile[0].x || l.y > ValleyEnd || side > ValleyHalfWidth + ValleyWall) return h;
            float floor = ValleyProfile[0].y;
            for (int i = 1; i < ValleyProfile.Length; i++)
                if (l.y >= ValleyProfile[i - 1].x)
                    floor = Mathf.Lerp(ValleyProfile[i - 1].y, ValleyProfile[i].y, Mathf.InverseLerp(ValleyProfile[i - 1].x, ValleyProfile[i].x, l.y));
            // The dam towards the lake is only as wide as the arm; the valley walls run out and the lower end climbs back.
            float w = (1 - Smooth(ValleyHalfWidth, ValleyHalfWidth + ValleyWall, side)) * (1 - Smooth(ValleyExit, ValleyEnd, l.y)) * Smooth(ValleyProfile[0].x, 0, l.y);
            return Mathf.Lerp(h, floor, w);
        }

        private bool InValley(Vector3 n) => Dry(n);

        /// <summary>Basin in front of the quays, deep enough for the ships that once moored there.</summary>
        private float HarbourBasin(Vector3 n, float h)
        {
            if (Vector3.Dot(n, Harbour) < .9f) return h;
            Vector2 l = Local(Harbour, harbourForward, harbourRight, n);
            float w = Smooth(1, 9, l.y) * (1 - Smooth(28, 40, l.y)) * (1 - Smooth(34, 46, Mathf.Abs(l.x)));
            return Mathf.Lerp(h, Mathf.Min(h, -6), w);
        }

        /// <summary>Metres round a footprint in which the mounds of its neighbours are held down.</summary>
        private const float CapReach = 3;

        /// <summary>
        /// Heaps the earth over the ruins: every mound covers the footprint up to <see cref="StructureSpec.Bury"/> above the
        /// ground line and runs out softly; neighbouring mounds merge, but none buries another ruin deeper than its own.
        /// Nothing is heaped into the water (<paramref name="shore"/> = metres to the nearest water) and nothing is lowered.
        /// </summary>
        private float Bury(Vector3 n, float ground, float shore)
        {
            if (shore <= 0) return ground;
            float sum = 0;
            foreach (var ruin in ruins)
            {
                if (Vector3.Dot(n, ruin.Direction) < ruin.MinDot) continue;
                float w = 1 - Smooth(0, ruin.Run, StructureSiting.Distance(ruin.Spec, ruin.Position, ruin.Rotation, n * (R + ground)) - .5f);
                float lift = (Top(ruin, n, 1) - ground) * w;
                if (lift > 0) sum += lift * lift * lift * lift;
            }
            if (sum <= 0) return ground;
            float h = ground + Mathf.Sqrt(Mathf.Sqrt(sum));
            foreach (var ruin in ruins)
            {
                if (Vector3.Dot(n, ruin.Direction) < ruin.MinDot) continue;
                float d = StructureSiting.Distance(ruin.Spec, ruin.Position, ruin.Rotation, n * (R + ground));
                if (d >= CapReach) continue;
                h = Mathf.Min(h, Mathf.Lerp(Mathf.Max(ground, Top(ruin, n, 1.15f)), h, Smooth(0, CapReach, d)));
            }
            return Mathf.Lerp(ground, h, Smooth(0, 3, shore));
        }

        /// <summary>Height above the radius at which the direction leaves the earth cover of a ruin (level in model coordinates).</summary>
        private float Top(in Ruin ruin, Vector3 n, float share) =>
            (ruin.Position.magnitude + ruin.Spec.Bury * share) / Vector3.Dot(n, ruin.Direction) - R;

        /// <summary>The lock valley lies below the level of the lake beside it and is dry all the same.</summary>
        private bool Dry(Vector3 n)
        {
            if (Vector3.Dot(n, lockOrigin) < .7f) return false;
            Vector2 l = Local(lockOrigin, lockForward, lockRight, n);
            return l.y > -.2f && l.y < ValleyEnd && Mathf.Abs(l.x) < ValleyHalfWidth + ValleyWall;
        }

        // ---------------------------------------------------------------- the surface

        /// <summary>0 at the cities, the landing plateau and the lakes, 1 farther away (mountains stay out of them).</summary>
        private float CityCalm(Vector3 n) =>
            Smooth(120, 220, Arc(n, Harbour)) * Smooth(110, 200, Arc(n, highTown)) * Smooth(140, 240, Arc(n, Pole))
            * Smooth(60, 160, PolyDistance(sporeLake, n, out _)) * Smooth(60, 140, PolyDistance(mountainLake, n, out _));

        /// <summary>Land height before water, cities and pads.</summary>
        private float Land(Vector3 n)
        {
            float belt = Smooth(25, 90, BeltDistance(n));
            float hills = 7 + 6 * Fbm(n, 110, 11) + 2.5f * Fbm(n, 30, 13);
            // Mountain massifs away from the belt and the cities (relief over 60 m including the sea floor).
            float mountains = Mathf.Pow(Mathf.Max(0, Fbm(n, 170, 17)), 1.2f) * 95 * belt * CityCalm(n);
            // Basalt highland round the mountain lake, the watershed ridge and the high-town hill.
            float basalt = 22 * (1 - Smooth(40, 140, PolyDistance(mountainLake, n, out _)));
            float ridgeHeight = 20 * (1 - Smooth(10, 70, PolyDistance(ridge, n, out _))) * belt;
            float hill = (HighTownHeight - 6) * (1 - Smooth(20, 95, Arc(n, highTown)));
            float h = hills + Mathf.Max(mountains, Mathf.Max(basalt, Mathf.Max(ridgeHeight, hill)));
            return Mathf.Max(h, 2);
        }

        /// <summary>One sample of the maps: the ground with the mounds over the ruins, the biome and the water body.</summary>
        public void Sample(Vector3 n, out float height, out byte biome, out byte water)
        {
            EnsurePlan();
            float h = Ground(n, pads, out water, out float sea, out float lake, out float spore, out bool island);
            biome = (byte)Biome(n, h, sea, lake, spore, island);
            // Metres to the nearest water; in the dry lock valley the lake ends at the dam.
            float shore = Dry(n) ? Local(lockOrigin, lockForward, lockRight, n).y : lake;
            height = Bury(n, h, Mathf.Min(shore, Mathf.Min(sea, spore)));
        }

        /// <summary>Height above the radius of the ground without the mounds.</summary>
        private float Ground(Vector3 n, List<Pad> pads) => Ground(n, pads, out _, out _, out _, out _, out _);

        private float Ground(Vector3 n, List<Pad> pads, out byte water, out float sea, out float lake, out float spore, out bool island)
        {
            float h = Land(n);
            sea = Sea(n);
            float cliffy = Smooth(-.05f, .25f, Fbm(n, 120, 31));
            // Cliffs east of the harbour, beaches round the sickle bay.
            Vector2 hl = Local(Harbour, harbourForward, harbourRight, n);
            if (Vector3.Dot(n, Harbour) > .2f && hl.x > 40 && hl.x < 220 && Mathf.Abs(hl.y) < 160) cliffy = Mathf.Max(cliffy, 1 - Smooth(160, 220, hl.x));
            if (PolyDistance(bay, n, out _) < 90) cliffy *= .15f;
            // The harbour city stands on a gentle slope behind its quays.
            if (Vector3.Dot(n, Harbour) > .9f) cliffy *= Mathf.Max(Smooth(42, 62, Mathf.Abs(hl.x)), Smooth(90, 120, Mathf.Abs(hl.y)));
            island = false;
            foreach (var (centre, radius, top) in islands)
            {
                float d = Arc(n, centre);
                if (d < radius + 1)
                {
                    island = true;
                    h = top + 3 * Fbm(n, 12, 41);
                    cliffy = .8f;
                }
            }
            if (sea >= 0)
            {
                float beach = .15f + (h - .15f) * Smooth(0, 50, sea);
                float cliffTop = Mathf.Max(h, 13 + 5 * Fbm(n, 40, 37));
                float cliff = Mathf.Lerp(-4, cliffTop, Smooth(0, 3, sea));
                if (sea > 3) cliff = Mathf.Lerp(cliffTop, h, Smooth(10, 60, sea));
                h = Mathf.Lerp(beach, cliff, cliffy);
                if (sea < 70) h = Mathf.Max(h, .3f);
            }
            else
            {
                float depth = -sea;
                float beachFloor = .15f - Mathf.Min(26, depth * .14f);
                float cliffFloor = -4 - Mathf.Min(22, depth * .35f);
                h = Mathf.Lerp(beachFloor, cliffFloor, cliffy);
                // Sandbanks and shoals.
                h = Mathf.Max(h, -1.2f + 6 * (Fbm(n, 30, 43) - .55f) * 4);
                h = Mathf.Min(h, -.6f);
            }
            // Mountain lake: deep bowl, basalt walls, three ways in and out, shallow shelves.
            lake = MountainLake(n);
            if (lake < 60)
            {
                float entries = 0;
                foreach (var entry in MountainEntries) entries = Mathf.Max(entries, 1 - Smooth(18, 45, Arc(n, entry)));
                if (lake >= 0)
                {
                    float wall = MountainLevel + 18 + 4 * Fbm(n, 25, 47);
                    float steep = Mathf.Lerp(MountainLevel + .7f, wall, Smooth(1.5f, 9, lake));
                    float gentle = Mathf.Lerp(MountainLevel + .5f, Mathf.Max(h, MountainLevel + 6), Smooth(0, 40, lake));
                    h = Mathf.Lerp(steep, gentle, entries);
                    h = Mathf.Max(h, MountainLevel + .5f);
                }
                else
                {
                    float depth = Mathf.Min(18, 1.2f + -lake * .9f);
                    float shelf = Mathf.Lerp(.6f, 1.6f, Smooth(0, 30, -lake));
                    depth = Mathf.Lerp(depth, Mathf.Min(depth, shelf), Mathf.Max(entries, Smooth(.35f, .6f, Fbm(n, 22, 53))));
                    h = MountainLevel - depth;
                }
            }
            // Spore lake: broad and flat, glowing marsh shore, a tongue of land.
            spore = SporeLake(n);
            if (spore < 80)
            {
                // Continuous beach: the ground rises gently out of the water (no step at the water line).
                if (spore >= 0)
                {
                    float beach = SporeLevel + Mathf.Min(.35f + spore * .06f, .02f + spore * .08f);
                    h = Mathf.Max(beach, Mathf.Lerp(beach, h, Smooth(0, 70, spore)));
                }
                else
                {
                    float depth = Mathf.Min(5f, -spore * .12f);
                    // Shoals near the shores; the middle of the lake stays swimmable.
                    depth = Mathf.Lerp(depth, Mathf.Min(depth, .5f), Smooth(.3f, .55f, Fbm(n, 18, 59)) * (1 - Smooth(14, 28, -spore)));
                    h = SporeLevel - depth;
                }
                float tongue = Spit(n);
                // A rocky spine along the tongue (5 m above the water) so it reads from the observatory.
                if (tongue < 4) h = Mathf.Max(h, SporeLevel + Mathf.Lerp(-.4f, 5f, Smooth(4, -4, tongue)));
            }
            h = HarbourBasin(n, Valley(n, h));
            h = ApplyPads(n, h, pads);
            // Water bodies: the basin a direction drains into (water shows where the ground is below its level).
            water = 0;
            if (sea < 70) water = 1;
            else if (lake < 45 && !Dry(n)) water = 2;
            else if (spore < 60) water = 3;
            if (water == 2) h = lake < 0 || Dry(n) ? h : Mathf.Max(h, MountainLevel + .4f);
            if (water == 3 && spore >= 0) h = Mathf.Max(h, SporeLevel + Mathf.Min(.3f, .02f + spore * .08f));
            return h;
        }

        private Vector3[] mountainEntries;
        private Vector3[] MountainEntries => mountainEntries ??= new[]
        {
            Along(mountainLake[0], Tangent(mountainLake[0], mountainLake[1]), Vector3.Cross(mountainLake[0], Tangent(mountainLake[0], mountainLake[1])).normalized, 0, -30),
            Along(mountainLake[2], Tangent(mountainLake[2], mountainLake[3]), Vector3.Cross(mountainLake[2], Tangent(mountainLake[2], mountainLake[3])).normalized, -34, 0),
            Along(mountainLake[1], Tangent(mountainLake[1], mountainLake[2]), Vector3.Cross(mountainLake[1], Tangent(mountainLake[1], mountainLake[2])).normalized, 34, 0),
        };

        /// <summary>
        /// How damp the ground is (about -1 dry .. 1 wet): near water, in the low ground and by a slow drift of its own.
        /// The forests follow it: primeval forest and marsh in the wet lows, crystal steppe on the dry heights.
        /// </summary>
        private float Moisture(Vector3 n, float h, float sea, float lake, float spore)
        {
            // Nested on purpose: Mathf.Min with three values allocates, and this runs for every sample of the bake.
            float water = Mathf.Min(sea, Mathf.Min(lake, spore));
            return .45f * (1 - Smooth(10, 130, water)) + .35f * (1 - Smooth(5, 15, h)) - .55f * Smooth(12, 30, h) + .85f * Fbm(n, 150, 73);
        }

        /// <summary>
        /// Surface biome (ENTSCHEIDUNGEN.md, overgrown planet): forest covers about two thirds of the land. Water, beaches and
        /// the lake walls first, then the clearings (landing plateau, high town), the bare heights, the dry steppe, and
        /// everything else is forest whose kind follows moisture and place, broken by small meadow clearings.
        /// </summary>
        private SurfaceBiome Biome(Vector3 n, float h, float sea, float lake, float spore, bool island)
        {
            if (island) return SurfaceBiome.MushroomForest;
            if (sea < 0) return SurfaceBiome.Shore;
            if (sea < 14 && h < 3) return SurfaceBiome.Shore;
            float pole = Arc(n, Pole), town = Arc(n, highTown);
            if (pole < PlateauRadius) return SurfaceBiome.Meadow;
            if (lake < 0) return SurfaceBiome.Shore;
            if (lake < 22) return SurfaceBiome.RockField;
            if (spore < 0) return SurfaceBiome.Shore;
            if (spore < 26) return SurfaceBiome.GlowMarsh;
            if (town < 40) return SurfaceBiome.Meadow;
            float moisture = Moisture(n, h, sea, lake, spore);
            float rocky = Fbm(n, 120, 61), rough = Fbm(n, 28, 79);
            // Bare heights: the forest climbs higher where it is damp; rock fields break the highland.
            float treeLine = 22 + 5 * moisture + 3 * rough;
            if (h > treeLine) return rocky > .16f ? SurfaceBiome.RockField : SurfaceBiome.Highland;
            // Crystal steppe on the high ground between the landing plateau and the mountain lake, and on other dry heights.
            if (Arc(n, Dir(50, 45)) < 96 + 26 * rough) return SurfaceBiome.CrystalSteppe;
            if (moisture < -.44f + .1f * rough) return SurfaceBiome.CrystalSteppe;
            if (rocky > .46f) return SurfaceBiome.RockField;
            // Copper mushroom groves round the spore lake.
            if (spore < 110) return SurfaceBiome.MushroomForest;
            // Small clearings with an irregular rim: the only meadows outside the landing plateau and the high town.
            if (Fbm(n, 46, 83) > .47f) return SurfaceBiome.Meadow;
            // Hollows and flat damp shores: glow marsh.
            if (h < 6.5f && moisture > .62f + .1f * rough) return SurfaceBiome.GlowMarsh;
            float jungle = Fbm(n, 140, 67), spores = Fbm(n, 130, 71);
            if (jungle > -.02f && moisture > .42f) return SurfaceBiome.TentacleJungle;
            if (spores > .27f) return SurfaceBiome.SporeFields;
            if (jungle < -.3f) return SurfaceBiome.MushroomForest;
            return SurfaceBiome.DeepForest;
        }

        // ---------------------------------------------------------------- everything that is not a height

        public void Fill(BakedWorld world)
        {
            EnsurePlan();
            float Surface(Vector3 n) => R + world.Height(n);
            Vector3 At(Vector3 n, float above = 0) => n * (Surface(n) + above);
            Quaternion Frame(Vector3 up, Vector3 forward) => Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, up).normalized, up);

            // Water bodies (index + 1 = water map value).
            world.Water.Add(new BakedWorld.WaterBody { Name = CoastWorldGenerator.SeaName, Kind = WaterKind.Sea, Level = R + SeaLevel,
                Bed = R - 30, Centre = SeaCentre, Extent = seaRadius });
            world.Water.Add(new BakedWorld.WaterBody { Name = CoastWorldGenerator.MountainLakeName, Kind = WaterKind.Lake,
                Level = R + MountainLevel, Bed = R + MountainLevel - 18, Centre = mountainLake[1], Extent = PolyLength(mountainLake) * .5f });
            world.Water.Add(new BakedWorld.WaterBody { Name = CoastWorldGenerator.SporeLakeName, Kind = WaterKind.Lake,
                Level = R + SporeLevel, Bed = R + SporeLevel - 4.5f, Centre = sporeLake[1], Extent = PolyLength(sporeLake) * .5f });

            // Sites.
            Vector3 spawn = new Vector3(0, R, -7).normalized;
            world.Sites.Add(new BakedWorld.Site { Name = "spawn", Position = At(spawn), Rotation = Frame(spawn, Vector3.forward) });
            void SiteAt(string name, Vector3 position, Vector3 look) =>
                world.Sites.Add(new BakedWorld.Site { Name = name, Position = position, Rotation = Frame(position.normalized, look) });
            // Named places stand on the finished surface (with the mounds), those on open water just above it.
            void Site(string name, Vector3 o, Vector3 f, Vector3 r, float x, float z, Vector3 look)
            {
                Vector3 d = Along(o, f, r, x, z);
                int body = world.WaterAt(d);
                bool wet = body >= 0 && Surface(d) < world.Water[body].Level;
                SiteAt(name, d * (wet ? world.Water[body].Level + 1 : Surface(d)), look);
            }

            // ---- Ruins: poses from the siting, rooms above the mound filled up a little (the mound itself fills the rest).
            foreach (var ruin in ruins)
            {
                world.Structures.Add(new BakedWorld.Structure
                {
                    Model = ruin.Spec.Model, Position = ruin.Position, Rotation = ruin.Rotation, Scale = 1, Group = ruin.Group
                });
                if (ruin.Spec.Model == WorkshopModel) FillWorkshop(world, ruin, SiteAt, At);
                else FillRooms(world, ruin);
            }

            // ---- Harbour city.
            Vector3 o = Harbour, f = harbourForward, r = harbourRight;
            Site("harbour.quay", o, f, r, 3.5f, -7.5f, f);
            Site("harbour.lowerQuay", o, f, r, 7.1f, -.6f, f);
            Site("harbour.towers", o, f, r, 0, -42, f);

            // ---- Lock city.
            o = lockOrigin; f = lockForward; r = lockRight;
            Site("locks.third", o, f, r, 0, 2 * LockTerrace + 21.5f, f);
            Site("locks.view", o, f, r, 9.5f, 2 * LockTerrace + 14, f);
            Site("pump", o, f, r, 3, .6f, -f);

            // ---- High town.
            o = highTown; f = highForward; r = highRight;
            Site("hightown.alley", o, f, r, -8, 70, -f);
            Site("hightown.lookout", o, f, r, -8, 32, f);
            foreach (var ruin in ruins)
            {
                if (ruin.Spec.Model != "High_Observatory") continue;
                Vector3 slit = ruin.Rotation * Vector3.forward, floor = Vector3.up * FloorOf(ruin.Spec);
                SiteAt("observatory.relief", ruin.Position + ruin.Rotation * floor, slit);
                SiteAt("observatory.footplate", ruin.Position + ruin.Rotation * (floor + Vector3.back * 2.6f), slit);
                // On the earth behind the dome: the footplate itself is buried until the observatory is dug out.
                SiteAt("observatory.front", At((ruin.Position + ruin.Rotation * new Vector3(0, 0, -ruin.Spec.HalfZ - 6)).normalized), slit);
            }
            Site("spit", spit[1], Tangent(spit[1], spit[2]), Vector3.Cross(spit[1], Tangent(spit[1], spit[2])).normalized, 0, 0, Tangent(spit[1], spit[2]));

            // ---- Lakes, sea and the base.
            Site("lake.mountain", mountainLake[1], Tangent(mountainLake[1], mountainLake[2]), Vector3.Cross(mountainLake[1], Tangent(mountainLake[1], mountainLake[2])).normalized,
                MountainHalfWidth + 12, 0, -Vector3.Cross(mountainLake[1], Tangent(mountainLake[1], mountainLake[2])));
            Site("lake.spore", spit[0], Tangent(spit[0], spit[2]), Vector3.Cross(spit[0], Tangent(spit[0], spit[2])).normalized, 0, -6, Tangent(spit[0], spit[2]));
            Site("sea.beach", bay[0], Tangent(bay[0], bay[1]), Vector3.Cross(bay[0], Tangent(bay[0], bay[1])).normalized, 0, 0, Tangent(bay[0], bay[1]));
            SiteAt("orbit", Dir(30, 120) * R, Vector3.up);

            // ---- First cave right in front of the spawn (as on the earlier planets: walk forward and you are under rock),
            // descending 10 m along +Z to a chamber with copper, quartz and iron seams; ore outcrops round the base.
            Vector3 heading = Vector3.forward;
            const float descent = 10, tunnel = 2.8f;
            float caveLength = (descent + tunnel) * 2.8f;
            Vector3 previous = Vector3.zero;
            // The mouth lies 18 m ahead of the pole: the base area round the spawn stays level and solid.
            const float mouthAhead = 18;
            Vector3 mouth = Along(Pole, heading, Vector3.right, 0, mouthAhead);
            world.Sites.Add(new BakedWorld.Site { Name = "cave.first", Position = mouth * Surface(mouth), Rotation = Frame(mouth, heading) });
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f;
                Vector3 d = Along(Pole, heading, Vector3.right, 0, mouthAhead + caveLength * t);
                Vector3 point = d * (Surface(d) + Mathf.Lerp(tunnel, -descent, t));
                if (i > 0) world.Carves.Add(new BakedWorld.Carve { A = previous, B = point, Radius = tunnel, Kind = 0 });
                if (i == 4) world.Veins.Add(new BakedWorld.Vein { A = point - Vector3.right * tunnel, B = point - Vector3.right * tunnel, Radius = 1.2f, Material = MaterialId.CopperOre });
                previous = point;
            }
            world.Carves.Add(new BakedWorld.Carve { A = previous, B = previous, Radius = tunnel + 1.4f, Kind = 1 });
            world.Veins.Add(new BakedWorld.Vein { A = previous + Vector3.right * (tunnel + 1.4f), B = previous + Vector3.right * (tunnel + 1.4f), Radius = 1.2f, Material = MaterialId.Quartz });
            world.Veins.Add(new BakedWorld.Vein { A = previous - Vector3.right * (tunnel + 1.2f), B = previous - Vector3.right * (tunnel + 1.2f), Radius = 1.25f, Material = MaterialId.IronOre });
            (float x, float z, MaterialId m)[] outcrops =
            {
                (-30, 26, MaterialId.CopperOre), (24, -34, MaterialId.CopperOre), (-40, -18, MaterialId.IronOre), (38, 8, MaterialId.Quartz)
            };
            foreach (var (x, z, m) in outcrops)
            {
                Vector3 d = Along(Pole, Vector3.forward, Vector3.right, x, z);
                Vector3 a = d * (Surface(d) - 1.3f);
                world.Veins.Add(new BakedWorld.Vein { A = a, B = a + Vector3.ProjectOnPlane(Vector3.right, d).normalized * 3, Radius = 1.25f, Material = m });
            }

            // ---- Crystal cavern (the confetti mushroom) and the cave network.
            Vector3 crystal = CrystalPlace;
            float crystalCentre = Surface(crystal) - 15;
            world.Carves.Add(new BakedWorld.Carve { A = crystal * crystalCentre, B = crystal * crystalCentre, Radius = 4.6f, Kind = 2 });
            world.Carves.Add(new BakedWorld.Carve { A = crystal * (Surface(crystal) + 2), B = crystal * crystalCentre, Radius = 1.7f, Kind = 3 });
            world.Sites.Add(new BakedWorld.Site { Name = "crystal", Position = crystal * crystalCentre, Rotation = Frame(crystal, Vector3.forward) });
            AddCaves(world, Surface);

            // ---- Walking route round the planet along the belt (detour round the landing base).
            for (int i = 0; i < 720; i++)
            {
                float angle = i * .5f * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0);
                float fromPole = Arc(d, Pole);
                if (fromPole < 60)
                {
                    // Bend towards -Z (the harbour side) so the route passes the elevator, its ramp and the spawn.
                    float bend = 22 * (1 - Smooth(30, 60, fromPole));
                    d = Along(d, Vector3.back, Vector3.Cross(d, Vector3.back).normalized, 0, bend);
                }
                world.Route.Add(d);
            }
        }

        private Vector3 CrystalPlace => Dir(-35, 60);
        private const string WorkshopModel = "Harbor_Workshop";
        /// <summary>Metres the silt in a room stands above the earth outside, and the gap it keeps to walls and ceiling.</summary>
        private const float RoomSilt = 1, RoomGap = .35f;

        /// <summary>Floor height of the first room of a model (its ground line without a room).</summary>
        private static float FloorOf(in StructureSpec spec) => spec.Interior.Length > 0 ? Mathf.Max(0, spec.Interior[0].min.y) : 0;

        /// <summary>
        /// Earth in the rooms: the mound fills everything below its top, so only rooms that reach higher get a box of their
        /// own, up to a little above the earth outside.
        /// </summary>
        private static void FillRooms(BakedWorld world, in Ruin ruin)
        {
            foreach (var room in ruin.Spec.Interior)
            {
                float bottom = Mathf.Max(room.min.y, ruin.Spec.Bury - 1), top = Mathf.Min(room.max.y - RoomGap, ruin.Spec.Bury + RoomSilt);
                if (room.min.y > ruin.Spec.Bury || top < ruin.Spec.Bury + .3f) continue;
                world.Boxes.Add(RoomBox(ruin, new Vector3(room.center.x, (bottom + top) * .5f, room.center.z),
                    new Vector3(room.extents.x - RoomGap, (top - bottom) * .5f, room.extents.z - RoomGap), BoxKind.Solid, BoxMaterial.Field));
            }
        }

        private static BakedWorld.Box RoomBox(in Ruin ruin, Vector3 centre, Vector3 half, BoxKind kind, BoxMaterial material) => new BakedWorld.Box
        {
            Centre = ruin.Position + ruin.Rotation * centre, Rotation = ruin.Rotation, Half = half, Kind = kind, Material = material
        };

        /// <summary>
        /// The secret workshop at the foot of the third lock (#99): the door is closed by dry harbour silt with copper-green
        /// streaks, the room behind it stayed open with the patched model boat in it, and copper veins in the earth
        /// round the door give it away.
        /// </summary>
        private static void FillWorkshop(BakedWorld world, in Ruin ruin, Action<string, Vector3, Vector3> site, Func<Vector3, float, Vector3> at)
        {
            Vector3 position = ruin.Position, front = ruin.Rotation * Vector3.forward;
            Quaternion rotation = ruin.Rotation;
            Vector3 World(float x, float y, float z) => position + rotation * new Vector3(x, y, z);
            float face = ruin.Spec.HalfZ;
            Bounds room = ruin.Spec.Interior.Length > 0 ? ruin.Spec.Interior[0] : new Bounds(new Vector3(0, 1.6f, 0), new Vector3(5, 3, 4));
            site("workshop.portal", World(0, 0, face), front);
            site("workshop.front", at(World(0, 0, face + 6).normalized, 0), -front);
            site("workshop.boat", World(room.center.x, room.min.y + 1.4f, room.center.z), front);
            // The silt reaches 1.6 m into the building; the room is open behind it.
            float inner = face - 1.6f, outer = face + 2;
            Vector3 low = room.min + Vector3.one * .15f, high = room.max - Vector3.one * .15f;
            high.z = Mathf.Min(high.z, inner);
            world.Boxes.Add(RoomBox(ruin, new Vector3(0, 1.75f, (inner + outer) * .5f), new Vector3(2, 1.75f, (outer - inner) * .5f), BoxKind.Solid, BoxMaterial.Sediment));
            world.Boxes.Add(RoomBox(ruin, (low + high) * .5f, (high - low) * .5f, BoxKind.Air, BoxMaterial.Field));
            foreach (var (x0, y0, x1, y1) in WorkshopVeins)
                world.Veins.Add(new BakedWorld.Vein { A = World(x0, y0, face + 1), B = World(x1, y1, face + 1), Radius = .55f, Material = MaterialId.CopperOre });
        }

        private static readonly (float x0, float y0, float x1, float y1)[] WorkshopVeins =
            { (-4.2f, 3.2f, -2.6f, .2f), (3.9f, 3.1f, 2.4f, .4f), (-3.1f, 2.2f, -4.3f, -.2f), (4.3f, 1.6f, 3.0f, -.1f) };

        private Vector3 RandomDirection(int index, int salt)
        {
            float z = Hash(index, 0, 0, salt) * 2 - 1, a = Hash(index, 0, 0, salt + 100) * Mathf.PI * 2, ring = Mathf.Sqrt(Mathf.Max(0, 1 - z * z));
            return new Vector3(ring * Mathf.Cos(a), z, ring * Mathf.Sin(a));
        }

        /// <summary>
        /// Generator 2 of the coast planet: about 70 shallow galleries (twice as many as before), the crystal caverns,
        /// then the underworld (<see cref="UnderworldPlan"/>): about ten cave systems 40-90 m deep, eight domes
        /// 100-220 m deep (radius 14-25 m) on shafts, alien ruins, ore nests and the heart-view chamber. Everything keeps
        /// the exclusion zones (landing pole and elevator, belt, sea and lakes, the ruins).
        /// </summary>
        private void AddCaves(BakedWorld world, Func<Vector3, float> surface)
        {
            int galleries = Mathf.RoundToInt(R / 4.85f), caverns = Mathf.RoundToInt(R / 30);
            int placed = 0;
            bool Clear(Vector3 d, float margin)
            {
                if (Arc(d, Pole) < 110 || BeltDistance(d) < 20) return false;
                if (Sea(d) < margin || MountainLake(d) < margin || SporeLake(d) < margin) return false;
                foreach (var ruin in ruins) if (Arc(d, ruin.Direction) < CaveDistance) return false;
                return true;
            }
            for (int attempt = 0; placed < galleries && attempt < galleries * 10; attempt++)
            {
                Vector3 d = RandomDirection(attempt, 21);
                if (!Clear(d, 40)) continue;
                placed++;
                Vector3 tangent = Vector3.Cross(d, RandomDirection(attempt, 22)).normalized;
                float width = Mathf.Lerp(2.3f, 3.2f, Hash(attempt, 0, 0, 23));
                float target = Mathf.Lerp(9, 30, Hash(attempt, 0, 0, 24));
                bool blind = Hash(attempt, 0, 0, 25) < .3f;
                float depth = blind ? 6 : -width;
                Vector3 previous = d * (surface(d) - depth);
                if (!blind) world.Sites.Add(new BakedWorld.Site { Name = "cave.entrance", Position = d * surface(d), Rotation = Quaternion.LookRotation(tangent, d) });
                for (int segment = 0; segment < 7; segment++)
                {
                    float step = Mathf.Lerp(6, 9, Hash(attempt, segment, 0, 26));
                    float bend = (Hash(attempt, segment, 0, 27) - .5f) * .9f;
                    tangent = (Quaternion.AngleAxis(bend * Mathf.Rad2Deg, previous.normalized) * tangent).normalized;
                    depth = Mathf.Min(target, depth + step * .45f);
                    Vector3 along = (previous + tangent * step).normalized;
                    Vector3 next = along * (surface(along) - depth);
                    world.Carves.Add(new BakedWorld.Carve { A = previous, B = next, Radius = width, Kind = 0 });
                    tangent = Vector3.ProjectOnPlane(tangent, along).normalized;
                    previous = next;
                }
                world.Carves.Add(new BakedWorld.Carve { A = previous, B = previous, Radius = width + Mathf.Lerp(1.5f, 3f, Hash(attempt, 0, 0, 28)), Kind = 1 });
            }
            placed = 0;
            for (int attempt = 0; placed < caverns && attempt < caverns * 12; attempt++)
            {
                Vector3 d = RandomDirection(attempt, 31);
                if (!Clear(d, 10)) continue;
                placed++;
                float size = Mathf.Lerp(5, 7, Hash(attempt, 0, 0, 32));
                Vector3 centre = d * (surface(d) - Mathf.Lerp(22, 45, Hash(attempt, 0, 0, 33)));
                world.Carves.Add(new BakedWorld.Carve { A = centre, B = centre, Radius = size, Kind = 2 });
            }
            new UnderworldPlan
            {
                CoreRadius = EarthPlanetField.CoreRadiusFor(R), HeartRadius = EarthPlanetField.HeartRadiusFor(R),
                Systems = Mathf.RoundToInt(R / 34), Domes = Mathf.RoundToInt(R / 42),
                MidMin = EarthPlanetField.MidCaveMinDepth, MidMax = EarthPlanetField.MidCaveMaxDepth,
                DomeMin = EarthPlanetField.DomeMinDepth, DomeMax = EarthPlanetField.DomeMaxDepth, DomeRadiusMin = 14, DomeRadiusMax = 25,
                Surface = surface, Clear = Clear, Hash = Hash,
                // Deep features keep 180 m (30°) from the pole: the elevator platform is lowered along that axis.
                DeepClear = d => Arc(d, Pole) > 180,
                Carve = (a, b, r, k) => world.Carves.Add(new BakedWorld.Carve { A = a, B = b, Radius = r, Kind = k }),
                AirBox = (c, q, h) => world.Boxes.Add(new BakedWorld.Box { Centre = c, Rotation = q, Half = h, Kind = BoxKind.Air, Material = BoxMaterial.Field }),
                Vein = (a, b, r, m) => world.Veins.Add(new BakedWorld.Vein { A = a, B = b, Radius = r, Material = m }),
                Entrance = (d, forward) => world.Sites.Add(new BakedWorld.Site { Name = "cave.entrance", Position = d * surface(d),
                    Rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, d).normalized, d) }),
                Site = (name, p, q) => world.Sites.Add(new BakedWorld.Site { Name = name, Position = p, Rotation = q }),
            }.Build();
        }
    }
}
