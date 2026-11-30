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
    /// The space elevator base (model v3, BlenderExports/SpaceElevator): placed through the shared placement rules on
    /// a round footprint. The material containers stand in a yard ring on the ground around the platform
    /// (<see cref="ElevatorYardLayout"/>, every slot reserved, each container placed with the placement rules and a
    /// foundation); a container shows up once its material is unlocked and lands on its slot from orbit. The intake
    /// hopper sorts backpacks into the containers (visible material stream), the terminal at the tower foot sends
    /// them, and the model's own cabin carries each load up the shaft (<see cref="EarthFreight"/> leg progress). The
    /// tower grows by one segment per fulfilled contract and the tether lengthens with the later ones.
    /// </summary>
    public sealed class EarthElevator : MonoBehaviour
    {
        /// <summary>Tower segments standing at the landing; one more per fulfilled contract up to the full eight.</summary>
        public const int InitialSegments = 4;
        private static readonly Color Idle = Color.white, Loading = new Color(1f, .72f, .25f), Launch = new Color(.45f, 1f, .55f);
        /// <summary>Yard containers stand at full size: width x depth of the footprint (m).</summary>
        public static readonly Vector2 ContainerSize = new Vector2(1.6f, 1.5f);
        /// <summary>Container pivot above its foot (body from -0.85 to 0.75, see EarthCargoBin).</summary>
        private const float ContainerFoot = .85f;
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
        private EarthCargoBin[] bins;
        private Transform[] anchors;
        private float[] foundationDepth, landingStart;
        private long[] seenAmount;
        private Material hardware;
        private MaterialId launched;
        private bool carrying, wasUp, yardReady;
        private MaterialId wasFlying;
        private float loadingUntil;
        private int labelLanguage = -1, shownMask = -1;
        private ElevatorYardLayout.Layout yard;
        private ElevatorYardLayout.Opening[] openings;
        private CargoStream stream;
        private VoxelPlanet planetRef;

        /// <summary>Radius of the container yard ring (container centres, m).</summary>
        public float YardRadius => yard.Angles != null ? yard.Radius : 0;
        /// <summary>Lanes kept open in the ring: bridge, landing dock, intake (beam corridor).</summary>
        public System.Collections.Generic.IReadOnlyList<ElevatorYardLayout.Opening> YardOpenings => openings;
        /// <summary>Placement problems of the yard slots at build time (empty when every slot was valid).</summary>
        public System.Collections.Generic.List<string> YardReport { get; } = new System.Collections.Generic.List<string>();
        public CargoStream Stream => stream;
        /// <summary>Ground frame of a container slot (foot pose; also for locked, hidden containers).</summary>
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

        /// <summary>True if a world point lies under or on the platform or the bridge (kept free of props and buildings).</summary>
        public bool Occupies(Vector3 world, float margin = 1)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            if (local.y < -8 || local.y > 60) return false;
            float flat = new Vector2(local.x, local.z).magnitude;
            if (flat < PlatformRadius + margin) return true;
            // Container yard: the ring and its walkway stay free, except the intake lane (beam masts reach the hopper there).
            if (yardReady && flat < yard.Radius + ContainerSize.y * .5f + margin && !ElevatorYardLayout.InLane(local, openings[2]))
                return true;
            if (Rig != null && Vector2.Distance(new Vector2(local.x, local.z), new Vector2(Rig.JetpackDock.x, Rig.JetpackDock.z)) < 2.6f + margin)
                return true;
            if (Rig == null || !Rig.Bridge) return false;
            Vector3 start = transform.InverseTransformPoint(Rig.Bridge.position);
            Vector3 end = transform.InverseTransformPoint(Rig.BridgeFoot);
            Vector2 a = new Vector2(start.x, start.z), b = new Vector2(end.x, end.z), p = new Vector2(local.x, local.z);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / Mathf.Max(.01f, (b - a).sqrMagnitude));
            return Vector2.Distance(p, a + (b - a) * t) < 2 + margin;
        }

        /// <summary>
        /// True for a world point in the ground below a container slot down to its foundation (mining refused there,
        /// like the pad), so the containers never hang in the air.
        /// </summary>
        public bool InYardFoundation(Vector3 world)
        {
            if (!yardReady) return false;
            for (int i = 0; i < anchors.Length; i++)
            {
                Vector3 local = anchors[i].InverseTransformPoint(world);
                if (Mathf.Abs(local.x) < ContainerSize.x * .5f + .1f && Mathf.Abs(local.z) < ContainerSize.y * .5f + .1f &&
                    local.y < .4f && local.y > -(foundationDepth[i] + 1.5f)) return true;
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
            Vector3 local = (spawn + new Vector3(16, 0, 16)).normalized;
            Vector3 toSpawn = planet.transform.TransformDirection(spawn.normalized - local);
            var site = placement.Site(PlaceableKind.ElevatorBase, local, toSpawn, 0, 6, null, transform, false);
            transform.SetPositionAndRotation(site.Pose.position, site.Pose.rotation);
            if (Rig != null)
            {
                // The model hangs its slab below the deck; lift it so the slab clears the highest contact.
                transform.position += transform.up * Mathf.Max(0, -Rig.SlabBottom + .02f);
                Physics.SyncTransforms();
                Rig.LayBridge(planet.transform.position, world => GroundBelow(placement, planet, world));
            }
            Physics.SyncTransforms();
            planetRef = planet;
            MarkInteraction();
            BuildContainers(planet, placement);
            UpdateTower();
            Physics.SyncTransforms();
        }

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

        private static Vector3? GroundBelow(PlanetPlacement placement, VoxelPlanet planet, Vector3 world)
        {
            Vector3 up = (world - planet.transform.position).normalized;
            return placement.Ground.Cast(world + up * 6, -up, 40, out float distance, out _) ? world + up * 6 - up * distance : (Vector3?)null;
        }

        private void BuildContainers(VoxelPlanet planet, PlanetPlacement placement)
        {
            var program = Freight.Program;
            int count = program.Materials.Count;
            bins = new EarthCargoBin[count];
            anchors = new Transform[count];
            foundationDepth = new float[count];
            landingStart = new float[count];
            seenAmount = new long[count];
            for (int i = 0; i < count; i++) landingStart[i] = -10;
            openings = BuildOpenings();
            var footprint = placement.Catalog.Footprint(PlaceableKind.Container);
            // Ground check per angle: the ring leaves out craters and steep flanks like it leaves lanes (deterministic,
            // both host and guest evaluate the untouched starting terrain here).
            bool GroundOk(float angle, float radius)
            {
                var site = SiteAt(Quaternion.Euler(0, angle, 0) * Vector3.forward * radius, planet, placement);
                return site.Valid && site.FoundationDepth <= MaxYardFoundation;
            }
            yard = ElevatorYardLayout.Solve(PlatformRadius, ContainerSize, count, openings, GroundOk);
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
                anchors[i] = new GameObject($"Containerplatz {i + 1} · {spec.Id}").transform;
                anchors[i].SetParent(transform, false);
                var result = SiteAt(yard.Position(i), planet, placement);
                if (!result.Valid) YardReport.Add($"{spec.Id}: {result.Reason} {result.Argument}");
                var plinth = Grounding.Apply(anchors[i], result, footprint, models, hardware);
                foundationDepth[i] = plinth ? result.FoundationDepth : 0;
                bins[i].transform.SetParent(anchors[i], false);
                bins[i].Dock(Vector3.up * ContainerFoot, Quaternion.identity, 1);
                bins[i].BuildGauge(hardware, spec.Container, models);
            }
            if (!program.Contains(soil.Material)) soil.gameObject.SetActive(false);
            if (!program.Contains(stone.Material)) stone.gameObject.SetActive(false);
            stream = new GameObject("Materialstrom").AddComponent<CargoStream>();
            stream.transform.SetParent(transform, false);
            stream.Initialize(models, hardware);
            yardReady = true;
            SnapContainers();
        }

        /// <summary>Tallest foundation a yard container may get before the ring avoids the spot.</summary>
        public const float MaxYardFoundation = 1.2f;

        /// <summary>Container site for a local yard position: ground below, placement rules, pose facing the tower.</summary>
        private PlacementResult SiteAt(Vector3 local, VoxelPlanet planet, PlanetPlacement placement)
        {
            Vector3 centre = planet.transform.position;
            Vector3 slot = transform.TransformPoint(local);
            Vector3 outward = transform.TransformDirection(local.normalized);
            Vector3 direction = planet.transform.InverseTransformDirection(slot - centre).normalized;
            if (!placement.Surface(direction, out var point, out var normal))
            {
                var none = PlacementResult.Invalid("place.noGround");
                none.Pose = new Pose(slot, PlacementService.Frame(slot, centre, outward, 0));
                return none;
            }
            var request = placement.Request(PlaceableKind.Container, point, 0, normal);
            request.ReferenceForward = outward;
            var result = placement.Evaluate(request);
            if (result.Contacts == 0) result.Pose = new Pose(point, PlacementService.Frame(point, centre, outward, 0));
            return result;
        }

        /// <summary>Lanes of the ring from the model: bridge, landing dock and the intake side (beam corridor).</summary>
        private ElevatorYardLayout.Opening[] BuildOpenings()
        {
            float Angle(Vector3 local) => Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float bridge = Rig != null && Rig.Bridge ? Angle(transform.InverseTransformPoint(Rig.Bridge.position)) : 0;
            float dock = Rig != null ? Angle(Rig.JetpackDock) : 180;
            float intake = Rig != null ? Angle(Rig.Intake) : 90;
            return new[]
            {
                new ElevatorYardLayout.Opening(bridge, 2.1f),
                new ElevatorYardLayout.Opening(dock, 2.45f),
                new ElevatorYardLayout.Opening(intake, 0, ElevatorYardLayout.Lane * .5f)
            };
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

        private void Update()
        {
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
            Rig.Animate(Time.deltaTime, loading, flying != MaterialId.None && !(up && progress < Boarding) ? Launch : loading ? Loading : Idle, launchedNow);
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
