using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Art
{
    public enum GameModel
    {
        HandDrill, Workbench, TractorMast, BeamHopper, DrillRobot, Pump, AlienCrew, SpaceElevator
    }

    /// <summary>
    /// Planet decoration and scenery from the final Blender set (E:\Planet_Miner\BlenderExports, Art/Models/Props).
    /// Values are appended only; the ModelLibrary asset stores them by index.
    /// </summary>
    public enum PropModel
    {
        MushroomOrange, MushroomRed, GrassTuft, Rock, RockCluster, CrystalMagenta, CrystalCyan,
        MushroomCluster, Bush, Boulder, TreeRound, TreeSpire, CompanyFlag, ConfettiMushroom
    }

    /// <summary>Hand-held material samples (Art/Models/Rohstoffe).</summary>
    public enum ResourceModel { Soil, Stone, Iron, Copper, Quartz, Crystal, Water, Biomass }

    /// <summary>
    /// References to the Blender-generated models (Tools/Blender/build_models.py). Every system keeps a primitive
    /// fallback, so a missing model never breaks gameplay. Instances use the shared vertex-colour finish.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Modellbibliothek")]
    public sealed class ModelLibrary : ScriptableObject
    {
        [SerializeField] private GameObject handDrill, workbench, tractorMast, beamHopper, drillRobot, pump, alienCrew, spaceElevator;
        [SerializeField] private GameObject pressTub, barrel, oreHopper, magneticBin, prismBox, glassSphere, organicTank, glowPrism;
        [Tooltip("Indexed by PropModel.")]
        [SerializeField] private GameObject[] props = new GameObject[0];
        [Tooltip("Indexed by ResourceModel.")]
        [SerializeField] private GameObject[] resources = new GameObject[0];

        public GameObject Resource(ResourceModel model) => (int)model < resources.Length ? resources[(int)model] : null;

        public GameObject Prop(PropModel model) => (int)model < props.Length ? props[(int)model] : null;

        [System.NonSerialized] private System.Collections.Generic.Dictionary<Mesh, Mesh> merged;

        /// <summary>
        /// Mesh of a single-mesh prop with all submeshes merged into one. The final Blender exports carry one submesh
        /// per colour material, but colour also lives in the vertex colours, so one draw with the shared finish suffices.
        /// Null when the prop is not assigned.
        /// </summary>
        public Mesh PropMesh(PropModel model)
        {
            var prefab = Prop(model);
            var filter = prefab ? prefab.GetComponentInChildren<MeshFilter>() : null;
            return filter ? SingleSubmesh(filter.sharedMesh) : null;
        }

        private Mesh SingleSubmesh(Mesh source)
        {
            if (!source || source.subMeshCount <= 1) return source;
            merged ??= new System.Collections.Generic.Dictionary<Mesh, Mesh>();
            if (merged.TryGetValue(source, out var mesh) && mesh) return mesh;
            mesh = Instantiate(source);
            mesh.name = source.name + " (vereint)";
            var indices = new System.Collections.Generic.List<int>(source.triangles.Length);
            for (int i = 0; i < source.subMeshCount; i++) indices.AddRange(source.GetTriangles(i));
            mesh.subMeshCount = 1;
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            merged[source] = mesh;
            return mesh;
        }

        public GameObject Prefab(GameModel model) => model switch
        {
            GameModel.HandDrill => handDrill, GameModel.Workbench => workbench, GameModel.TractorMast => tractorMast,
            GameModel.BeamHopper => beamHopper, GameModel.DrillRobot => drillRobot, GameModel.Pump => pump,
            GameModel.AlienCrew => alienCrew, GameModel.SpaceElevator => spaceElevator, _ => null
        };

        public GameObject Container(ContainerKind kind) => kind switch
        {
            ContainerKind.PressTub => pressTub, ContainerKind.Barrel => barrel, ContainerKind.OreHopper => oreHopper,
            ContainerKind.MagneticBin => magneticBin, ContainerKind.PrismBox => prismBox,
            ContainerKind.GlassSphere => glassSphere, ContainerKind.OrganicTank => organicTank,
            ContainerKind.GlowPrism => glowPrism, _ => null
        };

        /// <summary>Instantiates a model under a parent; null when the model is not assigned.</summary>
        public Transform Spawn(GameModel model, Transform parent, Material finish) => Spawn(Prefab(model), parent, finish);

        public Transform SpawnContainer(ContainerKind kind, Transform parent, Material finish) => Spawn(Container(kind), parent, finish);

        public static Transform Spawn(GameObject prefab, Transform parent, Material finish)
        {
            if (!prefab) return null;
            var instance = Instantiate(prefab, parent, false);
            instance.name = prefab.name;
            foreach (var collider in instance.GetComponentsInChildren<Collider>()) Destroy(collider);
            // Final exports have one submesh per colour material: every slot gets the vertex-colour finish.
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var slots = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                for (int i = 0; i < slots.Length; i++) slots[i] = finish;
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
    }
}
