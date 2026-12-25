using PlanetHarvest.Audio;
using PlanetHarvest.Machines;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Robot part of the build mode (ENTSCHEIDUNGEN.md #203). The preview shows the zone grid on the terrain with the zones
    /// of working robots and the column the new robot will dig. The zone under the aim locks in and jumps to the free tile
    /// next to a taken one (<see cref="ZoneSnap"/>, G switches it off), so zones line up without measuring. The robot stands
    /// at the aimed point of its zone. R/Q and the wheel turn it, Shift + wheel sets the zone size, PageUp/PageDown the
    /// depth, U the material filter. The mode stays open after placing until the limit or the credits are used up.
    /// </summary>
    public sealed partial class BuildPlanner
    {
        /// <summary>A hit steeper than this against the radial up is a wall: the ground in front of it is meant (degrees).</summary>
        private const float WallDegrees = 50;
        /// <summary>The zone grid is drawn up to this distance from the aimed point, at least and per zone width (m).</summary>
        private const float GridRadius = 26, GridRadiusPerWidth = 1.4f;

        private RobotOrder robotOrder;
        private RobotZone heldZone;
        private int zoneMetres;
        private bool takerNear;
        private Vector3 takerPoint;

        /// <summary>Zone, depth and filter the preview shows (valid zone only while a robot is previewed on ground).</summary>
        public RobotOrder RobotOrder => robotOrder;
        /// <summary>A hopper or buffer takes the load of the previewed robot.</summary>
        public bool RobotTakerNear => takerNear;

        private static bool IsRobot(BuildChoice choice) =>
            choice == BuildChoice.Robot || choice == BuildChoice.Sweeper || choice == BuildChoice.GiantRobot;

        /// <summary>Robot type the current robot choice places or moves.</summary>
        public RobotFleet RobotTarget => moving == BuildMove.Robot ? movingFleet
            : Active == BuildChoice.GiantRobot ? RobotFleet.Giant
            : Active == BuildChoice.Sweeper ? RobotFleet.Sweeper : RobotFleet.Precision;

        private MiningRobotFleet RobotFleetShown => miner ? miner.FleetOf(RobotTarget) : null;

        /// <summary>Moves a robot of a type with its load, zone size, depth and filter (the host decides for a guest).</summary>
        public bool BeginMoveRobot(RobotFleet fleet, int index)
        {
            var f = miner ? miner.FleetOf(fleet) : null;
            if (!f || index < 0 || index >= f.Count) return false;
            Cancel();
            StartMove(fleet == RobotFleet.Giant ? BuildChoice.GiantRobot : fleet == RobotFleet.Sweeper ? BuildChoice.Sweeper : BuildChoice.Robot,
                BuildMove.Robot, f.Body(index));
            movingFleet = fleet;
            movingRobot = index;
            var robot = f.Robot(index);
            f.Choose(robot.Zone.Side, robot.ChosenDepth, robot.Filter);
            miner.Notify(Localization.Format("panel.moving", Localization.Text(f.Spec.NameKey)));
            return true;
        }

        // ------------------------------------------------------------------ input

        /// <summary>Size, depth and filter keys; returns true when the wheel was used for the size (no turn then).</summary>
        private bool ReadRobotInput(float scroll)
        {
            var fleet = RobotFleetShown;
            if (!fleet) return false;
            var keys = Keyboard.current;
            bool shift = keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);
            if (shift && scroll != 0) StepRobotSize(scroll > 0 ? 1 : -1);
            if (Input.LevelDown) StepRobotDepth(1);
            if (Input.LevelUp) StepRobotDepth(-1);
            if (Input.Tier) StepRobotFilter();
            return shift && scroll != 0;
        }

        /// <summary>Next larger or smaller zone of the previewed robot type.</summary>
        public void StepRobotSize(int steps)
        {
            var fleet = RobotFleetShown;
            if (!fleet) return;
            if (fleet.Spec.Sides.Count < 2) { miner.Notify(Localization.Text("robot.oneSize")); return; }
            fleet.Choose(fleet.Spec.StepSide(fleet.PlannedSide, steps), fleet.PlannedDepth, fleet.PlannedFilter);
            SoundBoard.Play(SoundId.BuildLevel);
        }

        /// <summary>Next deeper (+1) or shallower (−1) order of the previewed robot type.</summary>
        public void StepRobotDepth(int steps)
        {
            var fleet = RobotFleetShown;
            if (!fleet) return;
            int depth = fleet.PlannedDepth;
            fleet.Choose(fleet.PlannedSide, fleet.Spec.StepDepth(depth, steps), fleet.PlannedFilter);
            if (fleet.PlannedDepth != depth) SoundBoard.Play(SoundId.BuildLevel);
        }

        /// <summary>Precision robots: every material, then each terrain material of the program alone.</summary>
        public void StepRobotFilter()
        {
            var fleet = RobotFleetShown;
            if (!fleet) return;
            if (!fleet.Spec.Filter) { miner.Notify(Localization.Text("robot.filterInvalid")); return; }
            fleet.Choose(fleet.PlannedSide, fleet.PlannedDepth, RobotText.NextFilter(miner.Elevator.Freight.Program, fleet.PlannedFilter));
            SoundBoard.Play(SoundId.BuildLevel);
        }

        // ------------------------------------------------------------------ preview

        /// <summary>Zone, stand and placement check for an aimed terrain hit. No allocation while the preview is valid.</summary>
        private void EvaluateRobot(in RaycastHit hit, Transform view)
        {
            var fleet = RobotFleetShown;
            if (!fleet) return;
            var planet = miner.Planet.transform;
            Vector3 aim = hit.point, normal = hit.normal;
            Vector3 up = Planets.RadialGravity.Up(aim, planet.position);
            // Aiming at the wall of a pit means the ground in front of it.
            if (Vector3.Angle(normal, up) > WallDegrees)
            {
                Vector3 front = Vector3.ProjectOnPlane(normal, up).normalized;
                RobotGround(aim + front * (Mathf.Max(fleet.Spec.BodySize.x, fleet.Spec.BodySize.z) * .5f + .4f), 1, 10, ref aim, ref normal);
            }
            Vector3 local = planet.InverseTransformPoint(aim), viewLocal = planet.InverseTransformDirection(view.forward);
            object own = moving == BuildMove.Robot ? fleet.RobotOrNull(movingRobot) : null;
            var zone = Snap ? ZoneSnap.Choose(fleet.Grid, fleet.Spec, fleet.Ledger, in heldZone, local, viewLocal, fleet.PlannedSide, own)
                : ZoneSnap.Under(fleet.Grid, fleet.Spec, local, fleet.PlannedSide);
            heldZone = zone;
            robotOrder = fleet.Planned(in zone);
            if (zone.Valid)
            {
                Vector3 stand = ZoneSnap.Stand(fleet.Grid, fleet.Spec, in zone, local);
                if ((stand - local).sqrMagnitude > .01f)
                {
                    Vector3 world = planet.TransformPoint(stand);
                    if (!RobotGround(world, 6, 14, ref aim, ref normal)) { aim = world; normal = up; }
                }
                zoneMetres = Mathf.RoundToInt(fleet.Grid.Width(in zone, stand.magnitude));
            }
            Target = aim;
            TargetNormal = normal;
            HasTarget = true;
            Preview = moving == BuildMove.Robot
                ? fleet.PlanMove(movingRobot, in robotOrder, aim, Yaw, normal, view.position, EarthMining.BuildReach)
                : fleet.Plan(in robotOrder, aim, Yaw, normal, view.position, EarthMining.BuildReach);
            takerNear = zone.Valid && fleet.BoxNear(in zone, aim, out takerPoint);
        }

        /// <summary>Terrain below a world point, searched from <paramref name="above"/> metres over it.</summary>
        private bool RobotGround(Vector3 world, float above, float reach, ref Vector3 point, ref Vector3 normal)
        {
            Vector3 up = Planets.RadialGravity.Up(world, miner.Planet.transform.position);
            Vector3 from = world + up * above;
            if (!miner.Placement.Ground.Cast(from, -up, reach, out float distance, out var hitNormal)) return false;
            point = from - up * distance;
            normal = hitNormal;
            return true;
        }

        private void ShowRobot(in PlacementResult shown)
        {
            var fleet = RobotFleetShown;
            if (!fleet) { ghost.Hide(); return; }
            ghost.Show(fleet.Spec.Model, miner.Elevator.Models);
            ghost.Pose(shown, miner.Placement.Catalog.Footprint(fleet.Spec.Placeable));
            ghost.HideCircle();
            Vector3 foot = shown.Pose.position;
            // A line to the place of the robot's box (#237).
            if (takerNear)
                ghost.Link(foot + Planets.RadialGravity.Up(foot, miner.Planet.transform.position) * fleet.Spec.BodySize.y * .6f, takerPoint);
            else ghost.HideLink();
            var zone = robotOrder.Zone;
            if (!zone.Valid) { ghost.HideArea(); HideGrid(); return; }
            var planet = miner.Planet.transform;
            float top = planet.InverseTransformPoint(foot).magnitude;
            float floor = Mathf.Max(fleet.Spec.FloorFor(top, robotOrder.Depth), fleet.Grid.CoreRadius);
            ghost.Zone(fleet.Grid, in zone, planet, top, floor, Preview.Valid);
            object own = moving == BuildMove.Robot ? fleet.RobotOrNull(movingRobot) : null;
            GridOverlay.ShowZones(planet.worldToLocalMatrix, fleet.Grid, in zone, Preview.Valid, fleet.Ledger, own, Target,
                GridRadius + GridRadiusPerWidth * zoneMetres);
            gridShown = true;
        }

        private void ConfirmRobot()
        {
            var fleet = RobotFleetShown;
            if (!fleet) return;
            if (moving == BuildMove.Robot)
            {
                if (miner.MoveRobot(movingFleet, movingRobot, in robotOrder, Target, Yaw, TargetNormal)) Cancel();
                return;
            }
            if (!miner.PlaceRobot(RobotTarget, in robotOrder, Target, Yaw, TargetNormal)) return;
            if (miner.Crew.IsGuest) { miner.Notify(Localization.Text("place.sentToHost")); return; }
            // The next robot goes next to this one; without a free place or credits the mode ends.
            if (fleet.AtLimit || miner.Elevator.Freight.Credits < fleet.Spec.Price) Cancel();
        }

        // ------------------------------------------------------------------ texts

        private string RobotTitle()
        {
            var fleet = RobotFleetShown;
            if (!fleet) return string.Empty;
            string name = Localization.Text(fleet.Spec.NameKey);
            string title = moving == BuildMove.Robot ? Localization.Format("panel.moveTitle", name)
                : Localization.Format("build.price", name, fleet.Spec.Price);
            if (robotOrder.Zone.Valid && HasTarget)
                title += "  ·  " + Localization.Format("robot.zone", zoneMetres, RobotText.Depth(fleet.PlannedDepth));
            if (fleet.Spec.Filter) title += "  ·  " + RobotText.Filter(miner.Elevator.Freight.Program, fleet.PlannedFilter);
            return title;
        }

        private int RobotSignature()
        {
            var fleet = RobotFleetShown;
            if (!fleet) return 0;
            unchecked
            {
                int hash = fleet.PlannedSide;
                hash = hash * 31 + fleet.PlannedDepth;
                hash = hash * 31 + fleet.PlannedFilter;
                hash = hash * 31 + (robotOrder.Zone.Valid ? zoneMetres : -1);
                hash = hash * 31 + (takerNear ? 1 : 0);
                return hash;
            }
        }
    }
}
