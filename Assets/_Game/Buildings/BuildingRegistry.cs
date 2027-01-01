using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>What the HUD shows for the building under the crosshair (<see cref="BuildingRegistry.Hint"/>).</summary>
    public struct BuildingHint
    {
        /// <summary>Building id, 0 = none.</summary>
        public int Id;
        public BuildingKind Kind;
        /// <summary>Localization key of the name (<c>building.&lt;id&gt;</c>).</summary>
        public string NameKey;
        /// <summary>Level index (0 = level 1) and number of levels.</summary>
        public int Level, Tiers;
        public SupportState Support;
        /// <summary>Supported share of the footprint (0..1, HUD "support n %").</summary>
        public float SupportShare;
        public bool Paused, SwitchedOff, Moving;
        public BuildingLamp Lamp;
        /// <summary>Stored volume and capacity (cm³ units of <see cref="HarvestInventory"/>); 0 for kinds without storage.</summary>
        public long Stored, Capacity;
        /// <summary>Sorter: the material that waits most for room in its container.</summary>
        public MaterialId Waiting;
        /// <summary>Pumps: what the pump does now, and its rate with the pump hub (m³ per minute). Else default.</summary>
        public bool IsPump;
        public PumpStatus Pump;
        public float PumpRate;
        /// <summary>Pumps: remaining volume of the body it draws from (cm³); 0 without one.</summary>
        public long BodyRemaining;
        public bool Valid => Id > 0;
    }

    /// <summary>What a standing building shows and does right now, for its sounds (<see cref="BuildingRegistry.Heard"/>).</summary>
    internal struct HeardBuilding
    {
        public int Id, Level;
        public BuildingKind Kind;
        public GridAddress Address;
        /// <summary>Middle of the model (world).</summary>
        public Vector3 Position;
        /// <summary>Being moved by the player (out of operation, its lamp says nothing).</summary>
        public bool Moving;
        /// <summary>Glides down to new ground.</summary>
        public bool Lowering;
        /// <summary>Colour shown on the lamp; -1 before its first check.</summary>
        public BuildingLamp Lamp;
        /// <summary>0..1: how hard it works (pumps: the share that moves, others: works or not).</summary>
        public float Effort;
        /// <summary>Pumps and pump hub: turns of the crank per second at full effort; 0 for other kinds.</summary>
        public float Turns;
        /// <summary>Signals of its movement table: door, gate or roof, work.</summary>
        public bool Door, Gate, Works;
        /// <summary>Movements started so far (<see cref="LogisticsRig"/>, <see cref="PumpRig"/>).</summary>
        public int HeadTurns, FlapMoves, LegMoves, PipeMoves;
        /// <summary>Cargo dock: samples of material sent so far; this vehicle's service has begun, has ended.</summary>
        public int Lumps;
        public bool DockBegan, DockEnded;
    }

    /// <summary>
    /// Scene side of the grid buildings (plan §3–§4, §8): owns the <see cref="BuildingLedger"/>, keeps one scene object per
    /// building (<c>Gebäude:&lt;id&gt;</c> at the middle of the front edge, forward out of the operating side, with the
    /// named points <c>Gebäude:&lt;id&gt;.Ausgabe</c>, <c>.Port_In</c>, <c>.Port_Out</c>), watches their support, and wires
    /// every building into the existing systems (beam endpoints and sources, pump hub, depot levels,
    /// workshop delivery, survey finds, field teleporter). The build panel calls the public API only: solo and host
    /// decide at once with <see cref="BuildRules"/>, a guest sends the same request as an intent (<c>building_*</c>) and
    /// the host decides with the same rules. Every refusal names exactly one localization key and its argument
    /// (<see cref="LastReason"/>, <see cref="LastArgument"/>, and the message shown).
    /// </summary>
    [DefaultExecutionOrder(LogisticsClock.BuildingOrder)]
    public sealed class BuildingRegistry : MonoBehaviour, IBeamRoutes
    {
        /// <summary>Support checks per frame (plan §8).</summary>
        public const int SupportChecksPerFrame = 4;
        /// <summary>Seconds the lowering of a building takes on screen (the ledger changes at once).</summary>
        public const float LowerSeconds = 3f;
        /// <summary>A player within this distance of a workshop's footprint stands at it (orders, cancellations, stages).</summary>
        public const float WorkshopReach = 6f;
        /// <summary>Ground ray above and below a delivery point (metres).</summary>
        private const float DeliveryLift = 4f, DeliveryDepth = 10f;

        private sealed class View
        {
            public int Id;
            public BuildingKind Kind;
            public GridAddress Address;
            public float Foot = float.NaN, Foundation = float.NaN;
            public int Level = -1;
            public Transform Root, Model;
            public BoxCollider Box;
            public BuildingPoints Points;
            public BuildingLamp Lamp = (BuildingLamp)(-1);
            public bool Seen;
            public Vector3 Target, LowerFrom;
            public float LowerStart = -1;
            /// <summary>Moving parts of a water building (null for other kinds and for models without parts).</summary>
            public PumpRig Rig;
            /// <summary>Seconds not shown yet (far rigs are stepped every third frame).</summary>
            public float RigTime;
            /// <summary>Moving parts of a logistics building (merger, sorter, drone stations), or null.</summary>
            public LogisticsRig Logistics;
            /// <summary>Moving parts after a movement table (workshop and the other rebuilt models), or null.</summary>
            public BuildingRig Moving;
            /// <summary>Content revision seen last and until when the building counts as working (logistics rigs).</summary>
            public int SeenContent = -1;
            public float WorkingUntil;
            /// <summary>Where the hand-over beam of a floating pump starts (null for the other kinds).</summary>
            public Transform Emitter;
            /// <summary>Cargo dock: what it does with the vehicle on its pad, and which one that is (-1: none).</summary>
            public DockActivity Dock;
            public int DockVehicle = -1;
            /// <summary>Cargo dock: what this stay on the pad has been announced already (bits of <see cref="DockTold"/>).</summary>
            public int DockTold;
            public float NextLump;
            public int Lumps;
            public MaterialId LumpMaterial;
            /// <summary>Cargo dock: the emitter head at the tip of its boom (null: the intake port stands in).</summary>
            public Transform Head;
            /// <summary>Drone sender: the perches of its second and third drone (looked up once; entries may be null).</summary>
            public Transform[] Perches;
        }

        private sealed class SurveySlot
        {
            public int Id, Level = -1;
            public GridAddress Address;
            public float Foot = float.NaN;
            public readonly SurveyFinds Finds = new SurveyFinds();
        }

        /// <summary>A pump's place seen from the water: what its intake reaches (recomputed when it moves) and its stroke fraction.</summary>
        private sealed class PumpSlot
        {
            public int Id;
            public BuildingKind Kind;
            public GridAddress Address;
            public float Foot = float.NaN;
            public WaterIntakeSpot Spot;
            public double Carry;
            public PumpStatus Status = PumpStatus.Paused;
            /// <summary>0..1: how hard the pump works right now (moved share of the last steps; animation and sound).</summary>
            public float Effort;
            /// <summary>Time of the next ring on the water at the intake.</summary>
            public float NextRipple;
            /// <summary>A floating pump stands on the bed: judged at the calm line, so the swell never moves its legs.</summary>
            public bool Aground = true;
        }

        private readonly List<View> views = new List<View>(16);
        private readonly List<PumpSlot> pumps = new List<PumpSlot>(8);
        private readonly List<WaterSource> waterSources = new List<WaterSource>(8);
        private int shownWater = -1, hubLevel = -1;
        private int shownFloat = -1, floating;
        private readonly List<BuildingEndpoint> endpoints = new List<BuildingEndpoint>(8);
        private readonly List<BufferSource> sources = new List<BufferSource>(8);
        private readonly List<SurveySlot> surveys = new List<SurveySlot>(2);
        private readonly SupportWatch watch = new SupportWatch();
        private readonly long[] load = new long[HarvestInventory.MaterialSlots];
        private readonly Vector3[] zonePositions = new Vector3[WorkshopLayout.MaxAssemblyCandidates],
            zoneForwards = new Vector3[WorkshopLayout.MaxAssemblyCandidates];
        private bool legacyPending;
        private float nextLegacyTry;
        private MaterialPropertyBlock lampBlock;
        private EarthMining miner;
        private VoxelPlanet planet;
        private Material finish;
        private VoxelGround voxelGround;
        private Func<PlacementRequest, PlacementResult> evaluate;
        private Func<Pose, BuildingEntry, string> deckCheck;
        /// <summary>Original surface of the planet for the height limit (cached: the preview checks every frame).</summary>
        private Func<Vector3, float> surfaceRadius;
        private Transform ignoredRoot;
        private Func<HarvestInventory, bool> remover;
        private int removingId, removedRefund;
        private string removeReason;
        private int shownRevision = -1, nextSurvey;
        private bool hubDirty = true, linksDirty;
        /// <summary>Removals the local player asked for: their sound plays at the click, not when the building goes.</summary>
        private readonly Audio.RecentIds ownRemovals = new Audio.RecentIds();

        /// <summary>The standing buildings (host state, replicated to guests).</summary>
        public BuildingLedger Ledger { get; } = new BuildingLedger();
        /// <summary>Changes with every layout change of the ledger (build, move, upgrade, removal, load).</summary>
        public int Revision => Ledger.Revision;
        /// <summary>Building under the crosshair within E reach this frame (0 = none; set by <c>EarthMining</c>).</summary>
        public int Aimed { get; private set; }
        /// <summary>Hint of the aimed building (Id 0 when none).</summary>
        public BuildingHint AimedHint => Hint(Aimed);
        /// <summary>Highest depot level (-1 = no depot, 0 = level 1, 1 = level 2).</summary>
        public int DepotLevel => DepotRules.LevelOf(Ledger);
        /// <summary>Localization key of the last refusal of a local call (null after a success) and its argument.</summary>
        public string LastReason { get; private set; }
        public object LastArgument { get; private set; }
        private CourierViews courierViews, collectorViews;
        /// <summary>Robot boxes for the collection drones, filled again every step (reused, no allocation).</summary>
        private readonly List<Crate> crates = new List<Crate>(64);
        private Func<int, Vector3?> padOf;
        private CourierSpot spotOf;

        /// <summary>The window of the first drone sender (button in the elevator's shipping terminal); its routes part lists them all.</summary>
        public bool OpenCourierRoutes()
        {
            for (int i = 0; i < Ledger.Count; i++)
                if (Ledger[i].Kind == BuildingKind.DroneSender) return miner.OpenDevice(Mining.DeviceTarget.Building(Ledger[i].Id));
            return Refuse(miner.RiderId, "courier.none", null);
        }

        /// <summary>Courier drones shown now (tests).</summary>
        public int CouriersShown => courierViews?.Visible ?? 0;
        /// <summary>Collection drones shown now (tests).</summary>
        public int CollectorsShown => collectorViews?.Visible ?? 0;

        /// <summary>Planet-local landing pad of a drone station, or null (no view yet, other kind).</summary>
        public Vector3? PadOf(int id)
        {
            var view = ViewOf(id);
            if (view == null || !view.Root || (view.Kind != BuildingKind.DroneSender && view.Kind != BuildingKind.DroneReceiver &&
                                               view.Kind != BuildingKind.CollectorStation)) return null;
            return planet.transform.InverseTransformPoint(PointOrTop(view, view.Points.Launch));
        }

        /// <summary>Anchors of the perches on which the second and third drone of a sender wait (Tools/Blender/gebaeude/g14).</summary>
        private static readonly string[] PerchNames = { "Warte1", "Warte2" };

        /// <summary>
        /// Where a drone stands at a drone station (planet-local) and the way the deck faces: place 0 is the deck itself
        /// (<see cref="PadOf"/>), 1 and 2 the perches of a sender. False without a view or without that anchor in the model.
        /// </summary>
        private bool SpotOf(int id, int place, out Vector3 local, out Vector3 forward)
        {
            local = forward = default;
            var view = ViewOf(id);
            if (view == null || !view.Root || (view.Kind != BuildingKind.DroneSender && view.Kind != BuildingKind.DroneReceiver)) return false;
            Transform point = view.Points.Launch;
            if (place > 0)
            {
                if (place > PerchNames.Length || !view.Model) return false;
                if (view.Perches == null)
                {
                    view.Perches = new Transform[PerchNames.Length];
                    for (int i = 0; i < PerchNames.Length; i++) view.Perches[i] = Art.ModelLibrary.Find(view.Model, PerchNames[i]);
                }
                point = view.Perches[place - 1];
                if (!point) return false;
            }
            local = planet.transform.InverseTransformPoint(PointOrTop(view, point));
            forward = planet.transform.InverseTransformDirection(view.Root.forward);
            return true;
        }

        /// <summary>Courier drones standing at home at their senders now (tests).</summary>
        public int CouriersAtHome => courierViews?.AtHome ?? 0;

        /// <summary>Highest working pump hub level (-1 = none): every pump's rate factor (<see cref="PumpHubRules.Factor"/>).</summary>
        public int HubLevel => hubLevel;
        private WaterWorks Works => miner.Water;
        private Planets.WaterLevels Levels => miner.Landscape ? miner.Landscape.Water : null;
        private EarthFreight Wallet => miner.Elevator.Freight;
        private BuildSites Sites => miner.Sites;
        /// <summary>Standing construction modules (decks, volumes, sites they keep), or null without the module registry.</summary>
        private Construction.ModuleLedger Modules => miner && miner.Modules ? miner.Modules.Ledger : null;
        private bool Guest => miner.Crew != null && miner.Crew.IsGuest;
        private Matrix4x4 PlanetToWorld => planet.transform.localToWorldMatrix;

        // ------------------------------------------------------------------ setup

        internal void Initialize(EarthMining mining)
        {
            miner = mining ? mining : throw new ArgumentNullException(nameof(mining));
            planet = miner.Planet;
            finish = Art.FieldProps.Finish();
            lampBlock = new MaterialPropertyBlock();
            padOf = PadOf;
            spotOf = SpotOf;
            courierViews = new CourierViews(transform, finish, miner.Elevator ? miner.Elevator.Models : null);
            collectorViews = new CourierViews(transform, finish, miner.Elevator ? miner.Elevator.Models : null);
            voxelGround = new VoxelGround(planet);
            // Construction modules are left out of the physics overlap: the module ledger decides building volumes
            // (BuildWorld.Modules), so a plate above the roof or a wall along the outline does not block.
            evaluate = request => miner.Placement.Evaluate(request, null, ignoredRoot, true, false, true);
            deckCheck = (pose, entry) => miner.Placement.Obstruction(pose, entry.Footprint, ignoredRoot);
            surfaceRadius = planet.Earth != null ? planet.Earth.SurfaceRadius : null;
            remover = catcher => BuildRules.Remove(removingId, Ledger, Sites, Wallet, catcher, out removedRefund, out removeReason,
                Modules);
            planet.CellMined += OnCellMined;
            if (miner.Beams) miner.Beams.Routes = this;
            Sync();
        }

        // IBeamRoutes: the courier routes count as connections when the links are checked for loops.
        int IBeamRoutes.RouteCount => Ledger.Count;

        void IBeamRoutes.Route(int index, out int from, out int to)
        {
            var building = Ledger[index];
            bool sends = building.Kind == BuildingKind.DroneSender;
            from = sends ? building.Id : 0;
            to = sends ? CourierRules.Target(building.Config) : 0;
        }

        /// <summary>
        /// A sorter's waiting material whose outlets all lack a chain, and the first such outlet (-1 = nothing is stuck).
        /// </summary>
        public int StuckOutlet(int id, out MaterialId material)
        {
            material = MaterialId.None;
            var building = Ledger.Find(id);
            if (building == null || building.Kind != BuildingKind.Sorter || !miner.Beams) return -1;
            int linked = 0;
            for (int o = 0; o < SorterRules.Outlets; o++)
                if (miner.Beams.LinkCount(new BeamLinkRef(BeamDevice.Building, id, o)) > 0) linked |= 1 << o;
            return SorterRules.Stuck(building.Config, building.Content, linked, out material);
        }

        private void OnDestroy()
        {
            if (planet) planet.CellMined -= OnCellMined;
            if (miner && miner.Beams)
            {
                foreach (var endpoint in endpoints) miner.Beams.UnregisterEndpoint(endpoint);
                foreach (var source in sources) miner.Beams.UnregisterSource(source);
                foreach (var source in waterSources) miner.Beams.UnregisterSource(source);
            }
            foreach (var view in views) DestroyView(view);
            views.Clear();
            if (finish) Destroy(finish);
        }

        private void OnCellMined(Vector3Int cell)
        {
            if (watch.Count > 0) watch.Touch(planet.Data.ChunkKey(cell));
        }

        // ------------------------------------------------------------------ load, join, network

        /// <summary>
        /// Applies validated buildings of a save or the host (call after the build sites). A guest update with the same
        /// layout only replaces the stored material. Null (older saves) = no buildings. Every support is checked again.
        /// </summary>
        public void Restore(BuildingsSnapshot state, bool contentOnly = false)
        {
            if (contentOnly && Ledger.RestoreContent(state)) return;
            Ledger.Restore(state, Sites != null ? Sites.Capture() : null, Wallet.Program);
            Sync();
            watch.MarkAll();
            // Workshops of saves before version 19 are rebuilt or refunded by the host with the next frame.
            legacyPending = true;
            nextLegacyTry = 0;
        }

        // ------------------------------------------------------------------ frame

        /// <summary>EarthMining: nothing aimed this frame.</summary>
        internal void ClearAim() => Aimed = 0;

        /// <summary>EarthMining: the crosshair rests on building <paramref name="id"/> within E reach.</summary>
        internal void Aim(int id) => Aimed = Ledger.Find(id) != null ? id : 0;

        /// <summary>Time this component's frame work took (frame benchmark, QA-010).</summary>
        public double LastFrameMs { get; private set; }

        /// <summary>Managed allocations of that frame work; counted only while the frame benchmark asks (FrameMeter).</summary>
        public int LastFrameAllocations { get; private set; }

        private void Update()
        {
            long started = global::PlanetHarvest.Core.FrameMeter.Begin();
            Tick();
            LastFrameMs = global::PlanetHarvest.Core.FrameMeter.End(started, out int allocated);
            LastFrameAllocations = allocated;
        }

        private void Tick()
        {
            if (!miner) return;
            if (Ledger.Revision != shownRevision) Sync();
            CheckSupport();
            AnimateLowering();
            UpdateLamps();
            StepSurvey();
            if (hubDirty) ApplyHub();
            StepPumps(Time.deltaTime);
            StepRigs(Time.deltaTime);
            StepCouriers(Time.deltaTime);
            StepDocks();
            ShowDocks();
            StepCollectors(Time.deltaTime);
            if (legacyPending && !Guest && Time.time >= nextLegacyTry) ConvertLegacyWorkshops();
            if (hubDirty) ApplyHub();
            if (linksDirty)
            {
                linksDirty = false;
                if (miner.Beams) miner.Beams.Reevaluate();
            }
        }

        private void CheckSupport()
        {
            if (Sites == null) return;
            Matrix4x4 matrix = PlanetToWorld;
            for (int n = 0; n < SupportChecksPerFrame && watch.TryNext(out int id); n++)
            {
                var building = Ledger.Find(id);
                if (building == null) continue;
                var before = building.Support;
                BuildRules.Support(id, Ledger, Sites, matrix, voxelGround, out _);
                if (building.Support == before) continue;
                hubDirty = true;
                linksDirty = true;
                if (building.Support == SupportState.Lost)
                    miner.Notify(UI.Localization.Format("building.noSupport", UI.Localization.Text(building.Entry.NameKey)));
            }
        }

        private void AnimateLowering()
        {
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                if (view.LowerStart < 0 || !view.Root) continue;
                float t = Mathf.Clamp01((Time.time - view.LowerStart) / LowerSeconds);
                view.Root.position = Vector3.Lerp(view.LowerFrom, view.Target, t * t * (3 - 2 * t));
                if (t >= 1) view.LowerStart = -1;
            }
        }

        private void UpdateLamps()
        {
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                var building = Ledger.Find(view.Id);
                if (building == null) continue;
                var lamp = LampOf(building);
                // Pumps: amber while the tank is full, red when the water is gone or out of reach.
                if (lamp == BuildingLamp.Works && PumpRules.IsPump(building.Kind))
                {
                    var status = PumpStatusOf(building.Id);
                    lamp = status == PumpStatus.Pumping ? BuildingLamp.Works : status == PumpStatus.Full ? BuildingLamp.AtRisk
                        : BuildingLamp.Stopped;
                }
                if (lamp == view.Lamp) continue;
                view.Lamp = lamp;
                BuildingModels.SetLamp(view.Points.Lamp, lamp, lampBlock);
            }
        }

        private void StepSurvey()
        {
            if (surveys.Count == 0 || planet.Data == null) return;
            nextSurvey = (nextSurvey + 1) % surveys.Count;
            var slot = surveys[nextSurvey];
            var building = Ledger.Find(slot.Id);
            if (building == null || building.Paused) return;
            // First pass with a share of the frame budget per station, afterwards a slow refresh.
            int budget = slot.Finds.Cycles == 0 ? SurveyFinds.FrameBudget / 2 : SurveyFinds.RefreshBudget;
            slot.Finds.Step(new VoxelOreSource(planet.Data), budget);
        }

        private void ApplyHub()
        {
            hubDirty = false;
            hubLevel = PumpHubRules.LevelOf(Ledger);
        }

        /// <summary>
        /// The pumps (host: draws water into the tanks and hands it on to ball tanks; everyone: status, water lines and
        /// the floating pumps riding on them). No allocation.
        /// </summary>
        private void StepPumps(float seconds)
        {
            var works = Works;
            if (works == null) return;
            bool host = !Guest;
            // The sea sinks only as far as the stages of the cannon allow (SeaPlan); lakes have no reserve.
            int sea = miner.Planet && miner.Planet.Earth != null ? miner.Planet.Earth.SeaIndex : -1;
            long seaReserve = sea >= 0 && Wallet != null
                ? Progression.SeaPlan.Reserve(Wallet.Program, Wallet.CompletedContracts, works.Capacity(sea)) : 0;
            for (int i = 0; i < pumps.Count; i++)
            {
                var slot = pumps[i];
                var building = Ledger.Find(slot.Id);
                if (building == null) continue;
                long moved = 0;
                long reserve = slot.Spot.Body == sea ? seaReserve : 0;
                double rate = PumpRules.Rate(building.Kind, building.Level, hubLevel);
                if (host && !building.Paused && slot.Spot.Found)
                    moved = PumpRules.Advance(works, slot.Spot.Body, slot.Spot.FloorFill, building.Content, rate, seconds, ref slot.Carry, reserve);
                slot.Status = PumpRules.StatusOf(building, works, slot.Spot, reserve);
                // Effort: the host knows what moved; a guest reads the status (a full tank that drains keeps pumping).
                float target = host ? (rate * seconds > 0 ? Mathf.Clamp01((float)(moved / (rate * seconds))) : 0)
                    : slot.Status == PumpStatus.Pumping ? 1 : 0;
                slot.Effort = Mathf.MoveTowards(slot.Effort, target, seconds * (target > slot.Effort ? 1 / 1.2f : 1 / 2.5f));
            }
            if (works.Revision != shownWater) SyncWaterLines();
            var levels = Levels;
            if (levels == null) return;
            // Floating pumps ride on the swell: every frame while there are waves, otherwise when a level moved.
            if (levels.ShownRevision != shownFloat || (levels.Swell > 0 && floating > 0))
            {
                shownFloat = levels.ShownRevision;
                FloatViews(levels);
            }
            RippleIntakes(levels);
        }

        /// <summary>Rings on the water where a working pump draws (visual only).</summary>
        private void RippleIntakes(Planets.WaterLevels levels)
        {
            float now = Time.time;
            for (int i = 0; i < pumps.Count; i++)
            {
                var slot = pumps[i];
                if (slot.Effort < .3f || !slot.Spot.Found || now < slot.NextRipple || levels.Empty(slot.Spot.Body)) continue;
                slot.NextRipple = now + .9f + (slot.Id % 5) * .07f;
                Vector3 direction;
                if (PumpRules.Floats(slot.Kind))
                {
                    var view = ViewOf(slot.Id);
                    if (view == null || !view.Model) continue;
                    direction = planet.transform.InverseTransformPoint(view.Model.position).normalized;
                }
                else direction = slot.Spot.Point.normalized;
                Art.WaterRipples.Add(planet.transform.TransformPoint(direction * levels.Surface(slot.Spot.Body, direction)), 1.4f);
            }
        }

        /// <summary>
        /// Moves the parts of the water buildings near the camera (<see cref="PumpRig"/>): fully within
        /// <see cref="PumpRig.FullDistance"/>, every third frame up to <see cref="PumpRig.ReducedDistance"/>. Host and guest
        /// derive the same picture from the pump status. No allocation.
        /// </summary>
        private void StepRigs(float seconds)
        {
            Vector3 eye = miner.View ? miner.View.transform.position : miner.transform.position;
            var levels = Levels;
            int frame = Time.frameCount;
            float hubEffort = -1;
            // The assembly pictures start their beams at the hook and arms of the workshop model.
            var assembly = miner.Vehicles ? miner.Vehicles.Assembly : null;
            if (assembly != null) assembly.WorkshopModel ??= WorkshopModelOf;
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                if ((view.Rig == null && view.Logistics == null && view.Moving == null) || !view.Model) continue;
                float distance = (view.Model.position - eye).sqrMagnitude;
                if (distance > PumpRig.ReducedDistance * PumpRig.ReducedDistance) { view.RigTime = 0; continue; }
                view.RigTime += seconds;
                if (distance > PumpRig.FullDistance * PumpRig.FullDistance && (frame + view.Id) % 3 != 0) continue;
                var building = Ledger.Find(view.Id);
                if (building == null) continue;
                // A movement table adds its parts on top of the pump or logistics rig of the same building.
                if (view.Moving != null) view.Moving.Step(view.RigTime, MovingInput(view, building, ref hubEffort));
                if (view.Logistics != null)
                {
                    view.Logistics.Step(view.RigTime, LogisticsInput(view, building));
                    view.RigTime = 0;
                    continue;
                }
                if (view.Rig == null)
                {
                    view.RigTime = 0;
                    continue;
                }
                var input = new PumpRigInput { Drop = -1 };
                if (building.Content != null && building.Content.Capacity > 0)
                    input.Fill = (float)((double)building.Content.Amount / building.Content.Capacity);
                if (building.Kind == BuildingKind.PumpHub)
                {
                    // The hub turns as hard as the busiest pump it drives.
                    if (hubEffort < 0) hubEffort = HubEffort();
                    input.Effort = building.Paused || building.Support == SupportState.Lost ? 0 : hubEffort;
                    input.Speed = PumpHubRules.Factor(building.Level);
                }
                else if (PumpRules.IsPump(building.Kind))
                {
                    var slot = SlotOf(building.Id);
                    input.Effort = slot != null ? slot.Effort : 0;
                    input.Speed = PumpSpeed(building);
                    if (slot != null && slot.Spot.Found && levels != null)
                    {
                        float line = levels.Shown(slot.Spot.Body);
                        float foot = planet.transform.InverseTransformPoint(view.Model.position).magnitude;
                        input.Drop = Mathf.Max(0, foot - line);
                        input.Intake = view.Model.InverseTransformDirection(planet.transform.TransformPoint(slot.Spot.Point) - view.Model.position);
                        input.Settled = PumpRules.Floats(building.Kind) && slot.Aground;
                    }
                    else input.Settled = PumpRules.Floats(building.Kind);
                }
                view.Rig.Step(view.RigTime, input);
                view.RigTime = 0;
            }
        }

        /// <summary>
        /// State a logistics rig shows: working while its store changed within the last 1.2 s (replicated, so guests see
        /// the same), the sorter's last outlet (host), the chains feeding a merger, a courier docked on a station's pad.
        /// </summary>
        private LogisticsRigInput LogisticsInput(View view, Building building)
        {
            var input = new LogisticsRigInput { Outlet = -1 };
            if (building.Content != null)
            {
                if (building.Content.Revision != view.SeenContent)
                {
                    if (view.SeenContent >= 0) view.WorkingUntil = Time.time + 1.2f;
                    view.SeenContent = building.Content.Revision;
                }
                if (building.Content.Capacity > 0) input.Fill = (float)((double)building.Content.Amount / building.Content.Capacity);
            }
            input.Working = !building.Paused && Time.time < view.WorkingUntil;
            switch (building.Kind)
            {
                case BuildingKind.Sorter:
                    input.Outlet = building.Split.LastOutlet;
                    break;
                case BuildingKind.Merger:
                    if (miner.Beams)
                    {
                        var lines = miner.Beams.Lines;
                        for (int i = 0; i < lines.Count; i++) if (lines[i].EndpointId == building.Id) input.Inlets++;
                    }
                    break;
                case BuildingKind.CollectorStation:
                    var collectors = Ledger.Collectors;
                    for (int i = 0; i < collectors.Count; i++)
                        if (collectors[i].Station == building.Id && collectors[i].Phase == CollectorPhase.Unloading) input.Docked = true;
                    input.Working |= input.Docked;
                    break;
                case BuildingKind.DroneSender:
                case BuildingKind.DroneReceiver:
                    // Clamps, arm and the light in the coupling follow the drone on the deck (CourierDock): the receiver's
                    // drum and gate run while the crate empties, not only once the load is booked.
                    var pose = CourierDock.Of(Ledger.Couriers, building.Id, building.Kind == BuildingKind.DroneSender, out input.Docked);
                    input.Clamp = pose.Clamp;
                    input.Arm = pose.Arm;
                    input.Flow = pose.Flow;
                    input.Working |= pose.Flow;
                    break;
            }
            return input;
        }

        /// <summary>
        /// State a table-driven rig shows. Workshop: its machines follow the order being built (<see cref="AssemblyView.Drive"/>)
        /// and rest while it only waits; its door opens for players in front of or behind it, its gate for players near it,
        /// while a vehicle waits in the bay and while drones fetch parts in front of it.
        /// </summary>
        private BuildingRigInput MovingInput(View view, Building building, ref float hubEffort)
        {
            var input = new BuildingRigInput { Powered = !building.Paused && building.Support != SupportState.Lost };
            if (building.Content != null)
            {
                // Every store works while its content changes (replicated, so guests see the same).
                if (building.Content.Revision != view.SeenContent)
                {
                    if (view.SeenContent >= 0) view.WorkingUntil = Time.time + 1.2f;
                    view.SeenContent = building.Content.Revision;
                }
                if (building.Content.Capacity > 0) input.Fill = (float)((double)building.Content.Amount / building.Content.Capacity);
            }
            input.Working = input.Powered && Time.time < view.WorkingUntil;
            // A dock works for as long as it serves the vehicle on its pad: gate, boom, beam head, signal rollers, beacon.
            if (building.Kind == BuildingKind.CargoDock) input.Working |= input.Powered && DockRules.Runs(view.Dock);
            if (building.Kind == BuildingKind.PumpHub)
            {
                if (hubEffort < 0) hubEffort = HubEffort();
                input.Working |= input.Powered && hubEffort > .05f;
            }
            else if (PumpRules.IsPump(building.Kind))
            {
                var slot = SlotOf(building.Id);
                input.Working |= input.Powered && slot != null && slot.Effort > .05f;
            }
            if (building.Kind != BuildingKind.Workshop)
            {
                // Doors and hatches open for a player close to the building.
                Vector2 size = BuildingModels.Size(building.Kind);
                float reach = Mathf.Max(size.x, size.y) * .5f + 3;
                var riders = miner.Vehicles.RiderTransform;
                for (int seat = 0; seat < Core.CrewRoster.MaxPlayers && riders != null; seat++)
                {
                    var player = riders(seat);
                    if (player && (player.position - view.Model.position).sqrMagnitude < reach * reach) input.AtDoor = true;
                }
                switch (building.Kind)
                {
                    // The station scans all the time it runs.
                    case BuildingKind.Survey:
                        input.Working = input.Powered;
                        break;
                    // A transfer: somebody just left from or arrived at this pad.
                    case BuildingKind.Teleporter:
                        input.Working = input.Powered && Time.unscaledTime - miner.LastTeleport < 4 &&
                                        (miner.transform.position - view.Model.position).sqrMagnitude < 12 * 12;
                        break;
                    // Bays charge while robots are in service.
                    case BuildingKind.Depot:
                        input.Working = input.Powered && miner.Fleet && miner.Fleet.Count > 0;
                        break;
                }
                if (building.Kind == BuildingKind.Hangar && miner.Drones)
                {
                    // Roof open and lift up while a drone launches or lands; clamps and fuel arms hold a docked one.
                    miner.Drones.HangarTraffic(building.Id, view.Model.position, 16, out bool near, out bool docked);
                    input.AtGate = near || docked;
                    input.Working = input.Powered && docked;
                }
                return input;
            }
            var bay = miner.Vehicles;
            // Crane, arms, lift and turntable follow the vehicle being built (a function of the order's progress).
            bay.Assembly?.Drive(building.Id, ref input);
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var kind = (VehicleKind)i;
                bool ordered = bay.OrderWorkshop(kind) == building.Id && bay.OrderPlace(kind, out _, out _);
                if (!ordered && bay.ParkedPosition(kind, out Vector3 parked) && WorkshopLayout.InBay(view.Model.InverseTransformPoint(parked)))
                    input.AtGate = true;
            }
            for (int seat = 0; seat < Core.CrewRoster.MaxPlayers; seat++)
            {
                var player = bay.RiderTransform?.Invoke(seat);
                if (!player) continue;
                Vector3 at = view.Model.InverseTransformPoint(player.position);
                input.AtDoor |= WorkshopLayout.NearDoor(at);
                input.AtGate |= WorkshopLayout.NearGate(at);
            }
            return input;
        }

        /// <summary>How fast a pump's drive turns against its base speed: pump hub and level.</summary>
        private float PumpSpeed(Building pump) => PumpHubRules.Factor(hubLevel) * (1 + .3f * pump.Level);

        /// <summary>Effort (0..1) of the busiest pump: the pump hub turns as hard as that.</summary>
        private float HubEffort()
        {
            float effort = 0;
            for (int n = 0; n < pumps.Count; n++) effort = Mathf.Max(effort, pumps[n].Effort);
            return effort;
        }

        /// <summary>Model of building <paramref name="id"/> (for a workshop its frame is the hall frame), or null.</summary>
        private Transform WorkshopModelOf(int id) => ViewOf(id)?.Model;

        /// <summary>Table-driven rig of building <paramref name="id"/>, or null (tests).</summary>
        public BuildingRig MovingRigOf(int id) => ViewOf(id)?.Moving;

        /// <summary>Logistics rig of building <paramref name="id"/>, or null (tests).</summary>
        public LogisticsRig LogisticsRigOf(int id) => ViewOf(id)?.Logistics;

        /// <summary>Crank angle of the rig of building <paramref name="id"/> in degrees; -1 without a rig (tests, sound).</summary>
        public float RigAngle(int id) => ViewOf(id)?.Rig?.CrankAngle ?? -1;

        /// <summary>Buildings with a scene object, for <see cref="Heard"/>.</summary>
        internal int HeardCount => views.Count;

        /// <summary>
        /// Building number <paramref name="index"/> (below <see cref="HeardCount"/>) as the sound hears it; false when it is not
        /// shown. The signals of the moving parts rest beyond <see cref="PumpRig.ReducedDistance"/>, where nothing is heard. No
        /// allocation.
        /// </summary>
        internal bool Heard(int index, out HeardBuilding heard)
        {
            heard = default;
            var view = views[index];
            var building = Ledger.Find(view.Id);
            if (building == null || !view.Model) return false;
            heard.Id = view.Id;
            heard.Level = view.Level;
            heard.Kind = view.Kind;
            heard.Address = view.Address;
            heard.Position = view.Model.position;
            heard.Moving = building.Moving;
            heard.Lowering = view.LowerStart >= 0;
            heard.Lamp = view.Lamp;
            heard.Lumps = view.Lumps;
            heard.DockBegan = (view.DockTold & DockToldStart) != 0;
            heard.DockEnded = (view.DockTold & DockToldEnd) != 0;
            if (view.Moving != null)
            {
                heard.Door = view.Moving.Signal(BuildingRig.Door) > 0;
                heard.Gate = view.Moving.Signal(BuildingRig.Gate) > 0;
                heard.Works = view.Moving.Signal(BuildingRig.Work) > 0;
            }
            if (view.Logistics != null)
            {
                heard.HeadTurns = view.Logistics.HeadTurns;
                heard.FlapMoves = view.Logistics.FlapMoves;
            }
            if (view.Rig != null)
            {
                heard.LegMoves = view.Rig.LegMoves;
                heard.PipeMoves = view.Rig.PipeMoves;
            }
            // Pumps by what they move, also without a rig; a dock by the vehicle it serves.
            if (PumpRules.IsPump(view.Kind))
            {
                heard.Effort = PumpEffort(view.Id);
                heard.Turns = PumpRig.GeometryOf(view.Kind).Turns * PumpSpeed(building);
            }
            else if (building.Paused) heard.Effort = 0;
            else if (view.Kind == BuildingKind.PumpHub)
            {
                heard.Effort = HubEffort();
                heard.Turns = PumpRig.GeometryOf(view.Kind).Turns * PumpHubRules.Factor(building.Level);
            }
            else if (view.Kind == BuildingKind.CargoDock) heard.Effort = DockRules.Runs(view.Dock) ? 1 : 0;
            else heard.Effort = heard.Works ? 1 : 0;
            return true;
        }

        /// <summary>Buildings taken down by others so far, and where the last one stood (sound).</summary>
        internal int GoneCount { get; private set; }
        internal Vector3 GoneAt { get; private set; }

        /// <summary>Courier drones for the sound: number <paramref name="index"/> below <see cref="CouriersShown"/>.</summary>
        internal Drones.HeardDrone HeardCourier(int index) => courierViews.Heard(index);
        /// <summary>Collection drones for the sound: number <paramref name="index"/> below <see cref="CollectorsShown"/>.</summary>
        internal Drones.HeardDrone HeardCollector(int index) => collectorViews.Heard(index);

        /// <summary>The water lines follow the reservoirs (rules at once, the picture smoothly; <c>WaterLevels</c>).</summary>
        private void SyncWaterLines()
        {
            var works = Works;
            var levels = Levels;
            if (works == null || levels == null) return;
            shownWater = works.Revision;
            for (int body = 0; body < works.Count && body < levels.Count; body++) levels.SetFill(body, (float)works.Fill(body));
        }

        /// <summary>Applies the reservoirs to the water lines now (after loading and joining, before the first frame).</summary>
        public void RefreshWater() => SyncWaterLines();

        /// <summary>Floating buildings ride on the shown water line and settle on the bed when it is gone.</summary>
        private void FloatViews(Planets.WaterLevels levels)
        {
            Matrix4x4 matrix = PlanetToWorld;
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                if (!PumpRules.Floats(view.Kind) || !view.Root) continue;
                var building = Ledger.Find(view.Id);
                if (building == null || !BuildRules.TryPose(building, Sites, matrix, out Pose pose)) continue;
                Vector2 size = BuildingModels.Size(view.Kind);
                view.Target = FloatPosition(building, pose, levels) + pose.rotation * Vector3.forward * (size.y * .5f);
                view.Root.position = view.Target;
                // The outlet rides along: reach and beam follow the water line.
                for (int s = 0; s < waterSources.Count; s++)
                    if (waterSources[s].SourceId == view.Id) waterSources[s].OutletPosition = PointOrTop(view, view.Points.PortOut);
            }
        }

        /// <summary>Footprint centre of a floating building on the shown water line (its bed pose lifted along its up).</summary>
        private Vector3 FloatPosition(Building building, Pose bedPose, Planets.WaterLevels levels)
        {
            var slot = SlotOf(building.Id);
            if (slot != null) slot.Aground = true;
            if (levels == null || slot == null || !slot.Spot.Found || levels.Empty(slot.Spot.Body)) return bedPose.position;
            Vector3 local = planet.transform.InverseTransformPoint(bedPose.position);
            float footRadius = local.magnitude;
            slot.Aground = PumpRules.FloatLift(levels.Shown(slot.Spot.Body), footRadius) <= 0;
            // The raft is six metres wide: it follows the swell at its centre only half.
            float line = levels.Shown(slot.Spot.Body) + levels.WaveAt(slot.Spot.Body, local / footRadius, footRadius) * .5f;
            return bedPose.position + bedPose.rotation * Vector3.up * PumpRules.FloatLift(line, footRadius);
        }

        private PumpSlot SlotOf(int id)
        {
            for (int i = 0; i < pumps.Count; i++) if (pumps[i].Id == id) return pumps[i];
            return null;
        }

        /// <summary>What pump <paramref name="id"/> does now (Paused for unknown ids and other kinds).</summary>
        public PumpStatus PumpStatusOf(int id) => SlotOf(id)?.Status ?? PumpStatus.Paused;

        /// <summary>0..1: how hard pump <paramref name="id"/> works right now (animation, sound).</summary>
        public float PumpEffort(int id) => SlotOf(id)?.Effort ?? 0;

        /// <summary>What the intake of pump <paramref name="id"/> reaches (Body -1 for unknown ids).</summary>
        public WaterIntakeSpot IntakeOf(int id) => SlotOf(id)?.Spot ?? new WaterIntakeSpot { Body = -1 };

        /// <summary>Recomputes the intakes of the pumps that are new or stand somewhere else (layout changes only).</summary>
        private void SyncPumps()
        {
            for (int i = pumps.Count - 1; i >= 0; i--)
                if (Ledger.Find(pumps[i].Id) == null) pumps.RemoveAt(i);
            var levels = Levels;
            floating = 0;
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                if (!PumpRules.IsPump(building.Kind)) continue;
                if (PumpRules.Floats(building.Kind)) floating++;
                var slot = SlotOf(building.Id);
                if (slot == null)
                {
                    slot = new PumpSlot { Id = building.Id, Kind = building.Kind };
                    pumps.Add(slot);
                }
                if (slot.Address == building.Address && slot.Foot == building.Foot) continue;
                slot.Address = building.Address;
                slot.Foot = building.Foot;
                slot.Carry = 0;
                slot.Spot = new WaterIntakeSpot { Body = -1 };
                if (levels == null || !Sites.TryGet(building.Address.Site, out var site)) continue;
                slot.Spot = WaterIntake.Probe(levels, SurfaceGrid.Centre(site, building.Address, building.Cells, building.Foot),
                    PumpRules.Reach(building.Kind), PumpRules.Lift(building.Kind));
            }
        }

        private void ApplyDepot()
        {
            // The robots count depot levels 0–2 (0 = none); the ledger -1–1.
            int level = DepotRules.LevelOf(Ledger) + 1;
            if (miner.Fleet) miner.Fleet.DepotLevel = level;
            if (miner.Precision) miner.Precision.DepotLevel = level;
            if (miner.Sweepers) miner.Sweepers.DepotLevel = level;
        }

        // ------------------------------------------------------------------ scene objects

        /// <summary>Rebuilds what changed after a layout change (views, endpoints, survey lists, support watch, depot, hub).</summary>
        private void Sync()
        {
            shownRevision = Ledger.Revision;
            if (Sites == null) return;
            Matrix4x4 matrix = PlanetToWorld;
            for (int i = 0; i < views.Count; i++) views[i].Seen = false;
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                var view = ViewOf(building.Id);
                if (view != null && view.Kind != building.Kind)
                {
                    DestroyView(view);
                    views.Remove(view);
                    view = null;
                }
                bool fresh = view == null;
                if (fresh)
                {
                    view = CreateView(building);
                    views.Add(view);
                }
                view.Seen = true;
                bool remodel = fresh || view.Level != building.Level || view.Foundation != building.Foundation;
                bool moved = fresh || view.Address != building.Address || view.Foot != building.Foot;
                bool lowered = !fresh && view.Address == building.Address && building.Foot < view.Foot;
                Vector3 shownBefore = view.Root.position;
                if (remodel) Remodel(view, building);
                if (moved || remodel) Place(view, building, matrix);
                if (lowered && moved)
                {
                    view.LowerFrom = shownBefore;
                    view.LowerStart = Time.time;
                    view.Root.position = shownBefore;
                }
                view.Address = building.Address;
                view.Foot = building.Foot;
                view.Foundation = building.Foundation;
                view.Level = building.Level;
            }
            for (int i = views.Count - 1; i >= 0; i--)
            {
                if (views[i].Seen) continue;
                if (views[i].Root && !ownRemovals.Take(views[i].Id))
                {
                    GoneCount++;
                    GoneAt = views[i].Root.position;
                }
                DestroyView(views[i]);
                views.RemoveAt(i);
            }
            SyncPumps();
            SyncEndpoints();
            SyncSurveys();
            SyncWatch(matrix);
            ApplyDepot();
            ApplyHub();
            linksDirty = true;
            if (Aimed != 0 && Ledger.Find(Aimed) == null) Aimed = 0;
        }

        private View ViewOf(int id)
        {
            for (int i = 0; i < views.Count; i++) if (views[i].Id == id) return views[i];
            return null;
        }

        private View CreateView(Building building)
        {
            var root = new GameObject(BuildingModels.ObjectName(building.Entry)).transform;
            root.SetParent(transform, false);
            var view = new View { Id = building.Id, Kind = building.Kind, Root = root };
            // Default layer: the collider blocks walking and placements (GroundLayer.BlockerMask) and takes the E ray.
            view.Box = root.gameObject.AddComponent<BoxCollider>();
            root.gameObject.AddComponent<BuildingMarker>().Id = building.Id;
            return view;
        }

        private void Remodel(View view, Building building)
        {
            if (view.Model) Destroy(view.Model.gameObject);
            var models = miner.Elevator ? miner.Elevator.Models : null;
            Vector2 size = BuildingModels.Size(building.Kind);
            view.Model = BuildingModels.Build(building.Kind, building.Level, view.Root, finish, models, view.Root.name + ".",
                true, out view.Points);
            view.Model.localPosition = new Vector3(0, 0, -size.y * .5f);
            view.Model.localRotation = Quaternion.identity;
            if (building.Foundation > 0)
                Planets.Grounding.Foundation(view.Model, -size * .5f, size * .5f, building.Foundation, models, finish);
            float height = BuildingModels.ColliderHeight(building.Kind);
            view.Box.size = new Vector3(Mathf.Max(.2f, size.x - .2f), height, Mathf.Max(.2f, size.y - .2f));
            view.Box.center = new Vector3(0, height * .5f + .05f, -size.y * .5f);
            // A Blender model brings its own colliders (walk-in hall, pipes, arms): no solid box over it then. The parts
            // are children of this root, so aiming, using and removing find the BuildingMarker through the parent.
            view.Box.enabled = !view.Points.OwnColliders;
            // The open machines of the water buildings have gaps between pipes and frames: a low solid core keeps them
            // easy to aim at (E, removing) from every side. Not the drone stations (#639): their deck is open, the drone
            // lands on it and the player walks across it; deck, tank, mast and desk bring their own colliders.
            bool openDeck = building.Kind == BuildingKind.DroneSender || building.Kind == BuildingKind.DroneReceiver;
            if (view.Points.OwnColliders && !openDeck && (PumpRig.Has(building.Kind) || LogisticsRig.Has(building.Kind)))
            {
                float core = Mathf.Min(height, 2f);
                view.Box.size = new Vector3(Mathf.Max(.2f, size.x - .6f), core, Mathf.Max(.2f, size.y - .6f));
                view.Box.center = new Vector3(0, core * .5f + .05f, -size.y * .5f);
                view.Box.enabled = true;
            }
            view.Lamp = (BuildingLamp)(-1);
            view.Rig = null;
            view.Logistics = null;
            view.Perches = null;
            view.Moving = BuildingRig.Create(building.Kind, view.Model);
            view.SeenContent = -1;
            view.RigTime = 0;
            view.Emitter = building.Kind == BuildingKind.FloatPump ? Art.ModelLibrary.Find(view.Model, "Emitter") : null;
            view.Head = building.Kind == BuildingKind.CargoDock ? Art.ModelLibrary.Find(view.Model, "Strahlkopf") : null;
            if (PumpRig.Has(building.Kind))
            {
                var rig = new PumpRig(building.Kind, view.Model);
                if (rig.Any) view.Rig = rig;
            }
            if (LogisticsRig.Has(building.Kind))
            {
                var rig = new LogisticsRig(building.Kind, view.Model);
                if (rig.Any) view.Logistics = rig;
            }
        }

        /// <summary>Root at the middle of the front edge (foot height), rotation of the canonical grid pose.</summary>
        private void Place(View view, Building building, Matrix4x4 matrix)
        {
            if (!BuildRules.TryPose(building, Sites, matrix, out Pose pose))
            {
                view.Root.gameObject.SetActive(false);
                return;
            }
            view.Root.gameObject.SetActive(true);
            Vector2 size = BuildingModels.Size(building.Kind);
            Vector3 centre = PumpRules.Floats(building.Kind) ? FloatPosition(building, pose, Levels) : pose.position;
            view.Target = centre + pose.rotation * Vector3.forward * (size.y * .5f);
            // The old and the new place: grass does not grow through a hall floor and returns where a building left.
            RefreshGrass(view.Root.position, size);
            view.Root.SetPositionAndRotation(view.Target, pose.rotation);
            RefreshGrass(view.Target, size);
            // The builder clears its own ground: plants in the footprint and on the two metres one works the building from go
            // without a yield (host; guests get the list).
            if (miner) miner.ClearPlants(centre, size.magnitude * .5f + 2);
            view.LowerStart = -1;
        }

        private void DestroyView(View view)
        {
            if (!view.Root) return;
            RefreshGrass(view.Root.position, BuildingModels.Size(view.Kind));
            Destroy(view.Root.gameObject);
        }

        private void RefreshGrass(Vector3 world, Vector2 size)
        {
            var landscape = miner ? miner.Landscape : null;
            if (landscape && landscape.Grass) landscape.Grass.Invalidate(world, size.magnitude + 2);
            // Trees and rocks scattered before the building do not grow through its floor (and return when it leaves).
            if (landscape && landscape.Decoration) landscape.Decoration.Invalidate(world, size.magnitude + 2);
        }

        private void SyncEndpoints()
        {
            var beams = miner.Beams;
            for (int i = endpoints.Count - 1; i >= 0; i--)
            {
                if (endpoints[i].Current != null) continue;
                if (beams) beams.UnregisterEndpoint(endpoints[i]);
                // Gone for good: the chains that delivered here lose their target and say so.
                if (beams && !Guest) beams.ForgetEndpoint(endpoints[i].EndpointId);
                endpoints.RemoveAt(i);
            }
            // Saves from before this rule may still name a building that no longer exists.
            if (beams && !Guest)
                for (int l = 0; l < beams.Lines.Count; l++)
                    if (beams.Lines[l].EndpointId > 0 && beams.FindEndpoint(beams.Lines[l].EndpointId) == null &&
                        Ledger.Find(beams.Lines[l].EndpointId) == null) beams.ForgetEndpoint(beams.Lines[l].EndpointId);
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                if (sources[i].Current != null) continue;
                if (beams) beams.UnregisterSource(sources[i]);
                // The building is gone for good: chains drop their link to it (#233).
                if (beams && !Guest) beams.ForgetSource(BeamDevice.Building, sources[i].SourceId);
                sources.RemoveAt(i);
            }
            for (int i = waterSources.Count - 1; i >= 0; i--)
            {
                if (waterSources[i].Current != null) continue;
                if (beams) beams.UnregisterSource(waterSources[i]);
                // The building is gone for good: chains drop their link to it (#233).
                if (beams && !Guest) beams.ForgetSource(BeamDevice.Building, waterSources[i].SourceId);
                waterSources.RemoveAt(i);
            }
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                if (!PumpRules.HoldsWater(building.Kind)) continue;
                var view = ViewOf(building.Id);
                WaterSource source = null;
                for (int s = 0; s < waterSources.Count; s++) if (waterSources[s].SourceId == building.Id) source = waterSources[s];
                if (source == null)
                {
                    source = new WaterSource(Ledger, building.Id);
                    waterSources.Add(source);
                }
                source.OutletPosition = PointOrTop(view, view?.Points.PortOut);
                if (beams) beams.RegisterSource(source);
            }
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                if (!BuildingEndpoint.Receives(building.Kind)) continue;
                var view = ViewOf(building.Id);
                var endpoint = EndpointOf(building.Id);
                if (endpoint == null)
                {
                    endpoint = new BuildingEndpoint(Ledger, building.Id, Wallet, clock);
                    endpoints.Add(endpoint);
                }
                endpoint.InletPosition = PointOrTop(view, view?.Points.PortIn);
                if (beams) beams.RegisterEndpoint(endpoint);
            }
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                if (!BufferSource.Hands(building.Kind)) continue;
                var view = ViewOf(building.Id);
                // Outlets: one for the merger and the drone receiver, up to four for a store, A/B/C for the sorter (#238); the
                // ball tank hands out through its water source above (#239).
                int outlets = BuildingSheet.Outlets(building);
                for (int outlet = 0; outlet < outlets; outlet++)
                {
                    var source = SourceOf(building.Id, outlet);
                    if (source == null)
                    {
                        source = new BufferSource(Ledger, building.Id, Wallet.Program, outlet, clock, wanted ??= material => Wallet.NeededForContract(material) > 0);
                        sources.Add(source);
                    }
                    source.OutletPosition = PointOrTop(view, OutletPoint(view, outlet));
                    if (beams) beams.RegisterSource(source);
                }
            }
        }

        /// <summary>
        /// Courier drones (#240): the host flies them and books their loads (pure <see cref="CourierRules.Step"/>), guests
        /// move the replicated drones on; both show them.
        /// </summary>
        private void StepCouriers(float seconds)
        {
            var couriers = Ledger.Couriers;
            if (couriers.Count == 0 && Ledger.CountOf(BuildingKind.DroneSender) == 0)
            {
                if (courierViews.Visible + courierViews.AtHome > 0) courierViews.Show(Ledger, spotOf, padOf, planet.transform, seconds);
                return;
            }
            CourierRules.Measure(Ledger, padOf);
            if (Guest) CourierRules.Animate(Ledger, seconds);
            else CourierRules.Step(Ledger, Wallet.Program, padOf, seconds, Time.time);
            courierViews.Show(Ledger, spotOf, padOf, planet.transform, seconds);
        }

        private float nextDock;

        /// <summary>
        /// Collection drones (#306): the host flies them and books their loads (pure <see cref="CollectorRules.Step"/>),
        /// guests move the replicated drones on; both show them.
        /// </summary>
        private void StepCollectors(float seconds)
        {
            var collectors = Ledger.Collectors;
            if (collectors.Count == 0 && Ledger.CountOf(BuildingKind.CollectorStation) == 0)
            {
                if (collectorViews.Visible > 0) collectorViews.Show(collectors, padOf, planet.transform, seconds);
                return;
            }
            FillCrates();
            CollectorRules.Measure(Ledger, crates, padOf);
            if (Guest) CollectorRules.Animate(Ledger, seconds);
            else CollectorRules.Step(Ledger, Wallet.Program, crates, padOf, seconds);
            collectorViews.Show(collectors, padOf, planet.transform, seconds);
        }

        /// <summary>The robot boxes now: every placed robot with a box, keyed by its box link (<see cref="Machines.RobotBox.LinkId"/>).</summary>
        public IReadOnlyList<Crate> Crates
        {
            get
            {
                FillCrates();
                return crates;
            }
        }

        private void FillCrates()
        {
            crates.Clear();
            for (var kind = RobotFleet.Precision; kind <= RobotFleet.Giant; kind++)
            {
                if (!(miner.FleetOf(kind) is MiningRobotFleet fleet) || !fleet) continue;
                for (int i = 0; i < fleet.Count; i++)
                {
                    var robot = fleet.Robot(i);
                    if (robot.Box == Vector3.zero || robot.Id <= 0) continue;
                    crates.Add(new Crate
                    {
                        Key = Machines.RobotBox.LinkId(fleet.Spec.Class, robot.Id), Class = fleet.Spec.Class, Local = robot.Box, Hopper = robot.Hopper
                    });
                }
            }
        }

        /// <summary>
        /// Cargo docks (#305): the host moves material between each dock and the vehicle a player parked on its pad, a
        /// quarter second at a time (pure <see cref="DockRules.Transfer"/>). Guests see the replicated holds and stores.
        /// </summary>
        private void StepDocks()
        {
            if (Guest || Time.time < nextDock || Ledger.CountOf(BuildingKind.CargoDock) == 0) return;
            nextDock = Time.time + DockRules.StepSeconds;
            for (int i = 0; i < Ledger.Count; i++)
            {
                var dock = Ledger[i];
                if (dock.Kind != BuildingKind.CargoDock || dock.Paused || !TryDocked(dock, out var kind)) continue;
                DockRules.Transfer(dock, miner.Vehicles.Cargo(kind), Wallet.Program, DockRules.StepSeconds);
            }
        }

        private const int DockToldStart = 1, DockToldEnd = 2, DockToldWait = 4;
        /// <summary>Seconds between two samples of the material stream at a dock, and how near a player hears of it (m).</summary>
        private const float DockLumpSeconds = .22f, DockNoticeRange = 30;
        private Logistics.CargoStream dockStream;

        /// <summary>Samples on their way between docks and vehicles (tests, pictures).</summary>
        public int DockLumps => dockStream ? dockStream.Flying : 0;

        /// <summary>What the dock serving this vehicle does (Idle: it stands on no pad).</summary>
        public DockActivity DockingOf(VehicleKind kind)
        {
            for (int i = 0; i < views.Count; i++)
                if (views[i].Kind == BuildingKind.CargoDock && views[i].DockVehicle == (int)kind) return views[i].Dock;
            return DockActivity.Idle;
        }

        /// <summary>
        /// What every dock does with the vehicle on its pad, shown the same on host and guest (#474): the rig works, samples of
        /// the material fly between the vehicle and the beam head, and a player on the vehicle or near the dock is told when
        /// it starts, when it is finished and when the buffer makes it wait. All from replicated state, nothing sent.
        /// </summary>
        private void ShowDocks()
        {
            if (Ledger.CountOf(BuildingKind.CargoDock) == 0) return;
            var bay = miner.Vehicles;
            if (!bay) return;
            float now = Time.time;
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                if (view.Kind != BuildingKind.CargoDock) continue;
                var dock = Ledger.Find(view.Id);
                if (dock == null) continue;
                var activity = DockActivity.Idle;
                int vehicle = -1;
                HarvestInventory hold = null;
                if (TryDocked(dock, out var kind))
                {
                    vehicle = (int)kind;
                    hold = bay.Cargo(kind);
                    activity = DockRules.Activity(dock, hold, Wallet.Program);
                }
                if (vehicle != view.DockVehicle) view.DockTold = 0;
                view.DockVehicle = vehicle;
                view.Dock = activity;
                if (vehicle < 0) continue;
                Announce(view, dock, kind, activity);
                if (!DockRules.Runs(activity) || now < view.NextLump || !view.Model) continue;
                view.NextLump = now + DockLumpSeconds;
                view.LumpMaterial = DockRules.Shown(dock, hold, Wallet.Program, view.LumpMaterial);
                if (view.LumpMaterial == MaterialId.None) continue;
                if (!dockStream)
                {
                    dockStream = new GameObject("Dockstrom").AddComponent<Logistics.CargoStream>();
                    dockStream.transform.SetParent(transform, false);
                    dockStream.Initialize(miner.Elevator ? miner.Elevator.Models : null, finish);
                }
                // Between the hold of the vehicle and the beam head over it; loading runs the other way.
                var body = bay.Body(kind);
                var head = view.Head ? view.Head : view.Points.PortIn ? view.Points.PortIn : view.Model;
                Vector3 at = bay.LivePosition(kind), up = (at - planet.transform.position).normalized;
                if (activity == DockActivity.Unloading) dockStream.Send(view.LumpMaterial, (body ? body.position : at) + up * 1.2f, head, Vector3.zero, up, 1, .35f);
                else if (body) dockStream.Send(view.LumpMaterial, head.position, body, body.InverseTransformVector(up * 1.2f), up, 1, .35f);
                view.Lumps++;
            }
        }

        /// <summary>One notice per stay on the pad for its start, its end and a wait, for those who are there.</summary>
        private void Announce(View view, Building dock, VehicleKind kind, DockActivity activity)
        {
            bool unload = DockRules.Mode(dock.Config) == DockMode.Unload, began = (view.DockTold & DockToldStart) != 0;
            // Loading ends when the buffer has given all it had: that is "loaded", not a wait.
            int tell = DockRules.Runs(activity) ? DockToldStart
                : began && (activity == DockActivity.Done || (!unload && activity == DockActivity.Blocked)) ? DockToldEnd
                : activity == DockActivity.Blocked ? DockToldWait : 0;
            if (tell == 0 || (view.DockTold & tell) != 0) return;
            view.DockTold |= tell;
            if (miner.Riding != kind && (!view.Model || (miner.transform.position - view.Model.position).sqrMagnitude > DockNoticeRange * DockNoticeRange))
                return;
            string name = UI.Localization.Data(VehicleBay.Spec(kind).Name);
            string key = tell == DockToldStart ? (unload ? "dock.notice.unload" : "dock.notice.load")
                : tell == DockToldEnd ? (unload ? "dock.notice.unloaded" : "dock.notice.loaded")
                : unload ? "dock.notice.full" : "dock.notice.empty";
            miner.Notify(UI.Localization.Format(key, name));
        }

        /// <summary>
        /// The vehicle with a hold on a dock's pad, parked or with its rider on it, at the place it is now (#474; a ridden
        /// hover vehicle used to be left out). Its height must be near the dock's, so a vehicle in a tunnel below is not.
        /// </summary>
        public bool TryDocked(Building dock, out VehicleKind kind)
        {
            kind = default;
            var bay = miner ? miner.Vehicles : null;
            if (dock == null || dock.Kind != BuildingKind.CargoDock || bay == null || Sites == null || !Sites.TryGet(dock.Address.Site, out var site))
                return false;
            var pad = dock.Reserved;
            var root = ViewOf(dock.Id)?.Root;
            float floor = root ? SurfaceGrid.HeightAbovePlane(site, planet.transform.InverseTransformPoint(root.position)) : 0;
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var candidate = (VehicleKind)i;
                if (!bay.Owned(candidate) || bay.Cargo(candidate) == null) continue;
                Vector3 local = planet.transform.InverseTransformPoint(bay.LivePosition(candidate));
                if (Mathf.Abs(SurfaceGrid.HeightAbovePlane(site, local) - floor) > DockRules.PadHeight) continue;
                if (!DockRules.OnPad(pad, SurfaceGrid.PlanePoint(site, local))) continue;
                kind = candidate;
                return true;
            }
            return false;
        }

        /// <summary>World point in the middle of a dock's pad, on the site's tangent plane (tests, help arrows).</summary>
        public bool TryPadCentre(int id, out Vector3 world)
        {
            world = default;
            var dock = Ledger.Find(id);
            if (dock == null || dock.Kind != BuildingKind.CargoDock || Sites == null || !Sites.TryGet(dock.Address.Site, out var site)) return false;
            var pad = dock.Reserved;
            var plane = new Vector2((pad.x + pad.width * .5f) * SurfaceGrid.CellSize, (pad.y + pad.height * .5f) * SurfaceGrid.CellSize);
            world = planet.transform.TransformPoint(SurfaceGrid.PointOnPlane(site, plane));
            return true;
        }

        /// <summary>World position of a named point at its final place (also while the lowering animates).</summary>
        private static Vector3 PointOrTop(View view, Transform point)
        {
            if (view == null || !view.Root) return Vector3.zero;
            Vector3 world = point ? point.position : view.Root.position + view.Root.up * BuildingModels.MinColliderHeight;
            return world + (view.Target - view.Root.position);
        }

        private BuildingEndpoint EndpointOf(int id)
        {
            for (int i = 0; i < endpoints.Count; i++) if (endpoints[i].EndpointId == id) return endpoints[i];
            return null;
        }

        private BufferSource SourceOf(int id, int outlet)
        {
            for (int i = 0; i < sources.Count; i++) if (sources[i].SourceId == id && sources[i].Outlet == outlet) return sources[i];
            return null;
        }

        private static Transform OutletPoint(View view, int outlet) => view == null ? null
            : outlet == 1 ? view.Points.PortOutB : outlet == 2 ? view.Points.PortOutC : outlet == 3 ? view.Points.PortOutD : view.Points.PortOut;

        private static readonly Func<float> clock = () => Time.time;
        private Func<MaterialId, bool> wanted;

        private void SyncSurveys()
        {
            for (int i = surveys.Count - 1; i >= 0; i--)
                if (Ledger.Find(surveys[i].Id) == null) surveys.RemoveAt(i);
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                if (building.Kind != BuildingKind.Survey) continue;
                SurveySlot slot = null;
                for (int s = 0; s < surveys.Count; s++) if (surveys[s].Id == building.Id) slot = surveys[s];
                if (slot == null)
                {
                    slot = new SurveySlot { Id = building.Id };
                    surveys.Add(slot);
                }
                if (slot.Level == building.Level && slot.Address == building.Address && slot.Foot == building.Foot) continue;
                slot.Level = building.Level;
                slot.Address = building.Address;
                slot.Foot = building.Foot;
                if (!Sites.TryGet(building.Address.Site, out var site)) continue;
                Vector3 local = SurfaceGrid.Centre(site, building.Address, building.Cells, building.Foot);
                var cell = Vector3Int.FloorToInt(local / Mathf.Max(1, planet.CellSize));
                slot.Finds.Configure(cell, Wallet.Program, building.Level);
            }
            if (nextSurvey >= surveys.Count) nextSurvey = 0;
        }

        /// <summary>Tracks the voxel chunks under every footprint (probe start down to the deepest probe).</summary>
        private void SyncWatch(Matrix4x4 matrix)
        {
            watch.Clear();
            if (planet.Data == null) return;
            Matrix4x4 toLocal = matrix.inverse;
            float cellSize = Mathf.Max(1, planet.CellSize);
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                // A deck carries for good and a floating pump rides on the water: nothing to watch.
                if (building.OnDeck || PumpRules.Floats(building.Kind)) continue;
                if (!BuildRules.TryPose(building, Sites, matrix, out Pose pose)) continue;
                Vector2 half = BuildingModels.Size(building.Kind) * .5f;
                float above = SupportCheck.ProbeLift, below = SupportCheck.Reach(building.Entry.Footprint) - SupportCheck.ProbeLift;
                Vector3Int min = default, max = default;
                bool empty = true;
                for (int k = 0; k < 8; k++)
                {
                    var corner = new Vector3((k & 1) == 0 ? -half.x : half.x, (k & 2) == 0 ? above : -below, (k & 4) == 0 ? -half.y : half.y);
                    Vector3 local = toLocal.MultiplyPoint3x4(pose.position + pose.rotation * corner);
                    var key = planet.Data.ChunkKey(Vector3Int.FloorToInt(local / cellSize));
                    SupportWatch.Encapsulate(ref min, ref max, ref empty, key);
                }
                if (!empty) watch.Track(building.Id, min, max);
            }
            watch.MarkAll();
        }

        // ------------------------------------------------------------------ queries for HUD and panel

        /// <summary>Lamp state of a building: red when paused, amber when endangered, else green.</summary>
        public static BuildingLamp LampOf(Building building)
        {
            if (building == null || building.Paused) return BuildingLamp.Stopped;
            if (building.Support == SupportState.Endangered) return BuildingLamp.AtRisk;
            return BuildingLamp.Works;
        }

        /// <summary>HUD data of a building (Id 0 when it does not exist). No allocation.</summary>
        public BuildingHint Hint(int id)
        {
            var building = id > 0 ? Ledger.Find(id) : null;
            if (building == null) return default;
            bool isPump = PumpRules.IsPump(building.Kind);
            var slot = isPump ? SlotOf(building.Id) : null;
            return new BuildingHint
            {
                IsPump = isPump, Pump = slot?.Status ?? PumpStatus.Paused,
                PumpRate = isPump ? PumpRules.CubicMetresPerMinute(building.Kind, building.Level, hubLevel) : 0,
                BodyRemaining = slot != null && slot.Spot.Found && Works != null ? Works.Remaining(slot.Spot.Body) : 0,
                Id = building.Id, Kind = building.Kind, NameKey = building.Entry.NameKey, Level = building.Level,
                Tiers = building.Entry.Tiers, Support = building.Support, SupportShare = building.SupportShare, Paused = building.Paused,
                SwitchedOff = building.SwitchedOff, Moving = building.Moving, Lamp = LampOf(building),
                Stored = building.Content?.Amount ?? 0, Capacity = building.Content?.Capacity ?? 0,
                Waiting = building.Kind == BuildingKind.Sorter ? Machines.RobotHopper.Largest(building.Content) : MaterialId.None
            };
        }

        /// <summary>World transform of a building's scene object (root at the front-edge middle), or null.</summary>
        public Transform RootOf(int id) => ViewOf(id)?.Root;

        /// <summary>
        /// Ghost template of the build preview: the same model as the scene object, origin at the footprint centre (the
        /// pose of <see cref="BuildCheck.Pose"/>), no collider, no named scene points. The caller owns the result.
        /// </summary>
        public Transform GhostTemplate(BuildingKind kind, Transform parent, Material material = null)
        {
            var models = miner && miner.Elevator ? miner.Elevator.Models : null;
            return BuildingModels.Build(kind, 0, parent, material ? material : finish, models, string.Empty, out _);
        }

        /// <summary>Standing buildings (grid) or placed devices of a catalogue entry.</summary>
        public int CountOf(BuildingEntry entry)
        {
            if (entry == null) return 0;
            if (entry.IsGrid) return Ledger.CountOf(entry.Kind);
            switch (entry.Id)
            {
                case "route": return miner.Beams ? miner.Beams.Lines.Count : 0;
                case "hopper":
                    int funnels = 0;
                    if (miner.Beams)
                        for (int i = 0; i < miner.Beams.Lines.Count; i++) if (miner.Beams.Lines[i].IsFunnel(0)) funnels++;
                    return funnels;
                case "mast": return miner.Beams ? miner.Beams.TotalMasts : 0;
                case "hovernode": return miner.Beams ? miner.Beams.HoveringNodes : 0;
                case "robot": return miner.Precision ? miner.Precision.Count : 0;
                case "sweeper": return miner.Sweepers ? miner.Sweepers.Count : 0;
                case "giant": return miner.Fleet ? miner.Fleet.Count : 0;
                case "elevatorBase": return 1;
                default: return 0;
            }
        }

        /// <summary>How many of an entry may stand now (contracts, depot).</summary>
        public int LimitOf(BuildingEntry entry) => BuildingCatalog.Limit(entry, Wallet.CompletedContracts, DepotLevel);

        /// <summary>Price of the next one of an entry (devices: their system's price at the current build tier).</summary>
        public int PriceOf(BuildingEntry entry)
        {
            if (entry == null) return 0;
            if (entry.IsGrid) return entry.Price(0);
            switch (entry.Id)
            {
                case "hopper": return miner.Beams ? miner.Beams.HopperPriceOf(Logistics.BeamTiers.MkI) : entry.Price(0);
                case "route": return miner.Beams ? miner.Beams.MastPriceOf(Logistics.BeamTiers.MkI) : entry.Price(0);
                case "mast": return miner.Beams ? miner.Beams.MastPriceOf(Logistics.BeamTiers.MkI) : entry.Price(0);
                case "hovernode": return miner.Beams ? miner.Beams.MastPriceOf(Logistics.BeamTiers.MkIV) : entry.Price(0);
                case "robot": return miner.Precision ? miner.Precision.Spec.Price : entry.Price(0);
                case "sweeper": return miner.Sweepers ? miner.Sweepers.Spec.Price : entry.Price(0);
                case "giant": return miner.Fleet ? miner.Fleet.Spec.Price : entry.Price(0);
                default: return entry.Price(0);
            }
        }

        /// <summary>
        /// Why the next one of an entry cannot be built now (localization key, <paramref name="argument"/> fills it), or
        /// null. Grid buildings: <see cref="BuildRules.CatalogProblem"/>; devices ask their own systems.
        /// </summary>
        public string Problem(BuildingEntry entry, out object argument)
        {
            argument = null;
            if (entry == null) return "place.invalid";
            var wallet = Wallet;
            if (entry.IsGrid || !entry.Selectable)
                return BuildRules.CatalogProblem(entry, 0, wallet.CompletedContracts, wallet.Credits, CountOf(entry), DepotLevel, out argument);
            int price = PriceOf(entry);
            string problem = null;
            switch (entry.Id)
            {
                case "route":
                case "hopper":
                case "mast":
                    if (miner.Beams && !miner.Beams.Unlocked) { argument = miner.Beams.Settings.UnlockAfterContracts; return "place.lockedAfter"; }
                    break;
                case "hovernode":
                    // Its own stage first: "after stage 1" was true and useless on a card of the dry sea, and the licence
                    // it needs is not sold before that stage either.
                    if (wallet.CompletedContracts < entry.UnlockContracts(0)) { argument = entry.UnlockContracts(0); return "place.lockedAfter"; }
                    if (miner.Beams && !miner.Beams.Unlocked) { argument = miner.Beams.Settings.UnlockAfterContracts; return "place.lockedAfter"; }
                    // The hover node needs the Mk IV licence (bought aboard the station).
                    if (miner.Beams && miner.Beams.License < Logistics.BeamTiers.MkIV)
                    {
                        argument = Logistics.BeamTiers.Numeral(Logistics.BeamTiers.MkIV);
                        return "beam.licenseNeeded";
                    }
                    if (miner.Beams && miner.Beams.TotalMasts >= miner.Beams.Settings.MaximumMasts)
                    {
                        argument = miner.Beams.Settings.MaximumMasts;
                        return "place.limit";
                    }
                    break;
                case "robot":
                    problem = FleetProblem(miner.Precision, out argument);
                    break;
                case "sweeper":
                    problem = FleetProblem(miner.Sweepers, out argument);
                    break;
                case "giant":
                    problem = FleetProblem(miner.Fleet, out argument);
                    break;
            }
            if (problem != null) return problem;
            if (wallet.Credits < price) { argument = price; return "place.credits"; }
            return null;
        }

        private static string FleetProblem(Machines.MiningRobotFleet fleet, out object argument)
        {
            argument = null;
            if (!fleet) return "place.invalid";
            if (!fleet.Unlocked) { argument = fleet.Spec.UnlockAfterContracts; return "place.lockedAfter"; }
            if (fleet.Limit <= 0 && fleet.Spec.NeedsDepot) return "place.needsDepot";
            if (fleet.AtLimit) { argument = fleet.Limit; return "place.limit"; }
            return null;
        }

        // ------------------------------------------------------------------ upgrade lines (BuildingUpgrade:<id>)

        /// <summary>Building the upgrade line raises next (lowest level first), 0 for the beam line or none.</summary>
        public int UpgradeTarget(string line)
        {
            if (line == "beam" || !BuildingCatalog.TryGet(line, out var entry) || !entry.IsGrid) return 0;
            return BuildRules.PanelUpgradeTarget(Ledger, entry.Kind);
        }

        /// <summary>Current level of a line: the beam licence (0 = Mk I), else the level of its target or the highest standing.</summary>
        public int UpgradeLevel(string line)
        {
            if (line == "beam") return miner.Beams ? miner.Beams.License : 0;
            int target = UpgradeTarget(line);
            if (target > 0) return Ledger.Find(target).Level;
            return BuildingCatalog.TryGet(line, out var entry) && entry.IsGrid ? Math.Max(0, Ledger.HighestLevel(entry.Kind)) : 0;
        }

        /// <summary>Price of the next step of a line, 0 when there is none.</summary>
        public int UpgradePrice(string line)
        {
            if (line == "beam") return miner.Beams ? miner.Beams.NextLicensePrice : 0;
            var building = Ledger.Find(UpgradeTarget(line));
            return building != null ? building.Entry.Price(building.Level + 1) : 0;
        }

        /// <summary>
        /// Why the next step of a line cannot be bought on the ground (key and argument), or null. The beam line has no step
        /// here: its licence is sold aboard the station (<see cref="UpgradeLicenses"/>).
        /// </summary>
        public string UpgradeProblem(string line, out object argument)
        {
            argument = null;
            var wallet = Wallet;
            if (line == "beam")
            {
                var beams = miner.Beams;
                if (!beams) return "place.invalid";
                if (beams.License >= BeamTiers.Highest) return "building.maxLevel";
                if (wallet.CompletedContracts < beams.NextLicenseContracts) { argument = beams.NextLicenseContracts; return "place.lockedAfter"; }
                return UpgradeLicenses.NeededKey;
            }
            if (!BuildingCatalog.TryGet(line, out var entry) || !entry.Upgradeable) return "place.invalid";
            var building = Ledger.Find(UpgradeTarget(line));
            if (building == null)
            {
                if (Ledger.CountOf(entry.Kind) == 0) { argument = UI.Localization.Text(entry.NameKey); return "building.noneStanding"; }
                return "building.maxLevel";
            }
            return BuildRules.UpgradeProblem(building, miner.Licenses, wallet.CompletedContracts, wallet.Credits, out argument);
        }

        /// <summary>Raises the target building of an upgrade line; the beam line is refused with its reason.</summary>
        public bool TryUpgradeLine(string line)
        {
            int target = UpgradeTarget(line);
            if (target > 0) return TryUpgrade(target);
            string problem = UpgradeProblem(line, out object argument);
            return Refuse(miner.RiderId, problem ?? "place.invalid", argument);
        }

        // ------------------------------------------------------------------ build, move, remove, upgrade, lower (local API)

        /// <summary>Checks a grid building at an aimed point without changing anything (ghost, panel; guest included).</summary>
        public BuildCheck Preview(in BuildQuery query) =>
            Preview(query, miner.View ? miner.View.transform.position : miner.transform.position, EarthMining.BuildReach);

        /// <summary>The same check for a builder at <paramref name="viewer"/> (world); reach 0 = from anywhere (test world).</summary>
        internal BuildCheck Preview(in BuildQuery query, Vector3 viewer, float reach)
        {
            ignoredRoot = query.MovingId != 0 ? RootOf(query.MovingId) : null;
            try { return BuildRules.Check(query, Ledger, Sites, Wallet, World(viewer, reach), evaluate); }
            finally { ignoredRoot = null; }
        }

        /// <summary>
        /// Builds (solo, host) or asks the host (guest; true = sent, the answer arrives as a notice). A guest sends the
        /// address of its preview; the host refuses a different result with <c>place.gridChanged</c> and books nothing.
        /// </summary>
        public bool TryPlace(in BuildQuery query, out BuildCheck check)
        {
            if (Guest)
            {
                check = Preview(query);
                if (!check.Valid) return Refuse(miner.RiderId, check.Reason, check.Argument);
                var sent = query;
                sent.HasExpected = true;
                sent.Expected = check.Address;
                miner.Crew.RequestBuilding("building_place", (int)query.Kind, sent);
                return Accept();
            }
            return PlaceFor(query, miner.View ? miner.View.transform.position : miner.transform.position, EarthMining.BuildReach,
                miner.RiderId, out check) > 0;
        }

        /// <summary>Marks a building as being moved (out of operation while the ghost is shown; runtime only) or back.</summary>
        public bool BeginMove(int id) => SetMoving(id, true);

        public bool CancelMove(int id) => SetMoving(id, false);

        private bool SetMoving(int id, bool moving)
        {
            if (!Ledger.SetMoving(id, moving)) return false;
            // Paused state changes without a layout revision: hub level and chain targets follow at once.
            hubDirty = true;
            linksDirty = true;
            return true;
        }

        /// <summary>Moves a standing building (free; content, level and flags stay). Guest: asks the host.</summary>
        public bool TryMove(int id, in BuildQuery query, out BuildCheck check)
        {
            var moved = query;
            moved.MovingId = id;
            var building = Ledger.Find(id);
            if (building != null) moved.Kind = building.Kind;
            if (Guest)
            {
                check = Preview(moved);
                if (!check.Valid) return Refuse(miner.RiderId, check.Reason, check.Argument);
                moved.HasExpected = true;
                moved.Expected = check.Address;
                miner.Crew.RequestBuilding("building_move", id, moved);
                CancelMove(id);
                return Accept();
            }
            return MoveFor(id, moved, miner.View ? miner.View.transform.position : miner.transform.position, EarthMining.BuildReach,
                miner.RiderId, out check);
        }

        /// <summary>Dismantles a building (100 % refund): content into the backpack, the rest into a salvage capsule.</summary>
        public bool TryRemove(int id)
        {
            ownRemovals.Note(id);
            if (Guest)
            {
                if (Ledger.Find(id) == null) return Refuse(miner.RiderId, "place.invalid", null);
                miner.Crew.RequestBuildingAction("building_remove", id);
                return Accept();
            }
            return RemoveFor(id, miner.Inventory, miner.RiderId);
        }

        /// <summary>Raises a building to its next level.</summary>
        public bool TryUpgrade(int id)
        {
            var building = Ledger.Find(id);
            if (Guest)
            {
                if (building == null) return Refuse(miner.RiderId, "place.invalid", null);
                string problem = BuildRules.UpgradeProblem(building, miner.Licenses, Wallet.CompletedContracts, Wallet.Credits, out object argument);
                if (problem != null) return Refuse(miner.RiderId, problem, argument);
                miner.Crew.RequestBuildingAction("building_upgrade", id, building.Level);
                return Accept();
            }
            return UpgradeFor(id, -1, miner.RiderId);
        }

        /// <summary>Lowers a building to the next valid ground below it (free; shown over <see cref="LowerSeconds"/>).</summary>
        public bool TryLower(int id)
        {
            if (Guest)
            {
                if (Ledger.Find(id) == null) return Refuse(miner.RiderId, "place.invalid", null);
                miner.Crew.RequestBuildingAction("building_lower", id);
                return Accept();
            }
            return LowerFor(id, miner.RiderId);
        }

        /// <summary>Switches a building off or on (host decides; saved). Paused buildings keep their content.</summary>
        public bool TrySwitch(int id, bool off)
        {
            if (Guest)
            {
                if (Ledger.Find(id) == null) return Refuse(miner.RiderId, "place.invalid", null);
                miner.Crew.RequestBuildingAction("building_switch", id, off ? 1 : 0);
                return Accept();
            }
            return SwitchFor(id, off, miner.RiderId);
        }

        /// <summary>E at building <paramref name="id"/> (local player): every building opens the same window (#246).</summary>
        public bool Use(int id) => miner.OpenDevice(Mining.DeviceTarget.Building(id)) || Refuse(miner.RiderId, "place.invalid", null);

        /// <summary>Local player: the backpack into a store (what it takes and what fits; a guest asks the host).</summary>
        public bool TryStore(int id)
        {
            if (Guest) { miner.Crew.RequestBuildingAction("building_store", id); return Accept(); }
            return StoreFor(id, miner.Inventory, miner.RiderId);
        }

        /// <summary>Local player: the content of a store, tank or pump into the backpack (a guest asks the host).</summary>
        public bool TryTake(int id)
        {
            if (Guest) { miner.Crew.RequestBuildingAction("building_take", id); return Accept(); }
            return TakeFor(id, miner.Inventory, miner.RiderId);
        }

        /// <summary>Survey station: names and marks the nearest find (local on both sides).</summary>
        public bool ShowFind(int id)
        {
            var building = Ledger.Find(id);
            if (building == null || building.Kind != BuildingKind.Survey) return Refuse(miner.RiderId, "place.invalid", null);
            if (building.Paused) return Refuse(miner.RiderId, "building.paused", UI.Localization.Text(building.Entry.NameKey));
            return Survey(building, miner.CrewPosition);
        }

        // ------------------------------------------------------------------ host decisions (solo, host, guest intents)

        /// <summary>
        /// Context of every check: the terrain-only ground line (natural sites unchanged), the module ledger whose decks
        /// carry buildings (<see cref="BuildRules.AllowedOnDeck"/>) and whose volumes block, the scene check of a building
        /// on a deck, and the height limit (muzzle at landing height or original ground, 0 = unknown, no limit).
        /// </summary>
        private BuildWorld World(Vector3 viewer, float reach) => new BuildWorld
        {
            PlanetToWorld = PlanetToWorld, Ground = miner.Placement.Ground, Viewer = viewer, MaxReach = reach, Modules = Modules,
            Water = Levels,
            TopRadius = miner.Elevator ? miner.Elevator.TopRadius : 0, SurfaceRadius = surfaceRadius, DeckCheck = deckCheck
        };

        /// <summary>Host: builds for crew member <paramref name="owner"/> (eye <paramref name="viewer"/>, reach in metres). Returns the id or 0.</summary>
        internal int PlaceFor(in BuildQuery query, Vector3 viewer, float reach, int owner, out BuildCheck check)
        {
            if (Guest) { check = default; Refuse(owner, "place.hostOnly", null); return 0; }
            ignoredRoot = null;
            int id = BuildRules.Place(query, Ledger, Sites, Wallet, World(viewer, reach), evaluate, voxelGround, out check);
            if (id <= 0)
            {
                Refuse(owner, check.Reason ?? "place.blocked", check.Argument);
                return 0;
            }
            Sync();
            var entry = BuildingCatalog.Get(query.Kind);
            Report(owner, "building.built", UI.Localization.Text(entry.NameKey), check.Price);
            return id;
        }

        /// <summary>Host: moves building <paramref name="id"/> for crew member <paramref name="owner"/>.</summary>
        internal bool MoveFor(int id, in BuildQuery query, Vector3 viewer, float reach, int owner, out BuildCheck check)
        {
            if (Guest) { check = default; return Refuse(owner, "place.hostOnly", null); }
            ignoredRoot = RootOf(id);
            bool moved;
            try { moved = BuildRules.Move(id, query, Ledger, Sites, World(viewer, reach), evaluate, voxelGround, out check); }
            finally { ignoredRoot = null; }
            if (!moved)
            {
                // Only the mover's own move ends here: a refused guest intent must not end the host's move in progress.
                if (owner == miner.RiderId) SetMoving(id, false);
                return Refuse(owner, check.Reason ?? "place.blocked", check.Argument);
            }
            if (Ledger.Find(id) is { Kind: BuildingKind.Workshop }) WorkshopMoved?.Invoke(id);
            Sync();
            Report(owner, "build.moved");
            return Accept(owner);
        }

        /// <summary>
        /// Host: dismantles building <paramref name="id"/> for crew member <paramref name="owner"/>: its whole content
        /// into <paramref name="pack"/>, the rest into a salvage capsule at its operating point, 100 % refund.
        /// </summary>
        internal bool RemoveFor(int id, HarvestInventory pack, int owner)
        {
            var building = Ledger.Find(id);
            if (building == null || !Sites.TryGet(building.Address.Site, out var site)) return Refuse(owner, "place.invalid", null);
            string name = UI.Localization.Text(building.Entry.NameKey);
            Vector3 drop = SurfaceGrid.FrontCentre(site, building.Address, building.Cells, building.Foot + 1);
            Array.Clear(load, 0, load.Length);
            if (building.Content != null)
                for (int m = 1; m < load.Length; m++) load[m] = building.Content.AmountOf((MaterialId)m);
            removingId = id;
            removeReason = null;
            removedRefund = 0;
            var outcome = miner.RemoveWithLoad(load, drop, pack, remover, out long toPack, out long toCapsule);
            removingId = 0;
            switch (outcome)
            {
                case RemovalOutcome.NoRoom:
                    return Refuse(owner, "capsule.full", null);
                case RemovalOutcome.Refused:
                    return Refuse(owner, removeReason ?? "place.blocked", null);
            }
            Sync();
            if (toPack + toCapsule == 0) Report(owner, "building.removed", name, removedRefund);
            else Report(owner, "building.removedLoad", name, Cubic(toPack), Cubic(toCapsule));
            return Accept(owner);
        }

        /// <summary>Host: next level of building <paramref name="id"/>; <paramref name="seenLevel"/> ≥ 0 must match (stale guest clicks buy nothing).</summary>
        internal bool UpgradeFor(int id, int seenLevel, int owner)
        {
            var building = Ledger.Find(id);
            if (building == null) return Refuse(owner, "place.invalid", null);
            if (seenLevel >= 0 && building.Level != seenLevel) return Refuse(owner, "place.gridChanged", null);
            if (!BuildRules.Upgrade(id, Ledger, miner.Licenses, Wallet, out string reason, out object argument)) return Refuse(owner, reason, argument);
            Sync();
            Report(owner, "building.upgraded", UI.Localization.Text(building.Entry.NameKey), building.Level + 1);
            return Accept(owner);
        }

        /// <summary>Host: lowers building <paramref name="id"/> to the next valid ground below it (free).</summary>
        internal bool LowerFor(int id, int owner)
        {
            var building = Ledger.Find(id);
            if (building == null) return Refuse(owner, "place.invalid", null);
            bool lowered;
            ignoredRoot = RootOf(id);
            try { lowered = BuildRules.Lower(id, Ledger, Sites, World(Vector3.zero, 0), evaluate, voxelGround, out string reason); if (!lowered) removeReason = reason; }
            finally { ignoredRoot = null; }
            if (!lowered) return Refuse(owner, removeReason ?? "building.lowerNone", null);
            Sync();
            Report(owner, "building.lowered", UI.Localization.Text(building.Entry.NameKey));
            return Accept(owner);
        }

        /// <summary>Host: switches building <paramref name="id"/> off or on.</summary>
        internal bool SwitchFor(int id, bool off, int owner)
        {
            var building = Ledger.Find(id);
            if (building == null || !Ledger.SetSwitchedOff(id, off)) return Refuse(owner, "place.invalid", null);
            hubDirty = true;
            linksDirty = true;
            Report(owner, off ? "building.switchedOff" : "building.switchedOn", UI.Localization.Text(building.Entry.NameKey));
            return Accept(owner);
        }

        /// <summary>Host: crew member <paramref name="owner"/> empties the backpack into a store.</summary>
        internal bool StoreFor(int id, HarvestInventory pack, int owner)
        {
            var building = Ledger.Find(id);
            if (building == null || pack == null || !BuildingSheet.Stores(building.Kind)) return Refuse(owner, "place.invalid", null);
            if (building.Moving || building.Support == SupportState.Lost)
                return Refuse(owner, "building.paused", UI.Localization.Text(building.Entry.NameKey));
            // A drone receiver keeps the room its incoming drones were promised, or they could never unload.
            long room = building.Kind == BuildingKind.DroneReceiver ? CourierRules.FreeRoom(building, Ledger.Couriers) : long.MaxValue;
            long moved = building.Kind == BuildingKind.BallTank ? PumpRules.Store(building, pack)
                : StorageRules.IsStore(building.Kind) ? StorageRules.Feed(building, Wallet.Program, pack)
                : BufferRules.Feed(building.Content, Wallet.Program, pack, room);
            if (moved <= 0) return Refuse(owner, building.Content.Free <= 0 || room <= 0 ? "sheet.storeFull" : "sheet.nothingToStore", null);
            Report(owner, "buffer.stored", Cubic(moved), Cubic(building.Content.Amount));
            return Accept(owner);
        }

        /// <summary>Host: the content of a store, tank or pump into the backpack of crew member <paramref name="owner"/>.</summary>
        internal bool TakeFor(int id, HarvestInventory pack, int owner)
        {
            var building = Ledger.Find(id);
            if (building == null || pack == null || !BuildingSheet.Hands(building.Kind)) return Refuse(owner, "place.invalid", null);
            if (building.Moving) return Refuse(owner, "building.paused", UI.Localization.Text(building.Entry.NameKey));
            long moved = BufferRules.Take(building.Content, pack);
            if (moved <= 0) return Refuse(owner, building.Content.Amount <= 0 ? "sheet.storeEmpty" : "box.packFull", null);
            Report(owner, "buffer.retrieved", Cubic(moved), Cubic(building.Content.Amount));
            return Accept(owner);
        }

        /// <summary>Survey station: names the nearest stored find (or a fresh bearing) and marks it (local, both sides).</summary>
        private bool Survey(Building building, Vector3 askerWorld)
        {
            SurveySlot slot = null;
            for (int s = 0; s < surveys.Count; s++) if (surveys[s].Id == building.Id) slot = surveys[s];
            if (slot == null || planet.Data == null) return Refuse(miner.RiderId, "place.invalid", null);
            var source = new VoxelOreSource(planet.Data);
            if (slot.Finds.Count == 0) slot.Finds.Prime(source, SurveyFinds.FrameBudget * 8);
            Vector3 from = planet.transform.InverseTransformPoint(askerWorld);
            if (slot.Finds.TryNearest(source, from, out var find))
            {
                miner.MarkFind(find.Cell, find.Material);
                string rest = find.RestCapped ? find.RestCells + "+" : find.RestCells.ToString(CultureInfo.CurrentCulture);
                miner.Notify(UI.Localization.Format("survey.found", find.Material.Name(), Mathf.RoundToInt(find.Distance), rest));
                return Accept();
            }
            var names = new StringBuilder();
            for (int i = 0; i < slot.Finds.TargetCount; i++)
            {
                if (i > 0) names.Append(", ");
                names.Append(slot.Finds.Target(i).Name());
            }
            // Nothing in range: a message, and no marker (an older one would point at something else).
            miner.MarkFind(default, MaterialId.None);
            miner.Notify(UI.Localization.Format("survey.none", names.ToString()));
            return Accept();
        }

        // ------------------------------------------------------------------ field teleporter arrival (plan §5)

        /// <summary>Arrival: capsule centre above the pad, clear radius and the ring of fallback spots around the pad (metres).</summary>
        public const float ArrivalLift = 1.2f, ArrivalClear = .32f, ArrivalRing = 2.6f;
        public const int ArrivalSpots = 8;

        /// <summary>
        /// Where a traveller arrives at field teleporter <paramref name="id"/>: above the model's point "Ankunft" if a
        /// standing player fits there, else the first free of <see cref="ArrivalSpots"/> spots around the pad that has
        /// ground below. False when everything is blocked. <paramref name="number"/> = its display number.
        /// </summary>
        public bool TryArrival(int id, out Pose arrival, out int number)
        {
            arrival = default;
            number = 0;
            var building = Ledger.Find(id);
            var view = ViewOf(id);
            if (building == null || building.Kind != BuildingKind.Teleporter || view == null || !view.Root) return false;
            for (int i = 0; i < Ledger.Count; i++)
            {
                var other = Ledger[i];
                if (other.Kind == BuildingKind.Teleporter && other.Id <= id) number++;
            }
            Transform point = view.Points.Arrival ? view.Points.Arrival : view.Root;
            Vector3 up = view.Root.up;
            Vector3 centre = view.Points.Arrival ? point.position : view.Target;
            Vector3 forward = Vector3.ProjectOnPlane(view.Root.forward, up).normalized;
            var rotation = Quaternion.LookRotation(forward, up);
            if (Fits(centre + up * ArrivalLift, up))
            {
                arrival = new Pose(centre + up * ArrivalLift, rotation);
                return true;
            }
            for (int spot = 0; spot < ArrivalSpots; spot++)
            {
                Vector3 side = Quaternion.AngleAxis(spot * 360f / ArrivalSpots, up) * forward;
                Vector3 from = centre + side * ArrivalRing + up * 2.5f;
                // The spot needs something to stand on (terrain or deck) within reach below.
                if (!Physics.Raycast(from, -up, out var hit, 6, Planets.Placement.PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 stand = hit.point + up * ArrivalLift;
                if (!Fits(stand, up)) continue;
                arrival = new Pose(stand, Quaternion.LookRotation(-side, up));
                return true;
            }
            return false;
        }

        /// <summary>A standing player (capsule 2.2 m, radius 0.3 m) fits with its centre at <paramref name="centre"/>.</summary>
        private static bool Fits(Vector3 centre, Vector3 up) =>
            !Physics.CheckCapsule(centre - up * .7f, centre + up * .75f, ArrivalClear, Physics.AllLayers, QueryTriggerInteraction.Ignore);

        // ------------------------------------------------------------------ workshop: console, bay, drone assembly (plan §4)

        /// <summary>
        /// Id of the nearest working workshop a world point (save convention on the planet: a player's body centre) stands
        /// at: within <see cref="WorkshopReach"/> of its footprint, inside the hall or outside at any wall (#246). 0 = none.
        /// </summary>
        public int WorkshopAt(Vector3 world)
        {
            int best = 0;
            float nearest = float.MaxValue;
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                if (building.Kind != BuildingKind.Workshop || building.Paused || !InReach(building.Id, world, WorkshopReach)) continue;
                var root = RootOf(building.Id);
                float distance = root ? Vector3.Distance(world, root.position) : WorkshopReach;
                if (distance >= nearest) continue;
                nearest = distance;
                best = building.Id;
            }
            return best;
        }

        /// <summary>Hook <c>EarthMining.WorkshopAt</c>: a world point stands at a working workshop.</summary>
        public bool StandsAtWorkshop(Vector3 world) => WorkshopAt(world) != 0;

        /// <summary>
        /// Hook <c>VehicleBay.WorkshopExists</c>: the workshop of an order still stands. One being moved still counts (its
        /// assembly site waits meanwhile); a completed move reports <see cref="WorkshopMoved"/>.
        /// </summary>
        public bool WorkshopExists(int id)
        {
            var building = Ledger.Find(id);
            return building != null && building.Kind == BuildingKind.Workshop;
        }

        /// <summary>Host: a workshop stands at a new place (its open vehicle orders finish at the base).</summary>
        public event Action<int> WorkshopMoved;

        /// <summary>
        /// Hook <c>VehicleBay.AssemblySite</c> (host): the place where workshop <paramref name="id"/> builds a vehicle.
        /// Hover vehicles: the bay inside the hall while nobody stands and nothing parks or is built there. Heavy vehicles:
        /// the first free assembly zone on the gate axis beyond the apron (<see cref="WorkshopLayout.AssemblyCandidates"/>)
        /// that no building, no kept-free area and no other assembly covers and where the vehicle's own placement rules
        /// hold. Invalid = the order keeps waiting (paused or lowering workshop, bay or every zone blocked).
        /// </summary>
        public PlacementResult AssemblySite(VehicleKind kind, int id)
        {
            bool inBay = VehicleOrders.BuiltInBay(kind);
            var waiting = PlacementResult.Invalid(inBay ? "order.queuedBay" : "order.queuedZone");
            var building = Ledger.Find(id);
            var view = ViewOf(id);
            if (building == null || view == null || !view.Root || building.Kind != BuildingKind.Workshop || building.Paused ||
                building.Moving || building.Legacy || view.LowerStart >= 0 || !Sites.TryGet(building.Address.Site, out var site))
                return waiting;
            var frame = planet.transform;
            if (inBay)
            {
                if (BayOccupied(view, id, kind)) return waiting;
                return new PlacementResult { Valid = true, Pose = BayPose(view, building, site) };
            }
            Vector2 footprint = VehicleBay.Spec(kind).Footprint;
            int count = WorkshopLayout.AssemblyCandidates(site, building.Address, building.Foot, footprint, zonePositions, zoneForwards);
            for (int i = 0; i < count; i++)
            {
                Vector3 world = frame.TransformPoint(zonePositions[i]);
                if (ZoneTaken(kind, world, footprint) || VehicleInZone(kind, world, footprint)) continue;
                RectInt cells = WorkshopLayout.ZoneCells(building.Address, footprint, i);
                if (Ledger.Overlapping(site.Id, cells, 0, true) != null) continue;
                var result = Evaluate(kind, world, frame.TransformDirection(zoneForwards[i]));
                if (result.Valid) return result;
            }
            return waiting;
        }

        /// <summary>
        /// Hook <c>VehicleBay.AssemblyClear</c> (host): the finished vehicle can be released on its place: the bay is
        /// empty of players and parked vehicles, or the assembly zone still takes the heavy vehicle (nobody stands in it).
        /// </summary>
        public bool AssemblyClear(VehicleKind kind, int id, Pose place)
        {
            var view = ViewOf(id);
            if (view == null || !view.Root) return false;
            if (VehicleOrders.BuiltInBay(kind)) return !BayOccupied(view, id, kind);
            return !VehicleInZone(kind, place.position, VehicleBay.Spec(kind).Footprint) &&
                Evaluate(kind, place.position, place.rotation * Vector3.forward).Valid;
        }

        /// <summary>
        /// A vehicle the crew owns stands in an assembly zone, parked or ridden (QA-035 F-18). The placement rules do not see
        /// it (heavy bodies are no blockers, hover vehicles have no collider), so a delivered machine that was never driven
        /// away got the next one built into it. The zone as a circle against the vehicle's footprint as it stands.
        /// </summary>
        private bool VehicleInZone(VehicleKind kind, Vector3 world, Vector2 footprint)
        {
            var bay = miner.Vehicles;
            float radius = footprint.magnitude * .5f + AssemblyView.ZoneMargin;
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var other = (VehicleKind)i;
                if (other == kind || !bay.Owned(other)) continue;
                bay.Pose(other, out _, out Quaternion facing);
                Vector3 offset = Quaternion.Inverse(facing) * (world - bay.LivePosition(other));
                Vector2 half = VehicleBay.Spec(other).Footprint * .5f;
                float aside = Mathf.Max(Mathf.Abs(offset.x) - half.x, 0), along = Mathf.Max(Mathf.Abs(offset.z) - half.y, 0);
                if (aside * aside + along * along < radius * radius) return true;
            }
            return false;
        }

        /// <summary>World pose of a vehicle built in the bay: the model's bay point, else the layout's socket; facing out of the gate.</summary>
        private Pose BayPose(View view, Building building, in BuildSite site)
        {
            if (view.Points.Bay)
                return new Pose(view.Points.Bay.position, Quaternion.LookRotation(view.Points.Bay.forward, view.Root.up));
            WorkshopLayout.BayPose(site, building.Address, building.Foot, out Vector3 position, out Vector3 forward);
            var frame = planet.transform;
            Vector3 up = frame.TransformDirection(site.Up);
            return new Pose(frame.TransformPoint(position),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(frame.TransformDirection(forward), up).normalized, up));
        }

        /// <summary>
        /// A player (host or guest), a parked vehicle or another order being built stands in the bay of a workshop
        /// (<see cref="WorkshopLayout.InBay"/> in the hall's own frame; hover vehicles have no collider, so positions decide).
        /// </summary>
        private bool BayOccupied(View view, int id, VehicleKind except)
        {
            // The hall frame is the model's (origin at the centre of the floor); the root stands at the front edge.
            var hall = view.Model ? view.Model : view.Root;
            if (miner.Location == Station.CrewLocation.Planet && WorkshopLayout.InBay(hall.InverseTransformPoint(miner.CrewPosition))) return true;
            for (int seat = 1; miner.Crew != null && seat < Core.CrewRoster.MaxPlayers; seat++)
                if (miner.Crew.PackOnPlanet(seat, out Vector3 partner) != null &&
                    WorkshopLayout.InBay(hall.InverseTransformPoint(partner))) return true;
            var bay = miner.Vehicles;
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var kind = (VehicleKind)i;
                if (bay.ParkedPosition(kind, out Vector3 parked) && WorkshopLayout.InBay(hall.InverseTransformPoint(parked))) return true;
                if (kind != except && VehicleOrders.BuiltInBay(kind) && bay.OrderWorkshop(kind) == id && bay.OrderPlace(kind, out _, out _)) return true;
            }
            return false;
        }

        /// <summary>Another heavy order is being assembled so close that the two zones would touch (their pictures have no colliders).</summary>
        private bool ZoneTaken(VehicleKind kind, Vector3 world, Vector2 footprint)
        {
            var bay = miner.Vehicles;
            float radius = footprint.magnitude * .5f + AssemblyView.ZoneMargin;
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var other = (VehicleKind)i;
                if (other == kind || VehicleOrders.BuiltInBay(other) || !bay.OrderPlace(other, out Vector3 position, out _)) continue;
                if (Vector3.Distance(position, world) < radius + VehicleBay.Spec(other).Footprint.magnitude * .5f + AssemblyView.ZoneMargin) return true;
            }
            return false;
        }

        /// <summary>Placement of a vehicle at a world point (ground found along the radial line) facing <paramref name="forward"/>.</summary>
        private PlacementResult Evaluate(VehicleKind kind, Vector3 world, Vector3 forward)
        {
            Vector3 up = Planets.RadialGravity.Up(world, planet.transform.position);
            Vector3 origin = world + up * DeliveryLift;
            var ground = miner.Placement.Ground;
            if (ground == null || !ground.Cast(origin, -up, DeliveryLift + DeliveryDepth, out float hit, out Vector3 normal))
                return PlacementResult.Invalid("place.noGround");
            var request = miner.Placement.Request(VehicleBay.PlaceableOf(kind), origin - up * hit, 0, normal);
            request.ReferenceForward = forward;
            return miner.Placement.Evaluate(request);
        }

        // ------------------------------------------------------------------ workshops of older saves (plan §4, decision: refund)

        /// <summary>Seconds until the next try while a player stands in the new footprint of an old workshop.</summary>
        private const float LegacyRetrySeconds = 2;

        /// <summary>
        /// Host, after loading: every workshop that still has the footprint of a save before version 19 is checked at its
        /// own address with the new hall (<see cref="BuildRules.InPlace"/>, the same rule as a move). It fits: rebuilt in
        /// place. A player stands in the way: tried again. It does not fit (neighbour, terrain, obstacle): dismantled
        /// with the full refund and a message; nothing is built over. Its open orders finish at the base.
        /// </summary>
        private void ConvertLegacyWorkshops()
        {
            legacyPending = false;
            if (Sites == null) return;
            for (int i = Ledger.Count - 1; i >= 0; i--)
            {
                var building = Ledger[i];
                if (!building.Legacy || !Sites.TryGet(building.Address.Site, out var site)) continue;
                int id = building.Id;
                var query = BuildRules.InPlace(building, site);
                bool rebuilt;
                BuildCheck check;
                ignoredRoot = RootOf(id);
                try { rebuilt = BuildRules.Move(id, query, Ledger, Sites, World(default, 0), evaluate, voxelGround, out check); }
                finally { ignoredRoot = null; }
                if (rebuilt)
                {
                    Sync();
                    miner.Notify(UI.Localization.Text("workshop.rebuilt"));
                    continue;
                }
                if (check.Reason == "place.player")
                {
                    legacyPending = true;
                    nextLegacyTry = Time.time + LegacyRetrySeconds;
                    continue;
                }
                long before = Wallet.Credits;
                if (RemoveFor(id, miner.Inventory, miner.RiderId))
                    miner.Notify(UI.Localization.Format("workshop.legacyRefunded", Wallet.Credits - before));
                else
                {
                    legacyPending = true;
                    nextLegacyTry = Time.time + LegacyRetrySeconds;
                }
            }
        }

        // ------------------------------------------------------------------ guest reach (host side of intents)

        /// <summary>Host: whether an eye is within <paramref name="reach"/> of a building's footprint (rough box distance).</summary>
        internal bool InReach(int id, Vector3 eye, float reach)
        {
            var building = Ledger.Find(id);
            if (building == null || !BuildRules.TryPose(building, Sites, PlanetToWorld, out Pose pose)) return false;
            Vector2 half = BuildingModels.Size(building.Kind) * .5f;
            return Vector3.Distance(eye, pose.position) - half.magnitude <= reach;
        }

        // ------------------------------------------------------------------ messages

        private bool Refuse(int owner, string key, object argument)
        {
            if (owner == miner.RiderId)
            {
                LastReason = key;
                LastArgument = argument;
            }
            miner.Report(owner, key, argument);
            return false;
        }

        private bool Accept(int owner = -1)
        {
            if (owner < 0 || owner == miner.RiderId)
            {
                LastReason = null;
                LastArgument = null;
            }
            return true;
        }

        private void Report(int owner, string key, object a = null, object b = null, object c = null) => miner.Report(owner, key, a, b, c);

        private static string Cubic(long volume) =>
            (volume / (double)HarvestInventory.CubicMetre).ToString("0.#", CultureInfo.CurrentCulture);
    }
}
