using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>Gameplay models. Values are appended only; new entries live in <c>ModelLibrary.more</c> by offset.</summary>
    public enum GameModel
    {
        HandDrill, Workbench, TractorMast, BeamHopper, DrillRobot, Pump, AlienCrew, SpaceElevator,
        // v2 (BlenderExports, 28.11.2026): stored in ModelLibrary.more, index = value - LaserPick.
        LaserPick, DrillGlove, SuctionTrunk, ResidueScanner,
        PlasmaDrill, TwinRotorDrill, TunnelBorer, LaserDrillTower, SeismicHammer, CoreDrillRig,
        MaterialSorter, PowerCell,
        SuctionTubeStraight, SuctionTubeBend, SuctionTubeInlet, TowDrone, GravitySling, AntigravCart, Rover,
        HoverBike, HoverHauler, DrillTank, MiningMech, OrbitalHarvester,
        CrawlerExcavator, BucketWheelDrill, MegaDrillRing,
        SpaceStation, TeleportPad, FoundationBlock,
        // Alien tech (Tools/Blender/alien, 02.12.2026): hand tools 6–11, vehicles 4–6, grav lift anchor.
        AlienResonanceFork, AlienPlasmaLash, AlienGravityGrapple, AlienPhaseSplitter, AlienNaniteHive, AlienSingularityLauncher,
        AlienDriftCollector, AlienCrystalCrawler, AlienLeviathan, GravLiftAnchor,
        // Buildings wave (Tools/Blender/buildings, 04.12.2026): the area sweeper with its own silhouette.
        AreaSweeper,
        // Hover node Mk IV (Tools/Blender/logistics, 05.12.2026): hovering mast and hopper with three shell LODs.
        HoverNode, HoverHopper,
        // Robot box (Tools/Blender/gebaeude/s05_roboterkiste.py, 18.12.2026): unit size, scaled per robot class.
        RobotBox,
        // Orbital station (Tools/Blender/station, 24.12.2026): walkable rooms, anchors ST_*, colliders COL_Box_*.
        OrbitalStation
    }

    /// <summary>
    /// Planet decoration and scenery from the final Blender set (E:\Planet_Miner\BlenderExports, Art/Models/Props,
    /// Vegetation, Landscape). Values are appended only; the ModelLibrary asset stores them by index.
    /// </summary>
    public enum PropModel
    {
        MushroomOrange, MushroomRed, GrassTuft, Rock, RockCluster, CrystalMagenta, CrystalCyan,
        MushroomCluster, Bush, Boulder, TreeRound, TreeSpire, CompanyFlag, ConfettiMushroom,
        ParkingMeter, LastBoulder,
        // Vegetation
        GrassPatch, GrassTall, FlowerGlow, FlowerStar, FlowerBell, Fern, BushRound, BushBerry, PlantTentacle, PlantPod,
        CactusAlien, ReedCluster, LilyPad, MossClump, Sapling, TreeBulb, TreePalm, TreeSpiral, TreeGiantMushroom, TreeCrystal,
        // Landscape
        RockArch, RockPillar, RockLayered, RockPebbles, CliffChunk, FloatingIsland, LogFallen, TreeStump, CrystalGeode,
        CaveEntrance, PondRim, GeyserVent, LampPost, Signpost, FenceSegment, CrateSupply, BarrelFuel, PathStones,
        BridgeSmall, BeaconTower,
        // Alien biomes (BlenderExports/Scripts/models_alien.py)
        AlienCrystalSpire, AlienGlowPod, AlienTentacleTree, AlienSporePuff, AlienJellyTree, AlienCoralFan,
        AlienEyeStalk, AlienRibArch, AlienBubbleShroom, AlienLakeLotus
    }

    /// <summary>Hand-held material samples (Art/Models/Rohstoffe). Append only.</summary>
    public enum ResourceModel { Soil, Stone, Iron, Copper, Quartz, Crystal, Water, Biomass, Gold, Titanium, AlienAlloy, CoreMaterial }

    /// <summary>
    /// References to the Blender models. Every system keeps a primitive fallback, so a missing model never breaks
    /// gameplay. Instances use the shared vertex-colour finish; Blender glow slots (PH_glow_*) use the emissive glow
    /// variant of the same shader so URP bloom can pick them up.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Modellbibliothek")]
    public sealed class ModelLibrary : ScriptableObject
    {
        /// <summary>_Glow of the glow material: lifts the vertex colour above 1 so bloom (threshold 1) catches it.</summary>
        public const float GlowStrength = 2.4f;

        [SerializeField] private GameObject handDrill, workbench, tractorMast, beamHopper, drillRobot, pump, alienCrew, spaceElevator;
        [SerializeField] private GameObject pressTub, barrel, oreHopper, magneticBin, prismBox, glassSphere, organicTank, glowPrism;
        [Tooltip("GameModel ab LaserPick, indiziert mit Wert - LaserPick.")]
        [SerializeField] private GameObject[] more = new GameObject[0];
        [Tooltip("ContainerKind ab GoldVault, indiziert mit Wert - GoldVault.")]
        [SerializeField] private GameObject[] moreContainers = new GameObject[0];
        [Tooltip("Indexed by PropModel.")]
        [SerializeField] private GameObject[] props = new GameObject[0];
        [Tooltip("Indexed by ResourceModel.")]
        [SerializeField] private GameObject[] resources = new GameObject[0];
        [Tooltip("Idle mit Jubel-Zustand \"Cheer\" für die Stationscrew.")]
        [SerializeField] private RuntimeAnimatorController crewController;

        [Tooltip("Aus den Modellen gebackene Icons (Editor/IconBaker).")]
        [SerializeField] private UI.IconLibrary icons;

        [Tooltip("Küstenstädte (Hafen, Schleusen, Hochstadt) nach Modellname.")]
        [SerializeField] private CoastModelSet coast;
        public CoastModelSet Coast => coast;

        [Tooltip("Pflanzen: Meshes, Material und Regeln je Art (Editor/FloraImport).")]
        [SerializeField] private Planets.Flora.FloraCatalog flora;
        /// <summary>Species of the wild planet; null until imported (then nothing grows).</summary>
        public Planets.Flora.FloraCatalog Flora => flora;

        [Tooltip("Gebäude und Konstruktionsbausatz nach Modellname (Editor/BuildingModelImport).")]
        [SerializeField] private BuildingModelSet buildings;
        /// <summary>Building and construction kit models; null until imported (every user has a primitive fallback).</summary>
        public BuildingModelSet Buildings => buildings;

        [Tooltip("Die vier spielbaren Charaktere (Editor/CharacterAssetBuilder).")]
        [SerializeField] private Characters.CharacterCatalog characters;
        /// <summary>The playable miners; null until built (avatars then fall back to the alien crew model).</summary>
        public Characters.CharacterCatalog Characters => characters;

        [Tooltip("Alle Klänge des Spiels (Editor/SoundImport aus dem Klangbausatz Tools/Audio).")]
        [SerializeField] private Audio.SoundBank sounds;
        /// <summary>The sounds of the game; null until imported (the game is then silent but for the synthesized cannon).</summary>
        public Audio.SoundBank Sounds => sounds;

        public RuntimeAnimatorController CrewController => crewController;
        public UI.IconLibrary Icons => icons;

        public GameObject Resource(ResourceModel model) => (int)model < resources.Length ? resources[(int)model] : null;

        /// <summary>Hand-held sample model of a material (lumps in the cargo stream, inventory icons).</summary>
        public GameObject Resource(MaterialId material) => ResourceFor(material) is ResourceModel model ? Resource(model) : null;

        public static ResourceModel? ResourceFor(MaterialId material) => material switch
        {
            MaterialId.Soil => ResourceModel.Soil, MaterialId.Stone => ResourceModel.Stone, MaterialId.IronOre => ResourceModel.Iron,
            MaterialId.CopperOre => ResourceModel.Copper, MaterialId.Quartz => ResourceModel.Quartz, MaterialId.Crystal => ResourceModel.Crystal,
            MaterialId.Water => ResourceModel.Water, MaterialId.Biomass => ResourceModel.Biomass, MaterialId.Gold => ResourceModel.Gold,
            MaterialId.Titanium => ResourceModel.Titanium, MaterialId.AlienAlloy => ResourceModel.AlienAlloy,
            MaterialId.CoreMaterial => ResourceModel.CoreMaterial, _ => null
        };

        public GameObject Prop(PropModel model) => (int)model < props.Length ? props[(int)model] : null;

        [System.NonSerialized] private Dictionary<Mesh, Mesh> merged;
        private static Material glow;

        /// <summary>Shared emissive variant of the field finish for glow slots. Created once, lives for the session.</summary>
        public static Material Glow
        {
            get
            {
                if (glow) return glow;
                glow = new Material(Resources.Load<Shader>("FieldFinish")) { name = "FieldGlow (Laufzeit)", enableInstancing = true };
                glow.SetFloat("_Glow", GlowStrength);
                return glow;
            }
        }

        /// <summary>True for Blender glow materials (PH_glow_*) and the project glow material.</summary>
        public static bool IsGlow(Material material) =>
            material && (material.name.StartsWith("PH_glow") || material.name.StartsWith("FieldGlow") ||
            material.name.StartsWith("SE_Glow"));

        /// <summary>See-through energy field (shader "Planet Harvest/Field Veil", e.g. the elevator teleporter rings): kept as authored.</summary>
        public static bool IsVeil(Material material) => material && material.shader && material.shader.name == "Planet Harvest/Field Veil";

        /// <summary>
        /// Mesh of a single-mesh prop with its submeshes merged: submesh 0 = every colour slot, submesh 1 = glow slots
        /// (only if the prop has any). Colour lives in the vertex colours, so at most two draws are needed.
        /// Null when the prop is not assigned.
        /// </summary>
        public Mesh PropMesh(PropModel model)
        {
            var prefab = Prop(model);
            var renderer = prefab ? prefab.GetComponentInChildren<MeshRenderer>() : null;
            var filter = renderer ? renderer.GetComponent<MeshFilter>() : null;
            return filter ? Merge(filter.sharedMesh, renderer.sharedMaterials) : null;
        }

        /// <summary>
        /// Mesh of a raw material for instanced drawing, where it sits in its model, and its material slots (one per
        /// submesh; the resource meshes are not readable, so the submeshes stay as imported). Null when the model is missing.
        /// </summary>
        public Mesh ResourceMesh(MaterialId material, out Matrix4x4 local, out Material[] slots)
        {
            local = Matrix4x4.identity;
            slots = null;
            var prefab = Resource(material);
            var renderer = prefab ? prefab.GetComponentInChildren<MeshRenderer>() : null;
            var filter = renderer ? renderer.GetComponent<MeshFilter>() : null;
            if (!filter) return null;
            local = prefab.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            slots = renderer.sharedMaterials;
            return filter.sharedMesh;
        }

        private Mesh Merge(Mesh source, Material[] slots)
        {
            if (!source || source.subMeshCount <= 1) return source;
            merged ??= new Dictionary<Mesh, Mesh>();
            if (merged.TryGetValue(source, out var mesh) && mesh) return mesh;
            mesh = Instantiate(source);
            mesh.name = source.name + " (vereint)";
            var plain = new List<int>(source.triangles.Length);
            var lit = new List<int>();
            for (int i = 0; i < source.subMeshCount; i++)
                (i < slots.Length && IsGlow(slots[i]) ? lit : plain).AddRange(source.GetTriangles(i));
            mesh.subMeshCount = lit.Count > 0 ? 2 : 1;
            mesh.SetTriangles(plain, 0);
            if (lit.Count > 0) mesh.SetTriangles(lit, 1);
            mesh.RecalculateBounds();
            merged[source] = mesh;
            return mesh;
        }

        public GameObject Prefab(GameModel model) => model switch
        {
            GameModel.HandDrill => handDrill, GameModel.Workbench => workbench, GameModel.TractorMast => tractorMast,
            GameModel.BeamHopper => beamHopper, GameModel.DrillRobot => drillRobot, GameModel.Pump => pump,
            GameModel.AlienCrew => alienCrew, GameModel.SpaceElevator => spaceElevator,
            _ => Extra(more, (int)model - (int)GameModel.LaserPick)
        };

        public GameObject Container(ContainerKind kind) => kind switch
        {
            ContainerKind.PressTub => pressTub, ContainerKind.Barrel => barrel, ContainerKind.OreHopper => oreHopper,
            ContainerKind.MagneticBin => magneticBin, ContainerKind.PrismBox => prismBox,
            ContainerKind.GlassSphere => glassSphere, ContainerKind.OrganicTank => organicTank,
            ContainerKind.GlowPrism => glowPrism,
            _ => Extra(moreContainers, (int)kind - (int)ContainerKind.GoldVault)
        };

        private static GameObject Extra(GameObject[] list, int index) => index >= 0 && index < list.Length ? list[index] : null;

        /// <summary>Instantiates a model under a parent; null when the model is not assigned.</summary>
        public Transform Spawn(GameModel model, Transform parent, Material finish, bool keepColliders = false) =>
            Spawn(Prefab(model), parent, finish, keepColliders);

        public Transform SpawnContainer(ContainerKind kind, Transform parent, Material finish) => Spawn(Container(kind), parent, finish);

        /// <summary>
        /// Instantiates a model. Colliders are removed unless <paramref name="keepColliders"/> (models with authored
        /// collider proxies such as the space elevator v3).
        /// </summary>
        public static Transform Spawn(GameObject prefab, Transform parent, Material finish, bool keepColliders = false)
        {
            if (!prefab) return null;
            var instance = Instantiate(prefab, parent, false);
            instance.name = prefab.name;
            if (!keepColliders)
                foreach (var collider in instance.GetComponentsInChildren<Collider>())
                {
                    // Edit mode (icon baker, tests) has no deferred Destroy.
                    if (Application.isPlaying) Destroy(collider);
                    else DestroyImmediate(collider);
                }
            // Final exports have one submesh per colour material: every slot gets the vertex-colour finish,
            // glow slots keep their light through the emissive variant, see-through field slots keep their veil.
            // Industrial models (buildings, elevator, machines, vehicles, robots, tools) get the shared worn metal
            // instead of the plain finish (IndustrialPalette); status lamps and previews with their own finish keep theirs.
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var source = renderer.sharedMaterials;
                var slots = new Material[Mathf.Max(1, source.Length)];
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = i >= source.Length ? IndustrialPalette.Finish(prefab.name, renderer, null, finish)
                        : IsVeil(source[i]) ? source[i]
                        : IsGlow(source[i]) ? Glow
                        : IndustrialPalette.Finish(prefab.name, renderer, source[i], finish);
                renderer.sharedMaterials = slots;
            }
            return instance.transform;
        }

        /// <summary>Finds a named part anywhere below a model root.</summary>
        public static Transform Find(Transform root, string name)
        {
            if (!root) return null;
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            return null;
        }

        /// <summary>
        /// Re-parents parts that follow another part (BlenderExports manifest "follows"), so code-driven motion of
        /// the parent carries them. World pose is kept.
        /// </summary>
        public static void ApplyFollows(Transform root, params (string child, string parent)[] links)
        {
            foreach (var (child, parent) in links)
            {
                var c = Find(root, child);
                var p = Find(root, parent);
                if (c && p && c != p) c.SetParent(p, true);
            }
        }
    }
}
