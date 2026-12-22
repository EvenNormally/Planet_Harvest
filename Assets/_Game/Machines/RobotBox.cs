using System;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Rules of the robot box (ENTSCHEIDUNGEN.md #237, pure): every placed robot gets a box at the edge of its zone. The
    /// robot loads only into its box; the box content is the robot's hopper (<see cref="MiningRobot.Hopper"/>, already part
    /// of the material balance), so a full box makes the robot wait. Beam chains draw from the box when it is linked to
    /// them (<see cref="BeamDevice.RobotBox"/>, link id from <see cref="LinkId"/>).
    /// </summary>
    public static class RobotBox
    {
        /// <summary>A hopper within this distance of the box outlet can draw from it (m), like a buffer store.</summary>
        public const float SupplyRange = 12;
        /// <summary>The box stands at most this far outside its robot's zone (m, along the ground).</summary>
        public const float MaxDistance = 24;
        /// <summary>Height of the outlet above the box's foot (m).</summary>
        public const float OutletHeight = 1.1f;
        /// <summary>Edge length of the box (m) of a robot class: bigger hoppers get bigger boxes.</summary>
        public static float Scale(RobotClass kind) => kind == RobotClass.Giant ? 2.4f : kind == RobotClass.Sweeper ? 1.7f : 1.2f;

        /// <summary>Robot classes share the link id range: id = robot id × <see cref="ClassSlots"/> + class.</summary>
        public const int ClassSlots = 4;
        /// <summary>Highest robot id (keeps link ids positive).</summary>
        public const int MaxRobotId = int.MaxValue / ClassSlots - 1;

        /// <summary>Link id of the box of robot <paramref name="robotId"/> (&gt; 0) of a class; 0 for an invalid id.</summary>
        public static int LinkId(RobotClass kind, int robotId) =>
            robotId > 0 && robotId <= MaxRobotId && (int)kind >= 0 && (int)kind < ClassSlots ? robotId * ClassSlots + (int)kind : 0;

        /// <summary>Robot class and robot id of a box link id.</summary>
        public static bool TryParse(int linkId, out RobotClass kind, out int robotId)
        {
            kind = (RobotClass)(linkId > 0 ? linkId % ClassSlots : 0);
            robotId = linkId > 0 ? linkId / ClassSlots : 0;
            return robotId > 0;
        }

        /// <summary>Next free robot id after the ids in use (ids are never 0).</summary>
        public static int NextId(int highest) => Math.Min(Math.Max(highest, 0), MaxRobotId - 1) + 1;

        /// <summary>
        /// Why the box may not stand at a planet-local point (localization key) or null: within <see cref="MaxDistance"/>
        /// of the zone (<paramref name="distanceToZone"/>, 0 inside) and not inside the zone itself (it would be dug away).
        /// </summary>
        public static string PlaceProblem(float distanceToZone, bool insideZone)
        {
            if (insideZone) return "box.inZone";
            return !(distanceToZone <= MaxDistance) ? "box.tooFar" : null;
        }

        /// <summary>
        /// Whether a robot's held material is drawn by a linked chain: the first held material no linked chain takes
        /// (<see cref="MaterialId.None"/> when every material is drawn or the box is empty). No allocation.
        /// </summary>
        public static MaterialId Undrawn(HarvestInventory box, Func<MaterialId, bool> drawn) => RobotHopper.Untaken(box, drawn);
    }

    /// <summary>
    /// The robot box as the source of beam chains (<see cref="IBeamSource"/>): hands the robot's hopper out to linked chain
    /// hoppers within <see cref="RobotBox.SupplyRange"/> of its outlet. Never while the hopper is in transit (a job books).
    /// </summary>
    public sealed class RobotBoxSource : IBeamSource
    {
        public RobotBoxSource(MiningRobot robot, int linkId)
        {
            Robot = robot ?? throw new ArgumentNullException(nameof(robot));
            if (linkId <= 0) throw new ArgumentOutOfRangeException(nameof(linkId));
            SourceId = linkId;
        }

        public MiningRobot Robot { get; }
        public int SourceId { get; }
        public BeamDevice Device => BeamDevice.RobotBox;
        public int Outlet => 0;
        public Vector3 OutletPosition { get; set; }
        public float SupplyRange => RobotBox.SupplyRange;
        public bool Available => Robot.Placed && Robot.Hopper.Amount > 0 && !Robot.Hopper.InTransit;
        public bool Stopped => !Robot.Placed;
        public float Rate => Robot.Spec.CubicMetresPerMinute;
        public bool Holds(MaterialId material) => Robot.Placed && Robot.Hopper.AmountOf(material) > 0;

        public long Supply(HarvestInventory hopper, MaterialId material, long limit) =>
            Available && hopper != null ? Robot.Hopper.TransferTo(hopper, material, limit) : 0;
    }
}
