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
    /// a round footprint, containers stand on the deck as storage and fill gauges, the model's own cabin carries each
    /// full container's load up the shaft (<see cref="EarthFreight"/> leg progress), the tower grows by one segment per
    /// fulfilled contract and the tether lengthens with the later ones. Every measure comes from the model
    /// (<see cref="SpaceElevatorRig"/>), no hard-coded rectangles.
    /// </summary>
    public sealed class EarthElevator : MonoBehaviour
    {
        /// <summary>Tower segments standing at the landing; one more per fulfilled contract up to the full eight.</summary>
        public const int InitialSegments = 4;
        private static readonly Color Idle = Color.white, Loading = new Color(1f, .72f, .25f), Launch = new Color(.45f, 1f, .55f);
        private static readonly Vector3 ContainerHalf = new Vector3(.78f, .72f, .74f);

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
        private Material hardware;
        private MaterialId launched;
        private bool carrying;
        private long lastStored;
        private float loadingUntil;
        private int labelLanguage = -1;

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
            if (local.y < -4 || local.y > 60) return false;
            if (new Vector2(local.x, local.z).magnitude < PlatformRadius + margin) return true;
            if (Rig != null && Vector2.Distance(new Vector2(local.x, local.z), new Vector2(Rig.JetpackDock.x, Rig.JetpackDock.z)) < 2.6f + margin)
                return true;
            if (Rig == null || !Rig.Bridge) return false;
            Vector3 start = transform.InverseTransformPoint(Rig.Bridge.position);
            Vector3 end = transform.InverseTransformPoint(Rig.BridgeFoot);
            Vector2 a = new Vector2(start.x, start.z), b = new Vector2(end.x, end.z), p = new Vector2(local.x, local.z);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / Mathf.Max(.01f, (b - a).sqrMagnitude));
            return Vector2.Distance(p, a + (b - a) * t) < 2 + margin;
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
            BuildContainers();
            UpdateTower();
            Physics.SyncTransforms();
        }

        private static Vector3? GroundBelow(PlanetPlacement placement, VoxelPlanet planet, Vector3 world)
        {
            Vector3 up = (world - planet.transform.position).normalized;
            return placement.Ground.Cast(world + up * 6, -up, 40, out float distance, out _) ? world + up * 6 - up * distance : (Vector3?)null;
        }

        private void BuildContainers()
        {
            var program = Freight.Program;
            bins = new EarthCargoBin[program.Materials.Count];
            var slots = Rig != null ? ElevatorDeckLayout.Find(Rig.Model, Rig, bins.Length, ContainerHalf) : null;
            if (slots != null && slots.Count < bins.Length)
                Debug.LogWarning($"Space Elevator: nur {slots.Count} von {bins.Length} Containerplätzen frei.");
            for (int i = 0; i < bins.Length; i++)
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
                if (slots != null && i < slots.Count)
                {
                    var slot = slots[i];
                    Vector3 position = Rig.Model.localPosition + slot.Position;
                    bins[i].Dock(position, slot.Rotation, slot.Scale);
                }
                else bins[i].Dock(new Vector3(-2 + i * 1.8f, 2.4f, -9), Quaternion.identity, 1);
                bins[i].BuildGauge(hardware, spec.Container, models);
            }
            if (!program.Contains(soil.Material)) soil.gameObject.SetActive(false);
            if (!program.Contains(stone.Material)) stone.gameObject.SetActive(false);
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
            var flying = Freight.Flying;
            bool launchedNow = flying != launched && flying != MaterialId.None && !Freight.Returning;
            launched = flying;
            long stored = 0;
            foreach (var bin in bins)
            {
                bool away = flying == bin.Material;
                bin.SetHeight(0, !away);
                var container = Freight.Container(bin.Material);
                stored += container.Amount;
                bin.SetFill((float)container.Amount / container.Capacity);
            }
            if (stored > lastStored) loadingUntil = Time.time + 1.2f;
            lastStored = stored;
            if (Rig == null) return;
            bool up = flying != MaterialId.None && !Freight.Returning;
            if (up != carrying)
            {
                carrying = up;
                Rig.SetFreight(models, up ? Freight.Program.Material(flying).Container : (ContainerKind?)null, hardware);
            }
            float fraction = Mathf.SmoothStep(0, 1, Freight.LegProgress);
            float height = flying == MaterialId.None ? 0 : Rig.Travel * (Freight.Returning ? 1 - fraction : fraction);
            Rig.SetCabin(height, flying == MaterialId.None ? 1 : 0);
            bool loading = Time.time < loadingUntil;
            Rig.Animate(Time.deltaTime, loading, flying != MaterialId.None ? Launch : loading ? Loading : Idle, launchedNow);
        }
    }
}
