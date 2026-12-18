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
    }

    /// <summary>
    /// Moving parts of the buildings from Tools/Blender/gebaeude (ENTSCHEIDUNGEN.md #248): turns the building's state into
    /// the signals of its movement table (<see cref="BuildingMotions"/>). Presentation only, no allocation per step.
    /// </summary>
    public sealed class BuildingRig
    {
        /// <summary>Signals of the movement tables.</summary>
        public const int Always = 0, Power = 1, Work = 2, Door = 3, Gate = 4, Progress = 5, Fill = 6, Reach = 7, Count = 8;

        /// <summary>Seconds of one to and fro of tools that travel over the work piece.</summary>
        public const float ReachSeconds = 7;

        private readonly PartMotion motion;
        private readonly float[] signals = new float[Count];
        private float reach;

        public int Parts => motion.Parts;
        /// <summary>Signal now (tests).</summary>
        public float Signal(int index) => signals[index];

        private BuildingRig(PartMotion motion)
        {
            this.motion = motion;
            signals[Always] = 1;
        }

        /// <summary>The rig of a kind, or null when it has no movement table or the model none of its parts.</summary>
        public static BuildingRig Create(BuildingKind kind, Transform model)
        {
            var moves = BuildingMotions.Of(kind);
            if (moves == null || !model) return null;
            var motion = new PartMotion(model, moves);
            return motion.Parts > 0 ? new BuildingRig(motion) : null;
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
            signals[Reach] = works ? Mathf.Sin(reach * 2 * Mathf.PI) : 0;
            motion.Step(seconds, signals);
        }
    }
}
