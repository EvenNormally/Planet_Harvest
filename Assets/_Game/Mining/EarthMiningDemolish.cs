using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Logistics;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Demolish mode (plan §7): started with the build panel's "Abbauen" button or N. Every frame the object under the
    /// crosshair is found (grid building, hopper, mast, robot, water pump, construction part) and described by the pure
    /// <see cref="DemolishRules"/>; it is tinted red as a whole (amber while it is locked), the HUD names it with its
    /// refund, where its content goes, or the lock. LMB removes exactly that object through the existing removal
    /// functions (host decides for a guest), the mode stays on; RMB / Esc / B end it. A removal happens only on the key
    /// edge and clears the target, which must be found again — so one press never removes two objects.
    /// </summary>
    public sealed partial class EarthMining
    {
        private static readonly int DemolishTintId = Shader.PropertyToID("_Tint");
        private static readonly Color DemolishRed = new Color(1f, .14f, .1f, 1f), DemolishLocked = new Color(1f, .62f, .12f, 1f);
        private const float DemolishBlend = .8f;
        /// <summary>Seconds after which the description of an unchanged target is refreshed (content, lock, refund).</summary>
        private const float DemolishRefreshSeconds = .2f;

        private bool demolishing;
        private DemolishTarget demolishTarget;
        private BeamLine demolishLine;
        private Transform demolishRoot;
        private bool demolishRootLocked;
        private int demolishStartFrame = -1, demolishRemoveFrame = -1, demolishSignature;
        private float demolishRefreshAt;
        private readonly List<Renderer> demolishRenderers = new List<Renderer>(64);
        private readonly List<Renderer> demolishTinted = new List<Renderer>(64);
        private readonly List<Color> demolishColours = new List<Color>(64);
        private readonly List<bool> demolishHadBlock = new List<bool>(64);
        private MaterialPropertyBlock demolishBlock;
        private System.Func<HarvestInventory, bool> pumpRemover;

        /// <summary>True while the demolish mode runs.</summary>
        public bool Demolishing => demolishing;
        /// <summary>The object aimed at in the demolish mode (<see cref="DemolishKind.None"/> without one).</summary>
        public DemolishTarget DemolishAim => demolishTarget;
        /// <summary>Scene root tinted now (null without a target and for protected objects).</summary>
        public Transform DemolishMarked => demolishRoot;
        /// <summary>Renderers that carry the tint now.</summary>
        public int DemolishTintedCount => demolishTinted.Count;
        /// <summary>Changes whenever the mode or the description of its target changes (HUD text).</summary>
        public int DemolishRevision { get; private set; }

        /// <summary>
        /// Starts the demolish mode (build panel button "Abbauen", N): closes the panel and a running preview. Only on
        /// foot on the planet. Returns true when the mode runs.
        /// </summary>
        public bool StartDemolish()
        {
            if (Location != Station.CrewLocation.Planet || Riding != null) return false;
            if (Menu == FieldMenu.Build)
            {
                panelReturn = BuildChoice.None;
                SetMenu(FieldMenu.Closed);
            }
            else if (Menu != FieldMenu.Closed) return false;
            if (demolishing) return true;
            Planner.Cancel();
            demolishing = true;
            // The press that started the mode (the panel button is a left click) never removes anything.
            demolishStartFrame = Time.frameCount;
            ClearDemolishAim();
            Planner.Input.Sync(true);
            DemolishRevision++;
            return true;
        }

        /// <summary>Ends the demolish mode and takes the marking away.</summary>
        public void StopDemolish()
        {
            if (!demolishing) return;
            demolishing = false;
            ClearDemolishAim();
            DemolishRevision++;
        }

        private void ClearDemolishAim()
        {
            Unmark();
            if (demolishTarget.Kind != DemolishKind.None) DemolishRevision++;
            demolishTarget = default;
            demolishLine = null;
            demolishSignature = 0;
            demolishRefreshAt = 0;
        }

        /// <summary>One frame of the mode: V opens the build plan, the aim is described and marked, LMB removes.</summary>
        private void StepDemolish()
        {
            DropToolInput();
            if (Equipment.gameObject.activeSelf) Equipment.gameObject.SetActive(false);
            if (Planner.Input.Panel || Planner.Input.OpenPanel)
            {
                OpenBuildPanel();
                return;
            }
            AimDemolish();
            if (Planner.Input.Confirm && Time.frameCount > demolishStartFrame + 1) DemolishAimed();
        }

        /// <summary>
        /// Removes the marked object (LMB in the demolish mode; a guest asks the host). False without a removable target,
        /// for a second call in the same frame, and when the removal was refused (the reason is shown). Afterwards the
        /// target is cleared and has to be aimed at again.
        /// </summary>
        public bool DemolishAimed()
        {
            if (!demolishing || Time.frameCount == demolishRemoveFrame) return false;
            var target = demolishTarget;
            if (target.Kind == DemolishKind.None)
            {
                Notify(UI.Localization.Text("demolish.none"));
                return false;
            }
            if (!target.Allowed)
            {
                Notify(target.LockArgument != null ? UI.Localization.Format(target.LockReason, target.LockArgument)
                    : UI.Localization.Text(target.LockReason));
                return false;
            }
            int robots = target.Kind == DemolishKind.Robot ? RobotCount((RobotFleet)target.Fleet) : 0;
            if (!DemolishRules.StillValid(target, robots)) { ClearDemolishAim(); return false; }
            var line = demolishLine;
            demolishRemoveFrame = Time.frameCount;
            // The marking goes first: the object's renderers disappear with it.
            ClearDemolishAim();
            switch (target.Kind)
            {
                case DemolishKind.Building: return Buildings && Buildings.TryRemove(target.Id);
                case DemolishKind.Module: return Modules && Modules.TryRemove(target.Id);
                case DemolishKind.BeamNode: return line != null && target.Node < line.NodeCount && RemoveBeamNode(line, target.Node);
                case DemolishKind.Robot: return RemoveRobot((RobotFleet)target.Fleet, target.Index, target.ExpectedCount);
                case DemolishKind.Pump: return RemovePump();
                default: return false;
            }
        }

        /// <summary>Finds and describes the aimed object; marks it when it changed.</summary>
        private void AimDemolish()
        {
            Transform root = null;
            BeamLine line = null;
            int signature = 0;
            DemolishKind kind = DemolishKind.None;
            int building = 0, node = -1, robot = -1, module = 0;
            RobotFleet fleet = RobotFleet.Drill;
            string protectedKey = null;
            bool hitSomething = BuildHit(out var hit);
            if (hitSomething)
            {
                var collider = hit.collider;
                if (Pump && collider.transform.IsChildOf(Pump.transform))
                {
                    if (Pump.Pump.Built) { kind = DemolishKind.Pump; root = Pump.transform; signature = 5; }
                }
                else if (BasePad && collider.transform.IsChildOf(BasePad.transform))
                {
                    kind = DemolishKind.Protected;
                    protectedKey = "teleport.basePad";
                    signature = 61;
                }
                else if (Elevator && collider.transform.IsChildOf(Elevator.transform))
                {
                    kind = DemolishKind.Protected;
                    protectedKey = "building.elevatorBase";
                    signature = 62;
                }
                else if (ClassifyBuildHit(hit, out building, out line, out node, out fleet, out robot, out module))
                {
                    if (building > 0) { kind = DemolishKind.Building; root = Buildings.RootOf(building); signature = 1000 + building; }
                    else if (module > 0) { kind = DemolishKind.Module; root = Modules.RootOf(module); signature = 2000000 + module; }
                    else if (line != null)
                    {
                        kind = DemolishKind.BeamNode;
                        root = node < line.NodeRoots.Count ? line.NodeRoots[node] : null;
                        signature = 3000000 + LineIndex(line) * 512 + node;
                    }
                    else
                    {
                        kind = DemolishKind.Robot;
                        root = fleet == RobotFleet.Drill
                            ? (Robot ? collider.GetComponentInParent<Machines.DrillRobotMarker>()?.transform : null)
                            : FleetOf(fleet) is Machines.GiantRobotFleet f && f && robot < f.Count ? f.Body(robot) : null;
                        signature = 4000000 + (int)fleet * 4096 + robot;
                    }
                }
            }
            // Masts have no collider: the crosshair on the pole itself marks the mast too.
            if (kind == DemolishKind.None &&
                NodeOnRay(view.transform.position, view.transform.forward, hitSomething ? hit.distance : BuildReach, out line, out node))
            {
                kind = DemolishKind.BeamNode;
                root = node < line.NodeRoots.Count ? line.NodeRoots[node] : null;
                signature = 3000000 + LineIndex(line) * 512 + node;
            }
            if (kind == DemolishKind.None)
            {
                if (demolishTarget.Kind != DemolishKind.None) ClearDemolishAim();
                return;
            }
            // The same object as before: its description is refreshed a few times a second (content, lock, refund).
            if (signature == demolishSignature && Time.unscaledTime < demolishRefreshAt && (root == demolishRoot || !root)) return;
            var described = Describe(kind, building, line, node, fleet, robot, module, protectedKey);
            if (described.Kind == DemolishKind.None)
            {
                if (demolishTarget.Kind != DemolishKind.None) ClearDemolishAim();
                return;
            }
            if (signature != demolishSignature || !Same(described, demolishTarget)) DemolishRevision++;
            demolishTarget = described;
            demolishLine = line;
            demolishSignature = signature;
            demolishRefreshAt = Time.unscaledTime + DemolishRefreshSeconds;
            if (described.Kind == DemolishKind.Protected) root = null;
            bool locked = !described.Allowed;
            if (root != demolishRoot || locked != demolishRootLocked)
            {
                Unmark();
                Mark(root, locked);
            }
        }

        private static bool Same(in DemolishTarget a, in DemolishTarget b) =>
            a.Kind == b.Kind && a.Id == b.Id && a.Line == b.Line && a.Node == b.Node && a.Fleet == b.Fleet && a.Index == b.Index &&
            a.ExpectedCount == b.ExpectedCount && a.Refund == b.Refund && a.Content == b.Content && a.Destination == b.Destination &&
            ReferenceEquals(a.NameKey, b.NameKey) && ReferenceEquals(a.LockReason, b.LockReason) &&
            ReferenceEquals(a.NoteKey, b.NoteKey) && Equals(a.LockArgument, b.LockArgument) && Equals(a.NoteArgument, b.NoteArgument);

        private DemolishTarget Describe(DemolishKind kind, int building, BeamLine line, int node, RobotFleet fleet, int robot,
            int module, string protectedKey)
        {
            long room = Inventory != null ? Inventory.Free : 0;
            switch (kind)
            {
                case DemolishKind.Protected:
                    return DemolishRules.Protected(protectedKey);
                case DemolishKind.Pump:
                    return DemolishRules.ForPump(Pump.Settings.PumpPrice, Pump.Pump.Tank.Amount, room);
                case DemolishKind.Building:
                {
                    var standing = Buildings.Ledger.Find(building);
                    if (standing == null) return default;
                    int dependent = standing.Kind == BuildingKind.Depot ? DepotRobots() : 0;
                    return DemolishRules.ForBuilding(building, standing.Entry, standing.Level, Buildings.Hint(building).Stored, room, dependent);
                }
                case DemolishKind.Module:
                {
                    var part = Modules.Ledger.Find(module);
                    if (part == null) return default;
                    string locked = Modules.LockReason(module, out object argument);
                    return DemolishRules.ForModule(module, part.Entry.NameKey, part.Entry.Price, locked, argument);
                }
                case DemolishKind.BeamNode:
                {
                    if (line == null || node < 0 || node >= line.NodeCount) return default;
                    int refund = node == 0 ? Beams.HopperPriceOf(line.Tier(0)) : Beams.MastPriceOf(line.Tier(node));
                    return DemolishRules.ForNode(LineIndex(line), node, node == 0, line.MastCount, refund, Total(LoadOf(line, node)), room);
                }
                case DemolishKind.Robot:
                {
                    if (fleet == RobotFleet.Drill)
                    {
                        if (!Robot || !Robot.Robot.Placed) return default;
                        return DemolishRules.ForRobot((int)fleet, 0, 1, Robot.Spec.NameKey, Robot.Spec.Price, Robot.Robot.Hopper.Amount, room);
                    }
                    var f = FleetOf(fleet);
                    if (!f || (uint)robot >= (uint)f.Count) return default;
                    return DemolishRules.ForRobot((int)fleet, robot, f.Count, f.Spec.NameKey, f.Spec.Price, f.Robot(robot).Hopper.Amount, room);
                }
                default:
                    return default;
            }
        }

        /// <summary>Standing robots of the types that need a depot (they stay when the last depot goes).</summary>
        private int DepotRobots()
        {
            int count = 0;
            for (var fleet = RobotFleet.Precision; fleet <= RobotFleet.Giant; fleet++)
                if (FleetOf(fleet) is Machines.GiantRobotFleet f && f && f.Spec.NeedsDepot) count += f.Count;
            return count;
        }

        private int LineIndex(BeamLine line)
        {
            var lines = Beams.Lines;
            for (int i = 0; i < lines.Count; i++)
                if (ReferenceEquals(lines[i], line)) return i;
            return -1;
        }

        private static long Total(long[] content)
        {
            long total = 0;
            for (int m = 1; m < content.Length; m++) total += content[m];
            return total;
        }

        // ------------------------------------------------------------------ marking

        /// <summary>Tints every renderer of <paramref name="root"/> (red, amber while locked) and remembers what it replaced.</summary>
        private void Mark(Transform root, bool locked)
        {
            demolishRoot = root;
            demolishRootLocked = locked;
            if (!root) return;
            demolishBlock ??= new MaterialPropertyBlock();
            root.GetComponentsInChildren(false, demolishRenderers);
            Color mark = locked ? DemolishLocked : DemolishRed;
            for (int i = 0; i < demolishRenderers.Count; i++)
            {
                var renderer = demolishRenderers[i];
                var material = renderer.sharedMaterial;
                if (!material || !material.HasProperty(DemolishTintId)) continue;
                renderer.GetPropertyBlock(demolishBlock);
                bool had = !demolishBlock.isEmpty;
                Color original = had && demolishBlock.HasColor(DemolishTintId) ? demolishBlock.GetColor(DemolishTintId)
                    : material.GetColor(DemolishTintId);
                Color tinted = Color.Lerp(original, mark, DemolishBlend);
                tinted.a = original.a;
                demolishBlock.SetColor(DemolishTintId, tinted);
                renderer.SetPropertyBlock(demolishBlock);
                demolishTinted.Add(renderer);
                demolishColours.Add(original);
                demolishHadBlock.Add(had);
            }
            demolishRenderers.Clear();
        }

        /// <summary>Takes the tint away in the same frame the target changes (renderers that are gone are skipped).</summary>
        private void Unmark()
        {
            for (int i = 0; i < demolishTinted.Count; i++)
            {
                var renderer = demolishTinted[i];
                if (!renderer) continue;
                if (!demolishHadBlock[i]) { renderer.SetPropertyBlock(null); continue; }
                renderer.GetPropertyBlock(demolishBlock);
                demolishBlock.SetColor(DemolishTintId, demolishColours[i]);
                renderer.SetPropertyBlock(demolishBlock);
            }
            demolishTinted.Clear();
            demolishColours.Clear();
            demolishHadBlock.Clear();
            demolishRoot = null;
            demolishRootLocked = false;
        }

        // ------------------------------------------------------------------ removals the mode adds

        /// <summary>
        /// Local player: dismantles robot <paramref name="index"/> of a type that held <paramref name="expectedCount"/>
        /// robots when it was marked. A guest sends the count along; the host refuses a request whose count is stale
        /// (another removal came first), so one index never removes two robots.
        /// </summary>
        public bool RemoveRobot(RobotFleet fleet, int index, int expectedCount)
        {
            if (Crew.IsGuest) { Crew.RequestRobot("robot_remove", fleet, index, expectedCount); return true; }
            if (RobotCount(fleet) != expectedCount) { NoticeTo(RiderId, "place.gridChanged"); return false; }
            return RemoveRobot(fleet, index, Inventory, RiderId);
        }

        /// <summary>Local player: dismantles the water pump (a guest asks the host).</summary>
        public bool RemovePump()
        {
            if (Crew.IsGuest) { Crew.Request("pump_remove", 0); return true; }
            return RemovePump(Inventory, RiderId);
        }

        /// <summary>
        /// Dismantles the water pump (host and solo): its price back, the tank into <paramref name="pack"/>, the rest into a
        /// salvage capsule at the pump. The lake keeps what was drawn; every cubic metre of water stays booked.
        /// </summary>
        public bool RemovePump(HarvestInventory pack, int owner)
        {
            if (!Pump || !Pump.Pump.Built) { NoticeTo(owner, "place.gridChanged"); return false; }
            pumpRemover ??= into =>
            {
                var tank = Pump.Pump.Tank;
                if (tank.Amount > 0 && tank.TransferTo(into, MaterialId.Water) <= 0) return false;
                if (tank.Amount > 0) return false;
                Pump.Pump.Unbuild();
                Elevator.Freight.Refund(Pump.Settings.PumpPrice);
                return true;
            };
            Vector3 drop = planet.transform.InverseTransformPoint(Pump.transform.position);
            var outcome = RemoveWithLoad(LoadOf(Pump.Pump.Tank), drop, pack, pumpRemover, out long toPack, out long toCapsule);
            return ReportRemoval(outcome, owner, toPack, toCapsule, "pump.removed", "pump.removedLoad", null);
        }
    }
}
