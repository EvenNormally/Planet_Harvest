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
    /// * +Z side: the deep mountain lake between basalt walls (lock city at its narrow outlet, aqueduct, workshop under
    ///   the third lock), the watershed ridge, and the broad spore lake with copper mushroom groves, glow marsh shores,
    ///   a tongue of land and the high town with the observatory above it.
    /// </summary>
    public static class CoastWorldGenerator
    {
        /// <summary>
        /// 2: twice the galleries, the underworld tiers and the indestructible planet heart (generator 7).
        /// 3: heart 20 m, core shell 61 m, the heart-view chamber moved out with them (generator 8).
        /// </summary>
        public const int Version = 3;
        public const int DefaultSeed = 7219, DefaultRadius = 340, DefaultFaceSize = 640;
        public const string SeaName = "Meer", MountainLakeName = "Bergsee", SporeLakeName = "Sporensee";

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
        private readonly Vector3 highTown, highForward, highRight, alleyStart, observatory;
        private float seaRadius;

        public const float SeaLevel = 0, MountainLevel = 14, SporeLevel = 5;
        public const float PlateauHeight = 10, PlateauRadius = 92, PlateauBlend = 140;
        public const float BeltDryMargin = 55;
        public const float MountainHalfWidth = 26, ArmHalfWidth = 7, SporeHalfWidth = 38;
        /// <summary>Walkway levels of the three lock chambers (height above the radius), from the lake downwards.</summary>
        public static readonly float[] ChamberWalk = { 15, 11.5f, 8 };
        /// <summary>Workshop portal: beside the head block of the third chamber (x), facing downstream at z.</summary>
        public const float WorkshopX = -11, WorkshopZ = 44, StairRun = 9;
        /// <summary>Tops of the maintenance stair flights along the lock axis (9-m runs) and the lane level before/after each.</summary>
        public static readonly float[] LaneSteps = { 8, 23, 38, 52 };
        public static readonly float[] LaneLevels = { 15, 11.5f, 8, 4.5f, 1 };
        public const float ValleyFloor = -.5f, HighTownHeight = 14.4f, AlleyBottom = 5.4f;
        /// <summary>Observatory position on the high-town plateau (x right, z towards the tongue of land).</summary>
        public const float ObservatoryX = 3, ObservatoryZ = 18;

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
            observatory = Along(highTown, Tangent(highTown, spit[1]), Vector3.Cross(highTown, Tangent(highTown, spit[1])).normalized, 0, 13);
            highForward = Tangent(highTown, spit[1]);
            highRight = Vector3.Cross(highTown, highForward).normalized;
            alleyStart = Along(highTown, highForward, highRight, -7, 64);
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

        // ---------------------------------------------------------------- structure frames and pads

        private readonly struct Pad
        {
            public readonly Vector3 O, F, Rt;
            public readonly float X0, X1, Z0, Z1, H0, H1, Margin;
            public readonly bool Round;

            public Pad(Vector3 o, Vector3 f, Vector3 r, float x0, float x1, float z0, float z1, float h0, float h1, float margin, bool round = false)
            {
                O = o; F = f; Rt = r; X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; H0 = h0; H1 = h1; Margin = margin; Round = round;
            }
        }

        // Published once, fully built: Sample runs on worker threads (parallel chunk sampling), and the first callers race
        // to build the lists. Publishing the half-built list let other threads enumerate it while it was still filled
        // ("Collection was modified", BUGS_2026-12-02 B-22).
        private volatile List<Pad> pads;
        private List<(Vector3 o, Vector3 f, Vector3 r, Rect area)> dryZones;
        private readonly object padLock = new object();

        private void EnsurePads()
        {
            if (pads != null) return;
            lock (padLock)
            {
                if (pads != null) return;
                BuildPads(out var built, out var dry);
                dryZones = dry;
                pads = built;
            }
        }

        private void BuildPads(out List<Pad> pads, out List<(Vector3, Vector3, Vector3, Rect)> dryZones)
        {
            pads = new List<Pad>();
            dryZones = new List<(Vector3, Vector3, Vector3, Rect)>();
            // Landing plateau first: the harbour notch cuts into its edge.
            pads.Add(new Pad(Pole, Vector3.forward, Vector3.right, -PlateauRadius, PlateauRadius, -PlateauRadius, PlateauRadius,
                PlateauHeight, PlateauHeight, PlateauBlend - PlateauRadius, true));
            Vector3 o = Harbour, f = harbourForward, r = harbourRight;
            // Harbour terraces (quay 1 m, towers 3 m, old harbour 5 m) in a notch that opens towards the sea.
            pads.Add(new Pad(o, f, r, -34, 34, -12, 0, 1, 1, 4));
            pads.Add(new Pad(o, f, r, -30, 30, -42, -12, 3, 3, 3));
            pads.Add(new Pad(o, f, r, -27, 27, -80, -42, 5, 5, 4));
            pads.Add(new Pad(o, f, r, -16, 16, -100, -80, 5, PlateauHeight, 6));
            pads.Add(new Pad(o, f, r, -34, 34, .6f, 26, -6, -6, 2));
            // Lock staircase: trench floors of the three chambers, the maintenance lane, the arm walls and the valley.
            o = lockOrigin; f = lockForward; r = lockRight;
            for (int k = 0; k < 3; k++)
            {
                float z0 = 15 * k;
                pads.Add(new Pad(o, f, r, -5.6f, 5.6f, z0 - .5f, z0 + 14.5f, ChamberWalk[k] - 4.3f, ChamberWalk[k] - 4.3f, 0));
            }
            // Maintenance lane east of the chambers: a level per stair flight (tops at LaneSteps, 7 m runs).
            for (int i = 0; i <= LaneSteps.Length; i++)
            {
                float z0 = i == 0 ? -24 : LaneSteps[i - 1], z1 = i < LaneSteps.Length ? LaneSteps[i] : 63;
                pads.Add(new Pad(o, f, r, 5.4f, 12, z0, z1, LaneLevels[i], LaneLevels[i], 0));
            }
            pads.Add(new Pad(o, f, r, 5.4f, 12, 63, 70, LaneLevels[LaneLevels.Length - 1], ValleyFloor, 0));
            pads.Add(new Pad(o, f, r, 12, 22, -24, -4, ChamberWalk[0], ChamberWalk[0], 0));
            pads.Add(new Pad(o, f, r, 12, 22, 6, 18, ChamberWalk[1], ChamberWalk[1], 0));
            pads.Add(new Pad(o, f, r, -18, 5.4f, 44, 70, ValleyFloor, ValleyFloor, 0));
            // Niche for the workshop portal: the rock face steps back 1.8 m so the frame stands free in front of it.
            pads.Add(new Pad(o, f, r, WorkshopX - 4.5f, WorkshopX + 4.5f, WorkshopZ - 1.8f, WorkshopZ + 1, ValleyFloor, ValleyFloor, 0));
            pads.Add(new Pad(o, f, r, -18, 12, 70, 150, ValleyFloor, 24, 25));
            dryZones.Add((o, f, r, new Rect(-30, -.2f, 60, 200)));
            // High town: plateau, alley ramp down to the spore lake and a small landing at the shore.
            o = highTown; f = highForward; r = highRight;
            pads.Add(new Pad(o, f, r, -24, 24, -24, 24, HighTownHeight, HighTownHeight, 16, true));
            pads.Add(new Pad(o, f, r, -9, -5, 22, 43, HighTownHeight, AlleyBottom, 3));
            pads.Add(new Pad(o, f, r, -9, -5, 43, 72, AlleyBottom, AlleyBottom, 3));
        }

        /// <summary>Applies the pads in order; returns true if the point lies on a hard (zero-margin) pad.</summary>
        private float ApplyPads(Vector3 n, float h)
        {
            foreach (var pad in pads)
            {
                Vector2 l = Local(pad.O, pad.F, pad.Rt, n);
                float outside;
                if (pad.Round)
                    outside = Mathf.Max(0, l.magnitude - pad.X1);
                else
                {
                    float dx = Mathf.Max(pad.X0 - l.x, l.x - pad.X1, 0), dz = Mathf.Max(pad.Z0 - l.y, l.y - pad.Z1, 0);
                    outside = Mathf.Sqrt(dx * dx + dz * dz);
                }
                if (outside > pad.Margin + 1e-4f || (pad.Margin <= 0 && outside > 0)) continue;
                float target = pad.Round ? pad.H0 : Mathf.Lerp(pad.H0, pad.H1, Mathf.InverseLerp(pad.Z0, pad.Z1, l.y));
                float w = pad.Margin <= 0 ? 1 : 1 - Smooth(0, pad.Margin, outside);
                h = Mathf.Lerp(h, target, w);
            }
            return h;
        }

        private bool Dry(Vector3 n)
        {
            foreach (var (o, f, r, area) in dryZones)
                if (area.Contains(Local(o, f, r, n))) return true;
            return false;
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

        public void Sample(Vector3 n, out float height, out byte biome, out byte water)
        {
            EnsurePads();
            float h = Land(n);
            float sea = Sea(n);
            float cliffy = Smooth(-.05f, .25f, Fbm(n, 120, 31));
            // Cliffs east of the harbour, beaches round the sickle bay.
            Vector2 hl = Local(Harbour, harbourForward, harbourRight, n);
            if (Vector3.Dot(n, Harbour) > .2f && hl.x > 40 && hl.x < 220 && Mathf.Abs(hl.y) < 160) cliffy = Mathf.Max(cliffy, 1 - Smooth(160, 220, hl.x));
            if (PolyDistance(bay, n, out _) < 90) cliffy *= .15f;
            bool island = false;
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
            float lake = MountainLake(n);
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
            float spore = SporeLake(n);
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
            h = ApplyPads(n, h);
            // Water bodies: the basin a direction drains into (water shows where the ground is below its level).
            water = 0;
            if (sea < 70) water = 1;
            else if (lake < 45 && !Dry(n)) water = 2;
            else if (spore < 60) water = 3;
            if (water == 2) h = lake < 0 || Dry(n) ? h : Mathf.Max(h, MountainLevel + .4f);
            if (water == 3 && spore >= 0) h = Mathf.Max(h, SporeLevel + Mathf.Min(.3f, .02f + spore * .08f));
            height = h;
            biome = (byte)Biome(n, h, sea, lake, spore, island);
        }

        private Vector3[] mountainEntries;
        private Vector3[] MountainEntries => mountainEntries ??= new[]
        {
            Along(mountainLake[0], Tangent(mountainLake[0], mountainLake[1]), Vector3.Cross(mountainLake[0], Tangent(mountainLake[0], mountainLake[1])).normalized, 0, -30),
            Along(mountainLake[2], Tangent(mountainLake[2], mountainLake[3]), Vector3.Cross(mountainLake[2], Tangent(mountainLake[2], mountainLake[3])).normalized, -34, 0),
            Along(mountainLake[1], Tangent(mountainLake[1], mountainLake[2]), Vector3.Cross(mountainLake[1], Tangent(mountainLake[1], mountainLake[2])).normalized, 34, 0),
        };

        private SurfaceBiome Biome(Vector3 n, float h, float sea, float lake, float spore, bool island)
        {
            if (island) return SurfaceBiome.MushroomForest;
            if (sea < 0) return SurfaceBiome.Shore;
            if (sea < 14 && h < 3) return SurfaceBiome.Shore;
            if (Arc(n, Pole) < PlateauRadius) return SurfaceBiome.Meadow;
            if (lake < 0) return SurfaceBiome.Shore;
            if (lake < 22) return SurfaceBiome.RockField;
            if (spore < 0) return SurfaceBiome.Shore;
            if (spore < 26) return SurfaceBiome.GlowMarsh;
            if (spore < 110 && Arc(n, highTown) > 40) return SurfaceBiome.MushroomForest;
            if (Arc(n, highTown) < 40) return SurfaceBiome.Meadow;
            if (lake < 90) return SurfaceBiome.Highland;
            // Crystal steppe on the high ground between the landing plateau and the mountain lake.
            if (Arc(n, Dir(50, 45)) < 150) return SurfaceBiome.CrystalSteppe;
            float a = Fbm(n, 200, 61), b = Fbm(n, 170, 67), c = Fbm(n, 150, 71);
            if (h > 20) return SurfaceBiome.Highland;
            if (a > .3f) return SurfaceBiome.RockField;
            if (b > .3f) return SurfaceBiome.TentacleJungle;
            if (c > .32f) return SurfaceBiome.SporeFields;
            if (a < -.32f) return SurfaceBiome.CrystalSteppe;
            if (b < -.3f) return SurfaceBiome.MushroomForest;
            return SurfaceBiome.Meadow;
        }

        // ---------------------------------------------------------------- everything that is not a height

        public void Fill(BakedWorld world)
        {
            EnsurePads();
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
            void Site(string name, Vector3 o, Vector3 f, Vector3 r, float x, float y, float z, Vector3 look)
            {
                Vector3 d = Along(o, f, r, x, z);
                Vector3 forward = Vector3.ProjectOnPlane(look, d);
                world.Sites.Add(new BakedWorld.Site { Name = name, Position = d * (R + y), Rotation = Frame(d, forward) });
            }
            void Put(string group, string model, Vector3 o, Vector3 f, Vector3 r, float x, float y, float z, float yaw, float scale = 1)
            {
                Vector3 d = Along(o, f, r, x, z);
                Vector3 forward = Vector3.ProjectOnPlane(Quaternion.AngleAxis(yaw, o) * f, d).normalized;
                world.Structures.Add(new BakedWorld.Structure
                {
                    Model = model, Position = d * (R + y), Rotation = Frame(d, forward), Scale = scale, Group = group
                });
            }

            // ---- Harbour city (towers, quays, rings, old harbour, ship hull, store houses).
            Vector3 o = Harbour, f = harbourForward, r = harbourRight;
            const string Harb = "Hafenstadt";
            for (int i = -3; i <= 3; i++)
                if (i != 0) Put(Harb, "Harbor_QuayStraight", o, f, r, i * 8, 1, -3, 0);
            Put(Harb, "Harbor_QuayStairs", o, f, r, 0, 1, -3, 0);
            Put(Harb, "Harbor_QuayCorner", o, f, r, -31, 1, -3, -90);
            Put(Harb, "Harbor_QuayCorner", o, f, r, 31, 1, -3, 0);
            Put(Harb, "Harbor_TowerA", o, f, r, -8, 3, -24, 0);
            Put(Harb, "Harbor_TowerB", o, f, r, 9, 3, -33, 0);
            Put(Harb, "Harbor_Steps", o, f, r, 0, 1, -8, 180);
            Put(Harb, "Harbor_Steps", o, f, r, 18, 3, -38, 180);
            Put(Harb, "Harbor_RingWall", o, f, r, -27, 1, -16, 90);
            Put(Harb, "Harbor_RingWall", o, f, r, 27, 1, -20, -90);
            Put(Harb, "Harbor_OldPier", o, f, r, -16, 5, -50, 0);
            Put(Harb, "Harbor_OldPier", o, f, r, 4, 5, -56, 0);
            Put(Harb, "Harbor_ShipHull", o, f, r, 16, 5, -62, 70);
            Put(Harb, "Harbor_Warehouse", o, f, r, -17, 5, -68, 180);
            Put(Harb, "Harbor_WarehouseSmall", o, f, r, -5, 5, -74, 180);
            Put(Harb, "Harbor_WarehouseSmall", o, f, r, 22, 1, -8, -90);
            Put(Harb, "Harbor_Bollard", o, f, r, -12, 1, -1, 0);
            Put(Harb, "Harbor_Bollard", o, f, r, 12, 1, -1, 0);
            Put(Harb, "Harbor_Crates", o, f, r, 15, 1, -9, 30);
            Put(Harb, "Harbor_Crates", o, f, r, -20, 5, -60, 10);
            Site("harbour.quay", o, f, r, 3.5f, 1, -6, f);
            Site("harbour.lowerQuay", o, f, r, 0, -1.5f, -1, f);
            Site("harbour.towers", o, f, r, 0, 3, -30, f);

            // ---- Lock city.
            o = lockOrigin; f = lockForward; r = lockRight;
            const string Lock = "Schleusenstadt";
            // Chamber k: walkway y0, centre z = 15k + 7; its downstream gate at chamber-local (0, -4, 7.5).
            for (int k = 0; k < 3; k++)
            {
                Put(Lock, "Lock_Chamber", o, f, r, 0, ChamberWalk[k], 15 * k + 7, 0);
                Put(Lock, "Lock_Gate", o, f, r, 0, ChamberWalk[k] - 4, 15 * k + 14.5f, 0);
            }
            Put(Lock, "Lock_Portal", o, f, r, 0, ChamberWalk[0] - 4, 0, 0);
            for (int i = 0; i < LaneSteps.Length; i++)
                Put(Lock, "Lock_MaintenanceStair", o, f, r, 9, LaneLevels[i + 1], LaneSteps[i] + StairRun, 180);
            Put(Lock, "Lock_MaintenancePath", o, f, r, 9, ChamberWalk[0], -10, 0);
            Put(Lock, "Lock_MaintenancePath", o, f, r, 9, ChamberWalk[0], -4, 0);
            const float wx = WorkshopX, wz = WorkshopZ;
            Put(Lock, "Lock_WorkshopPortal", o, f, r, wx, ValleyFloor, wz, 0);
            Put(Lock, "Lock_Workbench", o, f, r, wx - 1.4f, ValleyFloor, wz - 7.5f, 90);
            Put(Lock, "Lock_StoneTub", o, f, r, wx - 1.4f, ValleyFloor + .95f, wz - 7.5f, 90);
            Put(Lock, "Lock_ModelBoat", o, f, r, wx - 1.4f, ValleyFloor + .95f + .43f, wz - 7.5f, 75);
            Put(Lock, "Lock_ToolRack", o, f, r, wx + 2.9f, ValleyFloor, wz - 8.5f, -90);
            Put(Lock, "Lock_Shelf", o, f, r, wx, ValleyFloor, wz - 10.6f, 0);
            Put(Lock, "High_TerraceHouse", o, f, r, 15.5f, ChamberWalk[0], -14, -90);
            Put(Lock, "High_TerraceHouseB", o, f, r, 15.5f, ChamberWalk[1], 12, -90);
            // Aqueduct across the narrow arm: intact span from the west bank, a broken half and pier stubs.
            Vector3 arm = Along(o, f, r, 0, -26);
            Vector3 armForward = Tangent(arm, Along(o, f, r, 0, 0));
            Vector3 armRight = Vector3.Cross(arm, armForward).normalized;
            Put(Lock, "Lock_AqueductSpan", arm, armRight, -armForward, 0, MountainLevel + 8, -15, 0);
            Put(Lock, "Lock_AqueductSpan", arm, armRight, -armForward, 0, MountainLevel + 8, -5, 0);
            Put(Lock, "Lock_AqueductBroken", arm, armRight, -armForward, 0, MountainLevel + 8, 5, 0);
            Put(Lock, "Lock_AqueductPier", arm, armRight, -armForward, 0, MountainLevel + 8, 4, 0);
            Site("locks.third", o, f, r, 0, ChamberWalk[2], 37, f);
            Site("locks.view", o, f, r, 9, ChamberWalk[2], 30, f);
            Site("workshop.portal", o, f, r, WorkshopX, ValleyFloor, WorkshopZ, f);
            Site("workshop.front", o, f, r, WorkshopX, ValleyFloor, WorkshopZ + 5, -f);
            Site("workshop.boat", o, f, r, WorkshopX - 1.4f, ValleyFloor + .95f + .43f, WorkshopZ - 7.5f, f);
            Site("pump", o, f, r, 9, ChamberWalk[0], -20, -f);
            // Sediment plug in the workshop portal and the room behind it (under the third lock chamber).
            {
                Vector3 up = o;
                Vector3 plug = Along(o, f, r, WorkshopX, WorkshopZ - 1.25f);
                Vector3 room = Along(o, f, r, WorkshopX, WorkshopZ - 6.8f);
                world.Boxes.Add(new BakedWorld.Box { Centre = plug * (R + ValleyFloor + 1.85f), Rotation = Frame(plug, Vector3.ProjectOnPlane(f, plug)),
                    Half = new Vector3(1.95f, 1.85f, 1.35f), Kind = BoxKind.Solid, Material = BoxMaterial.Sediment });
                world.Boxes.Add(new BakedWorld.Box { Centre = room * (R + ValleyFloor + 1.5f), Rotation = Frame(room, Vector3.ProjectOnPlane(f, room)),
                    Half = new Vector3(3.3f, 1.5f, 4.2f), Kind = BoxKind.Air, Material = BoxMaterial.Field });
                // Copper-green veins on the cliff face round the portal give the workshop away.
                (float x0, float y0, float x1, float y1)[] veins = { (-4.2f, 3.6f, -2.6f, .2f), (3.9f, 3.4f, 2.4f, .4f), (-3.1f, 2.2f, -4.3f, -.2f), (4.3f, 1.6f, 3.0f, -.1f) };
                foreach (var (x0, y0, x1, y1) in veins)
                {
                    Vector3 a = Along(o, f, r, WorkshopX + x0, WorkshopZ - 2f), b = Along(o, f, r, WorkshopX + x1, WorkshopZ - 2f);
                    world.Veins.Add(new BakedWorld.Vein { A = a * (R + ValleyFloor + y0), B = b * (R + ValleyFloor + y1), Radius = .55f, Material = MaterialId.CopperOre });
                }
            }

            // ---- High town.
            o = highTown; f = highForward; r = highRight;
            const string High = "Hochstadt";
            Put(High, "High_Observatory", o, f, r, ObservatoryX, HighTownHeight, ObservatoryZ, 0);
            Put(High, "High_ReliefFrame", o, f, r, ObservatoryX, HighTownHeight, ObservatoryZ, 0);
            Put(High, "High_CisternCourt", o, f, r, 0, HighTownHeight, -6, 0);
            Put(High, "High_TerraceHouse", o, f, r, 13, HighTownHeight, -10, -90);
            Put(High, "High_TerraceHouseB", o, f, r, -14, HighTownHeight, -12, 90);
            Put(High, "High_TerraceHouse", o, f, r, 11, HighTownHeight, 6, -90);
            Put(High, "High_Lookout", o, f, r, -7, HighTownHeight, 18.6f, 0);
            Put(High, "High_Wall", o, f, r, 0, HighTownHeight, -21, 0);
            // Alley: stair flights from the lake shore up to the lookout (3 m per 7 m).
            for (int i = 0; i < 3; i++)
                Put(High, "High_StairAlley", o, f, r, -7, AlleyBottom + 3 * i, 43 - 7 * i, 180);
            Site("hightown.alley", o, f, r, -7, AlleyBottom, 62, -f);
            Site("hightown.lookout", o, f, r, -7, HighTownHeight, 18.6f, f);
            Site("observatory.footplate", o, f, r, ObservatoryX, HighTownHeight, ObservatoryZ - 2.6f, f);
            Site("observatory.relief", o, f, r, ObservatoryX, HighTownHeight, ObservatoryZ, f);
            Site("spit", spit[1], Tangent(spit[1], spit[2]), Vector3.Cross(spit[1], Tangent(spit[1], spit[2])).normalized, 0, SporeLevel + 5, 0, Tangent(spit[1], spit[2]));

            // ---- Lakes, sea and the base.
            Site("lake.mountain", mountainLake[1], Tangent(mountainLake[1], mountainLake[2]), Vector3.Cross(mountainLake[1], Tangent(mountainLake[1], mountainLake[2])).normalized,
                MountainHalfWidth + 12, MountainLevel + 2, 0, -Vector3.Cross(mountainLake[1], Tangent(mountainLake[1], mountainLake[2])));
            Site("lake.spore", spit[0], Tangent(spit[0], spit[2]), Vector3.Cross(spit[0], Tangent(spit[0], spit[2])).normalized, 0, SporeLevel + 1, -6, Tangent(spit[0], spit[2]));
            Site("sea.beach", bay[0], Tangent(bay[0], bay[1]), Vector3.Cross(bay[0], Tangent(bay[0], bay[1])).normalized, 0, 1, 0, Tangent(bay[0], bay[1]));
            Site("orbit", Dir(30, 120), Vector3.up, Vector3.right, 0, 0, 0, Vector3.up);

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
            Vector3 crystal = Dir(-35, 60);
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

        /// <summary>
        /// Generator 2 of the coast planet: about 70 shallow galleries (twice as many as before), the crystal caverns,
        /// then the underworld (<see cref="UnderworldPlan"/>): about ten cave systems 40-90 m deep, eight domes
        /// 100-220 m deep (radius 14-25 m) on shafts, alien ruins, ore nests and the heart-view chamber. Everything keeps
        /// the exclusion zones (landing pole and elevator, belt, sea and lakes, harbour, lock and high town).
        /// </summary>
        private void AddCaves(BakedWorld world, Func<Vector3, float> surface)
        {
            int galleries = Mathf.RoundToInt(R / 4.85f), caverns = Mathf.RoundToInt(R / 30);
            int placed = 0;
            bool Clear(Vector3 d, float margin)
            {
                if (Arc(d, Pole) < 110 || BeltDistance(d) < 20) return false;
                if (Sea(d) < margin || MountainLake(d) < margin || SporeLake(d) < margin) return false;
                if (Arc(d, Harbour) < 120 || Arc(d, lockOrigin) < 110 || Arc(d, highTown) < 90) return false;
                return true;
            }
            Vector3 Random(int index, int salt)
            {
                float z = Hash(index, 0, 0, salt) * 2 - 1, a = Hash(index, 0, 0, salt + 100) * Mathf.PI * 2, ring = Mathf.Sqrt(Mathf.Max(0, 1 - z * z));
                return new Vector3(ring * Mathf.Cos(a), z, ring * Mathf.Sin(a));
            }
            for (int attempt = 0; placed < galleries && attempt < galleries * 10; attempt++)
            {
                Vector3 d = Random(attempt, 21);
                if (!Clear(d, 40)) continue;
                placed++;
                Vector3 tangent = Vector3.Cross(d, Random(attempt, 22)).normalized;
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
                Vector3 d = Random(attempt, 31);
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
