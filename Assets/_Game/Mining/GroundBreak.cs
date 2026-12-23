using System;
using PlanetHarvest.Player;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>How mined ground comes apart. The numbers travel in <see cref="BreakNote"/>: append only.</summary>
    public enum BreakStyle : byte
    {
        /// <summary>No special tool known (robots, drones): the ground crumbles and falls.</summary>
        Crumble = 0,
        /// <summary>Hand drill, laser pick, drill glove: shards pop off towards the user and fall.</summary>
        Shards = 1,
        /// <summary>Suction trunk, twin rotor: lumps come loose and stream into the nozzle.</summary>
        Suction = 2,
        /// <summary>Plasma drill: glowing pieces that cool down while they fall.</summary>
        Plasma = 3,
        /// <summary>Dynamite: glowing pieces thrown outwards from the blast.</summary>
        Blast = 4,
        /// <summary>Resonance fork: the face trembles, then bursts into slices.</summary>
        Resonance = 5,
        /// <summary>Plasma lash: slabs with a glowing seam slide off.</summary>
        Slabs = 6,
        /// <summary>Gravity grapple: the plug rises as a cloud and flies to the user.</summary>
        Lift = 7,
        /// <summary>Phase splitter: cells dissolve along the path into light.</summary>
        Dissolve = 8,
        /// <summary>Nanite swarm: cells are eaten away bite by bite.</summary>
        Nanites = 9,
        /// <summary>Singularity: lumps spiral into the core.</summary>
        Vortex = 10,
        /// <summary>Leviathan: lumps spiral into the maw.</summary>
        Maw = 11,
        /// <summary>Giant drill: spoil runs along the spiral to the back.</summary>
        Auger = 12,
        /// <summary>Bucket wheel: lumps ride round with the wheel and drop at the boom.</summary>
        Wheel = 13,
        /// <summary>Crystal crawler: moves like <see cref="Dissolve"/>, in the accent colour of the crawler.</summary>
        Crystal = 14
    }

    /// <summary>
    /// What breaks the ground: style and geometry in planet-local cell units, and about how many cells it will take
    /// (<see cref="Cells"/>, 0 = unknown), from which follow how many of them get a piece and how large it is.
    /// </summary>
    public readonly struct BreakSource
    {
        public readonly BreakStyle Style;
        /// <summary>Nozzle, maw, eye of the user, middle of the blast, hub or tip of the drill, by style.</summary>
        public readonly Vector3 Focus;
        /// <summary>Unit direction of the cut or axis of the rotation, by style.</summary>
        public readonly Vector3 Axis;
        /// <summary>Reach of the cut or radius of drill and wheel (cells).</summary>
        public readonly float Radius;
        public readonly int Cells;

        public BreakSource(BreakStyle style, Vector3 focus, Vector3 axis = default, float radius = 0, int cells = 0)
        {
            Style = style;
            Focus = focus;
            Axis = axis;
            Radius = radius;
            Cells = cells;
        }

        public BreakSource For(int cells) => new BreakSource(Style, Focus, Axis, Radius, cells);

        internal bool Same(in BreakSource other) =>
            Style == other.Style && Radius == other.Radius && Cells == other.Cells && Focus == other.Focus && Axis == other.Axis;
    }

    /// <summary>An excavation that knows how its ground comes apart (optional next to <see cref="IExcavation"/>).</summary>
    public interface IBreaksGround
    {
        BreakSource Break { get; }
    }

    /// <summary>
    /// What a guest is told about a break of the host, next to the mined cells of the same update: every incoming cell in
    /// the box breaks in this style. Effect only; a missing or wrong note changes nothing but the look.
    /// </summary>
    [Serializable]
    public struct BreakNote
    {
        public int style, cells;
        public Vector3 focus, axis;
        public float radius;
        public Vector3Int min, max;

        public bool Holds(Vector3Int cell) => cell.x >= min.x && cell.y >= min.y && cell.z >= min.z &&
            cell.x <= max.x && cell.y <= max.y && cell.z <= max.z;

        public BreakSource Source => new BreakSource((BreakStyle)style, focus, axis, radius, cells);

        /// <summary>False for values no host sends (packets are checked before use).</summary>
        public bool Valid => style >= 0 && style < GroundBreak.Styles && cells >= 0 && Finite(focus) && Finite(axis) &&
            axis.sqrMagnitude < 1.1f && radius >= 0 && radius < 1000;

        private static bool Finite(Vector3 v)
        {
            float sum = v.x + v.y + v.z;
            return !float.IsNaN(sum) && !float.IsInfinity(sum);
        }
    }

    /// <summary>One flying lump; its whole way follows from these values and its age (<see cref="GroundBreak.Pose"/>).</summary>
    public struct BreakPiece
    {
        public BreakStyle Style;
        public MaterialId Material;
        public uint Seed;
        public Vector3 Start, Focus, Axis, Up;
        /// <summary>Reach or wheel radius, edge length at the start, metres it can fall before it lands (all in cells).</summary>
        public float Radius, Size, Drop;
        /// <summary>Seconds it still sits in its place, and seconds until it is gone (the delay included).</summary>
        public float Delay, Life;
    }

    public struct BreakPose
    {
        public Vector3 Position, Scale;
        public Quaternion Turn;
        /// <summary>Strength of the glow (0 … 1), coloured by <see cref="GroundBreak.Glow"/>.</summary>
        public float Heat;
    }

    /// <summary>
    /// Look of mined ground (pure logic, no Unity objects): which cells of a break get a piece, and where a piece is at any
    /// age. A piece starts at the place of its cell, so it fills the hole for the first instant, then leaves in the way
    /// of its tool and ends at size zero. Everything follows from the cell and the source; "down" is always towards the
    /// planet's centre, the origin of these coordinates.
    /// </summary>
    public static class GroundBreak
    {
        public const int Styles = (int)BreakStyle.Crystal + 1;
        /// <summary>Breaks smaller than this get several smaller pieces per cell (at most <see cref="MostPerCell"/>).</summary>
        public const int FewCells = 48, MostPerCell = 4;
        /// <summary>Largest piece of a sampled break (cells).</summary>
        public const float LargestPiece = 2.4f;
        /// <summary>Fall of the pieces (m/s²) and how far one falls if nothing is known about the ground below.</summary>
        public const float Gravity = 9.81f, FreeDrop = 6;
        /// <summary>No piece lives longer (s).</summary>
        public const float LongestLife = 2.4f;

        /// <summary>Pieces one break may have; machines that cut several times a second get fewer.</summary>
        public static int PieceCap(BreakStyle style)
        {
            switch (style)
            {
                case BreakStyle.Auger:
                case BreakStyle.Wheel: return 80;
                case BreakStyle.Maw: return 180;
                default: return 220;
            }
        }

        public static BreakStyle StyleOf(MiningTool tool)
        {
            switch (tool)
            {
                case MiningTool.SuctionTrunk:
                case MiningTool.TwinRotorDrill: return BreakStyle.Suction;
                case MiningTool.PlasmaDrill: return BreakStyle.Plasma;
                case MiningTool.ResonanceFork: return BreakStyle.Resonance;
                case MiningTool.PlasmaLash: return BreakStyle.Slabs;
                case MiningTool.GravityGrapple: return BreakStyle.Lift;
                case MiningTool.PhaseSplitter: return BreakStyle.Dissolve;
                case MiningTool.NaniteSwarm: return BreakStyle.Nanites;
                case MiningTool.SingularityLauncher: return BreakStyle.Vortex;
                default: return BreakStyle.Shards;
            }
        }

        /// <summary>Styles whose pieces end in <see cref="BreakSource.Focus"/>.</summary>
        public static bool EndsAtFocus(BreakStyle style) => style == BreakStyle.Suction || style == BreakStyle.Lift ||
            style == BreakStyle.Vortex || style == BreakStyle.Maw;

        // ------------------------------------------------------------------ sampling

        /// <summary>Share of the cells that get a piece (1 for small breaks).</summary>
        public static float Share(in BreakSource source) => Mathf.Min(1, PieceCap(source.Style) / (float)Mathf.Max(1, source.Cells));

        public static int PerCell(in BreakSource source) =>
            source.Cells <= 0 ? 1 : Mathf.Clamp(FewCells / source.Cells, 1, MostPerCell);

        /// <summary>Edge length of a piece (cells): together they fill about the volume of the hole.</summary>
        public static float PieceSize(in BreakSource source)
        {
            float share = Share(source);
            return share < 1 ? Mathf.Min(LargestPiece, Mathf.Pow(1 / share, 1 / 3f)) : Mathf.Pow(PerCell(source), -1 / 3f);
        }

        /// <summary>The same cells of a break get a piece on every machine and in every run.</summary>
        public static bool Sampled(Vector3Int cell, in BreakSource source)
        {
            float share = Share(source);
            return share >= 1 || Random(Seed(cell), 0) < share;
        }

        public static uint Seed(Vector3Int cell)
        {
            unchecked
            {
                return Mix((uint)cell.x * 73856093u ^ (uint)cell.y * 19349663u ^ (uint)cell.z * 83492791u);
            }
        }

        private static uint Mix(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>Random number <paramref name="index"/> of a seed, 0 … 1 (1 excluded).</summary>
        private static float Random(uint seed, uint index)
        {
            unchecked { return (Mix(seed + index * 0x9e3779b9u) >> 8) * (1f / 16777216f); }
        }

        /// <summary>Vector with each part between -1 and 1.</summary>
        private static Vector3 Spread(uint seed, uint index) => new Vector3(Random(seed, index) * 2 - 1,
            Random(seed, index + 1) * 2 - 1, Random(seed, index + 2) * 2 - 1);

        // ------------------------------------------------------------------ a piece

        /// <summary>Piece <paramref name="index"/> (0 … <see cref="PerCell"/> - 1) of a cell.</summary>
        public static BreakPiece Create(Vector3Int cell, MaterialId material, in BreakSource source, int index)
        {
            uint seed;
            unchecked { seed = Mix(Seed(cell) + (uint)index * 0x51ed270bu + 1); }
            float r = Random(seed, 1);
            Vector3 centre = (Vector3)cell + Vector3.one * .5f;
            if (PerCell(source) > 1) centre += Spread(seed, 2) * .26f;
            var piece = new BreakPiece
            {
                Style = source.Style, Material = material, Seed = seed, Start = centre, Focus = source.Focus, Axis = source.Axis,
                Up = RadialGravity.Up(centre, Vector3.zero), Radius = source.Radius, Drop = FreeDrop,
                Size = PieceSize(source) * Mathf.Lerp(.85f, 1.1f, Random(seed, 5))
            };
            if (piece.Axis.sqrMagnitude < 1e-6f) piece.Axis = piece.Up;
            float away = Vector3.Distance(centre, source.Focus), reach = Mathf.Max(1, source.Radius);
            float moves;
            switch (source.Style)
            {
                case BreakStyle.Shards: piece.Delay = r * .05f; moves = .9f + .4f * r; break;
                case BreakStyle.Suction: piece.Delay = .04f + r * .1f; moves = .3f + Mathf.Min(.5f, away * .06f); break;
                case BreakStyle.Plasma: piece.Delay = r * .1f; moves = 1.1f + .5f * r; break;
                case BreakStyle.Blast: piece.Delay = 0; moves = 1.2f + .8f * r; break;
                case BreakStyle.Resonance: piece.Delay = .16f + r * .1f; moves = .8f + .4f * r; break;
                case BreakStyle.Slabs: piece.Delay = r * .15f; moves = 1.1f + .5f * r; break;
                case BreakStyle.Lift: piece.Delay = r * .1f; moves = 1 + Mathf.Min(.5f, away * .03f); break;
                case BreakStyle.Dissolve:
                case BreakStyle.Crystal:
                    // The front runs along the path.
                    piece.Delay = .45f * Mathf.Clamp01(Mathf.Abs(Vector3.Dot(centre - source.Focus, piece.Axis)) / reach) + r * .06f;
                    moves = .5f + .35f * r;
                    break;
                case BreakStyle.Nanites: piece.Delay = 0; moves = .45f + .3f * r; break;
                case BreakStyle.Vortex: piece.Delay = .3f * Mathf.Clamp01(away / reach); moves = .75f + .35f * r; break;
                case BreakStyle.Maw: piece.Delay = .15f * Mathf.Clamp01(away / reach); moves = .5f + .3f * r; break;
                case BreakStyle.Auger: piece.Delay = r * .05f; moves = 1.1f + .5f * r; break;
                case BreakStyle.Wheel: piece.Delay = r * .05f; moves = 2 + .3f * r; break;
                default: piece.Delay = r * .18f; moves = .9f + .6f * r; break;
            }
            piece.Life = Mathf.Min(LongestLife, piece.Delay + moves);
            return piece;
        }

        /// <summary>Place, turn, size and glow of a piece at <paramref name="age"/> seconds. From its life on the size is zero.</summary>
        public static BreakPose Pose(in BreakPiece piece, float age)
        {
            float time = Mathf.Clamp(age, 0, piece.Life), moved = Mathf.Max(0, time - piece.Delay);
            float k = Mathf.Clamp01(moved / Mathf.Max(1e-3f, piece.Life - piece.Delay));
            uint seed = piece.Seed;
            float r = Random(seed, 10), s = Random(seed, 11);
            Vector3 up = piece.Up, spread = Spread(seed, 12);
            var pose = new BreakPose { Position = piece.Start, Scale = Vector3.one };
            // Share of the way from which the piece shrinks away, and how fast it tumbles (degrees per second).
            float fade = .7f, spin = 120 + 240 * r;
            switch (piece.Style)
            {
                case BreakStyle.Shards:
                    pose.Position = Fly(piece, Towards(piece) * (1 + 1.2f * r) + up * (.6f + s) + spread * .9f, moved);
                    spin = 360 + 360 * r;
                    break;
                case BreakStyle.Suction:
                {
                    float pull = k * k;
                    Vector3 side = Vector3.Cross(piece.Focus - piece.Start, spread);
                    side = side.sqrMagnitude > 1e-6f ? side.normalized : up;
                    pose.Position = Vector3.Lerp(piece.Start, piece.Focus, pull) + side * (.45f * r * Mathf.Sin(k * Mathf.PI));
                    pose.Scale = Vector3.one * Mathf.Lerp(1, .2f, pull);
                    fade = .9f;
                    spin = 500;
                    break;
                }
                case BreakStyle.Plasma:
                    pose.Position = Fly(piece, Towards(piece) * (1 + 1.5f * r) + up * (.5f + s) + spread * .8f, moved);
                    pose.Heat = Mathf.Exp(-3 * k);
                    break;
                case BreakStyle.Blast:
                {
                    Vector3 away = piece.Start - piece.Focus;
                    away = away.sqrMagnitude > 1e-4f ? away.normalized : up;
                    // A sphere in the ground opens upwards: the walls hold the rest, so every piece also gets lift.
                    pose.Position = Fly(piece, away * (5 + 7 * r) + up * (4 + 5 * s) + spread * 1.5f, moved);
                    pose.Heat = Mathf.Exp(-4 * k);
                    spin = 400 + 400 * r;
                    break;
                }
                case BreakStyle.Resonance:
                    if (moved <= 0)
                    {
                        pose.Position += spread * (.07f * Mathf.Sin(time * 115 + r * 6.28f));
                        pose.Heat = .25f;
                    }
                    else
                    {
                        pose.Position = Fly(piece, Towards(piece) * (2 + 2 * r) + up * (.4f + s) + spread * 1.4f, moved);
                        float cut = Mathf.Clamp01(moved * 9);
                        pose.Scale = Vector3.Lerp(Vector3.one, new Vector3(1.25f, .36f, 1.25f), cut);
                        pose.Heat = .25f * (1 - cut);
                    }
                    break;
                case BreakStyle.Slabs:
                {
                    Vector3 side = Vector3.Cross(piece.Axis, up);
                    if (Vector3.Dot(side, piece.Start - piece.Focus) > 0) side = -side;
                    pose.Position = Fly(piece, side * (.6f + .6f * r) + spread * .2f, moved);
                    pose.Scale = new Vector3(1.25f, .55f, 1.25f);
                    pose.Heat = Mathf.Exp(-2.5f * time / piece.Life);
                    spin = 30 + 50 * r;
                    break;
                }
                case BreakStyle.Lift:
                {
                    float rise = Mathf.SmoothStep(0, 1, k / .4f), fly = Mathf.Clamp01((k - .4f) / .6f);
                    fly *= fly;
                    Vector3 cloud = piece.Start + (up * (1.4f + 1.4f * r) + spread * .6f) * rise;
                    pose.Position = Vector3.Lerp(cloud, piece.Focus, fly);
                    pose.Scale = Vector3.one * Mathf.Lerp(1, .2f, fly);
                    pose.Heat = .3f * rise;
                    fade = .92f;
                    break;
                }
                case BreakStyle.Dissolve:
                case BreakStyle.Crystal:
                    pose.Position += up * ((.8f + .9f * r) * k * k) + spread * (.3f * Mathf.Sin(k * Mathf.PI * .5f));
                    pose.Scale = Vector3.one * Mathf.Lerp(1, .15f, Mathf.Sqrt(k));
                    pose.Heat = Mathf.Clamp01(.15f + k * 3);
                    fade = .6f;
                    break;
                case BreakStyle.Nanites:
                {
                    // Eaten in five bites, crawling a little towards the head of the swarm.
                    float bites = k * 5, whole = Mathf.Floor(bites);
                    pose.Scale = Vector3.one * (1 - Mathf.Min(5, whole + Mathf.SmoothStep(0, 1, (bites - whole) * 2)) * .18f);
                    pose.Position += Towards(piece) * (.3f * k) + spread * (.05f * Mathf.Sin(time * 40 + r * 6.28f));
                    pose.Heat = .2f + .5f * k;
                    fade = .8f;
                    spin = 20;
                    break;
                }
                case BreakStyle.Vortex:
                case BreakStyle.Maw:
                {
                    float pull = Mathf.Pow(k, 1.7f);
                    var turn = Quaternion.AngleAxis((piece.Style == BreakStyle.Maw ? 220 : 400) * pull, piece.Axis);
                    pose.Position = piece.Focus + turn * ((piece.Start - piece.Focus) * (1 - pull));
                    pose.Scale = Vector3.one * Mathf.Lerp(1, .25f, pull);
                    pose.Heat = piece.Style == BreakStyle.Vortex ? pull : .4f * pull;
                    fade = .94f;
                    spin = 400;
                    break;
                }
                case BreakStyle.Auger:
                {
                    Split(piece, out Vector3 along, out Vector3 arm);
                    // Out to the rim of the spiral, then round and back with it.
                    float radius = Mathf.Lerp(arm.magnitude, Mathf.Max(1, piece.Radius) * Mathf.Lerp(.82f, .95f, s), Mathf.Clamp01(k * 4));
                    pose.Position = piece.Focus + along - piece.Axis * (piece.Radius * 2.2f * k) +
                        Quaternion.AngleAxis(330 * k, piece.Axis) * (arm.normalized * radius);
                    fade = .8f;
                    break;
                }
                case BreakStyle.Wheel:
                    pose.Position = Ride(piece, k, moved);
                    fade = WheelShare;
                    spin = 0;
                    break;
                default:
                    pose.Position = Fly(piece, up * (.2f + .6f * s) + spread * .7f, moved);
                    break;
            }
            float shown = age >= piece.Life ? 0 : 1 - Mathf.SmoothStep(0, 1, (k - fade) / (1 - fade));
            pose.Scale *= piece.Size * shown;
            Vector3 axis = Spread(seed, 15);
            pose.Turn = Quaternion.AngleAxis(spin * moved, axis.sqrMagnitude > 1e-4f ? axis.normalized : up) *
                (piece.Style == BreakStyle.Slabs ? Quaternion.FromToRotation(Vector3.up, up) : Quaternion.Euler(axis * 180));
            return pose;
        }

        private static Vector3 Towards(in BreakPiece piece)
        {
            Vector3 way = piece.Focus - piece.Start;
            return way.sqrMagnitude > 1e-6f ? way.normalized : piece.Up;
        }

        /// <summary>Thrown with <paramref name="velocity"/>, pulled to the planet's centre; it lands after <see cref="BreakPiece.Drop"/>, hops once and lies.</summary>
        private static Vector3 Fly(in BreakPiece piece, Vector3 velocity, float time)
        {
            float rise = Vector3.Dot(velocity, piece.Up), slide = time, height;
            Vector3 side = velocity - piece.Up * rise;
            float land = (rise + Mathf.Sqrt(rise * rise + 2 * Gravity * Mathf.Max(0, piece.Drop))) / Gravity;
            land = Mathf.Max(0, land);
            if (time <= land) height = rise * time - .5f * Gravity * time * time;
            else
            {
                float after = time - land, hop = .28f * Mathf.Max(0, Gravity * land - rise);
                slide = land + (1 - Mathf.Exp(-7 * after)) / 7;
                height = -piece.Drop + Mathf.Max(0, hop * after - .5f * Gravity * after * after);
            }
            return piece.Start + side * slide + piece.Up * height;
        }

        /// <summary>Place of the piece relative to the focus: along the axis, and the arm across it (never zero).</summary>
        private static void Split(in BreakPiece piece, out Vector3 along, out Vector3 arm)
        {
            Vector3 offset = piece.Start - piece.Focus;
            along = piece.Axis * Vector3.Dot(offset, piece.Axis);
            arm = offset - along;
            if (arm.sqrMagnitude > 1e-4f) return;
            arm = Vector3.Cross(piece.Axis, Mathf.Abs(piece.Axis.y) < .9f ? Vector3.up : Vector3.right).normalized * .01f;
        }

        /// <summary>Share of its time a lump rides on the bucket wheel before it drops.</summary>
        private const float WheelShare = .62f;

        /// <summary>
        /// Round with the wheel at the pace of the model, then onto the boom behind the hub. The axis is up × heading, the
        /// way the model turns and its buckets open: down at the front, up at the back.
        /// </summary>
        private static Vector3 Ride(in BreakPiece piece, float k, float moved)
        {
            Split(piece, out Vector3 along, out Vector3 arm);
            float radius = Mathf.Max(1, piece.Radius);
            Vector3 top = Vector3.ProjectOnPlane(piece.Up, piece.Axis);
            top = top.sqrMagnitude > 1e-4f ? top.normalized : arm.normalized;
            float ride = Mathf.Min(moved, WheelShare * (piece.Life - piece.Delay));
            Vector3 place = Quaternion.AngleAxis(Vehicles.BucketWheelRig.SpinDegreesPerSecond * ride, piece.Axis) *
                (arm.normalized * Mathf.Lerp(arm.magnitude, radius * .97f, Mathf.Clamp01(ride * 3)));
            if (k > WheelShare)
            {
                float drop = (k - WheelShare) / (1 - WheelShare);
                Vector3 back = Vector3.Cross(top, piece.Axis), boom = back * (radius * .55f) + top * (radius * .2f);
                place = Vector3.Lerp(place, boom, Mathf.SmoothStep(0, 1, drop));
                along *= 1 - .6f * drop;
            }
            return piece.Focus + along + place;
        }

        // ------------------------------------------------------------------ marks before the break

        /// <summary>
        /// Slot for a mark at <paramref name="distance"/> when only the nearest ones are kept: the next free one, else that of
        /// the farthest mark if the new one is nearer, else -1. Slots before <paramref name="first"/> are never given away.
        /// </summary>
        public static int NearestSlot(float[] distances, int first, int count, float distance)
        {
            if (count < distances.Length) return count;
            int farthest = -1;
            for (int i = first; i < count; i++)
                if (distances[i] > distance && (farthest < 0 || distances[i] > distances[farthest])) farthest = i;
            return farthest;
        }

        // ------------------------------------------------------------------ colours

        /// <summary>Colour of a piece: the material's (same table as <see cref="MiningDebris"/>), ores with lumps of their host rock.</summary>
        public static Color Colour(MaterialId material, uint seed)
        {
            Color colour = Base(material);
            if (material != MaterialId.Stone && material != MaterialId.Soil && Random(seed, 20) < .4f)
                colour = Color.Lerp(colour, new Color(.45f, .38f, .45f), .75f);
            float light = Mathf.Lerp(.72f, 1.08f, Random(seed, 21));
            return new Color(colour.r * light, colour.g * light, colour.b * light);
        }

        private static Color Base(MaterialId material)
        {
            switch (material)
            {
                case MaterialId.Soil: return new Color(.80f, .47f, .25f);
                case MaterialId.IronOre: return new Color(1f, .62f, .14f);
                case MaterialId.CopperOre: return new Color(.20f, .86f, .88f);
                case MaterialId.Quartz:
                case MaterialId.Crystal: return new Color(.97f, .42f, .86f);
                case MaterialId.Gold: return new Color(1f, .80f, .22f);
                case MaterialId.Titanium: return new Color(.80f, .86f, .95f);
                case MaterialId.AlienAlloy: return new Color(.45f, 1f, .80f);
                case MaterialId.CoreMaterial: return new Color(1f, .45f, .12f);
                default: return new Color(.69f, .57f, .62f);
            }
        }

        /// <summary>
        /// The one accent of the alien vehicles as their models carry it: "glow_pink" in Tools/Blender/fahrzeuge/f06_mass.py and
        /// "glow_orange" in f07_form.py. The marks of the crawler in EarthTerrain.shader (BreakMarks) use the same pink.
        /// </summary>
        public static readonly Color32 CrawlerAccent = new Color32(0xFF, 0x4F, 0xC8, 0xFF), LeviathanAccent = new Color32(0xFF, 0x7A, 0x1A, 0xFF);
        /// <summary>Strength of the glow in a vehicle's accent.</summary>
        private const float AccentGlow = 2.2f;

        /// <summary>Glow in an accent colour: linear, as the shader takes it.</summary>
        private static Color Glowing(Color accent)
        {
            Color light = accent.linear;
            return new Color(light.r * AccentGlow, light.g * AccentGlow, light.b * AccentGlow);
        }

        /// <summary>Colour of the glow at full heat (alien tools and vehicles: their accent colour); above 1 so it blooms.</summary>
        public static Color Glow(BreakStyle style)
        {
            switch (style)
            {
                case BreakStyle.Plasma:
                case BreakStyle.Blast: return new Color(2.4f, .95f, .25f);
                case BreakStyle.Resonance: return new Color(.3f, .98f, .94f);
                case BreakStyle.Slabs: return new Color(2.2f, .6f, 1.7f);
                case BreakStyle.Lift: return new Color(.9f, .6f, 1.4f);
                case BreakStyle.Dissolve: return new Color(.75f, 1.8f, 1.3f);
                case BreakStyle.Nanites: return new Color(1.2f, 1.5f, .45f);
                case BreakStyle.Vortex: return new Color(1.1f, .7f, 1.9f);
                case BreakStyle.Maw: return Glowing(LeviathanAccent);
                case BreakStyle.Crystal: return Glowing(CrawlerAccent);
                default: return Color.black;
            }
        }
    }
}
