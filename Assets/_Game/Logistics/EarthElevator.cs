using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;


namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// The orbital cannon (ENTSCHEIDUNGEN.md #362 ff.; the class keeps the name of the space elevator it replaced): a
    /// giant mortar on the platform that shoots each stage's freight into orbit. It is placed through the shared
    /// placement rules on a round footprint. The intake hopper and the beam ports take everything: what the running
    /// stage needs fills its containers in the ring round the barrel (<see cref="StageCapsule"/>: one of its own kind per
    /// material, always on the same pedestal), the rest is sold on the spot (visible material stream to the buyer hatch).
    /// The loader arm runs round the breech to every full container, carries it up the rail and drops it into the barrel (<see cref="LoaderMotion"/> from the replicated loader state), and the crew fires at the
    /// console on the deck or in the loading screen at the breech. The barrel grows by one segment per fulfilled contract.
    /// </summary>
    public sealed class EarthElevator : MonoBehaviour
    {
        /// <summary>Barrel segments standing at the landing; one more per fulfilled contract up to the full eight.</summary>
        public const int InitialSegments = 4;
        private static readonly Color Idle = Color.white, Loading = new Color(1f, .72f, .25f), Launch = new Color(.45f, 1f, .55f);
        /// <summary>Clear height between the muzzle's rim and a container the arm swings over it (m).</summary>
        public const float MuzzleClearance = .8f;

        [SerializeField] private ElevatorContractSet contracts;
        [SerializeField] private PlacementCatalog placementRules;
        /// <summary>Footprints of every placeable type (null = shipped defaults).</summary>
        public PlacementCatalog PlacementRules => placementRules;
        [SerializeField] private BeamSettings beamSettings;
        public BeamSettings BeamSettings => beamSettings;
        [SerializeField] private Machines.RobotSettings robotSettings;
        public Machines.RobotSettings RobotSettings => robotSettings;
        [SerializeField] private WaterSettings waterSettings;
        public WaterSettings WaterSettings => waterSettings;
        [SerializeField] private ModelLibrary models;
        public ModelLibrary Models => models;
        [SerializeField] private PlatformSettings platformSettings;
        public PlatformSettings PlatformSettings => platformSettings ? platformSettings : PlatformSettings.Defaults;

        /// <summary>Sinking state of the platform (Paket 4): host decides, replicas follow the synchronised drop.</summary>
        public enum PlatformState { Standing, Warning, Sinking }
        public PlatformState Platform { get; private set; }
        /// <summary>Metres the platform has sunk below its landing pose, along its up axis (saved, replicated).</summary>
        public float PlatformDrop { get; private set; }
        /// <summary>Depth the platform is heading for (equals <see cref="PlatformDrop"/> while standing).</summary>
        public float PlatformTarget { get; private set; }
        /// <summary>Sirens and warning lights are on.</summary>
        public bool PlatformAlarm => Platform != PlatformState.Standing;
        /// <summary>Localization key + argument of platform messages for the HUD toast (EarthMining shows them).</summary>
        public event System.Action<string, object> PlatformNotice;
        private Pose landingPose;
        private float warningUntil;
        private PlanetPlacement placementRef;
        private readonly System.Collections.Generic.List<float?> footprintGround = new System.Collections.Generic.List<float?>(),
            stairsGround = new System.Collections.Generic.List<float?>();
        private readonly System.Collections.Generic.List<Vector3Int> swept = new System.Collections.Generic.List<Vector3Int>();
        /// <summary>Anchor pillar volume delivered directly by the sinking platform (diagnostics, tests).</summary>
        public long AnchorDelivered { get; private set; }
        /// <summary>Containers, pedestals, their directions and the load seen last, all in the order of the program's materials.</summary>
        private StageCapsule[] capsules = System.Array.Empty<StageCapsule>();
        private Transform[] bays = System.Array.Empty<Transform>();
        private float[] bayAzimuths = System.Array.Empty<float>();
        private long[] seenLoad = System.Array.Empty<long>();
        /// <summary>Height (elevator space) above which the arm passes over every container of the ring with its sign.</summary>
        private float ringTop;
        /// <summary>Replica: progress of the loader's way as shown, run on between the host's updates.</summary>
        private float shownLeg;
        private MaterialId shownFlying;
        private bool shownReturning;
        private Transform[] anchors;
        private Material hardware;
        private float loadingUntil, nextSaleLump;
        private long seenSold;
        private int shownStage = -1;
        private bool built;
        private readonly FiringClock firing = new FiringClock();
        private float nextRumble;
        /// <summary>A shot that is only shown (developer mode, finale): its own age (s, negative = none) and whether someone else drives it.</summary>
        private float stagedAge = -1, stagedBefore = -1;
        private bool stagedDriven, stagedFired, stagedArrived;
        private System.Collections.Generic.List<DeckSlot> plots;
        private CargoStream stream;
        private CannonBlast blast;
        private Transform buyer;
        private VoxelPlanet planetRef;

        /// <summary>Radius of the port plots on the deck (plot centres, m).</summary>
        public float RingRadius => Rig != null ? Rig.RingRadius : PlatformRadius * .78f;
        /// <summary>Every port plot of the deck in reservation order (more plots than materials = reserve).</summary>
        public System.Collections.Generic.IReadOnlyList<DeckSlot> Plots => plots;
        public CargoStream Stream => stream;
        /// <summary>The effect of the shots (charge, flash, smoke, shell).</summary>
        public CannonBlast Blast => blast;
        /// <summary>Moment of the firing sequence as shown on this machine (from the replicated progress of the shot).</summary>
        public FiringFrame Firing { get; private set; }
        /// <summary>How big the running or last shot is (picture, sound, shake and HUD scale with it).</summary>
        public ShotProfile Shot { get; private set; }
        /// <summary>Water lines of the planet for the effects of the shots, set by the scene.</summary>
        public Planets.WaterLevels WaterLines { get; set; }
        /// <summary>Deck frame of a material's port plot (also for materials that are still locked).</summary>
        public Transform Slot(int index) => anchors != null && index < anchors.Length ? anchors[index] : null;
        public int SlotCount => anchors?.Length ?? 0;
        /// <summary>Pedestals of the ring: one per material of the freight program.</summary>
        public int BayCount => bays.Length;
        /// <summary>Pedestal of a material (index in the freight program, pivot = foot of the container).</summary>
        public Transform Bay(int index) => (uint)index < (uint)bays.Length ? bays[index] : null;
        /// <summary>Direction of a material's pedestal round the barrel (degrees 0 … 360, 0 = main ramp, 90 = hopper).</summary>
        public float BayAzimuth(MaterialId material)
        {
            int index = Freight.Program.IndexOf(material);
            return (uint)index < (uint)bayAzimuths.Length ? bayAzimuths[index] : LoaderMotion.HomeAzimuth;
        }
        /// <summary>The container of a material the running stage asks for, while it stands in the ring or hangs on the arm; null otherwise.</summary>
        public StageCapsule Capsule(MaterialId material)
        {
            var capsule = Container(material);
            return capsule && capsule.InStage && capsule.gameObject.activeSelf ? capsule : null;
        }
        /// <summary>The container of a material whatever its state (open, sealed, or hidden while it lies in the barrel).</summary>
        public StageCapsule Container(MaterialId material)
        {
            int index = Freight.Program.IndexOf(material);
            return (uint)index < (uint)capsules.Length ? capsules[index] : null;
        }
        /// <summary>
        /// What the loader arm is doing: from the replicated loader state and the pedestal of the material on the arm, so
        /// every machine shows the same way round the barrel.
        /// </summary>
        public LoaderStep Loader => LoaderMotion.At(Freight.Flying != MaterialId.None, Freight.Returning, LoaderProgress, BayAzimuth(Freight.Flying));

        /// <summary>Progress of the loader's way as shown: the rules' own, on a guest run on between the host's updates.</summary>
        private float LoaderProgress => Replica && shownFlying == Freight.Flying && shownReturning == Freight.Returning ? shownLeg : Freight.LegProgress;

        public bool Replica { get; set; }
        public EarthFreight Freight { get; private set; }
        public SpaceElevatorRig Rig { get; private set; }
        /// <summary>
        /// Distance of the built tower crown's top edge from the planet centre (metres), with the platform's current
        /// drop: the build height limit (Buildings.HeightLimit). It rises with every tower segment and falls when the
        /// platform sinks. 0 while there is no planet or no elevator model (then nothing is limited).
        /// </summary>
        public float TopRadius => TopRadiusAfter(Vector3.zero);

        /// <summary>
        /// <see cref="TopRadius"/> after the platform moved by a world <paramref name="shift"/> (the sinking warning passes
        /// <see cref="PlannedShift"/>): how high may be built once it has landed. 0 when unknown.
        /// </summary>
        public float TopRadiusAfter(Vector3 shift) => planetRef && Rig != null && Rig.CrownTop > 0
            ? Vector3.Distance(Rig.Model.TransformPoint(new Vector3(0, Rig.CrownTop, 0)) + shift, planetRef.transform.position)
            : 0;

        /// <summary>Platform radius from the model (metres).</summary>
        public float PlatformRadius => Rig != null ? Rig.PlatformRadius : 7.7f;
        /// <summary>World point where beams and the dock take material in (resource hopper).</summary>
        public Vector3 IntakePoint => Rig != null ? transform.TransformPoint(Rig.Intake) : transform.position + transform.up * 1.6f;

        /// <summary>
        /// True if a world point lies under or on the platform or a ramp (kept free of props and buildings). Everything
        /// beyond the platform rim except the ramps is free: the containers stand on the deck, and the ground in front of
        /// every beam port stays a building plot for the last mast of a chain.
        /// </summary>
        public bool Occupies(Vector3 world, float margin = 1)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            if (local.y < -40 || local.y > 120) return false;
            float flat = new Vector2(local.x, local.z).magnitude;
            if (flat < PlatformRadius + margin) return true;
            if (Rig != null && Rig.JetpackDock is Vector3 dock &&
                Vector2.Distance(new Vector2(local.x, local.z), new Vector2(dock.x, dock.z)) < 2.6f + margin)
                return true;
            if (Rig == null) return false;
            if (Rig.OnBalcony(local, margin)) return true;
            foreach (var ramp in Rig.Ramps)
            {
                Vector3 start = transform.InverseTransformPoint(ramp.Straight.position);
                Vector3 end = transform.InverseTransformPoint(ramp.Foot);
                Vector2 a = new Vector2(start.x, start.z), b = new Vector2(end.x, end.z), p = new Vector2(local.x, local.z);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / Mathf.Max(.01f, (b - a).sqrMagnitude));
                if (Vector2.Distance(p, a + (b - a) * t) < 3.4f + margin) return true;
            }
            return false;
        }

        private void Awake()
        {
            if (contracts == null) throw new MissingReferenceException($"{name}: Elevator-Aufträge fehlen.");
            Freight = new EarthFreight(contracts.CreateProgram());
        }

        /// <summary>
        /// Puts the base beside the landing site: bridge towards the spawn, platform over the highest ground so no hill
        /// shows through the deck, struts and core anchor reaching below. Then lays the bridge and the containers.
        /// </summary>
        public void Place(VoxelPlanet planet, PlanetPlacement placement)
        {
            hardware = FieldProps.Finish();
            var model = models ? models.Spawn(GameModel.SpaceElevator, transform, hardware, true) : null;
            if (model) Rig = new SpaceElevatorRig(model);
            var field = planet.Earth;
            Vector3 spawn = field.SpawnDirection * field.Radius;
            // Far enough beside the landing site that the 35-m platform and its 22-m ramp leave the spawn free.
            Vector3 local = (spawn + BaseOffset).normalized;
            Vector3 toSpawn = planet.transform.TransformDirection(spawn.normalized - local);
            var site = placement.Site(PlaceableKind.ElevatorBase, local, toSpawn, 0, 6, null, transform, false);
            // The base stays meshed while players are elsewhere (legs and ramps check their ground continuously).
            VoxelPlanet.AddFocus(transform);
            transform.SetPositionAndRotation(site.Pose.position, site.Pose.rotation);
            // Build site 0 is anchored at the landing foot and stays there when the platform sinks (Plan 3.2).
            FootLocal = planet.transform.InverseTransformPoint(site.Pose.position);
            ForwardLocal = planet.transform.InverseTransformDirection(site.Pose.rotation * Vector3.forward);
            if (Rig != null)
            {
                // The model hangs its slab below the deck; lift it so the slab clears the highest contact.
                transform.position += transform.up * Mathf.Max(0, -Rig.SlabBottom + .02f);
                Physics.SyncTransforms();
                placementRef = placement;
                planetRef = planet;
                legProbe = LegDepth;
                heightProbe = HeightAboveGround;
                foreach (var ramp in Rig.Ramps)
                {
                    var set = ramp;
                    set.skyGround = (through, down) => SkyGround(set, through, down);
                    lifts.Add(new GravLift(set, transform, models, hardware));
                }
                LayBridge();
                Rig.StandLegs(legProbe);
                landingPose = new Pose(transform.position, transform.rotation);
                placed = true;
            }
            Physics.SyncTransforms();
            planetRef = planet;
            MarkInteraction();
            SolidAnchor();
            BuildContainers(planet, placement);
            UpdateTower();
            Physics.SyncTransforms();
        }

        /// <summary>Elevator centre relative to the spawn point on the surface (planet-local metres).</summary>
        public static readonly Vector3 BaseOffset = new Vector3(32, 0, 32);

        /// <summary>
        /// Planet-local ground point of the elevator site at landing (the foot; fixed, it does not follow the sinking
        /// platform). Origin of build site 0 (Plan 3.2).
        /// </summary>
        public Vector3 FootLocal { get; private set; }
        /// <summary>Planet-local forward of the elevator at landing: tangent of build site 0.</summary>
        public Vector3 ForwardLocal { get; private set; }

        /// <summary>
        /// Intake hopper and conveyor take backpacks (hold E); the breech with its status displays opens the loading
        /// screen; the console on the deck fires (hold E).
        /// </summary>
        private void MarkInteraction()
        {
            if (Rig == null) return;
            foreach (var collider in Rig.Model.GetComponentsInChildren<Collider>(true))
            {
                if (collider.name.StartsWith("COL_ResourceHopper") || collider.name.StartsWith("COL_Conveyor"))
                    collider.gameObject.AddComponent<ElevatorIntake>();
                else if (collider.name.StartsWith("COL_Tower_Base")) collider.gameObject.AddComponent<ShippingTerminal>();
                else if (collider.name.StartsWith("COL_FireConsole")) collider.gameObject.AddComponent<LaunchTrigger>();
            }
        }

        /// <summary>Name of the collider of the core anchor (<see cref="SolidAnchor"/>).</summary>
        public const string AnchorColliderName = "COL_CoreAnchor";

        /// <summary>
        /// #531: the ground round the core anchor may be mined, so the steel shaft of the cannon stands free under the
        /// tower. It gets a body of its own, measured from the model part: nobody walks or drives through it, and on the
        /// structure layer tools and E still aim through it at the ground behind.
        /// </summary>
        private void SolidAnchor()
        {
            if (Rig == null || Rig.AnchorRadius <= 0 || Rig.Model.Find(AnchorColliderName)) return;
            var body = new GameObject(AnchorColliderName) { layer = PhysicsLayers.Structure };
            body.transform.SetParent(Rig.Model, false);
            body.transform.localPosition = Rig.AnchorCentre;
            var shaft = body.AddComponent<CapsuleCollider>();
            shaft.direction = 1;
            shaft.radius = Rig.AnchorRadius;
            shaft.height = Mathf.Max(Rig.AnchorLength, 2 * Rig.AnchorRadius);
        }

        /// <summary>Distance from a leg top down to the ground along the platform axis (the legs stretch along it).</summary>
        private float? LegDepth(Vector3 world)
        {
            float? ground = GroundHeight(world);
            return ground == null ? (float?)null : Vector3.Dot(world - transform.position, transform.up) - ground.Value;
        }

        /// <summary>How far the probe climbs out of rock (m) and how far below a free point it looks for ground.</summary>
        public const float ProbeClimb = 40, ProbeReach = 60;
        private const float ProbeStep = .5f, ProbeLead = 1.5f;

        /// <summary>
        /// Radial height of a world point above the terrain below it (bridge, supports and grav lift): negative inside
        /// rock, null with no ground within <see cref="ProbeReach"/>. A point inside rock first climbs out through the
        /// voxel data (a collider ray that starts in rock finds no surface, the cause of B-01), then a collider ray from
        /// just above finds the rendered surface. The voxel data sees freshly mined cells before their collider rebuilds.
        /// </summary>
        public float? HeightAboveGround(Vector3 world)
        {
            if (planetRef == null || placementRef == null) return null;
            Vector3 centre = planetRef.transform.position;
            Vector3 up = (world - centre).normalized;
            float climbed = 0;
            while (climbed <= ProbeClimb && Solid(world + up * climbed)) climbed += ProbeStep;
            if (climbed > ProbeClimb) return -ProbeClimb;
            Vector3 origin = world + up * (climbed + ProbeLead);
            if (placementRef.Ground.Cast(origin, -up, climbed + ProbeLead + ProbeReach, out float distance, out _))
                return Vector3.Distance(world, centre) - Vector3.Distance(origin - up * distance, centre);
            if (climbed > 0) return -climbed;
            // No collider below (chunk not meshed yet): fall back to the voxel data.
            Vector3 local = planetRef.transform.InverseTransformPoint(world);
            Vector3 down = -planetRef.transform.InverseTransformDirection(up);
            return planetRef.TryVoxelRay(local, down, ProbeReach, out var hit, out _, out _) ? Vector3.Distance(local, hit) : (float?)null;
        }

        private bool Solid(Vector3 world) =>
            planetRef.Data.IsSolid(Vector3Int.FloorToInt(planetRef.transform.InverseTransformPoint(world) / planetRef.CellSize));

        private System.Func<Vector3, float?> legProbe;
        private System.Func<Vector3, float?> heightProbe;
        private readonly System.Collections.Generic.List<GravLift> lifts = new System.Collections.Generic.List<GravLift>();
        /// <summary>One grav lift per ramp; active while its ramp is retracted.</summary>
        public System.Collections.Generic.IReadOnlyList<GravLift> Lifts => lifts;
        /// <summary>The landing must be no lower than this under the deck: the pit rim, not its floor (m).</summary>
        public const float LiftRimBelowDeck = 1.5f;
        /// <summary>The lift's deck end lies this far inside the platform rim (m).</summary>
        public const float LiftDeckInset = 1.5f;
        /// <summary>Bridge and lifts are checked against the terrain this often while the platform stands (s).</summary>
        public const float BridgeCheckSeconds = 1.5f, LiftSinkingSeconds = .25f;
        private float nextBridgeCheck, nextLiftUpdate;
        private bool placed;

        /// <summary>
        /// Lays both ramps against the current terrain and updates the grav lifts. Same inputs (depth, terrain) give the
        /// same result on every client.
        /// </summary>
        private void LayBridge(bool withLifts = true)
        {
            if (Rig == null || planetRef == null) return;
            Rig.LayBridge(planetRef.transform.position, heightProbe);
            nextBridgeCheck = Time.time + BridgeCheckSeconds;
            if (withLifts) UpdateLifts();
        }

        /// <summary>
        /// First ground a line meets when it comes from the sky (ramp frame in and out): marches through the voxel data from
        /// outside the planet, so the rim is found from any depth, then takes the rendered surface there.
        /// </summary>
        private Vector3? SkyGround(RampSet ramp, Vector3 through, Vector3 down)
        {
            Vector3 world = ramp.ToWorld(through), direction = (ramp.ToWorld(through + down) - world).normalized;
            var frame = planetRef.transform;
            Vector3 o = frame.InverseTransformPoint(world), d = frame.InverseTransformDirection(direction);
            float top = (planetRef.Earth != null ? planetRef.Earth.Extent : planetRef.Data.Radius) * planetRef.CellSize;
            float b = Vector3.Dot(o, d), disc = b * b - o.sqrMagnitude + top * top;
            if (disc <= 0) return null;
            float half = Mathf.Sqrt(disc);
            for (float t = -b - half; t <= -b + half; t += 1)
            {
                if (!planetRef.Data.IsSolid(Vector3Int.FloorToInt((o + d * t) / planetRef.CellSize))) continue;
                Vector3 start = world + direction * (t - SkyLead);
                return ramp.ToFrame(placementRef.Ground.Cast(start, direction, 2 * SkyLead, out float distance, out _)
                    ? start + direction * distance : world + direction * (t - .5f));
            }
            return null;
        }

        private const float SkyLead = 2.5f;

        private void UpdateLifts()
        {
            nextLiftUpdate = Time.time + LiftSinkingSeconds;
            Vector3 centre = planetRef.transform.position, forward = planetRef.transform.forward;
            foreach (var lift in lifts)
            {
                var ramp = lift.Ramp;
                Vector3? landing = ramp.Laid ? null
                    : BridgePlanner.FindLanding(ramp.Geometry, ramp.Geometry.Hinge.y, LiftRimBelowDeck, ramp.skyGround);
                bool was = lift.Active;
                if (landing is Vector3 frame) lift.Show(frame, PlatformRadius - LiftDeckInset, centre, forward, ramp.frameProbe);
                else lift.Hide();
                if (lift.Active && !was && placed) PlatformNotice?.Invoke("platform.lift", null);
            }
        }

        /// <summary>The active lift whose end is within reach of a body centre; <paramref name="fromDeck"/> tells which end.</summary>
        public GravLift LiftAt(Vector3 body, out bool fromDeck)
        {
            fromDeck = false;
            foreach (var lift in lifts)
            {
                if (!lift.Active) continue;
                if (Vector3.Distance(body, lift.DeckEnd) < GravLift.UseRange) { fromDeck = true; return lift; }
                if (Vector3.Distance(body, lift.GroundEnd) < GravLift.UseRange) return lift;
            }
            return null;
        }

        private void BuildContainers(VoxelPlanet planet, PlanetPlacement placement)
        {
            var program = Freight.Program;
            int count = program.Materials.Count;
            anchors = new Transform[count];
            float deck = Rig != null ? Rig.DeckHeight : 1.65f;
            plots = Rig != null && Rig.Slots.Count >= count
                ? new System.Collections.Generic.List<DeckSlot>(Rig.Slots)
                : FallbackPlots(count, RingRadius, deck);
            for (int i = 0; i < count; i++)
            {
                anchors[i] = new GameObject($"Portplatz {plots[i].Index} · {program.Materials[i].Id}").transform;
                anchors[i].SetParent(transform, false);
                anchors[i].localPosition = plots[i].Local;
                anchors[i].localRotation = plots[i].Rotation;
            }
            // The water connection of the model serves the water material's port (#239).
            if (Rig != null && program.Contains(MaterialId.Water)) Rig.UseWaterPort(program.IndexOf(MaterialId.Water) + 1);
            // The ring: the model's pedestals, or the plots themselves on models without one per material.
            bays = new Transform[count];
            bayAzimuths = new float[count];
            capsules = new StageCapsule[count];
            seenLoad = new long[count];
            for (int i = 0; i < count; i++)
            {
                bays[i] = Rig != null && Rig.Bays.Count >= count ? Rig.Bays[i] : anchors[i];
                Vector3 foot = transform.InverseTransformPoint(bays[i].position);
                bayAzimuths[i] = Mathf.Repeat(Mathf.Atan2(foot.x, foot.z) * Mathf.Rad2Deg, 360);
                var spec = program.Materials[i];
                capsules[i] = StageCapsule.Create(transform, Rig?.CapsuleFor(spec.Container), hardware, spec);
            }
            buyer = new GameObject("Ankaufluke").transform;
            buyer.SetParent(transform, false);
            buyer.localPosition = Rig != null && Rig.Buyer is Vector3 hatch ? hatch : Vector3.up * (deck + 2.5f);
            stream = new GameObject("Materialstrom").AddComponent<CargoStream>();
            stream.transform.SetParent(transform, false);
            stream.Initialize(models, hardware);
            blast = new GameObject("Schuss").AddComponent<CannonBlast>();
            blast.transform.SetParent(transform, false);
            blast.Prepare();
            built = true;
            SnapContainers();
        }

        /// <summary>
        /// Plots without the v4 model (tests, missing model): an even ring on the deck that leaves 25 degrees free on both
        /// sides of the two ramp directions, in reservation order (nearest the main ramp first, alternating sides).
        /// </summary>
        public static System.Collections.Generic.List<DeckSlot> FallbackPlots(int count, float radius, float deck)
        {
            var angles = new System.Collections.Generic.List<float>();
            int perSide = (count + 1) / 2;
            for (int k = 0; k < perSide; k++)
            {
                float a = Mathf.Lerp(25, 155, perSide == 1 ? .5f : k / (float)(perSide - 1));
                angles.Add(a);
                angles.Add(-a);
            }
            angles.Sort((a, b) => Mathf.Abs(a) != Mathf.Abs(b) ? Mathf.Abs(a).CompareTo(Mathf.Abs(b)) : a.CompareTo(b));
            var result = new System.Collections.Generic.List<DeckSlot>(count);
            for (int i = 0; i < count; i++)
                result.Add(new DeckSlot(i + 1, angles[i], Quaternion.Euler(0, angles[i], 0) * Vector3.forward * radius + Vector3.up * deck));
            return result;
        }

        /// <summary>
        /// Shows the running stage as it is, without streams (start, loading a save, joining). A shot under way goes on in
        /// its phase; what is over is not shown again.
        /// </summary>
        public void SnapContainers()
        {
            if (!built) return;
            shownStage = -1;
            ShowStage();
            seenSold = Freight.SoldVolume;
            firing.Snap(Freight.ShotFlying, Freight.ShotProgress);
            if (Freight.ShotFlying) Shot = ShotProfile.Of(Freight);
        }

        /// <summary>Barrel segments follow the fulfilled contracts (also on replicas and after loading).</summary>
        private void UpdateTower()
        {
            if (Rig == null) return;
            Rig.SetBuilt(InitialSegments + Freight.CompletedContracts);
        }

        private void OnDestroy() => Destroy(hardware);

        // ------------------------------------------------------------------ sinking platform (Paket 4)
        /// <summary>
        /// Ground below a world point along the platform axis, as height relative to the platform origin. The platform
        /// moves along this axis, not towards the planet centre: near the core the two differ by up to 45° at the rim, and
        /// a radial ray would miss the rock the slab runs into.
        /// </summary>
        private float? GroundHeight(Vector3 world)
        {
            if (placementRef == null || planetRef == null) return null;
            Vector3 up = transform.up;
            // Start above the leg top: on flat ground the top sits inside the rock, where a ray finds no surface.
            Vector3 origin = world + up * 6;
            // Rock up to the start: a ray from inside would report a hole and let the platform sink into it.
            if (Solid(origin)) return Vector3.Dot(origin - transform.position, up);
            if (!placementRef.Ground.Cast(origin, -up, 406, out float distance, out _)) return null;
            Vector3 ground = origin - up * distance;
            return Vector3.Dot(ground - transform.position, transform.up);
        }

        /// <summary>
        /// Ground heights on a grid under the deck, leaving out the ground round the core anchor (the slab takes what is
        /// left of it along, <see cref="ReleaseAnchor"/>; since #531 it may also be mined like any other), under the
        /// balcony and under both ramps (#255: the stairs have to be mined as well, kept apart in <see cref="stairsGround"/>).
        /// </summary>
        private void SampleFootprint()
        {
            footprintGround.Clear();
            stairsGround.Clear();
            highestRock = null;
            float highest = float.NegativeInfinity;
            float spacing = PlatformSettings.SampleSpacing, radius = PlatformRadius - .3f;
            float pillar = (Rig != null ? Rig.KeepoutRadius : 3) + .6f;
            float slab = Rig != null ? Rig.SlabBottom : .2f;
            for (float x = -radius; x <= radius; x += spacing)
            for (float z = -radius; z <= radius; z += spacing)
            {
                float r = Mathf.Sqrt(x * x + z * z);
                if (r > radius || r < pillar) continue;
                float? ground = GroundHeight(transform.TransformPoint(new Vector3(x, slab, z)));
                footprintGround.Add(ground);
                Note(x, ground, 0, z);
            }
            if (Rig == null) return;
            // The ramps sink with the deck: the ground under their whole corridor must lie below the slab as well.
            foreach (var ramp in Rig.Ramps)
            {
                float end = StairsEnd(ramp);
                for (float z = radius; z <= end; z += spacing)
                for (float x = -PlatformLowering.StairsHalfWidth; x <= PlatformLowering.StairsHalfWidth + .01f; x += spacing)
                {
                    Vector3 local = transform.InverseTransformPoint(ramp.ToWorld(new Vector3(x, 0, z)));
                    float? ground = GroundHeight(transform.TransformPoint(new Vector3(local.x, slab, local.z)));
                    stairsGround.Add(ground);
                    Note(local.x, ground, 0, local.z);
                }
            }
            if (Rig.BalconyRadius <= 0) return;
            // v5 teleporter balcony: it sinks with the platform, so its underside must stay above the ground as well.
            // Its samples are shifted by the height difference and then compare against the same slab bottom.
            float lift = Rig.BalconyBottom - slab, reach = Rig.BalconyRadius - .3f;
            Vector3 c = Rig.BalconyCentre;
            for (float x = -reach; x <= reach; x += spacing)
            for (float z = -reach; z <= reach; z += spacing)
            {
                if (x * x + z * z > reach * reach) continue;
                float? ground = GroundHeight(transform.TransformPoint(new Vector3(c.x + x, Rig.BalconyBottom, c.z + z)));
                footprintGround.Add(ground - lift);
                Note(c.x + x, ground - lift, lift, c.z + z);
            }

            void Note(float x, float? height, float offset, float z)
            {
                if (height == null || height.Value <= highest) return;
                highest = height.Value;
                highestRock = new Vector3(x, height.Value + offset, z);
            }
        }

        /// <summary>Highest ground of the last <see cref="SampleFootprint"/> (platform space): the rock that stops the slab.</summary>
        private Vector3? highestRock;

        /// <summary>Deepest the origin may go: the slab rests on the indestructible planet heart (ENTSCHEIDUNGEN.md #200).</summary>
        private float MaximumDrop
        {
            get
            {
                if (planetRef == null || planetRef.Earth == null || Rig == null) return 0;
                float radius = Vector3.Distance(landingPose.position, planetRef.transform.position);
                return PlatformLowering.DropToHeart(radius, planetRef.Earth.PlanetHeartRadius, Rig.SlabBottom);
            }
        }

        /// <summary>Metres the platform still has to sink until it rests on the planet heart.</summary>
        public float DropToHeart => Mathf.Max(0, MaximumDrop - PlatformDrop);
        /// <summary>The platform stands on the planet heart (condition of the finale). Without a model there is nothing to sink.</summary>
        public bool OnHeart => Rig == null || planetRef == null || planetRef.Earth == null ||
            Platform == PlatformState.Standing && DropToHeart <= PlatformLowering.HeartTolerance;

        /// <summary>
        /// World point of the highest rock under the platform and its balcony, which keeps it from sinking further; null
        /// when nothing is there or the platform already rests on the heart (residue scanner, late game).
        /// </summary>
        public Vector3? RockUnderPlatform()
        {
            if (Rig == null || planetRef == null || OnHeart) return null;
            SampleFootprint();
            return highestRock is Vector3 rock ? transform.TransformPoint(rock) : (Vector3?)null;
        }

        /// <summary>Host: checks the ground every few seconds; warns, then sinks smoothly to the new level.</summary>
        private void UpdatePlatform()
        {
            if (Rig == null || !placed || planetRef == null) return;
            var settings = PlatformSettings;
            if (Replica)
            {
                // Replicas glide to the host's depth and lay the bridge themselves (same depth, same terrain).
                float target = PlatformTarget;
                if (!Mathf.Approximately(PlatformDrop, target))
                {
                    MoveTo(Mathf.MoveTowards(PlatformDrop, target, settings.Speed * Time.deltaTime));
                    if (Mathf.Approximately(PlatformDrop, target)) Settle();
                }
                else if (Time.time >= nextBridgeCheck) LayBridge();
                return;
            }
            switch (Platform)
            {
                case PlatformState.Standing:
                    // Mining along the ramps changes their ground: lay them again now and then.
                    if (Time.time >= nextBridgeCheck) LayBridge();
                    // #255: the platform never sinks by itself, only after the button (RequestLower).
                    if (!lowerRequested) return;
                    // B-08: the loader finishes its trip and a shot under way arrives, but no further container is fetched
                    // and the cannon does not fire until the platform has settled.
                    Freight.Hold = true;
                    heldForSink = true;
                    if (Freight.Flying != MaterialId.None || Freight.ShotFlying) return;
                    heldForSink = false;
                    lowerRequested = false;
                    // Measured again now: more may have been mined while the loader finished its trip.
                    var check = EvaluateLowering(out float drop);
                    if (check != LowerCheck.Ready)
                    {
                        Freight.Hold = false;
                        PlatformNotice?.Invoke(LowerKey(check), null);
                        return;
                    }
                    PlatformTarget = PlatformDrop + drop;
                    Platform = PlatformState.Warning;
                    warningUntil = Time.time + settings.WarningSeconds;
                    PlatformNotice?.Invoke("platform.warning", drop);
                    // Plan 8, E1: listeners predict which beam chains the sink takes out of port range (the ports move by
                    // PlannedShift; EarthMining asks BeamNetwork.LinesOutOfRangeAfter and warns the crew).
                    PlatformWarned?.Invoke(PlannedShift);
                    return;
                case PlatformState.Warning:
                    if (Time.time < warningUntil) return;
                    ReleaseAnchor(PlatformTarget - PlatformDrop);
                    Platform = PlatformState.Sinking;
                    PlatformNotice?.Invoke("platform.sinking", PlatformTarget - PlatformDrop);
                    return;
                case PlatformState.Sinking:
                    MoveTo(Mathf.MoveTowards(PlatformDrop, PlatformTarget, settings.Speed * Time.deltaTime));
                    if (PlatformDrop < PlatformTarget - 1e-4f) return;
                    Settle();
                    Platform = PlatformState.Standing;
                    Freight.Hold = false;
                    checkedAt = float.NegativeInfinity;
                    PlatformNotice?.Invoke("platform.landed", PlatformDrop);
                    return;
            }
        }

        /// <summary>The queue is held because a sink waits for the loader or a shot (B-08).</summary>
        private bool heldForSink;
        /// <summary>The button was pressed; the platform lowers once the loader is back and no shot is under way (#255).</summary>
        private bool lowerRequested;
        private float checkedAt = float.NegativeInfinity, checkedDrop;
        private LowerCheck checkedResult;

        /// <summary>The lowering waits for the loader to come back or the shot to arrive (host).</summary>
        public bool LowerRequested => lowerRequested;

        /// <summary>Outer end of a ramp corridor from the tower axis (m): straight plus ramp, short of the foot lip.</summary>
        private float StairsEnd(RampSet ramp) => ramp.Geometry.StraightLength > 0
            ? ramp.Geometry.Hinge.z + ramp.Geometry.StraightLength + ramp.Geometry.RampVector.z - 1
            : PlatformRadius + 20;

        /// <summary>
        /// True for a platform-local point whose ground has to be mined before the platform can sink below it: under
        /// the slab, under the balcony or under a ramp, up to <paramref name="above"/> m over the slab (tests, dev mode).
        /// </summary>
        public bool MustBeClear(Vector3 local, float margin = 0, float above = 0)
        {
            if (Rig == null) return false;
            if (local.y <= Rig.SlabBottom + above && new Vector2(local.x, local.z).magnitude <= PlatformRadius + margin) return true;
            if (local.y <= Rig.BalconyBottom + above && Rig.BalconyRadius > 0 && Rig.OnBalcony(local, margin)) return true;
            if (local.y > Rig.SlabBottom + above) return false;
            foreach (var ramp in Rig.Ramps)
                if (PlatformLowering.InStairs(local, ramp.Yaw, PlatformRadius - .3f, StairsEnd(ramp), margin)) return true;
            return false;
        }

        /// <summary>Measures the ground under deck, balcony and ramps: may the platform sink, and how far.</summary>
        private LowerCheck EvaluateLowering(out float drop)
        {
            drop = 0;
            if (Rig == null || planetRef == null || !placed) return LowerCheck.OnHeart;
            if (Platform != PlatformState.Standing || Replica && !Mathf.Approximately(PlatformDrop, PlatformTarget)) return LowerCheck.Busy;
            float remaining = DropToHeart;
            SampleFootprint();
            float deck = PlatformLowering.TargetDrop(footprintGround, Rig.SlabBottom, remaining);
            float stairs = PlatformLowering.TargetDrop(stairsGround, Rig.SlabBottom, remaining);
            var check = PlatformLowering.Check(deck, stairs, remaining, PlatformSettings.MinimumDrop);
            if (check == LowerCheck.Ready) drop = Mathf.Min(deck, stairs);
            checkedAt = Time.unscaledTime;
            checkedDrop = drop;
            checkedResult = check;
            return check;
        }

        /// <summary>
        /// State of the lowering button for the terminal and the HUD, measured at most once a second (a full ground
        /// sample costs a few hundred rays). <paramref name="drop"/> is how far it would sink.
        /// </summary>
        public LowerCheck LowerStatus(out float drop)
        {
            if (Platform != PlatformState.Standing || lowerRequested || Replica && !Mathf.Approximately(PlatformDrop, PlatformTarget))
            {
                drop = Mathf.Max(0, PlatformTarget - PlatformDrop);
                return LowerCheck.Busy;
            }
            if (Time.unscaledTime - checkedAt < 1) { drop = checkedDrop; return checkedResult; }
            return EvaluateLowering(out drop);
        }

        /// <summary>Localization key of a lowering answer.</summary>
        public static string LowerKey(LowerCheck check) => check switch
        {
            LowerCheck.Ready => "platform.status.ready",
            LowerCheck.Rock => "platform.status.rock",
            LowerCheck.StairsRock => "platform.status.stairsRock",
            LowerCheck.OnHeart => "platform.status.onHeart",
            _ => "platform.status.busy",
        };

        /// <summary>
        /// Host: the lowering button (terminal, also for guests). Lowers only when everything under the platform and its
        /// stairs is mined (#255); otherwise answers why not. Returns the localization key of the answer.
        /// </summary>
        public string RequestLower()
        {
            if (Replica) return "platform.status.busy";
            if (lowerRequested) return "platform.requested";
            var check = EvaluateLowering(out _);
            if (check != LowerCheck.Ready) return LowerKey(check);
            lowerRequested = true;
            // Held right away so no new trip starts in between (B-08).
            Freight.Hold = true;
            heldForSink = true;
            return Freight.Flying != MaterialId.None || Freight.ShotFlying ? "platform.requested" : "platform.lowering";
        }

        /// <summary>
        /// Depth written to saves and join snapshots: the target while sinking (loading lands there directly, the anchor
        /// was already released), but the current depth during the warning (B-10: the anchor is not released yet; the
        /// loaded game detects the lost ground again and warns anew).
        /// </summary>
        public float PlatformSavedDrop => Platform == PlatformState.Warning ? PlatformDrop : PlatformTarget;

        /// <summary>
        /// World displacement the base (deck, ports, containers) will make from its current depth to the target depth
        /// (zero while standing at the target). Used by the warning to predict beam chains out of reach.
        /// </summary>
        public Vector3 PlannedShift => -(landingPose.rotation * Vector3.up) * (PlatformTarget - PlatformDrop);

        /// <summary>Raised when the sinking warning starts, with <see cref="PlannedShift"/> (Plan 8, E1).</summary>
        public event System.Action<Vector3> PlatformWarned;

        /// <summary>
        /// Raised after the platform settled at a new depth (after sinking, on load, on replicas): beam chains judge their
        /// port links again (<see cref="BeamNetwork.Reevaluate"/>).
        /// </summary>
        public event System.Action PlatformSettled;

        /// <summary>Moves of the platform (world delta): parked vehicles on the deck follow (B-09).</summary>
        public event System.Action<Vector3> PlatformMoved;

        /// <summary>True for a world point standing on the deck (within the rim, up to 4 m above the walking surface).</summary>
        public bool OnDeck(Vector3 world)
        {
            if (Rig == null) return false;
            Vector3 local = transform.InverseTransformPoint(world);
            return (new Vector2(local.x, local.z).magnitude < PlatformRadius || Rig.OnBalcony(local)) &&
                local.y > Rig.DeckHeight - .5f && local.y < Rig.DeckHeight + 4;
        }

        /// <summary>
        /// The slab sweeps through what still stands round the core anchor: those cells are removed and delivered straight
        /// up the tower (contracts, credits, quota) – the global balance stays exact and 100 % stays reachable. The
        /// ground there is not protected (#531): whoever mined it before leaves nothing for the sweep.
        /// </summary>
        private void ReleaseAnchor(float drop)
        {
            if (Rig == null || drop <= 0) return;
            var platformToPlanet = planetRef.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            PlatformLowering.SweptAnchorCells(platformToPlanet, Rig.KeepoutRadius, Rig.SlabBottom + .5f, Rig.SlabBottom - drop,
                cell => planetRef.Data.IsSolid(cell), swept);
            if (swept.Count == 0) return;
            var pack = new HarvestInventory(swept.Count * HarvestInventory.CubicMetre);
            using (planetRef.Batch())
                foreach (var cell in swept) planetRef.TryMine(pack, cell, out _);
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long amount = pack.AmountOf(material);
                if (amount <= 0) continue;
                Freight.DeliverDirect(material, amount);
                AnchorDelivered += amount;
            }
            PlatformNotice?.Invoke("platform.anchor", pack.Amount / HarvestInventory.CubicMetre);
        }

        /// <summary>Moves the whole base (deck, containers, ports, cabin, legs) along its landing up axis.</summary>
        private void MoveTo(float drop)
        {
            Vector3 before = transform.position;
            PlatformDrop = drop;
            transform.position = landingPose.position - landingPose.rotation * Vector3.up * drop;
            Physics.SyncTransforms();
            if (Rig == null || planetRef == null) return;
            Rig.StandLegs(legProbe);
            // The bridge follows the terrain at every step (B-01); the lift landing search is heavier and runs less often.
            LayBridge(Time.time >= nextLiftUpdate);
            Vector3 delta = transform.position - before;
            if (delta.sqrMagnitude > 1e-8f)
            {
                LiftPlayersOutFromUnder(delta);
                PlatformMoved?.Invoke(delta);
            }
        }

        /// <summary>
        /// B-09: a player under the slab would be crushed by the sinking deck. Local players inside the footprint whose
        /// head the slab underside reaches are set onto the deck instead (each client moves its own player).
        /// </summary>
        private void LiftPlayersOutFromUnder(Vector3 delta)
        {
            if (Vector3.Dot(delta, -transform.up) <= 0) return;
            foreach (var player in Player.RadialPlayer.Active)
            {
                // Seated players count when their seat moves with them (a light vehicle under the rider, B-09); heavy
                // vehicles are moved by the bay with their driver on the roof.
                if (!player || player.Flying || (player.Seated && !(RescueSeated?.Invoke(player) ?? false))) continue;
                // Body centre 1.1 m above the feet; the head reaches 2.2 m.
                Vector3 feet = player.transform.position - player.transform.up * 1.1f;
                if (!DeckRescue(feet, 2.2f, 0, GravLift.BodyHeight, out var world, out var up)) continue;
                Vector3 forward = Logistics.PlatformLowering.SafeHeading(up, player.transform.forward, transform.forward);
                player.Teleport(world, Quaternion.LookRotation(forward, up), player.Gravity);
                PlatformNotice?.Invoke("platform.rescued", null);
            }
        }

        /// <summary>B-09: true for a seated local player whose seat follows them (light vehicle); set by the field.</summary>
        public System.Func<Player.RadialPlayer, bool> RescueSeated;

        /// <summary>
        /// B-09: if the slab reaches a body (base point <paramref name="world"/>, <paramref name="height"/>, half footprint),
        /// the deck point above it (outside the tower foot, inside the rim) <paramref name="lift"/> above the deck and the
        /// planet's up there. Pure rules in <see cref="PlatformLowering.UnderSlab"/> and <see cref="PlatformLowering.DeckSpot"/>.
        /// </summary>
        public bool DeckRescue(Vector3 world, float height, float halfWidth, float lift, out Vector3 target, out Vector3 up)
        {
            target = world;
            up = transform.up;
            if (Rig == null || planetRef == null) return false;
            Vector3 local = transform.InverseTransformPoint(world);
            if (!PlatformLowering.UnderSlab(local, height, halfWidth, Rig.SlabBottom, PlatformRadius)) return false;
            target = transform.TransformPoint(PlatformLowering.DeckSpot(local, halfWidth, Rig.DeckHeight, Rig.TowerFoot,
                PlatformRadius, lift));
            up = (target - planetRef.transform.position).normalized;
            return true;
        }

        /// <summary>After sinking (or loading a sunk platform): ramps to the new ground, legs reset their reference.</summary>
        private void Settle()
        {
            if (Rig == null || planetRef == null) return;
            Physics.SyncTransforms();
            LayBridge();
            Rig.StandLegs(legProbe);
            checkedAt = float.NegativeInfinity;
            Physics.SyncTransforms();
            // The ports moved with the deck: every chain's hand-over is judged again (Plan 8, E1).
            PlatformSettled?.Invoke();
        }

        /// <summary>Saved or replicated depth: a load mid-sink lands on the target depth (host), replicas glide there.</summary>
        public void RestorePlatform(float drop, bool snap)
        {
            drop = Mathf.Max(0, drop);
            PlatformTarget = drop;
            if (!snap && Replica) return;
            Platform = PlatformState.Standing;
            heldForSink = false;
            lowerRequested = false;
            Freight.Hold = false;
            MoveTo(drop);
            Settle();
        }

        private void Update()
        {
            UpdatePlatform();
            if (!Replica) Freight.Advance(Time.deltaTime);
            if (!built) return;
            UpdateTower();
            UpdateYard();
            bool shot = Freight.ShotFlying;
            firing.Step(Time.deltaTime, shot, Freight.ShotProgress, !Replica);
            StepStaged(Time.deltaTime);
            // The barrel holds what the stage loaded; after the arrival the shot keeps the size it had.
            if (shot) Shot = ShotProfile.Of(Freight);
            Firing = FiringSequence.At(Staged ? stagedAge : firing.Age, Rig != null ? Rig.BuiltSegments : InitialSegments);
            ShowShot(Staged ? stagedFired : firing.Fired);
            if (Staged ? stagedArrived : firing.Arrived) ShotArrived?.Invoke();
            RunOnLoader(Time.deltaTime);
            var step = Loader;
            UpdateLoader(step);
            if (Rig == null) return;
            var contract = Freight.Contracts.Current;
            int stage = contract?.Requirements.Count ?? 0, chambered = 0;
            for (int i = 0; i < stage; i++)
                if (Freight.State(contract.Requirements[i].Material) == CapsuleState.Chambered) chambered++;
            bool armed = Freight.CheckFire() == FireCheck.Ready;
            bool loading = Time.time < loadingUntil || step.Stage != LoaderStage.Rest;
            Rig.Alarm = PlatformAlarm;
            bool igniting = shot && !Firing.Fired;
            Rig.Animate(PlatformAlarm || igniting ? Loading : armed || shot ? Launch : loading ? Loading : Idle, shot ? stage : chambered, stage,
                armed, Firing);
        }

        /// <summary>World centre of the muzzle's mouth of the barrel as built.</summary>
        public Vector3 MuzzlePoint => Rig != null ? Rig.Model.TransformPoint(Rig.Muzzle) : transform.position + transform.up * 40;

        /// <summary>A shot is shown that is not one of the freight (developer mode, finale).</summary>
        public bool Staged => stagedAge >= 0;

        /// <summary>
        /// Shows a whole shot of any size without touching the freight: picture, sound and shake only, on this machine
        /// (developer mode). Refused while a real shot is under way.
        /// </summary>
        public bool StageShot(in ShotProfile profile)
        {
            if (!built || Freight.ShotFlying || stagedDriven) return false;
            Shot = profile;
            stagedAge = 0;
            stagedBefore = -1;
            blast.Begin();
            return true;
        }

        /// <summary>
        /// The finale fires the cannon by its own clock: <paramref name="age"/> in seconds since the button
        /// (<see cref="FiringSequence"/>); a negative age ends it. Called every frame.
        /// </summary>
        public void DriveShot(in ShotProfile profile, float age)
        {
            if (age < 0)
            {
                if (stagedDriven) stagedAge = stagedBefore = -1;
                stagedDriven = false;
                return;
            }
            if (!built) return;
            if (!stagedDriven) stagedBefore = age - .001f;
            stagedDriven = true;
            Shot = profile;
            stagedAge = age;
        }

        private void StepStaged(float seconds)
        {
            stagedFired = stagedArrived = false;
            if (!Staged) return;
            // A real shot comes first.
            if (Freight.ShotFlying && !stagedDriven) { stagedAge = stagedBefore = -1; return; }
            if (!stagedDriven) stagedAge += seconds;
            stagedFired = stagedBefore < FiringSequence.BlastAt && stagedAge >= FiringSequence.BlastAt &&
                          stagedAge < FiringSequence.BlastAt + FiringClock.LateBlast;
            stagedArrived = !stagedDriven && stagedBefore < FiringSequence.ArriveAt && stagedAge >= FiringSequence.ArriveAt;
            stagedBefore = stagedAge;
            if (!stagedDriven && stagedAge >= FiringSequence.EndAt) stagedAge = stagedBefore = -1;
        }

        /// <summary>Effects of the firing sequence at this moment, and the events for camera and sound.</summary>
        private void ShowShot(bool fired)
        {
            if (firing.Began) blast.Begin();
            if (!Firing.Active)
            {
                blast.Rest();
                return;
            }
            Vector3 up = transform.up;
            float deck = Rig != null ? Rig.DeckHeight : 1.65f, foot = Rig != null ? Rig.BarrelFoot : deck + 7;
            blast.Show(Firing, new CannonPlace(MuzzlePoint, up, transform.position + up * deck, transform.position + up * foot,
                Rig != null ? Rig.MuzzleRadius : 3, PlatformRadius, Rig != null ? Rig.SegmentHeight : 8,
                Firing.Recoil * SpaceElevatorRig.RecoilTravel, planetRef, WaterLines), Shot, Time.deltaTime, fired);
            if (fired) ShotFired?.Invoke();
            else if (!Firing.Fired && Time.time >= nextRumble)
            {
                nextRumble = Time.time + RumbleInterval;
                Rumbled?.Invoke(Firing.Rumble);
            }
        }

        /// <summary>A shot left the barrel in this frame (camera shake and sound, on every machine).</summary>
        public event System.Action ShotFired;
        /// <summary>The shot of <see cref="Shot"/> has arrived in orbit in this frame (celebration, on every machine).</summary>
        public event System.Action ShotArrived;
        /// <summary>While the charge builds up, every <see cref="RumbleInterval"/>: how much the deck trembles (0 … 1).</summary>
        public event System.Action<float> Rumbled;
        public const float RumbleInterval = .15f;

        /// <summary>
        /// Sets up the ring for the running stage: open containers, sized by their volume, for what it asks, sealed ones for
        /// every other material.
        /// </summary>
        private void ShowStage()
        {
            shownStage = Freight.CompletedContracts;
            ringTop = 0;
            for (int i = 0; i < capsules.Length; i++)
            {
                var capsule = capsules[i];
                var material = capsule.Material;
                long capacity = Freight.StageCapacity(material);
                if (Freight.StageRequired(material) <= 0) capsule.Seal();
                else if (capacity <= 0) capsule.Hide();
                else capsule.Open(capacity);
                seenLoad[i] = Freight.StageLoad(material);
                Dock(capsule, i);
                // The one on the arm counts as well: so the height stays the same for the whole stage.
                ringTop = Mathf.Max(ringTop, transform.InverseTransformPoint(bays[i].position).y + capsule.NeckHeight + StageCapsule.SignRoom);
            }
        }

        /// <summary>Puts a container on its pedestal, its front towards the rim.</summary>
        private void Dock(StageCapsule capsule, int bay)
        {
            var t = capsule.transform;
            if (t.parent != transform) t.SetParent(transform, true);
            t.SetPositionAndRotation(bays[bay].position, transform.rotation * Quaternion.Euler(0, bayAzimuths[bay] - capsule.Front, 0));
        }

        /// <summary>
        /// The ring: fill levels and signs follow the freight; what arrives streams in from the hopper, to its container
        /// or, when it is sold on the spot, to the buyer hatch.
        /// </summary>
        private void UpdateYard()
        {
            if (Freight.CompletedContracts != shownStage) ShowStage();
            float now = Time.time;
            for (int i = 0; i < capsules.Length; i++)
            {
                var capsule = capsules[i];
                var material = capsule.Material;
                var state = Freight.State(material);
                if (!capsule.InStage)
                {
                    if (state == CapsuleState.None) capsule.ShowSealed(Freight.Program.Material(material).Name, Freight.Unlocks.IsUnlocked(material));
                    continue;
                }
                // In the barrel (or flying): nothing left to show; the arm brings the capsule there itself.
                bool shown = state != CapsuleState.Chambered || (Freight.Flying == material && Freight.Returning && Loader.Falling >= 0);
                if (capsule.gameObject.activeSelf != shown) capsule.gameObject.SetActive(shown);
                if (!shown) continue;
                long load = Freight.StageLoad(material), capacity = Freight.StageCapacity(material);
                if (load > seenLoad[i] && (state == CapsuleState.Filling || state == CapsuleState.Ready))
                {
                    int lumps = Mathf.Clamp((int)((load - seenLoad[i]) / HarvestInventory.CubicMetre), 1, 6);
                    stream.Send(material, IntakePoint, capsule.transform, Vector3.up * capsule.NeckHeight / capsule.transform.localScale.y, transform.up, lumps);
                    loadingUntil = now + 1.2f;
                }
                seenLoad[i] = load;
                capsule.Show(load, capacity, state, Freight.Program.Material(material).Name);
                if (state == CapsuleState.Filling || state == CapsuleState.Ready) Dock(capsule, i);
            }
            long sold = Freight.SoldVolume;
            if (sold > seenSold && now >= nextSaleLump && Freight.LastSale != MaterialId.None)
            {
                // Sales come in a steady trickle from the beam ports: a few samples now and then are enough.
                int lumps = Mathf.Clamp((int)((sold - seenSold) / HarvestInventory.CubicMetre), 1, 4);
                stream.Send(Freight.LastSale, IntakePoint, buyer, Vector3.zero, transform.up, lumps);
                nextSaleLump = now + .35f;
                loadingUntil = now + 1.2f;
                // What is sold while the next samples wait is shown with them; this sale is done.
                seenSold = sold;
            }
            else if (sold < seenSold) seenSold = sold;
        }

        /// <summary>
        /// Guests get the loader's progress ten times a second: between two updates it runs on with the clock and is drawn
        /// back to the host's, so the carriage glides round the barrel instead of jumping. Shown only, no rule reads it.
        /// </summary>
        private void RunOnLoader(float deltaTime)
        {
            if (!Replica) return;
            float progress = Freight.LegProgress;
            if (Freight.Flying == MaterialId.None || shownFlying != Freight.Flying || shownReturning != Freight.Returning)
            {
                shownFlying = Freight.Flying;
                shownReturning = Freight.Returning;
                shownLeg = progress;
                return;
            }
            shownLeg += deltaTime / (Freight.Returning ? EarthFreight.ReturnSeconds : EarthFreight.LiftSeconds);
            float gap = progress - shownLeg;
            shownLeg = Mathf.Abs(gap) > LegJump ? progress : Mathf.Clamp01(shownLeg + gap * Mathf.Min(1, deltaTime * 4));
        }

        /// <summary>A shown progress further off than this share of the way is set right at once (joining, loading, a long stall).</summary>
        private const float LegJump = .06f;
        /// <summary>Way round the barrel (degrees) in which the arm lifts from its folded pose over the ring, before it meets the next container.</summary>
        private const float LiftAngle = 10;
        /// <summary>Height the open claw keeps above <see cref="ringTop"/> on its way to a container (m).</summary>
        private const float ClawRoom = .45f;

        /// <summary>
        /// Carriage, arm and the container it handles. The timetable comes from <see cref="LoaderMotion"/>, the poses are
        /// solved for the real places (pedestal, muzzle of the barrel as built) in the frame of the carriage as modelled: it
        /// turns round the barrel with its azimuth and takes arm and container along.
        /// </summary>
        private void UpdateLoader(in LoaderStep step)
        {
            float travel = Rig != null ? Rig.Travel : 0, ride = step.Ride * travel;
            if (Rig != null)
            {
                Rig.SetCarriage(ride, step.Azimuth);
                Rig.CarriageSolid = step.Stage != LoaderStage.Circle && step.Stage != LoaderStage.CircleBack;
            }
            var material = Freight.Flying;
            int bay = Freight.Program.IndexOf(material);
            var capsule = bay >= 0 ? capsules[bay] : null;
            var arm = Rig?.Arm;
            float turn = step.Azimuth - LoaderMotion.HomeAzimuth, bayTurn = bay >= 0 ? LoaderMotion.Way(bayAzimuths[bay]) : 0;
            Vector3 muzzle = Rig != null ? Rig.Muzzle : Vector3.up * 40;
            Vector3 foot = bay >= 0 ? transform.InverseTransformPoint(bays[bay].position) : Vector3.zero;
            float neck = capsule ? capsule.NeckHeight : StageCapsule.TemplateHeight;
            // Way of the container about its own axis since it was taken: it turns with the carriage and the arm.
            float swung = turn - bayTurn;
            if (arm != null)
            {
                var pose = arm.Rest;
                // The closed claw stays as wide as the neck of this container; folded away it closes completely.
                float grip = 1, held = capsule ? LoaderArm.HoldAngle(capsule.NeckRadius) : 0;
                if (bay >= 0)
                {
                    // Height of the claw tip: at the neck, over the ring empty and with the container, over the muzzle.
                    arm.Aim(LoaderArm.Unturn(foot, bayTurn), out float slew, out float away);
                    arm.Aim(Vector3.zero, out float slewOver, out float awayOver);
                    float highest = arm.Highest(away), grab = foot.y + neck;
                    float hover = Mathf.Max(Mathf.Min(ringTop + ClawRoom, highest), grab + ClawRoom);
                    float carry = Mathf.Max(Mathf.Min(ringTop + neck, highest), grab + ClawRoom);
                    float over = muzzle.y + MuzzleClearance + neck - travel;
                    // The muzzle lies behind the arm: half a turn, always the same way round.
                    float half = Mathf.DeltaAngle(slew, slewOver);
                    if (half < -179) half += 360;
                    float t = step.Blend;
                    switch (step.Stage)
                    {
                        case LoaderStage.Circle:
                            float lifted = Mathf.Max(t, Mathf.SmoothStep(0, 1, Mathf.Abs(turn) / LiftAngle));
                            pose = Blend(arm.Rest, arm.Solve(slew, away, hover), lifted);
                            held *= lifted;
                            break;
                        case LoaderStage.Reach:
                            pose = arm.Solve(slew, away, Mathf.Lerp(hover, grab, t));
                            // Open before the claws pass the collar of the neck.
                            grip = 1 - Mathf.Clamp01(t * 2);
                            break;
                        case LoaderStage.Grip:
                            pose = arm.Solve(slew, away, grab);
                            grip = t;
                            break;
                        case LoaderStage.Raise: pose = arm.Solve(slew, away, Mathf.Lerp(grab, carry, t)); break;
                        case LoaderStage.CircleBack:
                        case LoaderStage.Ride: pose = arm.Solve(slew, away, carry); break;
                        case LoaderStage.Hoist: pose = arm.Solve(slew, away, Mathf.Lerp(carry, over, t)); break;
                        case LoaderStage.Swing: pose = arm.Solve(slew + half * t, Mathf.Lerp(away, awayOver, t), over); break;
                        case LoaderStage.Release:
                            pose = arm.Solve(slew + half, awayOver, over);
                            grip = 1 - t;
                            break;
                        case LoaderStage.Withdraw:
                            pose = arm.Solve(slew + half * (1 - t), Mathf.Lerp(awayOver, away, t), Mathf.Lerp(over, carry, t));
                            grip = 0;
                            break;
                        case LoaderStage.Descend:
                            pose = arm.Solve(slew, away, carry);
                            grip = t;
                            break;
                        case LoaderStage.Park:
                            pose = Blend(arm.Solve(slew, away, carry), arm.Rest, t);
                            held *= 1 - t;
                            break;
                    }
                    swung += pose.Slew - slew;
                }
                arm.Apply(pose, ride, grip, held, turn);
            }
            if (!capsule || !capsule.InStage || !capsule.gameObject.activeSelf) return;
            var body = capsule.transform;
            if (step.Holding)
            {
                // Hangs upright under the claw (or, without an arm model, floats round the barrel and up beside it).
                Vector3 tip;
                if (arm != null) tip = arm.TipWorld;
                else
                {
                    Vector3 hang = LoaderArm.Unturn(foot, bayTurn - turn), mouth = muzzle + Vector3.up * MuzzleClearance;
                    hang.y = Mathf.Lerp(foot.y, mouth.y, step.Ride);
                    if (step.Stage == LoaderStage.Swing) hang = Vector3.Lerp(hang, mouth, step.Blend);
                    tip = transform.TransformPoint(hang + Vector3.up * neck);
                }
                body.SetPositionAndRotation(tip - transform.up * neck,
                    transform.rotation * Quaternion.Euler(0, bayAzimuths[bay] - capsule.Front + swung, 0));
            }
            else if (step.Falling >= 0 && Freight.State(material) >= CapsuleState.Lifting)
            {
                // Let go over the mouth: it drops into the barrel, out of sight.
                float fallen = .5f * 14 * step.Falling * step.Falling;
                body.position = transform.TransformPoint(muzzle + Vector3.up * (MuzzleClearance - fallen));
            }
        }

        /// <summary>Blend of two poses that slews the shorter way round.</summary>
        private static LoaderArm.Pose Blend(in LoaderArm.Pose from, in LoaderArm.Pose to, float t) =>
            LoaderArm.Pose.Lerp(from, Towards(from, to), t);

        /// <summary><paramref name="to"/> with its slew written next to <paramref name="from"/> (no turn through the far side).</summary>
        private static LoaderArm.Pose Towards(in LoaderArm.Pose from, LoaderArm.Pose to)
        {
            to.Slew = from.Slew + Mathf.DeltaAngle(from.Slew, to.Slew);
            return to;
        }
    }
}
