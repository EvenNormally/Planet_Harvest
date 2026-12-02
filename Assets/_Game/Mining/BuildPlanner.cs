using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Mining
{
    /// <summary>What the build mode places.</summary>
    public enum BuildChoice { None, Beam, Robot, GiantRobot }

    /// <summary>
    /// Build mode with preview. B (pad: d-pad up) picks the next hopper or mast, J (d-pad left) the drill robot.
    /// A see-through ghost follows the aimed ground: green = valid, red = invalid with a short reason in the HUD,
    /// plus foundation, beam range and link (masts) or work area (robot). LMB/E/right trigger builds, RMB/Esc/B
    /// cancels, wheel, Q/R or the shoulder buttons turn in 15° steps, G toggles snapping (mast onto the range
    /// circle of the last node). Credits are spent only on confirm; a guest sends the full pose to the host, which
    /// checks it with the same <see cref="PlacementService"/> call.
    /// </summary>
    [RequireComponent(typeof(EarthMining))]
    public sealed class BuildPlanner : MonoBehaviour
    {
        public const float YawStep = 15;
        private readonly Vector3[] corners = new Vector3[8];
        private EarthMining miner;
        private RadialPlayer player;
        private PlacementGhost ghost;
        private bool airTarget;

        public BuildChoice Active { get; private set; }
        public PlacementResult Preview { get; private set; }
        public bool HasTarget { get; private set; }
        public float Yaw { get; private set; }
        public bool Snap { get; private set; } = true;
        /// <summary>Beam port the player aims at (or the mast preview would connect to); 0 = none.</summary>
        public int AimedPort { get; private set; }
        /// <summary>Aimed ground point and normal of the current preview (world).</summary>
        public Vector3 Target { get; private set; }
        public Vector3 TargetNormal { get; private set; }

        private void Awake()
        {
            miner = GetComponent<EarthMining>();
            player = GetComponent<RadialPlayer>();
        }

        /// <summary>Starts (or switches) the build mode; the same choice again cancels it.</summary>
        public void Toggle(BuildChoice choice)
        {
            if (Active == choice) { Cancel(); return; }
            Active = choice;
            if (!ghost) ghost = PlacementGhost.Create(null);
            ghost.Hide();
        }

        public void Cancel()
        {
            Active = BuildChoice.None;
            HasTarget = false;
            AimedPort = 0;
            if (miner && miner.Beams) miner.Beams.PreviewPort = 0;
            if (ghost) ghost.Hide();
        }

        /// <summary>Name and price of what would be built, for the HUD.</summary>
        public string Title => Active == BuildChoice.GiantRobot
            ? Localization.Format("build.price", Localization.Text("giant.name"), Machines.GiantRobotSpec.Price)
            : Active == BuildChoice.Robot
            ? Localization.Format("build.price", Localization.Text("build.robot"), miner.Robot.Settings.Price)
            : miner.Beams.HasHopper
                ? Localization.Format("build.price", Localization.Format("build.mast", miner.Beams.MastCount + 1), miner.Beams.Settings.MastPrice)
                : Localization.Format("build.price", Localization.Text("build.hopper"), miner.Beams.Settings.HopperPrice);

        /// <summary>Localized state of the preview: why it is red, or that the site is clear.</summary>
        public string Status
        {
            get
            {
                if (!HasTarget) return Localization.Text("place.noGround");
                if (!Preview.Valid) return Localization.Format(Preview.Reason, Preview.Argument);
                if (Active != BuildChoice.Beam || !miner.Beams.HasHopper) return Localization.Text("place.ok");
                var beams = miner.Beams;
                int port = beams.BestPort(Preview.Pose.position, beams.Active, AimedPort, out string problem, out float distance);
                if (port > 0) return Localization.Format("build.portLink", beams.PortMaterial(port).Name());
                if (problem != null) return Localization.Format("build.portUnusable", Localization.Text(problem));
                return distance < float.MaxValue
                    ? Localization.Format("build.portDistance", distance, beams.PortRange)
                    : Localization.Text("place.ok");
            }
        }

        public string Hint => Localization.Format(Active == BuildChoice.Beam && miner.Beams.HasHopper ? "build.hintMast" : "build.hint",
            Localization.Text(Snap ? "settings.on" : "settings.off"));

        /// <summary>Re-evaluates and shows the preview for the current view without reading input (screenshots, tools).</summary>
        public void Refresh()
        {
            if (Active == BuildChoice.None) return;
            Evaluate();
            Show();
        }

        /// <summary>Runs one frame of the build mode. Returns true if it consumed the input of this frame.</summary>
        internal bool Tick(bool cancelPressed)
        {
            if (Active == BuildChoice.None) return false;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            if (cancelPressed || mouse?.rightButton.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                Cancel();
                miner.Notify(Localization.Text("build.cancelled"));
                return true;
            }
            float scroll = mouse?.scroll.ReadValue().y ?? 0;
            if (scroll > 0 || keys?.rKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true) Yaw += YawStep;
            if (scroll < 0 || keys?.qKey.wasPressedThisFrame == true || pad?.leftShoulder.wasPressedThisFrame == true) Yaw -= YawStep;
            Yaw = Mathf.Repeat(Yaw, 360);
            if (keys?.gKey.wasPressedThisFrame == true) Snap = !Snap;
            Evaluate();
            Show();
            bool confirm = player.MinePressed || player.InteractPressed || pad?.rightTrigger.wasPressedThisFrame == true;
            if (confirm && HasTarget)
            {
                if (!Preview.Valid) miner.Notify(Status);
                else Confirm();
            }
            return true;
        }

        private void Evaluate()
        {
            var view = miner.View.transform;
            HasTarget = false;
            AimedPort = 0;
            miner.Beams.PreviewPort = 0;
            bool mast = Active == BuildChoice.Beam && miner.Beams.HasHopper;
            // Ports sit high on the platform rim: look further for them than for the ground.
            bool hitSomething = Physics.Raycast(view.position, view.forward, out var hit, mast ? PortAimReach : EarthMining.BuildReach,
                ~(1 << 2), QueryTriggerInteraction.Ignore);
            int port = mast && hitSomething ? PortOf(hit.collider) : 0;
            if (port == 0 && hitSomething && hit.distance > EarthMining.BuildReach) hitSomething = false;
            airTarget = !hitSomething && mast;
            if (!hitSomething && !airTarget) return;
            if (port > 0)
            {
                // Aiming at a port snaps the mast onto a free site in front of it (Weiterentwicklung von PlanIntakeMast).
                AimedPort = port;
                miner.Beams.PreviewPort = port;
                Preview = miner.Beams.PlanPortMast(port, view.position + view.forward * EarthMining.BuildReach, view.position,
                    EarthMining.BuildReach, Yaw, out var site, out var siteNormal);
                Target = site;
                TargetNormal = siteNormal;
                HasTarget = true;
                return;
            }
            if (hitSomething && hit.collider.GetComponentInParent<Voxel.VoxelPlanet>() != miner.Planet) return;
            Vector3 target = airTarget ? view.position + view.forward * (EarthMining.BuildReach * .65f) : hit.point;
            Vector3 normal = airTarget ? Vector3.zero : hit.normal;
            if (mast && Snap && !airTarget) SnapToRange(ref target, ref normal);
            Target = target;
            TargetNormal = normal;
            HasTarget = true;
            Preview = Plan(target, Yaw, normal, view.position, EarthMining.BuildReach);
            if (mast && Preview.Valid) miner.Beams.PreviewPort = miner.Beams.BestPort(Preview.Pose.position, miner.Beams.Active, 0, out _, out _);
        }

        /// <summary>How far the build ray looks for a beam port on the platform rim.</summary>
        public const float PortAimReach = 24;

        /// <summary>Port index of a collider (COL_Port_XX or anything under SE_Port_XX), 0 for anything else.</summary>
        private static int PortOf(Collider collider)
        {
            for (var t = collider.transform; t; t = t.parent)
            {
                var part = t.GetComponent<Art.ModelPart>();
                if (part && part.Port > 0) return part.Port;
            }
            return 0;
        }

        /// <summary>Same evaluation the host runs for a guest request.</summary>
        internal PlacementResult Plan(Vector3 target, float yaw, Vector3 normal, Vector3 viewer, float reach) =>
            Active == BuildChoice.GiantRobot ? miner.Fleet.Plan(target, yaw, normal, viewer, reach)
            : Active == BuildChoice.Robot ? miner.Robot.Plan(target, yaw, normal, viewer, reach) : miner.Beams.Plan(target, yaw, normal, viewer, reach, airTarget);

        /// <summary>Pulls a mast that would be out of range onto the range circle of the last node (or out of its spacing).</summary>
        private void SnapToRange(ref Vector3 target, ref Vector3 normal)
        {
            var beams = miner.Beams;
            Vector3 last = beams.LastFoot;
            Vector3 centre = miner.Planet.transform.position;
            Vector3 up = (last - centre).normalized;
            Vector3 along = Vector3.ProjectOnPlane(target - last, up);
            float distance = along.magnitude;
            if (distance < .01f) return;
            float wanted = Mathf.Clamp(distance, beams.Settings.MinimumSpacing + .2f, beams.Settings.Range - .3f);
            if (Mathf.Approximately(wanted, distance)) return;
            Vector3 guess = last + along / distance * wanted;
            Vector3 radial = (guess - centre).normalized;
            if (miner.Placement.Ground.Cast(guess + radial * 6, -radial, 14, out float d, out var n))
            {
                Vector3 snapped = guess + radial * 6 - radial * d;
                // Snap only within the player's reach; otherwise the preview explains the range problem itself.
                if (Vector3.Distance(miner.View.transform.position, snapped) > EarthMining.BuildReach) return;
                target = snapped;
                normal = n;
            }
        }

        private void Show()
        {
            if (!HasTarget || Preview.Pose.rotation.Equals(default(Quaternion))) { ghost.Hide(); return; }
            var models = miner.Elevator.Models;
            var kind = Active == BuildChoice.GiantRobot ? Art.GameModel.MiningMech : Active == BuildChoice.Robot ? Art.GameModel.DrillRobot
                : miner.Beams.HasHopper ? Art.GameModel.TractorMast : Art.GameModel.BeamHopper;
            ghost.Show(kind, models);
            var footprint = miner.Placement.Catalog.Footprint(Active == BuildChoice.GiantRobot ? PlaceableKind.GiantRobot
                : Active == BuildChoice.Robot ? PlaceableKind.DrillRobot : miner.Beams.NextKind);
            ghost.Pose(Preview, footprint, airTarget);
            Vector3 centre = miner.Planet.transform.position;
            if (Active == BuildChoice.Beam)
            {
                ghost.HideArea();
                if (miner.Beams.HasHopper)
                {
                    ghost.Circle(miner.Beams.LastFoot, miner.Beams.Settings.Range, centre);
                    Vector3 foot = Preview.Pose.position;
                    int port = Preview.Valid ? miner.Beams.BestPort(foot, miner.Beams.Active, AimedPort, out _, out _) : 0;
                    ghost.Link(miner.Beams.Orb(miner.Beams.MastCount), miner.Beams.MastEmitter(foot),
                        port > 0 ? miner.Beams.PortPoint(port) : (Vector3?)null);
                }
                else
                {
                    ghost.HideCircle();
                    ghost.HideLink();
                }
                return;
            }
            ghost.HideCircle();
            ghost.HideLink();
            if (Active == BuildChoice.GiantRobot) miner.Fleet.AreaCorners(miner.Fleet.AreaCell(Preview.Pose.position), corners);
            else miner.Robot.AreaCorners(miner.Robot.AreaCell(Preview.Pose.position), corners);
            ghost.Area(corners);
        }

        private void Confirm()
        {
            var view = miner.View.transform;
            if (miner.Crew.IsGuest && Active == BuildChoice.GiantRobot)
            {
                miner.Crew.RequestPlacement("giant_robot_place", Target, Yaw, TargetNormal);
                miner.Notify(Localization.Text("place.sentToHost"));
                return;
            }
            if (Active == BuildChoice.GiantRobot)
            {
                // A giant robot is a single machine per placement: the mode closes after building.
                if (!miner.Fleet.TryPlace(Target, out var refused, Yaw, TargetNormal, view.position, EarthMining.BuildReach)) { miner.Notify(refused); return; }
                miner.Notify(Localization.Text("giant.placed"));
                Cancel();
                return;
            }
            if (miner.Crew.IsGuest)
            {
                miner.Crew.RequestPlacement(Active == BuildChoice.Robot ? "robot_place" : airTarget ? "build_air" : "build", Target, Yaw, TargetNormal, AimedPort);
                miner.Notify(Localization.Text("place.sentToHost"));
                return;
            }
            string name = Active == BuildChoice.Robot ? Localization.Text("build.robot")
                : miner.Beams.HasHopper ? Localization.Format("build.mast", miner.Beams.MastCount + 1) : Localization.Text("build.hopper");
            bool built = Active == BuildChoice.Robot
                ? miner.Robot.TryPlace(Target, out var reason, Yaw, TargetNormal, view.position, EarthMining.BuildReach)
                : miner.Beams.TryBuild(Target, miner.Elevator.Freight, out reason, Yaw, TargetNormal, view.position, EarthMining.BuildReach, airTarget, AimedPort);
            if (!built) { miner.Notify(reason); return; }
            var line = miner.Beams.StatusLine;
            bool linked = Active == BuildChoice.Beam && line != null && line.MastCount > 0 && miner.Beams.IsConnected(line) && miner.Beams.Active == null;
            miner.Notify(Active == BuildChoice.Robot ? Localization.Text("build.robotPlaced")
                : linked ? Localization.Format("build.portConnected", miner.Beams.PortMaterial(line.Port).Name())
                : Localization.Format("build.built", name));
            // The robot is a single machine; the beam chain usually grows mast by mast, so its mode stays open.
            if (Active == BuildChoice.Robot) Cancel();
        }

        private void OnDisable() => Cancel();

        private void OnDestroy()
        {
            if (ghost) Destroy(ghost.gameObject);
        }
    }
}
