using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>One part of a vehicle model at rest, in the vehicle frame (+z = forward, +y = up, metres).</summary>
    public readonly struct AssemblyPart
    {
        public readonly string Name;
        /// <summary>Index of the part it hangs on (always smaller than its own), -1 for a root.</summary>
        public readonly int Parent;
        /// <summary>Box of the part's own mesh, without its children.</summary>
        public readonly Bounds Bounds;
        /// <summary>Belongs to an upgrade stage: a new vehicle does not have it.</summary>
        public readonly bool Stage;

        public AssemblyPart(string name, int parent, Bounds bounds, bool stage)
        {
            Name = name; Parent = parent; Bounds = bounds; Stage = stage;
        }
    }

    /// <summary>How a part gets to its place.</summary>
    public enum AssemblyStyle
    {
        /// <summary>The chassis: rises out of the field under the vehicle, pulled by the crane (bay) or all drones (outside).</summary>
        Base,
        /// <summary>Rises out of a parts field and is brought round the vehicle by a tractor beam or a drone.</summary>
        Carried,
        /// <summary>Small part that slides out of the part it hangs on.</summary>
        Slide,
        /// <summary>Small part on something too thin to hide it: grows in a beam just outside and moves in.</summary>
        Glide,
        /// <summary>Upgrade part: never shown.</summary>
        Never
    }

    /// <summary>Where and with what a vehicle is built (<see cref="AssemblyPlan"/>).</summary>
    public struct AssemblySite
    {
        /// <summary>Inside the hall (crane, arms, turntable, parts lift) or in the zone in front of it (drones).</summary>
        public bool Bay;
        /// <summary>Middle of the parts field on the ground (vehicle frame) and the largest part it takes (x, z).</summary>
        public Vector3 Source;
        public Vector2 Pad;
        /// <summary>Half extents (x, z) of the marked zone with its posts: parts go round it. Zero in the bay.</summary>
        public Vector2 Zone;
        /// <summary>Vehicle size the drone orbits use.</summary>
        public Vector3 Size;
        /// <summary>Highest point a part may reach on its way (metres).</summary>
        public float Ceiling;
        /// <summary>Build drones (0 in the bay) and the number of loads the parts are gathered into (as far as they go together).</summary>
        public int Drones, Loads;
        /// <summary>Most loads that are carried (the largest ones); the time per load follows from it.</summary>
        public int Carried;

        /// <summary>The bay of the workshop hall.</summary>
        public static AssemblySite InBay() => new AssemblySite
        {
            Bay = true, Source = Buildings.WorkshopLayout.ToVehicle(Buildings.WorkshopLayout.LiftSocket),
            // The vehicle's x runs along the hall's z.
            Pad = new Vector2(Buildings.WorkshopLayout.LiftField.y, Buildings.WorkshopLayout.LiftField.x),
            Ceiling = 3.5f, Loads = 9, Carried = 4
        };

        /// <summary>
        /// The zone in front of the hall. <paramref name="source"/> = parts field in front of the gate
        /// (<see cref="DefaultSource"/> while the workshop's place is not known).
        /// </summary>
        public static AssemblySite Outside(Vector2 footprint, Vector3 size, int drones, float seconds, Vector3 source) => new AssemblySite
        {
            Source = source, Pad = new Vector2(6, 4.4f), Size = size, Ceiling = float.MaxValue, Drones = Math.Max(1, drones),
            Zone = new Vector2(footprint.x * .5f + 1.3f, footprint.y * .5f + 1.3f),
            Loads = Mathf.Clamp(6 + Mathf.RoundToInt(seconds / 5.5f), 10, 22), Carried = Mathf.Clamp(Mathf.RoundToInt(seconds * .34f), 4, 30)
        };

        /// <summary>Parts field on the apron of the nearest assembly zone (hall frame: 2.6 m in front of the gate).</summary>
        public static Vector3 DefaultSource(Vector2 footprint) => new Vector3(0, 0, -(footprint.y * .5f + 4.4f));
    }

    /// <summary>Pose of a part on its way: a turn about the up axis and a scale round <see cref="Pivot"/>, then a shift.</summary>
    public struct AssemblyPose
    {
        public bool Shown;
        public Vector3 Pivot, Offset;
        public float Yaw, Scale;

        /// <summary>Where a point of the resting vehicle is now (vehicle frame).</summary>
        public Vector3 Apply(Vector3 point) => Pivot + Offset + Quaternion.AngleAxis(Yaw, Vector3.up) * ((point - Pivot) * Scale);
    }

    /// <summary>One load (parts fitted together) at a moment.</summary>
    public struct AssemblyLoad
    {
        /// <summary>It is brought by a carrier and is above the ground, but not yet in its place.</summary>
        public bool Hanging;
        public bool Carried;
        /// <summary>Drone that brings it (outside) and welding arm that works on it (bay).</summary>
        public int Drone, Arm;
        public Vector3 Centre, Half, Normal;
        /// <summary>Weld seam that glows now and how strongly (0 … 1).</summary>
        public Vector3 Seam;
        public float Weld;
    }

    /// <summary>An opening in the ground that parts rise out of (frame of the building place: it does not turn with the turntable).</summary>
    public struct AssemblyField
    {
        public Vector3 Centre;
        public Vector2 Size;
        /// <summary>0 closed … 1 open.</summary>
        public float Open;
    }

    /// <summary>
    /// Assembly of a vehicle as a pure function of the order's progress, without scene objects: load, join and small
    /// corrections of the progress show the same picture on every machine. From the part list it gathers parts that lie
    /// together into loads, orders them (a part never before the one it hangs on, then from the ground up), spreads them over
    /// the time and gives each a way that goes round what already stands.
    /// <para>Course: blueprint and scan to <see cref="AssemblyPhases.ChassisStart"/>, chassis to <see cref="BaseEnd"/>, loads
    /// to <see cref="FitEnd"/>, test run (<see cref="AssemblyTest"/>) and parked pose before the release.</para>
    /// </summary>
    public sealed class AssemblyPlan
    {
        public const float BaseStart = AssemblyPhases.ChassisStart, BaseEnd = .25f, FitEnd = .80f;
        /// <summary>The chassis hangs clear of the ground: the drones let go, the posts of the zone lower it.</summary>
        public const float DroneOff = BaseStart + .65f * (BaseEnd - BaseStart);
        /// <summary>Shares of a carried load's window: out of the ground, round the vehicle, seated; the rest is welding.</summary>
        public const float Rise = .18f, Travel = .64f, Seat = .86f;
        /// <summary>Window of a small load, start of the next load after a carried or small one (in windows of a carried load).</summary>
        private const float SmallWindow = .5f, CarriedStep = .4f, SmallStep = .12f, DroneReturn = .75f;
        /// <summary>Loads from this share of the vehicle's largest side on are carried.</summary>
        private const float CarryShare = .2f;
        /// <summary>Height of a drone's middle above the load it carries (metres).</summary>
        public const float Sling = 2.2f;
        /// <summary>Room in the bay in front of the vehicle's origin up to the gate, and half width from which nothing goes round (metres).</summary>
        private const float BayFront = 4.05f, BayWide = 1.6f;
        /// <summary>Largest swing of the turntable (degrees); long vehicles turn less.</summary>
        public const float MaxTurn = 35;

        private struct Load
        {
            public int[] Parts;
            public int Drone, Arm;
            public bool Carried, Framed;
            public float Start, End, Yaw, Dock;
            public Vector3 Seat, Half, Normal, Buried, Lifted, A, B, C;
            public float First, Second, Third;
        }

        private sealed class Group
        {
            public readonly List<int> Parts = new List<int>();
            public Bounds Box;
            public Vector3 Normal;
            public int Depth, Order;
            public bool Inside, Carried;
            public float Start, End;
            public int Drone;
        }

        private readonly AssemblyPart[] parts;
        private readonly AssemblySite site;
        private readonly AssemblyStyle[] styles;
        private readonly float[] starts, ends;
        private readonly int[] loadOf, parents;
        private readonly Vector3[] shifts;
        private readonly Load[] loads;
        private readonly int[][] trips;
        private readonly float turnLimit;

        public int Parts => parts.Length;
        /// <summary>Loads after the chassis.</summary>
        public int Loads => loads.Length;
        /// <summary>The chassis part, -1 without parts.</summary>
        public int Root { get; }
        public int Drones => site.Drones;
        /// <summary>Box of everything a new vehicle has (vehicle frame).</summary>
        public Bounds Box { get; }
        /// <summary>Box of the chassis at its place.</summary>
        public Bounds RootBox { get; }
        public AssemblyPart Part(int part) => parts[part];
        public AssemblyStyle Style(int part) => styles[part];
        /// <summary>Progress at which a part starts to appear and at which it is fitted (above 1 for upgrade parts).</summary>
        public float Start(int part) => starts[part];
        public float End(int part) => ends[part];
        /// <summary>Load of a part, -1 for the chassis and upgrade parts.</summary>
        public int LoadOf(int part) => loadOf[part];
        public float LoadStart(int load) => loads[load].Start;
        public float LoadEnd(int load) => loads[load].End;

        public AssemblyPlan(IReadOnlyList<AssemblyPart> list, in AssemblySite place)
        {
            site = place;
            int count = list != null ? list.Count : 0;
            parts = new AssemblyPart[count];
            styles = new AssemblyStyle[count];
            starts = new float[count];
            ends = new float[count];
            loadOf = new int[count];
            parents = new int[count];
            shifts = new Vector3[count];
            var depth = new int[count];
            Root = -1;
            for (int i = 0; i < count; i++)
            {
                parts[i] = list[i];
                loadOf[i] = -1;
                bool below = parts[i].Parent >= 0 && parts[i].Parent < i;
                parents[i] = below ? parts[i].Parent : -1;
                bool never = parts[i].Stage || (below && styles[parts[i].Parent] == AssemblyStyle.Never);
                styles[i] = never ? AssemblyStyle.Never : AssemblyStyle.Slide;
                if (never) { starts[i] = ends[i] = 2; continue; }
                if (!below && (Root < 0 || Volume(parts[i].Bounds) > Volume(parts[Root].Bounds))) Root = i;
            }
            loads = Array.Empty<Load>();
            trips = new int[Math.Max(0, site.Drones)][];
            for (int d = 0; d < trips.Length; d++) trips[d] = Array.Empty<int>();
            if (Root < 0) return;

            var box = parts[Root].Bounds;
            for (int i = 0; i < count; i++)
            {
                if (styles[i] == AssemblyStyle.Never) continue;
                box.Encapsulate(parts[i].Bounds);
                // A second root counts as hanging on the chassis.
                if (parents[i] < 0 && i != Root) parents[i] = Root;
            }
            for (int i = 0; i < count; i++)
                for (int up = parents[i]; up >= 0 && depth[i] <= count; up = parents[up]) depth[i]++;
            Box = box;
            RootBox = parts[Root].Bounds;
            styles[Root] = AssemblyStyle.Base;
            starts[Root] = BaseStart;
            ends[Root] = BaseEnd;
            turnLimit = site.Bay ? TurnLimit(box) : 0;

            var groups = Gather(depth);
            Schedule(groups);
            loads = new Load[groups.Count];
            for (int g = 0; g < groups.Count; g++) loads[g] = Route(groups[g], g, depth);
            for (int d = 0; d < trips.Length; d++)
            {
                var mine = new List<int>();
                for (int g = 0; g < loads.Length; g++) if (loads[g].Carried && loads[g].Drone == d) mine.Add(g);
                trips[d] = mine.ToArray();
            }
        }

        // ------------------------------------------------------------------ building the plan

        private static float Volume(Bounds b) => b.size.x * b.size.y * b.size.z;

        /// <summary>
        /// Side of its parent a part sits on, as the direction it comes from (one of ±x, ±y, ±z).
        /// <paramref name="inside"/>: it sits within the parent.
        /// </summary>
        private Vector3 Side(int part, out bool inside)
        {
            Bounds own = parts[part].Bounds, on = parts[parents[part]].Bounds;
            Vector3 from = own.center - on.center, half = on.extents;
            float x = from.x / Mathf.Max(.02f, half.x), y = from.y / Mathf.Max(.02f, half.y), z = from.z / Mathf.Max(.02f, half.z);
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y), az = Mathf.Abs(z);
            inside = Mathf.Max(ax, Mathf.Max(ay, az)) < .5f;
            if (inside) return Vector3.up;
            if (ax >= ay && ax >= az) return x > 0 ? Vector3.right : Vector3.left;
            if (ay >= az) return y > 0 ? Vector3.up : Vector3.down;
            return z > 0 ? Vector3.forward : Vector3.back;
        }

        /// <summary>Extent of a half box along a main axis.</summary>
        private static float Along(Vector3 half, Vector3 axis) =>
            Mathf.Abs(half.x * axis.x) + Mathf.Abs(half.y * axis.y) + Mathf.Abs(half.z * axis.z);

        /// <summary>Joins parts of the same depth and side, the closest first, until the wanted number of loads is left.</summary>
        private List<Group> Gather(int[] depth)
        {
            var groups = new List<Group>();
            for (int i = 0; i < parts.Length; i++)
            {
                if (i == Root || styles[i] == AssemblyStyle.Never) continue;
                var group = new Group { Box = parts[i].Bounds, Normal = Side(i, out bool inside), Depth = depth[i], Order = i, Inside = inside };
                group.Parts.Add(i);
                groups.Add(group);
            }
            float largest = Mathf.Max(Box.size.x, Mathf.Max(Box.size.y, Box.size.z));
            Vector2 most = site.Bay ? site.Pad : Vector2.one * (largest * .5f);
            while (groups.Count > Math.Max(1, site.Loads))
            {
                int first = -1, second = -1;
                float best = float.MaxValue;
                for (int a = 0; a < groups.Count; a++)
                    for (int b = a + 1; b < groups.Count; b++)
                    {
                        if (groups[a].Depth != groups[b].Depth || groups[a].Normal != groups[b].Normal || groups[a].Inside != groups[b].Inside) continue;
                        var joined = groups[a].Box;
                        joined.Encapsulate(groups[b].Box);
                        if (joined.size.x > most.x || joined.size.z > most.y) continue;
                        float size = joined.size.sqrMagnitude;
                        if (size >= best) continue;
                        best = size;
                        first = a;
                        second = b;
                    }
                if (first < 0) break;
                groups[first].Parts.AddRange(groups[second].Parts);
                groups[first].Box.Encapsulate(groups[second].Box);
                groups.RemoveAt(second);
            }

            Group biggest = null;
            bool any = false;
            foreach (var group in groups)
            {
                if (group.Inside || group.Normal.y < 0) continue;
                group.Carried = group.Box.size.magnitude >= largest * CarryShare;
                any |= group.Carried;
                if (biggest == null || group.Box.size.sqrMagnitude > biggest.Box.size.sqrMagnitude) biggest = group;
            }
            if (!any && biggest != null) biggest.Carried = true;
            // Only the largest are carried, so that each has time to be seen.
            for (int rest = groups.Count; rest > 0; rest--)
            {
                int carried = 0;
                Group least = null;
                foreach (var group in groups)
                {
                    if (!group.Carried) continue;
                    carried++;
                    if (least == null || group.Box.size.sqrMagnitude < least.Box.size.sqrMagnitude) least = group;
                }
                if (carried <= Math.Max(1, site.Carried)) break;
                least.Carried = false;
            }
            groups.Sort((a, b) =>
            {
                int by = a.Depth.CompareTo(b.Depth);
                if (by == 0) by = a.Box.center.y.CompareTo(b.Box.center.y);
                return by != 0 ? by : a.Order.CompareTo(b.Order);
            });
            for (int g = 0; g < groups.Count; g++) groups[g].Order = g;
            return groups;
        }

        /// <summary>
        /// Start and end of every load: as early as its parents stand, a drone is free and the load before it is on its way.
        /// Somewhere a load is always being fitted. Afterwards the list is in the order of the starts.
        /// </summary>
        private void Schedule(List<Group> groups)
        {
            if (groups.Count == 0) return;
            var owner = new Group[parts.Length];
            foreach (var group in groups) foreach (int part in group.Parts) owner[part] = group;
            int drones = Math.Max(1, site.Drones);
            var free = new float[drones];
            float back = Mathf.Clamp((drones - 1) * CarriedStep - .05f, .2f, DroneReturn);
            var open = new List<Group>(groups);
            groups.Clear();
            float last = 0, total = 0;
            while (open.Count > 0)
            {
                Group next = null;
                float when = 0;
                int by = 0;
                foreach (var group in open)
                {
                    float start = last;
                    bool ready = true;
                    foreach (int part in group.Parts)
                    {
                        var on = owner[parents[part]];
                        if (on == null) continue;
                        if (on.End <= 0) { ready = false; break; }
                        start = Mathf.Max(start, on.End);
                    }
                    if (!ready) continue;
                    int drone = 0;
                    if (group.Carried && !site.Bay)
                    {
                        for (int d = 1; d < drones; d++) if (free[d] < free[drone]) drone = d;
                        start = Mathf.Max(start, free[drone]);
                    }
                    if (next != null && start >= when - 1e-5f) continue;
                    next = group;
                    when = start;
                    by = drone;
                }
                next.Start = when;
                next.End = when + (next.Carried ? 1 : SmallWindow);
                next.Drone = by;
                if (next.Carried && !site.Bay) free[by] = next.End + back;
                last = when + (next.Carried ? CarriedStep : SmallStep);
                total = Mathf.Max(total, next.End);
                open.Remove(next);
                groups.Add(next);
            }
            foreach (var group in groups)
            {
                group.Start = Mathf.Lerp(BaseEnd, FitEnd, group.Start / total);
                group.End = Mathf.Lerp(BaseEnd, FitEnd, group.End / total);
            }
        }

        /// <summary>Everything that may already stand when a load of this depth arrives, without the load itself.</summary>
        private Bounds Standing(Group group, int[] depth)
        {
            var box = RootBox;
            for (int i = 0; i < parts.Length; i++)
                if (styles[i] != AssemblyStyle.Never && depth[i] <= group.Depth && !group.Parts.Contains(i)) box.Encapsulate(parts[i].Bounds);
            return box;
        }

        private Load Route(Group group, int index, int[] depth)
        {
            Vector3 seat = group.Box.center, half = group.Box.extents, side = group.Normal;
            var load = new Load
            {
                Parts = group.Parts.ToArray(), Start = group.Start, End = group.End, Carried = group.Carried, Drone = group.Drone,
                Seat = seat, Half = half, Arm = seat.x > .1f ? 0 : seat.x < -.1f ? 1 : index & 1
            };
            int members = load.Parts.Length;
            float window = load.End - load.Start;
            for (int m = 0; m < members; m++)
            {
                int part = load.Parts[m];
                loadOf[part] = index;
                if (load.Carried)
                {
                    styles[part] = AssemblyStyle.Carried;
                    starts[part] = load.Start;
                    ends[part] = load.End;
                    continue;
                }
                // Small parts follow each other within the window of their load.
                float late = members > 1 ? .45f * m / (members - 1) : 0, length = members > 1 ? .55f : 1;
                starts[part] = load.Start + late * window;
                ends[part] = m == members - 1 ? load.End : load.Start + (late + length) * window;
                Vector3 own = Side(part, out bool inside);
                float thick = Along(parts[part].Bounds.extents, own), room = Along(parts[parents[part]].Bounds.extents, own);
                bool hides = inside || own.y < 0 || room >= 2 * thick;
                styles[part] = hides ? AssemblyStyle.Slide : AssemblyStyle.Glide;
                shifts[part] = hides ? own * -Mathf.Min(2 * thick + .02f, room + thick) : own * (thick + .12f * Box.size.magnitude);
            }
            load.Normal = side;
            if (!load.Carried) return load;

            var stands = Standing(group, depth);
            float gap = site.Bay ? .2f : .6f, lift = site.Bay ? .25f : .8f;
            bool straight = 2 * half.x <= site.Pad.x && 2 * half.z <= site.Pad.y, across = 2 * half.z <= site.Pad.x && 2 * half.x <= site.Pad.y;
            load.Framed = straight || across;
            bool pad = site.Bay || load.Framed;
            // A long piece has no room between the vehicle's tail and the hall: it comes from above.
            if (!pad && side == Vector3.back) side = Vector3.up;
            if (side == Vector3.forward)
            {
                // Outside, front parts have a field of their own: the way round the vehicle would be too long. In the bay
                // they come over the vehicle where the gate or a wide body leaves no room for the way round.
                if (!site.Bay) pad = false;
                else if (stands.max.z + 2 * half.z + gap > BayFront || stands.extents.x > BayWide) side = Vector3.up;
            }
            load.Normal = side;

            float hand = side.x != 0 ? Mathf.Sign(side.x) : seat.x >= 0 ? 1 : -1;
            float lane = hand > 0 ? Mathf.Max(stands.max.x, site.Zone.x) + half.x + gap : Mathf.Min(stands.min.x, -site.Zone.x) - half.x - gap;
            float ahead = Mathf.Max(stands.max.z, site.Zone.y) + half.z + gap, behind = Mathf.Min(stands.min.z, -site.Zone.y) - half.z - gap;
            if (side.x != 0) load.Dock = Mathf.Abs(lane - seat.x);
            else if (side == Vector3.up)
                load.Dock = Mathf.Max(.15f, Mathf.Min(Mathf.Max(stands.max.y + half.y + gap, seat.y + .3f), site.Ceiling - half.y) - seat.y);
            else load.Dock = Mathf.Max(.15f, side.z > 0 ? ahead - seat.z : seat.z - behind);
            load.C = seat + side * load.Dock;

            Vector3 from = pad ? site.Source
                : side == Vector3.up ? new Vector3(lane + hand * .5f, 0, seat.z)
                : new Vector3(load.C.x, 0, load.C.z);
            load.Buried = new Vector3(from.x, from.y - half.y - .15f, from.z);
            float high = from.y + half.y + lift;
            if (side != Vector3.up) high = Mathf.Max(high, seat.y);
            load.Lifted = new Vector3(from.x, Mathf.Max(from.y + half.y + .1f, Mathf.Min(high, site.Ceiling - half.y)), from.z);
            if (pad && side.x != 0)
            {
                load.A = new Vector3(lane, load.C.y, from.z);
                load.B = Vector3.Lerp(load.A, load.C, .5f);
            }
            else if (pad && side == Vector3.forward)
            {
                load.A = new Vector3(lane, load.C.y, from.z);
                load.B = new Vector3(lane, load.C.y, load.C.z);
            }
            else if (side == Vector3.up)
            {
                load.A = new Vector3(from.x, load.C.y, from.z);
                load.B = Vector3.Lerp(load.A, load.C, .5f);
            }
            else
            {
                load.A = Vector3.Lerp(load.Lifted, load.C, 1f / 3);
                load.B = Vector3.Lerp(load.Lifted, load.C, 2f / 3);
            }
            load.First = Vector3.Distance(load.Lifted, load.A);
            load.Second = Vector3.Distance(load.A, load.B);
            load.Third = Vector3.Distance(load.B, load.C);
            // Pieces that only fit the field across turn on their way; the others arrive slightly turned.
            load.Yaw = pad && !straight && across ? 90 : (index & 1) == 0 ? 1 : -1;
            if (load.Yaw != 90) load.Yaw *= site.Bay ? 10 : pad ? 22 : 8;
            return load;
        }

        /// <summary>Largest swing (degrees) that keeps a vehicle in the bay between arms and gate.</summary>
        private static float TurnLimit(Bounds box)
        {
            float x = Mathf.Max(Mathf.Abs(box.min.x), Mathf.Abs(box.max.x)), z = Mathf.Max(Mathf.Abs(box.min.z), Mathf.Abs(box.max.z));
            for (float angle = MaxTurn; angle > 0; angle -= 1)
            {
                float c = Mathf.Cos(angle * Mathf.Deg2Rad), s = Mathf.Sin(angle * Mathf.Deg2Rad);
                if (x * c + z * s <= 2.35f && z * c + x * s <= 3.6f) return angle;
            }
            return 0;
        }

        // ------------------------------------------------------------------ the picture at a progress

        /// <summary>Turntable angle (degrees about up): shows the arms one flank after the other, 0 before and after the loads.</summary>
        public float Turn(float progress)
        {
            float t = (Clean(progress) - BaseEnd) / (FitEnd - BaseEnd);
            if (t <= 0 || t >= 1) return 0;
            return turnLimit * Mathf.Sin(2 * Mathf.PI * t) * Smooth(Mathf.Min(t, 1 - t) * 6);
        }

        /// <summary>Height of the chassis above its place (negative while it is in the ground).</summary>
        public float RootHeight(float progress)
        {
            float t = (Clean(progress) - BaseStart) / (BaseEnd - BaseStart), above = site.Bay ? .3f : .8f;
            float deep = -(RootBox.max.y + .2f);
            if (t < .65f) return Mathf.Lerp(deep, above, Smooth(t / .65f));
            return Mathf.Lerp(above, 0, Smooth((t - .65f) / .27f));
        }

        /// <summary>Pose of a part. Continuous in the progress; before its start and for upgrade parts it is not shown.</summary>
        public AssemblyPose Pose(int part, float progress)
        {
            float p = Clean(progress);
            var pose = new AssemblyPose { Scale = 1, Pivot = parts[part].Bounds.center, Shown = p > starts[part] && styles[part] != AssemblyStyle.Never };
            if (p >= ends[part]) return pose;
            float t = (p - starts[part]) / (ends[part] - starts[part]);
            switch (styles[part])
            {
                case AssemblyStyle.Base:
                    pose.Offset = Vector3.up * RootHeight(p);
                    break;
                case AssemblyStyle.Carried:
                    ref var load = ref loads[loadOf[part]];
                    pose.Pivot = load.Seat;
                    pose.Offset = Centre(load, p, out pose.Yaw) - load.Seat;
                    break;
                case AssemblyStyle.Slide:
                    pose.Offset = shifts[part] * Approach(t);
                    break;
                case AssemblyStyle.Glide:
                    pose.Offset = shifts[part] * Approach((t - .25f) / .75f);
                    pose.Scale = Mathf.Max(.001f, Smooth(t / .3f));
                    break;
            }
            return pose;
        }

        /// <summary>
        /// The blueprint still shows this part: it is drawn from the top down while the scan passes and goes out just before the
        /// real part is in its place.
        /// </summary>
        public bool Ghosted(int part, float progress)
        {
            float p = Clean(progress);
            if (styles[part] == AssemblyStyle.Never || p <= 0) return false;
            float share = styles[part] == AssemblyStyle.Base ? .6f : styles[part] == AssemblyStyle.Carried ? Travel + .7f * (Seat - Travel) : .7f;
            if (p >= Mathf.Lerp(starts[part], ends[part], share)) return false;
            return p >= .054f || parts[part].Bounds.center.y >= Mathf.Lerp(Box.max.y + .1f, Box.min.y, Scan(p));
        }

        /// <summary>Middle of a carried load and its turn against its place.</summary>
        private Vector3 Centre(in Load load, float p, out float yaw)
        {
            float u = (p - load.Start) / (load.End - load.Start), carry = 0;
            Vector3 at;
            yaw = 0;
            if (u < Rise)
            {
                at = Vector3.Lerp(load.Buried, load.Lifted, Smooth(u / Rise));
                yaw = load.Yaw;
            }
            else if (u < Travel)
            {
                float t = Smooth((u - Rise) / (Travel - Rise));
                at = Way(load, t);
                yaw = load.Yaw * (1 - Smooth(t * 1.2f));
                carry = Smooth((t - .4f) / .6f);
            }
            else
            {
                at = load.Seat + load.Normal * (load.Dock * Approach((u - Travel) / (Seat - Travel)));
                carry = 1;
            }
            if (carry >= 1 || turnLimit <= 0) return at;
            // The parts field stands still while the turntable swings: the load joins the vehicle's frame on its way.
            float turned = Turn(p) * (1 - carry);
            yaw -= turned;
            return Quaternion.AngleAxis(-turned, Vector3.up) * at;
        }

        /// <summary>Way round the vehicle (0 … 1) with rounded corners.</summary>
        private static Vector3 Way(in Load load, float t)
        {
            float soft = Mathf.Min(.08f, Mathf.Min(t, 1 - t));
            return (Point(load, t - soft) + Point(load, t - soft * .5f) + Point(load, t) + Point(load, t + soft * .5f) + Point(load, t + soft)) * .2f;
        }

        private static Vector3 Point(in Load load, float t)
        {
            float way = Mathf.Clamp01(t) * (load.First + load.Second + load.Third);
            if (way < load.First) return Vector3.Lerp(load.Lifted, load.A, way / load.First);
            way -= load.First;
            if (way < load.Second) return Vector3.Lerp(load.A, load.B, way / load.Second);
            way -= load.Second;
            return load.Third > 0 ? Vector3.Lerp(load.B, load.C, way / load.Third) : load.C;
        }

        /// <summary>1 → 0 for the last stretch: up to a hand's breadth, a short stop, then it snaps in. Never beyond the place.</summary>
        internal static float Approach(float t)
        {
            const float close = .07f;
            t = Mathf.Clamp01(t);
            if (t < .75f) return Mathf.Lerp(1, close, Smooth(t / .75f));
            float last = (t - .75f) / .25f;
            return close * (1 - last * last * last);
        }

        /// <summary>State of a load: where it hangs, where it is welded.</summary>
        public AssemblyLoad LoadAt(int index, float progress)
        {
            ref var load = ref loads[index];
            float p = Clean(progress), u = (p - load.Start) / (load.End - load.Start);
            var state = new AssemblyLoad { Carried = load.Carried, Drone = load.Drone, Arm = load.Arm, Half = load.Half, Normal = load.Normal, Centre = load.Seat };
            if (u <= 0 || u >= 1) return state;
            if (load.Carried)
            {
                state.Centre = Centre(load, p, out _);
                state.Hanging = u < Seat;
                state.Weld = Ramp(u, Seat - .03f, Seat, .97f, 1);
                state.Seam = Seam(load.Seat, load.Half, load.Normal, (u - Seat) / (1 - Seat));
                return state;
            }
            // The seam goes from part to part as they come home.
            int member = Mathf.Clamp((int)(u * load.Parts.Length), 0, load.Parts.Length - 1);
            var own = parts[load.Parts[member]].Bounds;
            state.Weld = Ramp(u, .35f, .45f, .95f, 1) * .7f;
            state.Seam = Seam(own.center, own.extents, load.Normal, u * load.Parts.Length - member);
            return state;
        }

        /// <summary>Point that runs along the joint between a part and what it hangs on.</summary>
        private static Vector3 Seam(Vector3 centre, Vector3 half, Vector3 normal, float t)
        {
            Vector3 along = normal.x != 0 ? new Vector3(0, half.y * .3f, half.z) : normal.y != 0 ? new Vector3(half.x, 0, half.z * .6f) : new Vector3(half.x, half.y * .3f, 0);
            return centre - normal * (Along(half, normal) * .9f) + along * (.8f * Mathf.Sin((Mathf.Clamp01(t) - .5f) * 3));
        }

        /// <summary>Openings in the ground at a progress; fills the buffer and returns how many are open.</summary>
        public int Fields(float progress, AssemblyField[] buffer)
        {
            int count = 0;
            float p = Clean(progress);
            if (Root < 0 || buffer == null) return 0;
            float wide = Ramp(p, BaseStart - .03f, BaseStart, BaseEnd - .05f, BaseEnd - .01f);
            if (wide > 0 && buffer.Length > 0)
                buffer[count++] = new AssemblyField
                {
                    Centre = new Vector3(RootBox.center.x, 0, RootBox.center.z), Size = new Vector2(RootBox.size.x + .5f, RootBox.size.z + .5f), Open = wide
                };
            for (int i = 0; i < loads.Length && count < buffer.Length; i++)
            {
                ref var load = ref loads[i];
                if (!load.Carried) continue;
                float length = load.End - load.Start;
                float open = Ramp(p, load.Start - .16f * length, load.Start, load.Start + Rise * length, load.Start + (Rise + .16f) * length);
                if (open <= 0) continue;
                bool across = load.Yaw == 90;
                var at = new Vector3(load.Buried.x, load.Buried.y + load.Half.y + .15f, load.Buried.z);
                buffer[count++] = new AssemblyField
                {
                    Centre = at, Open = open,
                    Size = new Vector2(2 * (across ? load.Half.z : load.Half.x) + .5f, 2 * (across ? load.Half.x : load.Half.z) + .5f)
                };
            }
            return count;
        }

        // ------------------------------------------------------------------ workshop machines (bay)

        /// <summary>Scan frame: 0 parked above, 1 at the floor. Down and up again before the chassis comes.</summary>
        public static float Scan(float progress) => Ramp(Clean(progress), .012f, .052f, .056f, .094f);

        /// <summary>Print frame of the parts lift (0 … 1): goes up with a load that rises through it and sinks back round it.</summary>
        public float Lift(float progress)
        {
            if (!site.Bay) return 0;
            float p = Clean(progress), up = 0;
            for (int i = 0; i < loads.Length; i++)
            {
                ref var load = ref loads[i];
                if (!load.Carried || !load.Framed) continue;
                float length = load.End - load.Start;
                up = Mathf.Max(up, Ramp(p, load.Start - .04f * length, load.Start + .1f * length, load.Start + .12f * length, load.Start + .25f * length));
            }
            return up;
        }

        /// <summary>
        /// Crane: load point of the hook over the chassis (vehicle frame) and how far the crane left its parking place
        /// (<paramref name="travel"/>) and lowered its hoist (<paramref name="hoist"/>), 0 … 1.
        /// </summary>
        public Vector3 Hook(float progress, out float travel, out float hoist)
        {
            float p = Clean(progress);
            travel = hoist = 0;
            if (!site.Bay || Root < 0) return Vector3.zero;
            travel = Ramp(p, .02f, .075f, BaseEnd + .04f, BaseEnd + .12f);
            hoist = Ramp(p, .07f, BaseStart, BaseEnd, BaseEnd + .05f);
            float top = RootBox.max.y + RootHeight(Mathf.Max(p, BaseStart));
            return new Vector3(RootBox.center.x, top + .35f, RootBox.center.z);
        }

        /// <summary>
        /// What welding arm <paramref name="arm"/> points at (vehicle frame), the size of the thing round it and how far the
        /// arm has left its rest (0 … 1). It guides its loads in and welds them.
        /// </summary>
        public Vector3 Arm(int arm, float progress, out float radius, out float reach)
        {
            float p = Clean(progress), sum = 0;
            Vector3 at = Vector3.zero;
            radius = 0;
            for (int i = 0; site.Bay && i < loads.Length; i++)
            {
                ref var load = ref loads[i];
                if (load.Arm != arm) continue;
                float length = load.End - load.Start;
                float weight = Ramp(p, load.Start - .1f * length, load.Start + .3f * length, load.End, load.End + .45f * length);
                if (weight <= 0) continue;
                Vector3 point = load.Seat;
                float size = 0;
                if (load.Carried)
                {
                    float u = Mathf.Clamp01((p - load.Start) / length), home = Smooth((u - Travel) / (Seat - Travel));
                    point = Vector3.Lerp(Centre(load, Mathf.Clamp(p, load.Start, load.End), out _),
                        load.Seat - load.Normal * (Along(load.Half, load.Normal) * .9f), home);
                    size = load.Half.magnitude * (1 - home);
                }
                at += point * weight;
                radius += size * weight;
                sum += weight;
            }
            reach = Mathf.Min(1, sum);
            if (sum <= 0) return Vector3.zero;
            radius /= sum;
            return at / sum;
        }

        /// <summary>
        /// Moves the welding arms have begun by now (sound; grows with the progress): in the bay an arm reaches out shortly
        /// before each of its loads comes and leaves it when it sits, outside a drone swings its arm out for every seam.
        /// </summary>
        public int ArmMoves(float progress)
        {
            float p = Clean(progress);
            int moves = 0;
            for (int i = 0; i < loads.Length; i++)
            {
                ref var load = ref loads[i];
                float length = load.End - load.Start;
                if (site.Bay)
                {
                    if (p > load.Start - .1f * length) moves++;
                    if (p > load.End) moves++;
                }
                else if (load.Carried && p > load.Start + (Seat - .03f) * length) moves++;
            }
            return moves;
        }

        // ------------------------------------------------------------------ build drones (outside)

        /// <summary>
        /// Place of a build drone: from its arrival to a corner of the chassis, which all pull out of the ground together, then
        /// (from <see cref="DroneOff"/>) one load after the other between the parts field and the vehicle, at last over to the way out of
        /// <see cref="AssemblyPhases.DroneOffset"/>. Continuous, never below <see cref="AssemblyPhases.MinHeight"/>.
        /// </summary>
        public Vector3 Drone(int drone, float progress)
        {
            float p = Clean(progress);
            if (site.Drones <= 0) return Vector3.zero;
            drone = ((drone % site.Drones) + site.Drones) % site.Drones;
            Vector3 orbit = AssemblyPhases.DroneOffset(drone, site.Drones, p, site.Size);
            if (p >= AssemblyPhases.DepartStart || Root < 0) return orbit;
            if (p < BaseStart) return Vector3.Lerp(orbit, Corner(drone, BaseStart), Smooth(p / BaseStart));
            if (p <= DroneOff) return Corner(drone, p);
            Vector3 before = Corner(drone, DroneOff);
            float since = DroneOff;
            var mine = trips[drone];
            for (int k = 0; k < mine.Length; k++)
            {
                ref var load = ref loads[mine[k]];
                if (p < load.Start) return Flight(before, Above(load, load.Start), (p - since) / (load.Start - since), drone);
                if (p <= load.End) return Above(load, p);
                before = Above(load, load.End);
                since = load.End;
            }
            return Flight(before, orbit, (p - since) / (AssemblyPhases.DepartStart - since), drone);
        }

        /// <summary>The drone carries a load or pulls the chassis now.</summary>
        public bool DroneLoaded(int drone, float progress)
        {
            float p = Clean(progress);
            if (site.Drones <= 0) return false;
            if (p >= BaseStart && p < DroneOff) return true;
            foreach (int k in trips[drone])
                if (p >= loads[k].Start && p < Mathf.Lerp(loads[k].Start, loads[k].End, Seat)) return true;
            return false;
        }

        private Vector3 Corner(int drone, float p)
        {
            float angle = (drone + .5f) / site.Drones * 2 * Mathf.PI;
            return new Vector3(RootBox.center.x + Mathf.Cos(angle) * RootBox.extents.x * .7f,
                Mathf.Max(AssemblyPhases.MinHeight + .5f, RootBox.max.y + RootHeight(p) + Sling),
                RootBox.center.z + Mathf.Sin(angle) * RootBox.extents.z * .7f);
        }

        private Vector3 Above(in Load load, float p)
        {
            Vector3 at = Centre(load, p, out _);
            at.y = Mathf.Max(AssemblyPhases.MinHeight + .5f, at.y + load.Half.y + Sling);
            return at;
        }

        /// <summary>Free flight: up to the drone's own height over the vehicle, across, down.</summary>
        private Vector3 Flight(Vector3 from, Vector3 to, float t, int drone)
        {
            float height = Mathf.Max(Box.max.y + Sling + 1, Mathf.Max(from.y, to.y)) + drone * 1.2f;
            Vector3 at = Vector3.Lerp(from, to, Smooth((t - .12f) / .76f));
            at.y = Mathf.Lerp(Mathf.Lerp(from.y, height, Smooth(t / .35f)), to.y, Smooth((t - .65f) / .35f));
            return at;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>0 → 1 between a and b, 1 up to c, back to 0 at d; eased.</summary>
        internal static float Ramp(float p, float a, float b, float c, float d) =>
            Mathf.Min(Smooth((p - a) / Mathf.Max(1e-5f, b - a)), 1 - Smooth((p - c) / Mathf.Max(1e-5f, d - c)));

        internal static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        private static float Clean(float progress) => float.IsNaN(progress) ? 0 : Mathf.Clamp01(progress);
    }

    /// <summary>
    /// Test run at the end of the assembly, a pure function of the progress: the lights come on, everything that moves runs
    /// once through its range, hover vehicles rise for a moment, then the vehicle takes the pose it is parked in.
    /// </summary>
    public static class AssemblyTest
    {
        public const float Start = AssemblyPlan.FitEnd, ParkStart = .89f, End = .96f;
        /// <summary>Height a hover vehicle rises to in the test (metres).</summary>
        public const float HoverHeight = .28f;

        /// <summary>Peak of the dig signal in the test run, and the small one for vehicles whose tools reach below their own keel.</summary>
        public const float DigPeak = .8f, GroundedDigPeak = .08f;
        /// <summary>The leviathan stands on the ground while it is built: its feeding arms would swing metres into it.</summary>
        public static float PeakOf(VehicleDig dig) => dig == VehicleDig.Maw ? GroundedDigPeak : DigPeak;
        /// <summary>Share of the test run after which the tools start.</summary>
        private const float DigStart = .2f;

        /// <summary>How far the tracks run ahead in the test run before they run back (model metres).</summary>
        public const float TrackWay = 1.5f;

        /// <summary>Lights: 0 off, 1 on; they flicker once.</summary>
        public static float Lamps(float progress)
        {
            float t = (progress - Start) / .035f;
            return AssemblyPlan.Smooth(t) * (1 - .8f * AssemblyPlan.Ramp(t, .35f, .5f, .55f, .7f));
        }

        public static float Hover(float progress) => HoverHeight * AssemblyPlan.Ramp(progress, Start + .005f, Start + .035f, ParkStart - .025f, ParkStart + .01f);

        /// <summary>Share of the parked pose.</summary>
        public static float Parked(float progress) => AssemblyPlan.Smooth((progress - ParkStart) / (End - ParkStart));

        /// <summary>
        /// Signals of the vehicle's movement table: the first <see cref="VehicleRig.Count"/> are values, the next as many the
        /// seconds a spinning part has run at full signal. <paramref name="seconds"/> = length of the whole order. The tracks
        /// run <see cref="TrackWay"/> ahead and back, the belts a whole number of cleats: both end where they started.
        /// </summary>
        public static void Signals(float progress, float seconds, float[] signals, float dig = DigPeak)
        {
            const int n = VehicleRig.Count;
            Array.Clear(signals, 0, signals.Length);
            float length = ParkStart - Start, t = Mathf.Clamp01((progress - Start) / length), time = Mathf.Max(0, seconds) * length;
            float past = Mathf.Max(0, progress - Start) * Mathf.Max(0, seconds);
            signals[VehicleRig.Always] = AssemblyPlan.Smooth((progress - Start) / .03f);
            signals[n + VehicleRig.Always] = past;
            signals[VehicleRig.Parked] = Parked(progress);
            signals[n + VehicleRig.Parked] = Mathf.Max(0, progress - ParkStart) * Mathf.Max(0, seconds);
            Run(signals, VehicleRig.Ridden, t, 0, 1, 1, time);
            Run(signals, VehicleRig.Speed, t, .1f, 1, .7f, time);
            Run(signals, VehicleRig.Throttle, t, 0, .5f, 1, time);
            Run(signals, VehicleRig.Brake, t, .5f, 1, 1, time);
            Run(signals, VehicleRig.Dig, t, DigStart, 1, dig, time);
            float drive = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .1f) / .9f));
            signals[VehicleRig.WayL] = signals[VehicleRig.WayR] = TrackWay * drive * drive;
            // The belt runs with its drums, rounded to whole cleats. Half way the time goes back by all of them, which cannot
            // be seen (every cleat looks the same) and lets the signal end at 0 without a belt that runs backwards.
            float whole = dig * time * (1 - DigStart) * .5f;
            if (whole > 0)
            {
                float share = signals[n + VehicleRig.Dig] / whole;
                signals[VehicleRig.DigTime] = (share > .5f ? share - 1 : share) * Mathf.Round(whole / VehicleMotions.BeltPitch) * VehicleMotions.BeltPitch;
            }
            signals[VehicleRig.Steer] = Mathf.Sin(2 * Mathf.PI * t) * .9f;
        }

        /// <summary>One swell of a signal between two shares of the test and the seconds it adds up to.</summary>
        private static void Run(float[] signals, int signal, float t, float from, float to, float peak, float time)
        {
            float c = Mathf.Clamp01((t - from) / (to - from)), s = Mathf.Sin(Mathf.PI * c);
            signals[signal] = peak * s * s;
            signals[VehicleRig.Count + signal] = peak * time * (to - from) * (c * .5f - Mathf.Sin(2 * Mathf.PI * c) / (4 * Mathf.PI));
        }
    }
}
