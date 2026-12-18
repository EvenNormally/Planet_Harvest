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
    /// The space elevator base (model v4, BlenderExports/SpaceElevator/se_build_v4.py): placed through the shared
    /// placement rules on a round footprint. The material containers stand directly on the deck, one per marked plot
    /// of the model (SE_Slot_XX, ENTSCHEIDUNGEN.md #71, replaces the ground ring of #44/#45); every plot is reserved
    /// from the start, a container shows up once its material is unlocked and lands on its plot from orbit. The intake
    /// hopper (its own plot) sorts backpacks into the containers (visible material stream), the terminal at the tower
    /// foot sends them, and the model's own cabin carries each load up the shaft (<see cref="EarthFreight"/> leg
    /// progress). The tower grows by one segment per fulfilled contract and the tether lengthens with the later ones.
    /// </summary>
    public sealed class EarthElevator : MonoBehaviour
    {
        /// <summary>Tower segments standing at the landing; one more per fulfilled contract up to the full eight.</summary>
        public const int InitialSegments = 4;
        private static readonly Color Idle = Color.white, Loading = new Color(1f, .72f, .25f), Launch = new Color(.45f, 1f, .55f);
        /// <summary>Containers on the deck stand at 1.25 times the model size (1.6 x 1.5 m model footprint).</summary>
        public const float ContainerScale = 1.25f;
        /// <summary>Container footprint on the deck: width x depth (m).</summary>
        public static readonly Vector2 ContainerSize = new Vector2(1.6f, 1.5f) * ContainerScale;
        /// <summary>Container pivot above its foot (body from -0.85 to 0.75, see EarthCargoBin), at deck scale.</summary>
        private const float ContainerFoot = .85f * ContainerScale;
        /// <summary>Share of the upward leg spent loading the cabin (gate closes, the load flies in).</summary>
        public const float Boarding = .25f;
        public const float LandingSeconds = 1.3f;

        [SerializeField] private EarthCargoBin soil;
        [SerializeField] private EarthCargoBin stone;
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
        private EarthCargoBin[] bins;
        private Transform[] anchors;
        private float[] landingStart;
        private long[] seenAmount;
        private Material hardware;
        private MaterialId launched;
        private bool carrying, wasUp;
        private MaterialId wasFlying;
        private float loadingUntil;
        private int labelLanguage = -1, shownMask = -1;
        private System.Collections.Generic.List<DeckSlot> plots;
        private CargoStream stream;
        private VoxelPlanet planetRef;

        /// <summary>Radius of the container plots on the deck (container centres, m).</summary>
        public float RingRadius => Rig != null ? Rig.RingRadius : PlatformRadius * .78f;
        /// <summary>Every container plot of the deck in reservation order (more plots than materials = reserve).</summary>
        public System.Collections.Generic.IReadOnlyList<DeckSlot> Plots => plots;
        public CargoStream Stream => stream;
        /// <summary>Deck frame of a container plot (foot pose; also for locked, hidden containers).</summary>
        public Transform Slot(int index) => anchors != null && index < anchors.Length ? anchors[index] : null;
        public int SlotCount => anchors?.Length ?? 0;
        public EarthCargoBin Bin(MaterialId material)
        {
            if (bins == null) return null;
            foreach (var bin in bins) if (bin.Material == material) return bin;
            return null;
        }
        /// <summary>True while a newly unlocked container is still landing.</summary>
        public bool Landing(MaterialId material)
        {
            int i = Freight.Program.IndexOf(material);
            return i >= 0 && landingStart != null && Time.time - landingStart[i] < LandingSeconds;
        }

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
        /// True for a local point whose terrain must stay: the core anchor keep-out below the tower (model volume
        /// COL_CoreAnchor_Keepout). The deck itself rests on struts, so ground under its rim may be mined.
        /// </summary>
        public bool InFootprint(Vector3 local, float margin = .3f) =>
            Rig != null ? Rig.InKeepout(local, margin) : new Vector2(local.x, local.z).magnitude < 3 + margin && local.y < 2 && local.y > -8;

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

        /// <summary>Intake hopper and conveyor take backpacks (hold E); the tower foot with its status displays is the shipping terminal.</summary>
        private void MarkInteraction()
        {
            if (Rig == null) return;
            foreach (var collider in Rig.Model.GetComponentsInChildren<Collider>(true))
            {
                if (collider.name.StartsWith("COL_ResourceHopper") || collider.name.StartsWith("COL_Conveyor"))
                    collider.gameObject.AddComponent<ElevatorIntake>();
                else if (collider.name.StartsWith("COL_Tower_Base")) collider.gameObject.AddComponent<ShippingTerminal>();
            }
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
            bins = new EarthCargoBin[count];
            anchors = new Transform[count];
            landingStart = new float[count];
            seenAmount = new long[count];
            for (int i = 0; i < count; i++) landingStart[i] = -10;
            plots = Rig != null && Rig.Slots.Count >= count
                ? new System.Collections.Generic.List<DeckSlot>(Rig.Slots)
                : FallbackPlots(Mathf.Max(count, 16), RingRadius, Rig != null ? Rig.DeckHeight : 1.65f);
            for (int i = 0; i < count; i++)
            {
                var spec = program.Materials[i];
                // The prefab carries the two landing-contract bins; every further material gets a copy.
                if (spec.Id == soil.Material) bins[i] = soil;
                else if (spec.Id == stone.Material) bins[i] = stone;
                else
                {
                    bins[i] = Instantiate(stone, transform);
                    bins[i].ConfigureOre(spec, Vector3.zero);
                }
                anchors[i] = new GameObject($"Containerplatz {plots[i].Index} · {spec.Id}").transform;
                anchors[i].SetParent(transform, false);
                anchors[i].localPosition = plots[i].Local;
                anchors[i].localRotation = plots[i].Rotation;
                bins[i].transform.SetParent(anchors[i], false);
                bins[i].Dock(Vector3.up * ContainerFoot, Quaternion.identity, ContainerScale);
                bins[i].BuildGauge(hardware, spec.Container, models);
                // Water goes straight up through its own connection (#239): no container stands on its plot.
                if (EarthFreight.IsDirect(spec.Id)) bins[i].gameObject.SetActive(false);
            }
            // The water connection of the model serves the water material's port (#239).
            if (Rig != null && program.Contains(MaterialId.Water)) Rig.UseWaterPort(program.IndexOf(MaterialId.Water) + 1);
            if (!program.Contains(soil.Material)) soil.gameObject.SetActive(false);
            if (!program.Contains(stone.Material)) stone.gameObject.SetActive(false);
            stream = new GameObject("Materialstrom").AddComponent<CargoStream>();
            stream.transform.SetParent(transform, false);
            stream.Initialize(models, hardware);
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

        /// <summary>Shows exactly the unlocked containers without landing animation (start, loading a save, joining).</summary>
        public void SnapContainers()
        {
            if (bins == null) return;
            shownMask = Freight.Unlocks.Mask;
            for (int i = 0; i < bins.Length; i++)
            {
                anchors[i].gameObject.SetActive(Freight.Unlocks.IsUnlocked(bins[i].Material));
                landingStart[i] = -10;
                seenAmount[i] = Freight.Container(bins[i].Material).Amount;
            }
            wasFlying = Freight.Flying;
            wasUp = Freight.Flying != MaterialId.None && !Freight.Returning;
        }

        /// <summary>Tower segments and tether follow the fulfilled contracts (also on replicas and after loading).</summary>
        private void UpdateTower()
        {
            if (Rig == null) return;
            int done = Freight.CompletedContracts;
            int total = Mathf.Max(1, Freight.Contracts.Count);
            Rig.SetBuilt(InitialSegments + done);
            int towerContracts = SpaceElevatorRig.SegmentCount - InitialSegments;
            float tether = done <= towerContracts ? .15f
                : Mathf.Lerp(.15f, 1, (done - towerContracts) / (float)Mathf.Max(1, total - towerContracts));
            Rig.SetTether(tether);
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
        /// Ground heights on a grid under the deck, leaving out the anchor pillar (it sinks with the platform), under the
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
                    // B-08: the cabin finishes its trip, but no new trip may start, or continuous auto shipping would
                    // postpone the sinking for ever.
                    Freight.Hold = true;
                    heldForSink = true;
                    if (Freight.Flying != MaterialId.None) return;
                    heldForSink = false;
                    lowerRequested = false;
                    // Measured again now: more may have been mined while the cabin finished its trip.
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

        /// <summary>The queue is held because a sink waits for the cabin (B-08).</summary>
        private bool heldForSink;
        /// <summary>The button was pressed; the platform lowers once the cabin is back (#255).</summary>
        private bool lowerRequested;
        private float checkedAt = float.NegativeInfinity, checkedDrop;
        private LowerCheck checkedResult;

        /// <summary>The lowering waits for the cabin to come back (host).</summary>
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
            return Freight.Flying != MaterialId.None ? "platform.requested" : "platform.lowering";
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
        /// The slab sweeps through the top of the anchor pillar: those cells are removed and delivered straight up the
        /// tower (contracts, credits, quota) – the global balance stays exact and 100 % stays reachable.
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
            if (bins == null) return;
            UpdateTower();
            if (labelLanguage != UI.Localization.Revision)
            {
                labelLanguage = UI.Localization.Revision;
                foreach (var bin in bins) bin.Relabel(Freight.Program.Material(bin.Material).Name);
            }
            UpdateYard();
            var flying = Freight.Flying;
            bool up = flying != MaterialId.None && !Freight.Returning;
            bool launchedNow = up && (!wasUp || flying != wasFlying);
            if (launchedNow)
            {
                // Departure: the container load flies into the cabin.
                int index = Freight.Program.IndexOf(flying);
                if (Rig != null && Rig.Cabin && index >= 0 && anchors[index].gameObject.activeInHierarchy)
                    stream.Send(flying, bins[index].transform.position + anchors[index].up * .9f, Rig.Cabin, Vector3.up * .7f, transform.up, 5);
                loadingUntil = Time.time + 1.2f;
            }
            wasUp = up;
            wasFlying = flying;
            launched = flying;
            if (Rig == null) return;
            float progress = Freight.LegProgress;
            bool loaded = up && progress > Boarding * .8f;
            if (loaded != carrying)
            {
                carrying = loaded;
                Rig.SetFreight(models, loaded ? Freight.Program.Material(flying).Container : (ContainerKind?)null, hardware);
            }
            float ride = flying == MaterialId.None ? 0
                : up ? Mathf.SmoothStep(0, 1, Mathf.Clamp01((progress - Boarding) / (1 - Boarding)))
                : 1 - Mathf.SmoothStep(0, 1, progress);
            Rig.SetCabin(Rig.Travel * ride, flying == MaterialId.None ? 1 : 0);
            bool loading = Time.time < loadingUntil;
            Rig.Alarm = PlatformAlarm;
            Rig.Animate(Time.deltaTime, loading, PlatformAlarm ? Loading
                : flying != MaterialId.None && !(up && progress < Boarding) ? Launch : loading ? Loading : Idle, launchedNow);
        }

        /// <summary>Containers: unlocked ones land on their slot, fill gauges follow, sorted material streams in from the hopper.</summary>
        private void UpdateYard()
        {
            int mask = Freight.Unlocks.Mask;
            float now = Time.time;
            for (int i = 0; i < bins.Length; i++)
            {
                var bin = bins[i];
                bool unlocked = (mask & (1 << (int)bin.Material)) != 0;
                if (mask != shownMask)
                {
                    bool was = shownMask >= 0 && (shownMask & (1 << (int)bin.Material)) != 0;
                    if (unlocked && !was) landingStart[i] = now;
                    anchors[i].gameObject.SetActive(unlocked);
                }
                if (!unlocked) continue;
                float t = Mathf.Clamp01((now - landingStart[i]) / LandingSeconds);
                // Lands from orbit along the planet up: falls, brakes, a small bounce.
                float height = t >= 1 ? 0 : 24 * (1 - t) * (1 - t) * (1 - t) + Mathf.Sin(t * Mathf.PI) * .15f * t;
                bin.SetHeight(height, height < .05f);
                var container = Freight.Container(bin.Material);
                if (container.Amount > seenAmount[i] && t >= 1)
                {
                    int lumps = Mathf.Clamp((int)((container.Amount - seenAmount[i]) / HarvestInventory.CubicMetre), 1, 6);
                    stream.Send(bin.Material, IntakePoint, bin.transform, Vector3.up * 1.1f, transform.up, lumps);
                    loadingUntil = now + 1.2f;
                }
                seenAmount[i] = container.Amount;
                bin.SetFill((float)container.Amount / container.Capacity);
            }
            shownMask = mask;
        }
    }
}
