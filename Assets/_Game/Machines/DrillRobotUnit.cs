using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Scene side of the first precision robot (the former drill robot, the single <c>robot</c> entry of the save):
    /// placement, work-area preview, walking and drilling animation, status light and unloading into a nearby beam hopper.
    /// It cuts the cells of its work area directly (<see cref="PrecisionCutter"/>), honouring the material filter, the
    /// layer hardness and the protected ground. The host simulates; a guest only shows the replicated state.
    /// Further precision robots run in a <see cref="GiantRobotFleet"/> with the precision spec.
    /// </summary>
    public sealed class DrillRobotUnit : MonoBehaviour
    {
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly Color Orange = new Color(.98f, .6f, .16f), Graphite = new Color(.17f, .24f, .27f),
            Mint = new Color(.38f, .84f, .68f), Violet = new Color(.62f, .38f, .95f);
        private readonly List<GameObject> outline = new List<GameObject>();
        private readonly Transform[] legs = new Transform[4];
        private VoxelPlanet planet;
        private EarthFreight wallet;
        private BeamNetwork beams;
        private Predicate<Vector3Int> foundation;
        private Func<Vector3, bool> nearBase;
        private Planets.Placement.PlanetPlacement placement;
        private readonly Vector3[] areaCorners = new Vector3[8];
        private readonly Vector3[] outlineCorners = new Vector3[8];
        private Func<Planets.Placement.PlacementResult, Planets.Placement.PlacementResult> robotRule, moveRule;
        private Material finish;
        private MaterialPropertyBlock tint;
        private Transform body, drillHead;
        private Renderer lamp;
        private BoxCollider hitBox;
        private int shownRevision = -1, outlinedArea = -1, areaRevision;
        private float walk;
        private ModelLibrary models;
        private MiningDebris dust;
        private int dustStrokes;
        private float nextTakerCheck;
        private Vector3 takerAt;
        private Func<MaterialId, bool> takes;
        private PrecisionCutter precision;
        private int plannedWidth, plannedLength, plannedDepth, plannedFilter;

        public RobotSettings Settings { get; private set; }
        public DrillRobot Robot { get; private set; }
        public bool Replica { get; set; }
        public bool Unlocked => wallet.CompletedContracts >= Settings.UnlockAfterContracts;
        /// <summary>Further takers next to the beam hoppers (buffer store …); null = beam hoppers only.</summary>
        public IRobotTaker ExtraTaker { get; set; }

        /// <summary>Precision robot type with the tuning of <see cref="Settings"/> (<see cref="RobotCatalog.From"/>).</summary>
        public RobotSpec Spec { get; private set; }
        /// <summary>Robot depot level 0–2, set from outside (limits and hardness); 0 = no depot (behaviour before depots).</summary>
        public int DepotLevel { get; set; }
        /// <summary>Shared reservation of all robot work areas; null = no overlap check (tests, before wiring).</summary>
        public WorkAreaLedger Ledger { get; set; }
        /// <summary>Further precision robots placed elsewhere (the precision fleet), counted against the limit; null = none.</summary>
        public Func<int> OthersPlaced { get; set; }
        /// <summary>Most precision robots at the current depot level (this one included).</summary>
        public int Limit => Spec.LimitAt(DepotLevel);
        /// <summary>Hardness the robot cuts now: depot stage 2 adds a class within the contract floors (decision #143).</summary>
        public int Hardness => Spec.HardnessAt(DepotLevel, wallet != null ? wallet.CompletedContracts : 0);
        /// <summary>Work area and filter of the next placement (preview, build panel).</summary>
        public int PlannedWidth => plannedWidth;
        public int PlannedLength => plannedLength;
        public int PlannedDepth => plannedDepth;
        public int PlannedFilter => plannedFilter;

        /// <summary>World stand of a robot whose work area snaps to <paramref name="centre"/> (preview: unload range circle).</summary>
        public Vector3 StandPoint(Vector3Int centre) => planet.transform.TransformPoint(RobotWorkArea.StandOf(centre));

        /// <summary>World stand of the placed robot; unloading is measured from here. Undefined while not placed.</summary>
        public Vector3 StandPoint() => Robot.Placed ? StandPoint(Robot.Area.Centre) : body.position;

        public void Initialize(VoxelPlanet planet, EarthFreight wallet, BeamNetwork beams, RobotSettings settings,
            Predicate<Vector3Int> foundation, Func<Vector3, bool> nearBase, Planets.Placement.PlanetPlacement placement,
            ModelLibrary models = null)
        {
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            robotRule = RobotRule;
            moveRule = MoveRule;
            this.models = models;
            this.planet = planet;
            this.wallet = wallet;
            this.beams = beams;
            this.foundation = foundation;
            this.nearBase = nearBase;
            Settings = settings ? settings : throw new MissingReferenceException("Bohrroboter-Einstellungen fehlen.");
            Spec = RobotCatalog.From(settings);
            plannedWidth = settings.Width;
            plannedLength = settings.Length;
            plannedDepth = settings.Depth;
            plannedFilter = MaterialFilter.All;
            Robot = new DrillRobot(settings.HopperCubicMetres, settings.StrokeSeconds, foundation)
            {
                StrokeCells = settings.StrokeCubicMetres,
                Materials = cell => this.planet.Data.MaterialAt(cell)
            };
            precision = new PrecisionCutter(Robot, planet.Data, planet.Strata)
            {
                Removed = cell => this.planet.Changed(cell, true)
            };
            finish = FieldProps.Finish();
            tint = new MaterialPropertyBlock();
            BuildBody();
            dust = new GameObject("Roboterstaub").AddComponent<MiningDebris>();
            dust.transform.SetParent(transform, false);
            dust.Prepare(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
        }

        /// <summary>Work area of the default size (<see cref="Settings"/>) at a cell; loading uses it for saves without a size.</summary>
        public RobotWorkArea AreaAt(Vector3Int centre) => new RobotWorkArea(centre, Settings.Width, Settings.Length, Settings.Depth);

        /// <summary>Work area of the next placement (<see cref="Choose"/>) at a cell.</summary>
        public RobotWorkArea PlannedAreaAt(Vector3Int centre) => new RobotWorkArea(centre, plannedWidth, plannedLength, plannedDepth);

        /// <summary>
        /// Chooses work area and material filter of the next placement. Sizes snap to the catalog options
        /// (<see cref="RobotSpec.Clamp"/>; the default size of the asset always counts), an invalid filter becomes 0.
        /// </summary>
        public void Choose(int width, int length, int depth, int filter)
        {
            if (!Spec.IsValidArea(width, length, depth)) Spec.Clamp(ref width, ref length, ref depth);
            plannedWidth = width;
            plannedLength = length;
            plannedDepth = depth;
            plannedFilter = Spec.IsValidFilter(filter) ? filter : MaterialFilter.All;
        }

        private Planets.Placement.PlacementResult RobotRule(Planets.Placement.PlacementResult result) => Check(result, false);

        private Planets.Placement.PlacementResult MoveRule(Planets.Placement.PlacementResult result) => Check(result, true);

        /// <summary>Rules of a new robot (unlock, one unit robot, limit) or of moving the placed one, then area and reservation.</summary>
        private Planets.Placement.PlacementResult Check(Planets.Placement.PlacementResult result, bool moving)
        {
            if (moving)
            {
                if (!Robot.Placed) return result.Reject("place.blocked");
            }
            else
            {
                if (!Unlocked) return result.Reject("place.locked");
                if (Robot.Placed) return result.Reject("place.robotExists");
                if (OthersPlaced != null && OthersPlaced() + 1 > Limit) return result.Reject("place.limit", Limit);
            }
            if (nearBase(result.Pose.position)) return result.Reject("place.robotBase");
            var cell = AreaCell(result.Pose.position);
            var area = moving ? new RobotWorkArea(cell, Robot.Area.Width, Robot.Area.Length, Robot.Area.Depth) : PlannedAreaAt(cell);
            // The whole work area stays clear of the elevator platform, bridge, pad and protected ground: the robot
            // walks over its area and must never climb onto the bridge or dig under the base.
            if (!AreaClear(area)) return result.Reject("place.robotBase");
            if (Ledger != null && Ledger.Overlaps(area, Robot)) return result.Reject("place.areaTaken");
            return result;
        }

        /// <summary>True if no top corner of the area stands on kept or protected ground or near the base.</summary>
        private bool AreaClear(RobotWorkArea area)
        {
            Corners(area, areaCorners);
            for (int i = 0; i < 4; i++)
            {
                Vector3 up = (areaCorners[i] - planet.transform.position).normalized;
                Vector3 ground = areaCorners[i] - up * (RobotWorkArea.Above + .5f);
                if (placement.IsKept(ground) || placement.IsProtected(ground) || nearBase(ground)) return false;
            }
            return true;
        }

        /// <summary>Evaluates the robot at an aimed terrain point; preview and placement use the same call.</summary>
        public Planets.Placement.PlacementResult Plan(Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0) =>
            placement.Evaluate(placement.Request(Planets.Placement.PlaceableKind.DrillRobot, worldTarget, yaw, normal, viewer, reach),
                robotRule, body);

        /// <summary>
        /// Evaluates moving the placed robot to an aimed point (preview and confirmation): same ground and base rules, its
        /// current area size, the reservation without its own area; no unlock, limit or price.
        /// </summary>
        public Planets.Placement.PlacementResult PlanMove(Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0) =>
            placement.Evaluate(placement.Request(Planets.Placement.PlaceableKind.DrillRobot, worldTarget, yaw, normal, viewer, reach),
                moveRule, body);

        /// <summary>Voxel cell the work area of a placement snaps to (the area follows the voxel grid).</summary>
        public Vector3Int AreaCell(Vector3 worldFoot)
        {
            Vector3 local = planet.transform.InverseTransformPoint(worldFoot);
            return Vector3Int.FloorToInt(local - local.normalized * .3f);
        }

        /// <summary>World corners (four top, four bottom) of the work area a new robot at this cell would mine (planned size).</summary>
        public void AreaCorners(Vector3Int centre, Vector3[] corners) => Corners(PlannedAreaAt(centre), corners);

        /// <summary>World corners (four top, four bottom) of any work area of this planet.</summary>
        public void Corners(RobotWorkArea area, Vector3[] corners)
        {
            for (int k = 0; k < 8; k++) corners[k] = planet.transform.TransformPoint(area.Corner(k));
        }

        public bool TryPlace(Vector3 worldTarget, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var plan = Plan(worldTarget, yaw, normal, viewer, reach);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            if (!wallet.Spend(Settings.Price)) { reason = UI.Localization.Format("place.credits", Settings.Price); return false; }
            // The robot stands as previewed: its facing is part of the confirmed pose (save and network data).
            Robot.Place(PlannedAreaAt(AreaCell(plan.Pose.position)),
                planet.transform.InverseTransformDirection(plan.Pose.rotation * Vector3.forward), plannedFilter);
            Ledger?.Reserve(Robot, Robot.Area);
            areaRevision++;
            reason = null;
            return true;
        }

        /// <summary>
        /// Moves the placed robot with its load to a new checked pose (host; free of charge). Only while it does not dig
        /// (stopped, finished or recalled); the area keeps its size and filter, the order starts again stopped.
        /// </summary>
        public bool TryMove(Vector3 worldTarget, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            if (!Robot.Configurable) { reason = UI.Localization.Text("robot.busy"); return false; }
            var plan = PlanMove(worldTarget, yaw, normal, viewer, reach);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            var area = new RobotWorkArea(AreaCell(plan.Pose.position), Robot.Area.Width, Robot.Area.Length, Robot.Area.Depth);
            Robot.Place(area, planet.transform.InverseTransformDirection(plan.Pose.rotation * Vector3.forward));
            Ledger?.Reserve(Robot, Robot.Area);
            areaRevision++;
            reason = null;
            return true;
        }

        /// <summary>
        /// New work-area size and material filter for the placed robot (host). Only while it does not dig; the area must be
        /// a catalog size, stay clear of the base and of every other reservation. Reason keys on refusal:
        /// "place.hostOnly", "robot.busy", "robot.areaInvalid", "robot.filterInvalid", "place.robotBase", "place.areaTaken".
        /// </summary>
        public bool Configure(int width, int length, int depth, int filter, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            if (!Robot.Configurable) { reason = UI.Localization.Text("robot.busy"); return false; }
            if (!Spec.IsValidArea(width, length, depth)) { reason = UI.Localization.Text("robot.areaInvalid"); return false; }
            if (!Spec.IsValidFilter(filter)) { reason = UI.Localization.Text("robot.filterInvalid"); return false; }
            var area = new RobotWorkArea(Robot.Area.Centre, width, length, depth);
            if (!AreaClear(area)) { reason = UI.Localization.Text("place.robotBase"); return false; }
            if (Ledger != null && Ledger.Overlaps(area, Robot)) { reason = UI.Localization.Text("place.areaTaken"); return false; }
            if (!Robot.Configure(area, filter)) { reason = UI.Localization.Text("robot.busy"); return false; }
            Ledger?.Reserve(Robot, Robot.Area);
            areaRevision++;
            reason = null;
            return true;
        }

        /// <summary>Recall (host): ends the order, frees the reservation; the robot waits at its stand with its load.</summary>
        public bool Recall()
        {
            if (Replica || !Robot.Recall()) return false;
            Ledger?.Release(Robot);
            return true;
        }

        public bool TryRemove()
        {
            if (Replica || !Robot.TryRemove()) return false;
            wallet.Refund(Settings.Price);
            Ledger?.Release(Robot);
            areaRevision++;
            return true;
        }

        /// <summary>
        /// Removal with load (host): the whole hopper first moves into <paramref name="catcher"/>, then the robot is
        /// removed and refunded in full. False (nothing changed) on a guest, without a robot, or when the catcher cannot
        /// take the whole load. The caller splits the catcher into backpack and salvage capsule.
        /// </summary>
        public bool TryRemove(HarvestInventory catcher)
        {
            if (Replica || !Robot.TryRemove(catcher)) return false;
            wallet.Refund(Settings.Price);
            Ledger?.Release(Robot);
            areaRevision++;
            return true;
        }

        /// <summary>E on the robot: hand its load to the player first, otherwise start or stop it.</summary>
        public string Use(HarvestInventory pack)
        {
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                moved += Robot.Hopper.TransferTo(pack, (MaterialId)m);
            if (moved > 0) return UI.Localization.Format("robot.taken", moved / HarvestInventory.CubicMetre);
            Robot.Toggle();
            return UI.Localization.Text(Robot.State == RobotState.Stopped ? "robot.halted" : "robot.started");
        }

        public RobotSnapshot Capture() => Robot.Capture();

        public void Restore(RobotSnapshot state)
        {
            var before = Robot.Area;
            Robot.Restore(state, AreaAt);
            var after = Robot.Area;
            if ((before == null) != (after == null) || (after != null &&
                    (before.Centre != after.Centre || !before.Sized(after.Width, after.Length, after.Depth))))
                areaRevision++;
            Ledger?.Track(Robot, Robot.Area, Robot.Reserves);
        }

        /// <summary>
        /// Refusals of cells too hard for the robot since it was placed, and their hardest class (HUD; saved with the
        /// robot, see <see cref="DrillRobot.RefusedCells"/>).
        /// </summary>
        public int RefusedCells => Robot != null ? Robot.RefusedCells : 0;
        public int HardestRefused => Robot != null ? Robot.HardestRefused : 0;
        /// <summary>Finished with cells left standing as too hard (HUD).</summary>
        public bool FinishedWithRest => Robot != null && Robot.FinishedWithRest;
        /// <summary>Display status (HUD, light), see <see cref="RobotStatus"/>.</summary>
        public RobotStatus Status => Robot != null ? Robot.Status : RobotStatus.Stopped;

        private void Update()
        {
            if (Robot == null) return;
            if (!Replica)
            {
                precision.Hardness = Hardness;
                Robot.Advance(Time.deltaTime, precision.Cutter);
                Unload();
            }
            // The reservation follows the robot's order (host and guest; display and placement checks only).
            Ledger?.Track(Robot, Robot.Area, Robot.Reserves);
            // Host and guest run the taker check themselves (hopper and chains are replicated); it is display only.
            if (Time.time >= nextTakerCheck)
            {
                nextTakerCheck = Time.time + .25f;
                CheckTakers();
            }
            Animate();
        }

        private void Unload()
        {
            // Each hopper within range of the stand takes the material of its port; the rest waits in the robot. The
            // stand, not the walking body, counts: a full robot stops walking and would stay out of range for good.
            if (!Robot.Placed || Robot.Hopper.Amount == 0) return;
            Vector3 stand = StandPoint(Robot.Area.Centre);
            if (beams != null) beams.Feed(Robot.Hopper, stand, Settings.UnloadRange);
            if (ExtraTaker != null && Robot.Hopper.Amount > 0) ExtraTaker.Feed(Robot.Hopper, stand, Settings.UnloadRange);
        }

        private void CheckTakers()
        {
            if (!Robot.Placed || Robot.Hopper.Amount == 0) { Robot.NoteTakers(MaterialId.None); return; }
            takerAt = StandPoint(Robot.Area.Centre);
            if (takes == null) takes = Takes;
            Robot.NoteTakers(RobotHopper.Untaken(Robot.Hopper, takes));
        }

        private bool Takes(MaterialId material) =>
            (beams != null && beams.NearestHopper(takerAt, Settings.UnloadRange, material) != null) ||
            (ExtraTaker != null && ExtraTaker.Takes(material, takerAt, Settings.UnloadRange));

        private void BuildBody()
        {
            body = new GameObject("Bohrroboter").transform;
            body.SetParent(transform, false);
            hitBox = body.gameObject.AddComponent<BoxCollider>();
            hitBox.center = Vector3.up * .75f;
            hitBox.size = new Vector3(1.4f, 1.3f, 1.6f);
            body.gameObject.AddComponent<DrillRobotMarker>().Unit = this;
            var model = models ? models.Spawn(GameModel.DrillRobot, body, finish) : null;
            if (model)
            {
                lamp = ModelLibrary.Find(model, "Statusleuchte").GetComponent<Renderer>();
                drillHead = ModelLibrary.Find(model, "Bohrkopf");
                for (int i = 0; i < legs.Length; i++) legs[i] = ModelLibrary.Find(model, $"Bein{i}");
                body.gameObject.SetActive(false);
                return;
            }
            FieldProps.Part(body, "Rumpf", PrimitiveType.Cube, Vector3.up * .9f, new Vector3(1.1f, .6f, 1.3f), Orange, finish);
            FieldProps.Part(body, "Kuppel", PrimitiveType.Sphere, new Vector3(0, 1.25f, -.15f), new Vector3(.7f, .45f, .7f), Mint, finish);
            FieldProps.Part(body, "Antenne", PrimitiveType.Cylinder, new Vector3(.3f, 1.6f, -.3f), new Vector3(.04f, .25f, .04f), Graphite, finish);
            lamp = FieldProps.Part(body, "Statusleuchte", PrimitiveType.Sphere, new Vector3(.3f, 1.88f, -.3f), Vector3.one * .16f,
                Mint, finish).GetComponent<Renderer>();
            for (int i = 0; i < legs.Length; i++)
            {
                var hip = new GameObject("Bein").transform;
                hip.SetParent(body, false);
                hip.localPosition = new Vector3(i % 2 == 0 ? -.55f : .55f, .7f, i < 2 ? .45f : -.45f);
                FieldProps.Part(hip, "Bein", PrimitiveType.Cube, Vector3.down * .35f, new Vector3(.14f, .7f, .14f), Graphite, finish);
                legs[i] = hip;
            }
            drillHead = new GameObject("Bohrkopf").transform;
            drillHead.SetParent(body, false);
            drillHead.localPosition = new Vector3(0, .45f, .5f);
            FieldProps.Part(drillHead, "Bohrscheibe", PrimitiveType.Cylinder, Vector3.zero, new Vector3(.8f, .05f, .8f), Violet, finish);
            for (int i = 0; i < 4; i++)
            {
                var tooth = FieldProps.Part(drillHead, "Zahn", PrimitiveType.Cube, Quaternion.Euler(0, i * 90, 0) * Vector3.forward * .38f,
                    new Vector3(.12f, .12f, .12f), Color.gray, finish);
                tooth.transform.localRotation = Quaternion.Euler(0, i * 90, 0);
            }
            body.gameObject.SetActive(false);
        }

        private void BuildOutline()
        {
            outlinedArea = areaRevision;
            foreach (var edge in outline) Destroy(edge);
            outline.Clear();
            if (!Robot.Placed) return;
            // The frame follows the area box (any chosen size): four top, four bottom corners.
            Corners(Robot.Area, outlineCorners);
            for (int i = 0; i < 4; i++)
            {
                outline.Add(Edge(outlineCorners[i], outlineCorners[(i + 1) % 4]));
                outline.Add(Edge(outlineCorners[4 + i], outlineCorners[4 + (i + 1) % 4]));
                outline.Add(Edge(outlineCorners[i], outlineCorners[4 + i]));
            }
        }

        private GameObject Edge(Vector3 from, Vector3 to)
        {
            var edge = FieldProps.Part(transform, "Arbeitsbereich", PrimitiveType.Cube, Vector3.zero, Vector3.one, Mint, finish);
            edge.transform.position = (from + to) * .5f;
            edge.transform.rotation = Quaternion.LookRotation(to - from, (from - planet.transform.position).normalized);
            edge.transform.localScale = new Vector3(.05f, .05f, Vector3.Distance(from, to));
            return edge;
        }

        private void Animate()
        {
            if (outlinedArea != areaRevision) BuildOutline();
            body.gameObject.SetActive(Robot.Placed);
            if (!Robot.Placed) return;
            var area = Robot.Area;
            Vector3 contact = (Vector3)Robot.CurrentContact + Vector3.one * .5f;
            Vector3 target = planet.transform.TransformPoint(contact + area.Up * 1.1f);
            Vector3 up = (target - planet.transform.position).normalized;
            if (shownRevision < 0) body.position = target;
            float step = Time.deltaTime * 2.5f;
            bool moving = Vector3.Distance(body.position, target) > .05f;
            body.position = Vector3.MoveTowards(body.position, target, step);
            Vector3 facing = Robot.Facing != Vector3.zero ? Robot.Facing : area.Forward;
            body.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.TransformDirection(facing), up), up);
            shownRevision = Robot.Revision;
            bool working = Robot.State == RobotState.Working;
            if (moving || working) walk += Time.deltaTime * (moving ? 9 : 3);
            for (int i = 0; i < legs.Length; i++)
                legs[i].localRotation = Quaternion.Euler(Mathf.Sin(walk + (i % 3 == 0 ? 0 : Mathf.PI)) * 25, 0, 0);
            if (working) drillHead.Rotate(0, Time.deltaTime * 720, 0, Space.Self);
            if (Robot.Strokes != dustStrokes)
            {
                dustStrokes = Robot.Strokes;
                Vector3 hit = planet.transform.TransformPoint(contact);
                dust.Burst(hit, up, up, MaterialId.Stone);
            }
            Color color = Robot.Status switch
            {
                RobotStatus.Working => Mint,
                RobotStatus.Backlog => new Color(1f, .72f, .2f),
                // No taker in range of the stand: violet like the beam lumps (Plan 8, R2).
                RobotStatus.NoTaker => Violet,
                RobotStatus.Finished => new Color(.35f, .55f, 1f),
                RobotStatus.FinishedWithRest => Orange,
                _ => new Color(.55f, .55f, .55f)
            };
            tint.SetColor(TintId, color);
            lamp.SetPropertyBlock(tint);
            foreach (var edge in outline) edge.SetActive(Robot.State != RobotState.Finished);
        }

        private void OnDestroy()
        {
            Ledger?.Release(Robot);
            if (finish) Destroy(finish);
        }
    }
}
