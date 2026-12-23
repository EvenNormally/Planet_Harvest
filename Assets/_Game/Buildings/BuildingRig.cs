using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>What a building shows this frame; host and guest derive it from the same replicated state.</summary>
    public struct BuildingRigInput
    {
        /// <summary>Runs (built, carried by the ground, switched on).</summary>
        public bool Powered;
        /// <summary>Does its work right now (workshop: builds a vehicle).</summary>
        public bool Working;
        /// <summary>Progress of that work, 0 … 1.</summary>
        public float Progress;
        /// <summary>Somebody stands at the pedestrian door / at the gate or inside the bay.</summary>
        public bool AtDoor, AtGate;
        /// <summary>Fill of the store, 0 … 1.</summary>
        public float Fill;
        /// <summary>
        /// The to and fro of the tools comes from <see cref="Swing"/> (-1 … 1) instead of the rig's own clock, so every machine
        /// shows the same (workshop).
        /// </summary>
        public bool Paced;
        public float Swing;
        /// <summary>
        /// Workshop bay (<see cref="WorkshopLayout"/>, rig contract): crane along the bay, across it (-1 … 1) and its hoist, scan
        /// frame, print frame of the parts lift, turntable (-1 … 1). 0 = at rest.
        /// </summary>
        public float CraneX, CraneZ, Hoist, Scan, Lift, Turn;
        /// <summary>How far each welding arm has left its rest (0 … 1) and where its tip goes (model frame).</summary>
        public float Arm0, Arm1;
        public Vector3 Tip0, Tip1;
    }

    /// <summary>
    /// Moving parts of the buildings from Tools/Blender/gebaeude (ENTSCHEIDUNGEN.md #248): turns the building's state into
    /// the signals of its movement table (<see cref="BuildingMotions"/>). Presentation only, no allocation per step.
    /// </summary>
    public sealed class BuildingRig
    {
        /// <summary>Signals of the movement tables.</summary>
        public const int Always = 0, Power = 1, Work = 2, Door = 3, Gate = 4, Progress = 5, Fill = 6, Reach = 7,
            CraneX = 8, CraneZ = 9, Hoist = 10, Scan = 11, Lift = 12, Turn = 13, Arm0 = 14, Arm1 = 15, Count = 16;

        /// <summary>Seconds of one to and fro of tools that travel over the work piece.</summary>
        public const float ReachSeconds = 7;

        private readonly PartMotion motion;
        /// <summary>Welding arms of the workshop (null where the model has none).</summary>
        private readonly WeldingArm[] arms;
        private readonly float[] signals = new float[Count];
        private float reach;

        public int Parts { get; }
        /// <summary>Signal now (tests).</summary>
        public float Signal(int index) => signals[index];

        private BuildingRig(PartMotion motion, WeldingArm[] arms)
        {
            this.motion = motion;
            this.arms = arms;
            Parts = motion.Parts;
            if (arms != null) foreach (var arm in arms) if (arm != null) Parts += WeldingArm.Joints;
            signals[Always] = 1;
        }

        /// <summary>The rig of a kind, or null when it has no movement table or the model none of its parts.</summary>
        public static BuildingRig Create(BuildingKind kind, Transform model)
        {
            var moves = BuildingMotions.Of(kind);
            if (moves == null || !model) return null;
            var motion = new PartMotion(model, moves);
            WeldingArm[] arms = null;
            if (kind == BuildingKind.Workshop)
            {
                arms = new WeldingArm[WorkshopLayout.Arms];
                for (int i = 0; i < arms.Length; i++) arms[i] = WeldingArm.Create(model, i);
            }
            return motion.Parts > 0 ? new BuildingRig(motion, arms) : null;
        }

        public void Step(float seconds, in BuildingRigInput input)
        {
            if (!(seconds > 0)) return;
            bool works = input.Powered && input.Working;
            signals[Power] = input.Powered ? 1 : 0;
            signals[Work] = works ? 1 : 0;
            // Doors open without power as well: nobody may be locked in or walk through a closed leaf.
            signals[Door] = input.AtDoor ? 1 : 0;
            signals[Gate] = input.AtGate ? 1 : 0;
            signals[Progress] = Mathf.Clamp01(input.Progress);
            signals[Fill] = Mathf.Clamp01(input.Fill);
            // Cranes and tool heads travel from end to end while the building works (-1 … 1) and rest in the middle.
            if (works) reach = Mathf.Repeat(reach + seconds / ReachSeconds, 1);
            signals[Reach] = input.Paced ? (works ? Mathf.Clamp(input.Swing, -1, 1) : 0) : works ? Mathf.Sin(reach * 2 * Mathf.PI) : 0;
            signals[CraneX] = Mathf.Clamp01(input.CraneX);
            signals[CraneZ] = Mathf.Clamp(input.CraneZ, -1, 1);
            signals[Hoist] = Mathf.Clamp01(input.Hoist);
            signals[Scan] = Mathf.Clamp01(input.Scan);
            signals[Lift] = Mathf.Clamp01(input.Lift);
            signals[Turn] = Mathf.Clamp(input.Turn, -1, 1);
            signals[Arm0] = Mathf.Clamp01(input.Arm0);
            signals[Arm1] = Mathf.Clamp01(input.Arm1);
            motion.Step(seconds, signals);
            if (arms == null) return;
            arms[0]?.Step(seconds, input.Tip0, signals[Arm0]);
            arms[1]?.Step(seconds, input.Tip1, signals[Arm1]);
        }
    }
}
