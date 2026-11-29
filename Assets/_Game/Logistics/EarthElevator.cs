using PlanetHarvest.Mining;
using PlanetHarvest.Art;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    public sealed class EarthElevator : MonoBehaviour
    {
        [SerializeField] private EarthCargoBin soil;
        [SerializeField] private EarthCargoBin stone;
        [SerializeField] private ElevatorContractSet contracts;
        [SerializeField] private Planets.Placement.PlacementCatalog placementRules;
        /// <summary>Footprints of every placeable type (null = shipped defaults).</summary>
        public Planets.Placement.PlacementCatalog PlacementRules => placementRules;
        [SerializeField] private BeamSettings beamSettings;
        public BeamSettings BeamSettings => beamSettings;
        [SerializeField] private Machines.RobotSettings robotSettings;
        public Machines.RobotSettings RobotSettings => robotSettings;
        [SerializeField] private WaterSettings waterSettings;
        public WaterSettings WaterSettings => waterSettings;
        [SerializeField] private ModelLibrary models;
        public ModelLibrary Models => models;
        private Transform station;
        private MaterialId launched;
        private float pulse;
        private EarthCargoBin[] bins;
        private Material hardware;
        private Transform[] extensions;
        private float assembled;
        public bool Replica { get; set; }
        /// <summary>Local rectangle (x, z) of the base station model and of the loading deck.</summary>
        public static readonly Vector2 StationMin = new Vector2(-8.9f, -3.2f), StationMax = new Vector2(6.75f, 4.4f);
        public Vector2 DeckMin { get; private set; } = new Vector2(2.45f, -1.35f);
        public Vector2 DeckMax { get; private set; } = new Vector2(14.35f, 1.35f);
        /// <summary>Depth of the foundation below the base (0 if the ground was flat enough).</summary>
        public float FoundationDepth { get; private set; }

        /// <summary>True if a local point lies inside the base footprint or the foundation below it.</summary>
        public bool InFootprint(Vector3 local, float margin = .3f) => local.y < 2 && local.y > -(FoundationDepth + 2) &&
            ((local.x > StationMin.x - margin && local.x < StationMax.x + margin && local.z > StationMin.y - margin && local.z < StationMax.y + margin) ||
             (local.x > DeckMin.x - margin && local.x < DeckMax.x + margin && local.z > DeckMin.y - margin && local.z < DeckMax.y + margin));
        public EarthFreight Freight { get; private set; }

        private void Awake()
        {
            if (contracts == null) throw new MissingReferenceException($"{name}: Elevator-Aufträge fehlen.");
            Freight = new EarthFreight(contracts.CreateProgram());
            extensions = new Transform[Freight.Contracts.Count];
        }

        public void Place(VoxelPlanet planet)
        {
            Vector3 spawn = planet.Earth.SpawnDirection;
            Vector3 local = (spawn * planet.Earth.SurfaceRadius(spawn) + new Vector3(6, 0, 9)).normalized;
            Vector3 up = planet.transform.TransformDirection(local);
            Vector3 origin = planet.transform.position + up * (planet.Earth.Extent + 4);
            Vector3 foot = planet.transform.TransformPoint(local * planet.Earth.SurfaceRadius(local));
            if (Physics.Raycast(origin, -up, out var hit, planet.Earth.Extent, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<VoxelPlanet>() == planet) foot = hit.point;
            transform.SetPositionAndRotation(foot, Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up), up));
            hardware = FieldProps.Finish();
            var program = Freight.Program;
            bins = new EarthCargoBin[program.Materials.Count];
            int extraBins = 0;
            foreach (var spec in program.Materials) if (spec.Id != soil.Material && spec.Id != stone.Material) extraBins++;
            DeckMax = new Vector2(Mathf.Max(14.35f, 3.55f + (extraBins - 1) * 1.8f + 1.1f), DeckMax.y);
            Settle(planet);
            int extra = 0;
            for (int i = 0; i < bins.Length; i++)
            {
                var spec = program.Materials[i];
                // The prefab carries the two landing-contract bins; every further material gets a copy of the barrel.
                if (spec.Id == soil.Material) bins[i] = soil;
                else if (spec.Id == stone.Material) bins[i] = stone;
                else
                {
                    float x = 3.55f + extra++ * 1.8f;
                    bins[i] = Instantiate(stone, transform);
                    bins[i].ConfigureOre(spec, new Vector3(x,.85f,-.12f));
                    FieldProps.Part(transform, "Führungsschiene", PrimitiveType.Cube, new Vector3(x,33,.64f),
                        new Vector3(.07f,66,.07f), new Color(.29f,.39f,.4f), hardware);
                }
            }
            if (!program.Contains(soil.Material)) soil.gameObject.SetActive(false);
            if (!program.Contains(stone.Material)) stone.gameObject.SetActive(false);
            float deckLength = DeckMax.x - DeckMin.x;
            var deck = FieldProps.Part(transform, "Erzrampe", PrimitiveType.Cube, new Vector3(DeckMin.x + deckLength / 2,-.19f,0),
                new Vector3(deckLength,.52f,2.7f), new Color(.18f,.26f,.29f), hardware);
            deck.AddComponent<BoxCollider>();
            for (int i = 0; i < bins.Length; i++) bins[i].BuildGauge(hardware, program.Materials[i].Container, models);
            var model = models ? models.Spawn(GameModel.SpaceElevator, transform, hardware) : null;
            station = ModelLibrary.Find(model, "Basisstation");
            // The containers themselves ride the tether as cabins; the model's own cabin would double them.
            var cabin = ModelLibrary.Find(model, "Kabine");
            if (cabin) cabin.gameObject.SetActive(false);
            BuildExtensions();
        }

        /// <summary>
        /// Puts the base on the highest ground under station and deck (minus a small sink) and pulls a foundation
        /// below the lowest contact of each part, so curvature and hills never leave the base hanging in the air.
        /// </summary>
        private void Settle(VoxelPlanet planet)
        {
            Physics.SyncTransforms();
            var stationGround = Grounding.Probe(planet, transform, StationMin, StationMax);
            var deckGround = Grounding.Probe(planet, transform, DeckMin, DeckMax);
            if (!stationGround.Valid && !deckGround.Valid) return;
            float highest = Mathf.Max(stationGround.Valid ? stationGround.Highest : float.MinValue, deckGround.Valid ? deckGround.Highest : float.MinValue);
            float rise = highest - Grounding.Sink;
            transform.position += transform.up * rise;
            float stationDepth = stationGround.Valid ? rise - stationGround.Lowest : 0;
            float deckDepth = deckGround.Valid ? rise - deckGround.Lowest : 0;
            FoundationDepth = Mathf.Max(stationDepth, deckDepth) + Grounding.Skirt;
            if (stationDepth > .05f) Grounding.Foundation(transform, StationMin + Vector2.one * .2f, StationMax - Vector2.one * .2f,
                stationDepth + Grounding.Skirt, models, hardware).name = "Fundament Basisstation";
            if (deckDepth > .05f) Grounding.Foundation(transform, DeckMin, DeckMax, deckDepth + Grounding.Skirt + .45f, models, hardware)
                .name = "Fundament Erzrampe";
        }

        private void BuildExtensions()
        {
            string[] names = { "Wartungssteg", "Stützjoch", "Seilwinde", "Solarflügel", "Funkrelais" };
            Color frame = new Color(.22f,.32f,.36f), signal = new Color(.38f,.84f,.68f);
            for (int i = 0; i < extensions.Length; i++)
            {
                string label = names[i % names.Length];
                var module = new GameObject(label).transform;
                module.SetParent(transform, false);
                module.localPosition = new Vector3(-2.05f,5.9f+i*1.4f,.85f);
                int shape = i % names.Length;
                extensions[i] = module;
                FieldProps.Part(module,"Mastsegment",PrimitiveType.Cube,Vector3.up*.7f,new Vector3(.32f,1.4f,.36f),frame,hardware);
                FieldProps.Part(module,"Signalband",PrimitiveType.Cube,Vector3.up*1.28f,new Vector3(.38f,.13f,.42f),signal,hardware);
                if (shape < 2)
                {
                    var beam = FieldProps.Part(module,label,PrimitiveType.Cube,new Vector3(1.9f,.82f,0),
                        new Vector3(4.1f,.18f,.43f),frame,hardware);
                    beam.transform.localRotation = Quaternion.Euler(0,0,shape*12);
                }
                else if (shape == 2)
                {
                    var drum = FieldProps.Part(module,label,PrimitiveType.Cylinder,new Vector3(.43f,.8f,0),
                        new Vector3(.83f,.48f,.83f),signal,hardware);
                    drum.transform.localRotation = Quaternion.Euler(90,0,0);
                }
                else if (shape == 3)
                {
                    foreach (int side in new[] { -1,1 })
                        FieldProps.Part(module,label,PrimitiveType.Cube,new Vector3(side*1.22f,.87f,0),
                            new Vector3(2.35f,.11f,1.45f),new Color(.18f,.39f,.66f),hardware);
                }
                else
                {
                    var dish = FieldProps.Part(module,label,PrimitiveType.Sphere,Vector3.up*1.5f,
                        new Vector3(1.23f,.26f,1.23f),Color.white,hardware);
                    dish.transform.localRotation = Quaternion.Euler(-25,0,24);
                }
                module.gameObject.SetActive(false);
            }
        }

        private void AnimateConstruction()
        {
            if (assembled > Freight.CompletedContracts)
            {
                assembled = 0;
                foreach (var extension in extensions) extension.gameObject.SetActive(false);
            }
            if (assembled == Freight.CompletedContracts) return;
            float before = assembled;
            assembled = Mathf.MoveTowards(assembled,Freight.CompletedContracts,Time.deltaTime * 1.5f);
            for (int i = Mathf.FloorToInt(before); i < Mathf.CeilToInt(assembled); i++)
            {
                float amount = Mathf.SmoothStep(0,1,Mathf.Clamp01(assembled-i));
                extensions[i].gameObject.SetActive(true);
                extensions[i].localScale = new Vector3(1,amount,1);
            }
        }

        /// <summary>The base station bounces once whenever a full cabin leaves for orbit.</summary>
        private void AnimateLaunch()
        {
            if (Freight.Flying != launched)
            {
                if (Freight.Flying != MaterialId.None && !Freight.Returning) pulse = 1;
                launched = Freight.Flying;
            }
            if (!station) return;
            pulse = Mathf.Max(0, pulse - Time.deltaTime * 1.6f);
            float bounce = Mathf.Sin(pulse * Mathf.PI * 3) * pulse * .12f;
            station.localScale = new Vector3(1 - bounce * .5f, 1 + bounce, 1 - bounce * .5f);
        }

        private void OnDestroy() => Destroy(hardware);

        private void Update()
        {
            if (!Replica) Freight.Advance(Time.deltaTime);
            AnimateConstruction();
            AnimateLaunch();
            float fraction = Mathf.SmoothStep(0, 1, Freight.LegProgress);
            float height = 65 * (Freight.Returning ? 1 - fraction : fraction);
            if (bins != null) foreach (var bin in bins) Position(bin, height);
        }

        private void Position(EarthCargoBin bin, float height)
        {
            bool flying = Freight.Flying == bin.Material;
            bin.SetHeight(flying ? height : 0, !flying);
            var container = Freight.Container(bin.Material);
            bin.SetFill((float)container.Amount / container.Capacity);
        }
    }
}
