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
        /// <summary>Sorter: coupled reserve port (0 = none).</summary>
        public int Link;
        /// <summary>Localization key of what E does here (<c>building.use.&lt;id&gt;</c>), or <c>building.paused</c>.</summary>
        public string UseKey;
        public bool Valid => Id > 0;
    }

    /// <summary>
    /// Scene side of the grid buildings (plan §3–§4, §8): owns the <see cref="BuildingLedger"/>, keeps one scene object per
    /// building (<c>Gebäude:&lt;id&gt;</c> at the middle of the front edge, forward out of the operating side, with the
    /// named points <c>Gebäude:&lt;id&gt;.Ausgabe</c>, <c>.Port_In</c>, <c>.Port_Out</c>), watches their support, and wires
    /// every building into the existing systems (beam endpoints and sources, robot takers, pump hub, depot levels,
    /// workshop delivery, survey finds, field teleporter). The build panel calls the public API only: solo and host
    /// decide at once with <see cref="BuildRules"/>, a guest sends the same request as an intent (<c>building_*</c>) and
    /// the host decides with the same rules. Every refusal names exactly one localization key and its argument
    /// (<see cref="LastReason"/>, <see cref="LastArgument"/>, and the message shown).
    /// </summary>
    public sealed class BuildingRegistry : MonoBehaviour
    {
        /// <summary>Support checks per frame (plan §8).</summary>
        public const int SupportChecksPerFrame = 4;
        /// <summary>Seconds the lowering of a building takes on screen (the ledger changes at once).</summary>
        public const float LowerSeconds = 3f;
        /// <summary>A player within this distance of a workshop's operating point stands at it (orders, cancellations).</summary>
        public const float WorkshopReach = 6f;
        /// <summary>Seconds between two sorter coupling checks (host; ports sink with the platform).</summary>
        public const float CouplingInterval = 1f;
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
        }

        private sealed class SurveySlot
        {
            public int Id, Level = -1;
            public GridAddress Address;
            public float Foot = float.NaN;
            public readonly SurveyFinds Finds = new SurveyFinds();
        }

        private readonly List<View> views = new List<View>(16);
        private readonly List<BuildingEndpoint> endpoints = new List<BuildingEndpoint>(8);
        private readonly List<BufferSource> sources = new List<BufferSource>(8);
        private readonly List<SurveySlot> surveys = new List<SurveySlot>(2);
        private readonly SupportWatch watch = new SupportWatch();
        private readonly RobotTakers takers = new RobotTakers();
        private readonly long[] load = new long[HarvestInventory.MaterialSlots];
        private readonly List<int> reservePorts = new List<int>(8);
        private readonly List<Vector3> reservePoints = new List<Vector3>(8);
        private readonly Vector3[] heavySite = new Vector3[VehicleBay.Count], heavyForward = new Vector3[VehicleBay.Count];
        private readonly bool[] hasHeavySite = new bool[VehicleBay.Count];
        private BufferTakers bufferTakers;
        private MaterialPropertyBlock lampBlock;
        private EarthMining miner;
        private VoxelPlanet planet;
        private Material finish;
        private VoxelGround voxelGround;
        private Func<PlacementRequest, PlacementResult> evaluate;
        private Transform ignoredRoot;
        private Func<HarvestInventory, bool> remover;
        private int removingId, removedRefund;
        private string removeReason;
        private int shownRevision = -1, nextSurvey;
        private float nextCoupling;
        private bool hubDirty = true, linksDirty;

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
        /// <summary>Robot takers of the buildings (buffer stores), assigned to every robot and fleet as <c>ExtraTaker</c>.</summary>
        public IRobotTaker Takers => takers;
        /// <summary>Localization key of the last refusal of a local call (null after a success) and its argument.</summary>
        public string LastReason { get; private set; }
        public object LastArgument { get; private set; }
        /// <summary>
        /// E at a workshop (local player): the workshop screen of the next wave opens on this event. Argument = building id.
        /// Orders themselves go through <c>EarthMining.OrderVehicle</c>, which checks <see cref="StandsAtWorkshop"/>.
        /// </summary>
        public event Action<int> WorkshopOpened;
        /// <summary>Id of the workshop whose screen was asked for last (0 = none).</summary>
        public int OpenedWorkshop { get; private set; }
        /// <summary>E at a robot depot (local player): the depot's robot list opens on this event. Argument = building id.</summary>
        public event Action<int> DepotOpened;
        /// <summary>Id of the depot whose list was asked for last (0 = none).</summary>
        public int OpenedDepot { get; private set; }

        private EarthFreight Wallet => miner.Elevator.Freight;
        private BuildSites Sites => miner.Sites;
        private bool Guest => miner.Crew != null && miner.Crew.IsGuest;
        private Matrix4x4 PlanetToWorld => planet.transform.localToWorldMatrix;

        // ------------------------------------------------------------------ setup

        internal void Initialize(EarthMining mining)
        {
            miner = mining ? mining : throw new ArgumentNullException(nameof(mining));
            planet = miner.Planet;
            finish = Art.FieldProps.Finish();
            lampBlock = new MaterialPropertyBlock();
            voxelGround = new VoxelGround(planet);
            evaluate = request => miner.Placement.Evaluate(request, null, ignoredRoot);
            remover = catcher => BuildRules.Remove(removingId, Ledger, Sites, Wallet, catcher, out removedRefund, out removeReason);
            bufferTakers = new BufferTakers(Ledger, Sites, Wallet.Program) { PlanetToWorld = PlanetToWorld };
            takers.Add(bufferTakers);
            planet.CellMined += OnCellMined;
            Sync();
        }

        private void OnDestroy()
        {
            if (planet) planet.CellMined -= OnCellMined;
            if (miner && miner.Beams)
            {
                foreach (var endpoint in endpoints) miner.Beams.UnregisterEndpoint(endpoint);
                foreach (var source in sources) miner.Beams.UnregisterSource(source);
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
            if (bufferTakers != null) bufferTakers.PlanetToWorld = PlanetToWorld;
            if (Ledger.Revision != shownRevision) Sync();
            CheckSupport();
            AnimateLowering();
            UpdateLamps();
            StepSurvey();
            if (!Guest && Time.time >= nextCoupling)
            {
                nextCoupling = Time.time + CouplingInterval;
                CoupleSorters();
            }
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
            if (miner.Pump) miner.Pump.ApplyPumpHub(PumpHubRules.LevelOf(Ledger));
        }

        private void ApplyDepot()
        {
            // The robots count depot levels 0–2 (0 = none); the ledger -1–1.
            int level = DepotRules.LevelOf(Ledger) + 1;
            if (miner.Robot) miner.Robot.DepotLevel = level;
            if (miner.Fleet) miner.Fleet.DepotLevel = level;
            if (miner.Precision) miner.Precision.DepotLevel = level;
            if (miner.Sweepers) miner.Sweepers.DepotLevel = level;
        }

        /// <summary>Host: couples every sorter to the nearest reserve port within port range (saved as its link).</summary>
        private void CoupleSorters()
        {
            var beams = miner.Beams;
            if (!beams || endpoints.Count == 0) return;
            reservePorts.Clear();
            reservePoints.Clear();
            for (int port = 1; port <= beams.PortCount; port++)
            {
                if (beams.PortMaterial(port) != MaterialId.None) continue;
                reservePorts.Add(port);
                reservePoints.Add(beams.PortPoint(port));
            }
            float range = Mathf.Max(SorterRules.CouplingRange, beams.PortRange);
            for (int i = 0; i < endpoints.Count; i++)
            {
                var building = endpoints[i].Current;
                if (building == null || building.Kind != BuildingKind.Sorter) continue;
                int link = SorterRules.Couple(endpoints[i].InletPosition, reservePorts, reservePoints, range);
                if (link != building.Link)
                {
                    Ledger.SetLink(building.Id, link);
                    linksDirty = true;
                }
            }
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
                DestroyView(views[i]);
                views.RemoveAt(i);
            }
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
                out view.Points);
            view.Model.localPosition = new Vector3(0, 0, -size.y * .5f);
            view.Model.localRotation = Quaternion.identity;
            if (building.Foundation > 0)
                Planets.Grounding.Foundation(view.Model, -size * .5f, size * .5f, building.Foundation, models, finish);
            float height = BuildingModels.ColliderHeight(building.Kind);
            view.Box.size = new Vector3(Mathf.Max(.2f, size.x - .2f), height, Mathf.Max(.2f, size.y - .2f));
            view.Box.center = new Vector3(0, height * .5f + .05f, -size.y * .5f);
            view.Lamp = (BuildingLamp)(-1);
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
            view.Target = pose.position + pose.rotation * Vector3.forward * (size.y * .5f);
            view.Root.SetPositionAndRotation(view.Target, pose.rotation);
            view.LowerStart = -1;
        }

        private void DestroyView(View view)
        {
            if (view.Root) Destroy(view.Root.gameObject);
        }

        private void SyncEndpoints()
        {
            var beams = miner.Beams;
            for (int i = endpoints.Count - 1; i >= 0; i--)
            {
                if (endpoints[i].Current != null) continue;
                if (beams) beams.UnregisterEndpoint(endpoints[i]);
                endpoints.RemoveAt(i);
            }
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                if (sources[i].Current != null) continue;
                if (beams) beams.UnregisterSource(sources[i]);
                sources.RemoveAt(i);
            }
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                if (building.Kind != BuildingKind.Buffer && building.Kind != BuildingKind.Sorter) continue;
                var view = ViewOf(building.Id);
                var endpoint = EndpointOf(building.Id);
                if (endpoint == null)
                {
                    endpoint = new BuildingEndpoint(Ledger, building.Id, Wallet);
                    endpoints.Add(endpoint);
                }
                endpoint.InletPosition = PointOrTop(view, view?.Points.PortIn);
                if (beams) beams.RegisterEndpoint(endpoint);
                if (building.Kind != BuildingKind.Buffer) continue;
                var source = SourceOf(building.Id);
                if (source == null)
                {
                    source = new BufferSource(Ledger, building.Id, Wallet.Program);
                    sources.Add(source);
                }
                source.OutletPosition = PointOrTop(view, view?.Points.PortOut);
                if (beams) beams.RegisterSource(source);
            }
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

        private BufferSource SourceOf(int id)
        {
            for (int i = 0; i < sources.Count; i++) if (sources[i].SourceId == id) return sources[i];
            return null;
        }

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

        /// <summary>Lamp state of a building: red when paused, amber when endangered or a sorter is uncoupled, else green.</summary>
        public static BuildingLamp LampOf(Building building)
        {
            if (building == null || building.Paused) return BuildingLamp.Stopped;
            if (building.Support == SupportState.Endangered || (building.Kind == BuildingKind.Sorter && building.Link == 0))
                return BuildingLamp.AtRisk;
            return BuildingLamp.Works;
        }

        /// <summary>HUD data of a building (Id 0 when it does not exist). No allocation.</summary>
        public BuildingHint Hint(int id)
        {
            var building = id > 0 ? Ledger.Find(id) : null;
            if (building == null) return default;
            return new BuildingHint
            {
                Id = building.Id, Kind = building.Kind, NameKey = building.Entry.NameKey, Level = building.Level,
                Tiers = building.Entry.Tiers, Support = building.Support, SupportShare = building.SupportShare, Paused = building.Paused,
                SwitchedOff = building.SwitchedOff, Moving = building.Moving, Lamp = LampOf(building),
                Stored = building.Content?.Amount ?? 0, Capacity = building.Content?.Capacity ?? 0, Link = building.Link,
                UseKey = building.Support == SupportState.Lost && !building.Moving ? "building.use.lower"
                    : building.Kind == BuildingKind.Hangar && !building.Moving ? (building.SwitchedOff ? "building.use.hangarOn" : "building.use.hangarOff")
                    : building.Paused ? "building.paused" : UseKeyOf(building.Kind)
            };
        }

        private static string UseKeyOf(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Workshop: return "building.use.workshop";
                case BuildingKind.Depot: return "building.use.depot";
                case BuildingKind.Survey: return "building.use.survey";
                case BuildingKind.Buffer: return "building.use.buffer";
                case BuildingKind.Teleporter: return "building.use.teleporter";
                case BuildingKind.Sorter: return "building.use.sorter";
                default: return "building.use.info";
            }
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
                case "hopper": return miner.Beams ? miner.Beams.Lines.Count : 0;
                case "mast": return miner.Beams ? miner.Beams.TotalMasts : 0;
                case "robot": return (miner.Robot && miner.Robot.Robot.Placed ? 1 : 0) + (miner.Precision ? miner.Precision.Count : 0);
                case "sweeper": return miner.Sweepers ? miner.Sweepers.Count : 0;
                case "giant": return miner.Fleet ? miner.Fleet.Count : 0;
                case "pump": return miner.Pump && miner.Pump.Pump != null && miner.Pump.Pump.Built ? 1 : 0;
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
                case "hopper": return miner.Beams ? miner.Beams.HopperPriceOf(miner.Beams.BuildTier) : entry.Price(0);
                case "mast": return miner.Beams ? miner.Beams.MastPriceOf(miner.Beams.BuildTier) : entry.Price(0);
                case "robot": return miner.Robot ? miner.Robot.Settings.Price : entry.Price(0);
                case "sweeper": return miner.Sweepers ? miner.Sweepers.Spec.Price : entry.Price(0);
                case "giant": return miner.Fleet ? miner.Fleet.Spec.Price : entry.Price(0);
                case "pump": return miner.Pump ? miner.Pump.Settings.PumpPrice : entry.Price(0);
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
                case "hopper":
                case "mast":
                    if (miner.Beams && !miner.Beams.Unlocked) { argument = miner.Beams.Settings.UnlockAfterContracts; return "place.lockedAfter"; }
                    break;
                case "robot":
                    if (miner.Robot && !miner.Robot.Unlocked) { argument = miner.Robot.Settings.UnlockAfterContracts; return "place.lockedAfter"; }
                    if (miner.Robot && CountOf(entry) >= miner.Robot.Limit) { argument = miner.Robot.Limit; return "place.limit"; }
                    break;
                case "sweeper":
                    problem = FleetProblem(miner.Sweepers, out argument);
                    break;
                case "giant":
                    problem = FleetProblem(miner.Fleet, out argument);
                    break;
                case "pump":
                    if (miner.Pump && !miner.Pump.Unlocked) { argument = miner.Pump.Settings.UnlockAfterContracts; return "place.lockedAfter"; }
                    if (CountOf(entry) >= 1) { argument = 1; return "place.limit"; }
                    break;
            }
            if (problem != null) return problem;
            if (wallet.Credits < price) { argument = price; return "place.credits"; }
            return null;
        }

        private static string FleetProblem(Machines.GiantRobotFleet fleet, out object argument)
        {
            argument = null;
            if (!fleet) return "place.invalid";
            if (!fleet.Unlocked) { argument = fleet.Spec.UnlockAfterContracts; return "place.lockedAfter"; }
            if (fleet.Limit <= 0 && fleet.Spec.NeedsDepot) return "place.needsDepot";
            if (fleet.AtLimit) { argument = fleet.Limit; return "place.limit"; }
            return null;
        }

        // ------------------------------------------------------------------ upgrade lines (BuildingUpgrade:<id>)

        /// <summary>Building the upgrade line raises next (lowest level first), 0 for the beam licence or none.</summary>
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

        /// <summary>Why the next step of a line cannot be bought (key and argument), or null.</summary>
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
                if (wallet.Credits < beams.NextLicensePrice) { argument = beams.NextLicensePrice; return "place.credits"; }
                return null;
            }
            if (!BuildingCatalog.TryGet(line, out var entry) || !entry.Upgradeable) return "place.invalid";
            var building = Ledger.Find(UpgradeTarget(line));
            if (building == null)
            {
                if (Ledger.CountOf(entry.Kind) == 0) { argument = UI.Localization.Text(entry.NameKey); return "building.noneStanding"; }
                return "building.maxLevel";
            }
            return BuildRules.UpgradeProblem(building, wallet.CompletedContracts, wallet.Credits, out argument);
        }

        /// <summary>Buys the next step of an upgrade line (beam licence, or the line's target building).</summary>
        public bool TryUpgradeLine(string line)
        {
            if (line == "beam") return miner.BuyBeamLicense();
            int target = UpgradeTarget(line);
            if (target > 0) return TryUpgrade(target);
            string problem = UpgradeProblem(line, out object argument);
            return Refuse(miner.RiderId, problem ?? "place.invalid", argument);
        }

        // ------------------------------------------------------------------ build, move, remove, upgrade, lower (local API)

        /// <summary>Checks a grid building at an aimed point without changing anything (ghost, panel; guest included).</summary>
        public BuildCheck Preview(in BuildQuery query)
        {
            ignoredRoot = query.MovingId != 0 ? RootOf(query.MovingId) : null;
            try { return BuildRules.Check(query, Ledger, Sites, Wallet, World(miner.View ? miner.View.transform.position : miner.transform.position, EarthMining.BuildReach), evaluate); }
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
                string problem = BuildRules.UpgradeProblem(building, Wallet.CompletedContracts, Wallet.Credits, out object argument);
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

        /// <summary>
        /// E at building <paramref name="id"/> (local player). Without support: lowers it. Workshop:
        /// <see cref="WorkshopOpened"/>; robot depot: <see cref="DepotOpened"/>; hangar: on/off; survey station: the
        /// nearest find at once; field teleporter: to the base teleporter; buffer store and sorter: through the host
        /// (stores or retrieves the backpack, sorts it into the containers); other kinds: a short status.
        /// </summary>
        public bool Use(int id)
        {
            var building = Ledger.Find(id);
            if (building == null) return Refuse(miner.RiderId, "place.invalid", null);
            // Plan §3.1: E at a building without support lowers it to the next ground below (free).
            if (building.Support == SupportState.Lost && !building.Moving) return TryLower(id);
            // E at a hangar switches it on or off (a switched-off hangar is paused, so this comes first).
            if (building.Kind == BuildingKind.Hangar && !building.Moving) return TrySwitch(id, !building.SwitchedOff);
            if (building.Paused)
                return Refuse(miner.RiderId, "building.paused", UI.Localization.Text(building.Entry.NameKey));
            switch (building.Kind)
            {
                case BuildingKind.Workshop:
                    OpenedWorkshop = id;
                    WorkshopOpened?.Invoke(id);
                    return Accept();
                case BuildingKind.Depot:
                    // The robot list of the depot (UI/DepotScreen); robot calls go through EarthMining.
                    OpenedDepot = id;
                    DepotOpened?.Invoke(id);
                    return Accept();
                case BuildingKind.Survey:
                    return Survey(building, miner.CrewPosition);
                case BuildingKind.Teleporter:
                    return miner.TeleportToBase();
                case BuildingKind.Buffer:
                case BuildingKind.Sorter:
                    if (Guest)
                    {
                        miner.Crew.RequestBuildingAction("building_use", id);
                        return Accept();
                    }
                    return UseFor(id, miner.Inventory, miner.RiderId);
                default:
                    miner.Notify(UI.Localization.Format("building.info", UI.Localization.Text(building.Entry.NameKey), building.Level + 1));
                    return Accept();
            }
        }

        // ------------------------------------------------------------------ host decisions (solo, host, guest intents)

        private BuildWorld World(Vector3 viewer, float reach) => new BuildWorld
        {
            PlanetToWorld = PlanetToWorld, Ground = miner.Placement.Ground, Viewer = viewer, MaxReach = reach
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
                Ledger.SetMoving(id, false);
                return Refuse(owner, check.Reason ?? "place.blocked", check.Argument);
            }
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
            if (!BuildRules.Upgrade(id, Ledger, Wallet, out string reason, out object argument)) return Refuse(owner, reason, argument);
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

        /// <summary>Host: E at a buffer store or sorter with crew member <paramref name="owner"/>'s backpack.</summary>
        internal bool UseFor(int id, HarvestInventory pack, int owner)
        {
            var building = Ledger.Find(id);
            if (building == null || pack == null) return Refuse(owner, "place.invalid", null);
            if (building.Paused) return Refuse(owner, "building.paused", UI.Localization.Text(building.Entry.NameKey));
            if (building.Kind == BuildingKind.Sorter)
            {
                miner.ReportText(owner, miner.UnloadAt(pack));
                return Accept(owner);
            }
            if (building.Kind != BuildingKind.Buffer) return Refuse(owner, "place.invalid", null);
            switch (BufferRules.Use(building.Content, Wallet.Program, pack, out long moved))
            {
                case BufferUse.Stored: Report(owner, "buffer.stored", Cubic(moved), Cubic(building.Content.Amount)); break;
                case BufferUse.Retrieved: Report(owner, "buffer.retrieved", Cubic(moved), Cubic(building.Content.Amount)); break;
                default: Report(owner, "buffer.nothing"); break;
            }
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
                miner.MarkFind(find.Cell);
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
            miner.Notify(UI.Localization.Format("survey.none", names.ToString()));
            return Accept();
        }

        // ------------------------------------------------------------------ workshop delivery (plan §4.1)

        /// <summary>
        /// Hook <c>EarthMining.WorkshopAt</c>: a world point (save convention on the planet) stands at the operating side of a
        /// working workshop.
        /// </summary>
        public bool StandsAtWorkshop(Vector3 world)
        {
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                if (view.Kind != BuildingKind.Workshop || !view.Root) continue;
                var building = Ledger.Find(view.Id);
                if (building == null || building.Paused) continue;
                if (Vector3.Distance(world, view.Target) <= WorkshopReach) return true;
            }
            return false;
        }

        /// <summary>
        /// Hook <c>VehicleBay.DeliverySite</c>. Hover vehicles: the exit of the first working workshop whose exit is free in
        /// the ledger, checked only there (a blocked exit waits; no ring search); without any workshop the base parking site.
        /// Heavy vehicles: the delivery field set with <see cref="SetDeliverySite"/> while a working workshop is within
        /// <see cref="WorkshopLayout.HeavyDeliveryRadius"/>, else the base parking site.
        /// </summary>
        public PlacementResult DeliverySite(VehicleKind kind)
        {
            var bay = miner.Vehicles;
            if (VehicleBay.Spec(kind).Heavy)
            {
                int index = (int)kind;
                if ((uint)index < (uint)hasHeavySite.Length && hasHeavySite[index] && WorkshopNear(heavySite[index]))
                    return Evaluate(kind, planet.transform.TransformPoint(heavySite[index]), planet.transform.TransformDirection(heavyForward[index]));
                return bay.ParkingSite(kind);
            }
            bool any = false;
            PlacementResult waiting = PlacementResult.Invalid("place.blocked");
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                if (view.Kind != BuildingKind.Workshop || !view.Points.Exit) continue;
                var building = Ledger.Find(view.Id);
                if (building == null) continue;
                any = true;
                if (building.Paused || view.LowerStart >= 0 || !WorkshopLayout.ExitFree(Ledger, building.Address, building.Id)) continue;
                var exit = view.Points.Exit;
                var result = Evaluate(kind, exit.position, exit.forward);
                if (result.Valid) return result;
                waiting = result;
            }
            return any ? waiting : bay.ParkingSite(kind);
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

        private bool WorkshopNear(Vector3 local)
        {
            for (int i = 0; i < Ledger.Count; i++)
            {
                var building = Ledger[i];
                if (building.Kind != BuildingKind.Workshop || building.Paused || !Sites.TryGet(building.Address.Site, out var site)) continue;
                if (WorkshopLayout.InHeavyRange(WorkshopLayout.OperatorPoint(site, building.Address, building.Foot), local)) return true;
            }
            return false;
        }

        /// <summary>Delivery field of a heavy vehicle type (planet-local; runtime only, not saved), false when none is set.</summary>
        public bool TryGetDeliverySite(VehicleKind kind, out Vector3 local, out Vector3 localForward)
        {
            int index = (int)kind;
            bool has = (uint)index < (uint)hasHeavySite.Length && hasHeavySite[index];
            local = has ? heavySite[index] : default;
            localForward = has ? heavyForward[index] : default;
            return has;
        }

        /// <summary>
        /// Sets the delivery field of a heavy vehicle type (world pose): within <see cref="WorkshopLayout.HeavyDeliveryRadius"/>
        /// of a working workshop and a valid placement of the vehicle there. Guest: asks the host.
        /// </summary>
        public bool SetDeliverySite(VehicleKind kind, Pose pose)
        {
            Vector3 forward = pose.rotation * Vector3.forward;
            if (Guest)
            {
                miner.Crew.RequestDeliverySite(kind, pose.position, forward);
                return Accept();
            }
            return SetDeliverySiteFor(kind, pose.position, forward, miner.RiderId);
        }

        /// <summary>Host: checks and stores a heavy delivery field for crew member <paramref name="owner"/>.</summary>
        internal bool SetDeliverySiteFor(VehicleKind kind, Vector3 world, Vector3 worldForward, int owner)
        {
            int index = (int)kind;
            if ((uint)index >= (uint)VehicleBay.Count) return Refuse(owner, "place.invalid", null);
            if (!VehicleBay.Spec(kind).Heavy) return Refuse(owner, "delivery.heavyOnly", null);
            Vector3 local = planet.transform.InverseTransformPoint(world);
            if (!WorkshopNear(local)) return Refuse(owner, "delivery.tooFar", (int)WorkshopLayout.HeavyDeliveryRadius);
            var result = Evaluate(kind, world, worldForward);
            if (!result.Valid) return Refuse(owner, result.Reason ?? "place.blocked", result.Argument);
            heavySite[index] = local;
            heavyForward[index] = planet.transform.InverseTransformDirection(worldForward);
            hasHeavySite[index] = true;
            Report(owner, "delivery.set", VehicleBay.Spec(kind).Name);
            return Accept(owner);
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
