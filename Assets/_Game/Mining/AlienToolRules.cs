using System;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Pure rules of the alien tools (ENTSCHEIDUNGEN.md #118), shared by solo, host and the host's check of guest intents:
    /// the cut shape from the aimed cell and the view, the resonance fork's material factor and the singularity's
    /// safety distance to the elevator. Planet-local cell units throughout.
    /// </summary>
    public static class AlienToolRules
    {
        /// <summary>How far behind the contact a cut starts (m), so the aimed surface cell is always inside.</summary>
        public const float BackOffset = .6f;
        /// <summary>Resonance fork: brittle rock is cut to the full radius, normal rock to this share, soft soil less.</summary>
        public const float NormalShare = 1 / 1.4f, SoftShare = .7f / 1.4f;
        /// <summary>Singularity: no implosion whose sphere reaches this close to the elevator axis (m beyond its radius).</summary>
        public const float ElevatorMargin = 6f;

        private static readonly Func<MaterialId, float> ForkScale = ResonanceShare;

        /// <summary>
        /// Excavation shape of an excavating tool at a level: from just behind the contact along the view axis
        /// (<paramref name="axis"/>, planet-local, normalised here). The resonance fork's shape is its brittle-rock reach.
        /// </summary>
        public static ExcavationShape Shape(MiningTool tool, int level, Vector3 contact, Vector3 axis) =>
            Shape(tool, level, contact, axis, -1);

        /// <summary>
        /// Same with an explicit length along the view (m, clamped to the stage's length; below 0: the stage's length).
        /// The phase splitter uses it for the planned tunnel (at least <see cref="HandToolCatalog.PlanMinLength"/>).
        /// All sizes are the absolute values of the stage (<see cref="HandToolCatalog.Stage"/>).
        /// </summary>
        public static ExcavationShape Shape(MiningTool tool, int level, Vector3 contact, Vector3 axis, float length)
        {
            var spec = MiningTools.Spec(tool);
            if (spec.Action != ToolAction.Excavate) throw new ArgumentException($"{tool} is no excavating tool.", nameof(tool));
            if (axis.sqrMagnitude < 1e-6f) throw new ArgumentException("No view axis.", nameof(axis));
            axis.Normalize();
            var stage = HandToolCatalog.Stage(tool, level);
            float full = stage.Length;
            if (length >= 0)
            {
                float shortest = tool == MiningTool.PhaseSplitter ? Mathf.Min(HandToolCatalog.PlanMinLength, full) : .5f;
                full = Mathf.Clamp(length, shortest, full);
            }
            Vector3 from = contact - axis * BackOffset;
            Vector3 to = contact + axis * full;
            return new ExcavationShape(from, to, stage.RadiusNear, stage.RadiusFar);
        }

        /// <summary>
        /// Plasma lash trench (Sweep): from the cell aimed at the press to the cell aimed at the release, at most the
        /// stage's length long. A release without a drag (under 1 m) cuts the stage's trench straight along the view.
        /// </summary>
        public static ExcavationShape SweepShape(int level, Vector3 start, Vector3 end, Vector3 axis)
        {
            var stage = HandToolCatalog.Stage(MiningTool.PlasmaLash, level);
            Vector3 drag = end - start;
            if (drag.magnitude < 1f) return Shape(MiningTool.PlasmaLash, level, start, axis);
            if (drag.magnitude > stage.Length) drag = drag.normalized * stage.Length;
            return new ExcavationShape(start, start + drag, stage.RadiusNear, stage.RadiusFar);
        }

        // ------------------------------------------------------------------ plasma lash 3 "Bogenschlag" (arc strike)

        /// <summary>Arc strike: at most this many points per trench (the press, up to four bends, the release).</summary>
        public const int ArcMaxPoints = 6;
        /// <summary>Arc strike: shortest distance between two points of the path (m).</summary>
        public const float ArcMinSpacing = 1.5f;
        /// <summary>Extra points one tool use may carry (arc bends, multi grab marks); size of the shot buffers.</summary>
        public const int ShotPoints = ArcMaxPoints - 2;

        /// <summary>
        /// Distance between two points of an arc at a stage: the stage's length spread over the five segments of a full
        /// arc (12 m: 2.4 m, 16 m: 3.2 m), at least <see cref="ArcMinSpacing"/>.
        /// </summary>
        public static float ArcSpacing(int level) =>
            Mathf.Max(ArcMinSpacing, HandToolCatalog.Stage(MiningTool.PlasmaLash, level).Length / (ArcMaxPoints - 1));

        /// <summary>
        /// Records one bend of an arc while the sweep is held (allocation-free). <paramref name="cell"/> is kept when there
        /// is room for it (at most <see cref="ArcMaxPoints"/> − 2 bends, the release is the last point), the path from
        /// <paramref name="start"/> through the bends so far is still shorter than the stage's length, and it lies at
        /// least <see cref="ArcSpacing"/> beyond the last point. <see cref="ArcShapes"/> applies the same rule again.
        /// </summary>
        public static bool AddArcPoint(int level, Vector3Int start, Vector3Int[] bends, ref int count, Vector3Int cell)
        {
            if (bends == null || count < 0 || count >= bends.Length || count >= ArcMaxPoints - 2) return false;
            float length = HandToolCatalog.Stage(MiningTool.PlasmaLash, level).Length;
            float spacing = ArcSpacing(level);
            Vector3 last = Centre(start);
            float used = 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 next = Centre(bends[i]);
                used += Mathf.Sqrt((next - last).sqrMagnitude);
                last = next;
            }
            if (used >= length || (Centre(cell) - last).sqrMagnitude < spacing * spacing) return false;
            bends[count++] = cell;
            return true;
        }

        /// <summary>
        /// Trench of an arc strike (stage 3): capsules from the press cell through the bends to the release cell, the
        /// stage's radius, together at most the stage's length (the last segment is shortened, nothing beyond it). The
        /// bends pass the same rule as <see cref="AddArcPoint"/> (count, spacing, length), so the host builds the same
        /// trench from a guest's points and never a longer one. Without a usable bend the trench is the straight
        /// <see cref="SweepShape"/>. Writes into <paramref name="shapes"/> (at least <see cref="ArcMaxPoints"/> − 1 long
        /// for a full arc) and returns the number of shapes.
        /// </summary>
        public static int ArcShapes(int level, Vector3Int start, Vector3Int[] bends, int bendCount, Vector3Int end, Vector3 axis,
            ExcavationShape[] shapes)
        {
            if (shapes == null || shapes.Length == 0) return 0;
            var stage = HandToolCatalog.Stage(MiningTool.PlasmaLash, level);
            float spacing = ArcSpacing(level);
            Vector3 last = Centre(start);
            float used = 0;
            int count = 0, accepted = 0;
            int available = bends == null ? 0 : Mathf.Min(bendCount, bends.Length);
            for (int i = 0; i < available && accepted < ArcMaxPoints - 2 && count < shapes.Length - 1; i++)
            {
                if (used >= stage.Length) break;
                Vector3 next = Centre(bends[i]);
                float squared = (next - last).sqrMagnitude;
                if (squared < spacing * spacing) continue;
                accepted++;
                shapes[count++] = Segment(stage, last, next, Mathf.Sqrt(squared), ref used);
                last = next;
            }
            if (count == 0)
            {
                shapes[0] = SweepShape(level, Centre(start), Centre(end), axis);
                return 1;
            }
            Vector3 release = Centre(end);
            float tail = Mathf.Sqrt((release - last).sqrMagnitude);
            // The release closes the arc unless the length is used up or it sits on the last bend.
            if (used < stage.Length && tail >= .5f && count < shapes.Length)
                shapes[count++] = Segment(stage, last, release, tail, ref used);
            return count;
        }

        /// <summary>One capsule of an arc, shortened so the whole path stays within the stage's length.</summary>
        private static ExcavationShape Segment(in HandToolStage stage, Vector3 from, Vector3 to, float step, ref float used)
        {
            float room = Mathf.Max(0, stage.Length - used);
            if (step > room && step > 1e-6f) to = from + (to - from) * (room / step);
            used += Mathf.Min(step, room);
            return new ExcavationShape(from, to, stage.RadiusNear, stage.RadiusFar);
        }

        // ------------------------------------------------------------------ gravity grapple 3 "Mehrfachgriff" (multi grab)

        /// <summary>Multi grab: plugs one use lifts at most.</summary>
        public const int MaxGrabTargets = 3;

        /// <summary>Smallest distance between two plugs of one multi grab: the plug's diameter at the stage.</summary>
        public static float GrabSpacing(int level)
        {
            var stage = HandToolCatalog.Stage(MiningTool.GravityGrapple, level);
            return 2 * Mathf.Max(stage.RadiusNear, stage.RadiusFar);
        }

        /// <summary>
        /// Adds a grab target if there is room (at most <see cref="MaxGrabTargets"/> and the buffer) and it lies at least
        /// <paramref name="spacing"/> from every target so far, so no cell is grabbed twice. Allocation-free.
        /// </summary>
        public static bool AddGrabTarget(Vector3Int[] targets, ref int count, Vector3Int cell, float spacing)
        {
            if (targets == null || count < 0 || count >= targets.Length || count >= MaxGrabTargets) return false;
            float limit = Mathf.Max(spacing * spacing, .25f);
            for (int i = 0; i < count; i++)
                if ((Centre(targets[i]) - Centre(cell)).sqrMagnitude < limit) return false;
            targets[count++] = cell;
            return true;
        }

        /// <summary>
        /// Plugs of one grapple use: with the multi grab (stage 3) the cells marked while charging in their order, then
        /// the released aim if there is still room, each at least <see cref="GrabSpacing"/> from the others; below
        /// stage 3 only the released aim. Host and solo use the same call for guest marks. Returns the count.
        /// </summary>
        public static int GrabTargets(int level, Vector3Int release, Vector3Int[] marks, int markCount, Vector3Int[] result)
        {
            if (result == null || result.Length == 0) return 0;
            int count = 0;
            if (!HandToolCatalog.Has(MiningTool.GravityGrapple, level, ToolFeature.MultiGrab))
            {
                result[count++] = release;
                return count;
            }
            float spacing = GrabSpacing(level);
            int available = marks == null ? 0 : Mathf.Min(markCount, marks.Length);
            for (int i = 0; i < available; i++) AddGrabTarget(result, ref count, marks[i], spacing);
            AddGrabTarget(result, ref count, release, spacing);
            return count;
        }

        // ------------------------------------------------------------------ phase splitter 2 "Profilwahl" (profile choice)

        /// <summary>Profile choice of the phase splitter (R): round tube, square box, ramp.</summary>
        public const int TunnelRound = 0, TunnelSquare = 1, TunnelRamp = 2;
        /// <summary>Slope of the ramp profile against the local horizontal (degrees).</summary>
        public const float RampDegrees = 20;

        /// <summary>
        /// Planned tunnel of the phase splitter with the profile choice (stage 2, R). Round: the tube of
        /// <see cref="Shape(MiningTool, int, Vector3, Vector3, float)"/>. Square: the same axis and length as a box tunnel
        /// with the radius as half width and a floor facing the planet's up at the contact (planet centre = local origin,
        /// never world Y). Ramp: the tube turned to exactly <see cref="RampDegrees"/> against the local horizontal, rising
        /// when the view rises, otherwise falling, heading where the view points. Looking straight up or down the ramp has
        /// no heading and the tube follows the view.
        /// </summary>
        public static ExcavationShape TunnelShape(int level, Vector3 contact, Vector3 axis, float length, int profile)
        {
            if (axis.sqrMagnitude < 1e-6f) throw new ArgumentException("No view axis.", nameof(axis));
            axis.Normalize();
            Vector3 up = contact.sqrMagnitude > 1e-6f ? contact.normalized : Vector3.zero;
            switch (profile)
            {
                case TunnelSquare:
                {
                    var tube = Shape(MiningTool.PhaseSplitter, level, contact, axis, length);
                    return up == Vector3.zero ? tube : ExcavationShape.Box(tube.From, tube.To, tube.Radius, up);
                }
                case TunnelRamp:
                    return Shape(MiningTool.PhaseSplitter, level, contact, RampAxis(axis, up), length);
                default:
                    return Shape(MiningTool.PhaseSplitter, level, contact, axis, length);
            }
        }

        /// <summary>The view turned to <see cref="RampDegrees"/> against the plane across <paramref name="up"/>.</summary>
        public static Vector3 RampAxis(Vector3 axis, Vector3 up)
        {
            if (up.sqrMagnitude < 1e-6f) return axis.normalized;
            up.Normalize();
            Vector3 heading = Vector3.ProjectOnPlane(axis, up);
            if (heading.sqrMagnitude < 1e-4f) return axis.normalized;
            float sign = Vector3.Dot(axis, up) > 0 ? 1 : -1;
            float angle = RampDegrees * Mathf.Deg2Rad;
            return heading.normalized * Mathf.Cos(angle) + up * (Mathf.Sin(angle) * sign);
        }

        /// <summary>Centre of the aimed cell (cell units).</summary>
        public static Vector3 Centre(Vector3Int cell) => (Vector3)cell + Vector3.one * .5f;

        /// <summary>Material radius factor of an excavating tool (null: every material alike).</summary>
        public static Func<MaterialId, float> MaterialScale(MiningTool tool) => tool == MiningTool.ResonanceFork ? ForkScale : null;

        public static float ResonanceShare(MaterialId material) => material switch
        {
            MaterialId.Stone or MaterialId.Quartz or MaterialId.Crystal or MaterialId.Regolith => 1,
            MaterialId.Soil => SoftShare,
            _ => NormalShare
        };

        /// <summary>Radius of the singularity's crater at a stage (16, from stage 1 20, at stage 4 24 m).</summary>
        public static float SingularityRadius(int level) => HandToolCatalog.Stage(MiningTool.SingularityLauncher, level).RadiusNear;

        /// <summary>Hardness the singularity breaks at a stage (H4, from stage 1 H5).</summary>
        public static Clearance SingularityClearance(int level) =>
            HandToolCatalog.Stage(MiningTool.SingularityLauncher, level).Clearance;

        /// <summary>
        /// True if a crater at <paramref name="centre"/> keeps clear of the elevator: horizontal distance to the elevator
        /// axis (measured around the planet centre) larger than crater radius, keep-out radius and margin.
        /// </summary>
        public static bool ClearOfElevator(Vector3 centre, float radius, Vector3 elevator, float keepOutRadius)
        {
            if (elevator.sqrMagnitude < 1e-6f) return true;
            Vector3 up = elevator.normalized;
            Vector3 flat = Vector3.ProjectOnPlane(centre - elevator, up);
            return flat.magnitude > radius + keepOutRadius + ElevatorMargin;
        }

        /// <summary>Capacity of the orbit pack that catches a crater (bounding cube of the sphere).</summary>
        public static long CraterCapacity(float radius)
        {
            long side = Mathf.CeilToInt(2 * radius + 2);
            return side * side * side * HarvestInventory.CubicMetre;
        }
    }
}
