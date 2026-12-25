using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>What a logistics building shows this frame (host and guest derive it from replicated state).</summary>
    public struct LogisticsRigInput
    {
        /// <summary>Material moved recently: drum, beacon and gates run.</summary>
        public bool Working;
        /// <summary>Fill of the store, 0 … 1.</summary>
        public float Fill;
        /// <summary>Sorter: outlet the head points to (0 … 2), -1 = keep.</summary>
        public int Outlet;
        /// <summary>Merger: chains that deliver into it (flaps 0 … n-1 open while working).</summary>
        public int Inlets;
        /// <summary>Drone station: a courier is docked on the pad (clamps closed, arm down).</summary>
        public bool Docked;
    }

    /// <summary>
    /// Moving parts of the logistics buildings (Tools/Blender/logistics, MOTION CONTRACT in logistics_kit.py): merger drum
    /// and inlet flaps, sorter head and gates, landing clamps and loading arm of the drone stations, beacon, fill column and
    /// gauge. No animator, no allocation per step; geometry numbers (<see cref="GeometryOf"/>) equal the manifests' "rig"
    /// (LogisticsRigTests).
    /// </summary>
    public sealed class LogisticsRig
    {
        public const float DrumSpeed = 140, BeaconSpeed = 220, HeadSpeed = 160, Ease = 4;
        public const float NeedleZero = 120, NeedleSweep = -240;

        public struct Geometry
        {
            /// <summary>Gate lift (m), clamp swing, arm drop and flap opening (degrees).</summary>
            public float Gate, Clamp, Arm, Flap;
        }

        public static Geometry GeometryOf(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Merger: return new Geometry { Flap = 70 };
                case BuildingKind.Sorter: return new Geometry { Gate = .32f };
                case BuildingKind.DroneSender:
                case BuildingKind.DroneReceiver: return new Geometry { Clamp = 55, Arm = 28 };
                default: return default;
            }
        }

        public static bool Has(BuildingKind kind) =>
            kind == BuildingKind.Merger || kind == BuildingKind.Sorter || kind == BuildingKind.DroneSender || kind == BuildingKind.DroneReceiver;

        /// <summary>Head yaw (degrees, about y) that points the sorter's chute to an outlet: A = 0, B = -90, C = 180.</summary>
        public static float HeadAngle(int outlet) => outlet == 1 ? -90 : outlet == 2 ? 180 : 0;

        private readonly struct Part
        {
            public readonly Transform T;
            public readonly Vector3 Rest, Hinge;
            public Part(Transform t)
            {
                T = t;
                Rest = t.localPosition;
                var radial = new Vector3(Rest.x, 0, Rest.z);
                Hinge = radial.sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, radial).normalized : Vector3.right;
            }
            public void Turn(float degrees, Vector3 axis) => T.localRotation = Quaternion.AngleAxis(degrees, axis);
            public void Slide(float y) => T.localPosition = new Vector3(Rest.x, Rest.y + y, Rest.z);
        }

        private static readonly Part[] None = new Part[0];
        private static readonly Vector3 ArmAxis = new Vector3(-1, 0, 1).normalized;

        private readonly Geometry geometry;
        private readonly Part[] flaps, gates, clamps, needles;
        private readonly Transform drum, head, beacon, arm, level;
        private readonly float[] open;
        private float spin, flare, yaw, targetYaw, dock, shownFill = -1, run;

        public bool Any { get; }
        /// <summary>Times the sorter's head set out for another outlet (sound).</summary>
        public int HeadTurns { get; private set; }
        /// <summary>Times a merger flap started to open or to close (sound).</summary>
        public int FlapMoves { get; private set; }
        /// <summary>Head yaw now (tests).</summary>
        public float Yaw => yaw;
        /// <summary>0 … 1: how far the clamps and the arm are closed/down (tests).</summary>
        public float Dock => dock;
        /// <summary>Drum angle (tests).</summary>
        public float Spin => spin;

        public LogisticsRig(BuildingKind kind, Transform model)
        {
            geometry = GeometryOf(kind);
            var byName = new Dictionary<string, Transform>(64, StringComparer.Ordinal);
            if (model)
                foreach (var child in model.GetComponentsInChildren<Transform>(true))
                    if (!byName.ContainsKey(child.name)) byName.Add(child.name, child);
            flaps = Row(byName, "Einlassklappe");
            gates = Row(byName, "Klappe");
            clamps = Row(byName, "Landeklammer");
            needles = Row(byName, "Zeiger");
            byName.TryGetValue("Trommel", out drum);
            byName.TryGetValue("Waehlkopf", out head);
            byName.TryGetValue("Warnleuchte", out beacon);
            byName.TryGetValue("Ladearm", out arm);
            byName.TryGetValue("Fuellstand", out level);
            open = new float[Math.Max(flaps.Length, gates.Length)];
            Any = flaps.Length + gates.Length + clamps.Length + needles.Length > 0 || drum || head || beacon || arm || level;
            spin = model ? Mathf.Abs(model.GetInstanceID() % 360) : 0;
        }

        private static Part[] Row(Dictionary<string, Transform> byName, string prefix)
        {
            int count = 0;
            while (byName.ContainsKey(prefix + count)) count++;
            if (count == 0) return None;
            var row = new Part[count];
            for (int i = 0; i < count; i++) row[i] = new Part(byName[prefix + i]);
            return row;
        }

        public void Step(float seconds, in LogisticsRigInput input)
        {
            if (!(seconds > 0)) return;
            float k = 1 - Mathf.Exp(-Ease * seconds);
            run = Mathf.Lerp(run, input.Working ? 1 : 0, k);
            spin = Mathf.Repeat(spin + DrumSpeed * run * seconds, 360);
            flare = Mathf.Repeat(flare + BeaconSpeed * (input.Working || input.Docked ? 1 : .15f) * seconds, 360);
            if (drum) drum.localRotation = Quaternion.AngleAxis(spin, Vector3.up);
            if (beacon) beacon.localRotation = Quaternion.AngleAxis(flare, Vector3.up);

            // Sorter head: turns the short way to the outlet that hands out; its gate opens while it works.
            float before = targetYaw;
            if (input.Outlet >= 0) targetYaw = HeadAngle(input.Outlet);
            if (head && targetYaw != before) HeadTurns++;
            yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, HeadSpeed * seconds);
            if (head) head.localRotation = Quaternion.AngleAxis(yaw, Vector3.up);
            bool aimed = Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) < 5;
            for (int i = 0; i < gates.Length; i++)
            {
                bool wanted = input.Working && aimed && Mathf.Approximately(HeadAngle(i), targetYaw);
                open[i] = Mathf.MoveTowards(open[i], wanted ? 1 : 0, seconds * 3);
                gates[i].Slide(geometry.Gate * open[i]);
            }
            // Merger flaps: one per delivering chain.
            for (int i = 0; i < flaps.Length; i++)
            {
                bool wanted = input.Working && i < input.Inlets;
                if (open[i] == (wanted ? 0 : 1)) FlapMoves++;
                open[i] = Mathf.MoveTowards(open[i], wanted ? 1 : 0, seconds * 2.5f);
                flaps[i].Turn(geometry.Flap * open[i], flaps[i].Hinge);
            }
            // Drone pad: clamps close inwards and the arm lowers while a courier is docked.
            dock = Mathf.MoveTowards(dock, input.Docked ? 1 : 0, seconds * 2);
            for (int i = 0; i < clamps.Length; i++) clamps[i].Turn(geometry.Clamp * dock, clamps[i].Hinge);
            if (arm) arm.localRotation = Quaternion.AngleAxis(geometry.Arm * dock, ArmAxis);

            // Fill column and gauge, eased.
            float fill = Mathf.Clamp01(input.Fill);
            shownFill = shownFill < 0 ? fill : Mathf.Lerp(shownFill, fill, k);
            if (level) level.localScale = new Vector3(1, Mathf.Max(.02f, shownFill), 1);
            for (int i = 0; i < needles.Length; i++) needles[i].Turn(NeedleZero + NeedleSweep * shownFill, Vector3.forward);
        }
    }
}
