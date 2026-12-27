using PlanetHarvest.Art;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>Colour of a building's status lamp (plan §8).</summary>
    public enum BuildingLamp
    {
        /// <summary>Green: carries and works.</summary>
        Works = 0,
        /// <summary>Amber: support endangered, or a sorter without a coupled reserve port.</summary>
        AtRisk = 1,
        /// <summary>Red: no support, switched off or being moved (paused).</summary>
        Stopped = 2
    }

    /// <summary>Named points of a building model (world positions are read from these transforms).</summary>
    public struct BuildingPoints
    {
        /// <summary>Workshop: middle of the exit at foot height, forward out of the exit. Null for other kinds.</summary>
        public Transform Exit;
        /// <summary>Buffer and sorter: beam inlet; ball tank: where the pumps' hand-over beam ends. Null for other kinds.</summary>
        public Transform PortIn;
        /// <summary>Buffer, merger, pumps and ball tank: outlet that feeds linked chain hoppers; sorter: outlet A. Null for other kinds.</summary>
        public Transform PortOut;
        /// <summary>Sorter: outlets B and C (#238); stores: further outlets (#297). Null for other kinds.</summary>
        public Transform PortOutB, PortOutC, PortOutD;
        /// <summary>Status lamp renderer.</summary>
        public Renderer Lamp;
        /// <summary>Console the player operates the building at (Blender models); null for the primitive fallback.</summary>
        public Transform Console;
        /// <summary>Workshop: vehicle spot in the bay at floor height, forward out of the gate. Null for other kinds.</summary>
        public Transform Bay;
        /// <summary>Field teleporter: arrival point on the platform. Null for other kinds.</summary>
        public Transform Arrival;
        /// <summary>Hangar: launch point of the drones above the flight opening. Null for other kinds.</summary>
        public Transform Launch;
        /// <summary>The model brought its own colliders (walk-in hall, pipes): the registry adds no solid box then.</summary>
        public bool OwnColliders;
    }

    /// <summary>
    /// Models of the grid buildings: the Blender models of <see cref="BuildingModelSet"/> (Tools/Blender/buildings) when
    /// the library has them, otherwise placeholders from primitives in the style of the other field props (tests, old
    /// libraries). Origin = footprint centre at the foot, +z = front (operating side, console and lamp), +y = up.
    /// Blender models carry their own colliders (<see cref="BuildingPoints.OwnColliders"/>); for the fallback the
    /// registry adds one box per building. The same call builds the ghost template of the build preview and the icons.
    /// </summary>
    public static class BuildingModels
    {
        /// <summary>Prefix of the scene objects (test contract: <c>Gebäude:&lt;id&gt;</c>).</summary>
        public const string Prefix = "Gebäude:";
        public const string ExitName = "Ausgabe", PortInName = "Port_In", PortOutName = "Port_Out", LampName = "Statuslampe";
        /// <summary>Sorter outlets in Blender models (Port_Out_A … C); Port_Out counts as A.</summary>
        public const string PortOutAName = "Port_Out_A", PortOutBName = "Port_Out_B", PortOutCName = "Port_Out_C", PortOutDName = "Port_Out_D";
        public const string ConsoleName = "Bedienpult", BayName = "Bucht", ArrivalName = "Ankunft", LaunchName = "Start";
        /// <summary>Prefix of the level marks of a model ("Stufe1" … "Stufe3", shown up to the building's level).</summary>
        public const string LevelMarkPrefix = "Stufe";
        public const int LevelMarks = 3;
        /// <summary>Lowest collider height of a building, so the E ray at eye height always hits it.</summary>
        public const float MinColliderHeight = 3.5f;

        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly Color Console = new Color(.12f, .14f, .19f), Glow = new Color(.55f, .95f, .85f),
            Steel = new Color(.42f, .46f, .52f), Stripe = new Color(.98f, .78f, .18f);

        /// <summary>Lamp colours: green, amber, red.</summary>
        public static Color LampColor(BuildingLamp lamp) => lamp == BuildingLamp.Works ? new Color(.3f, .95f, .45f)
            : lamp == BuildingLamp.AtRisk ? new Color(1f, .72f, .2f) : new Color(.95f, .22f, .2f);

        /// <summary>Scene object name of a building of an entry (several of a type share it).</summary>
        public static string ObjectName(BuildingEntry entry) => Prefix + (entry != null ? entry.Id : "?");

        /// <summary>Main body height (metres) of a kind (the collider is at least <see cref="MinColliderHeight"/>).</summary>
        public static float BodyHeight(BuildingKind kind)
        {
            switch (kind)
            {
                // Top of the Blender models (Tools/Blender/buildings, BuildingModelTests): the rule volume and the
                // height limit use the same height the player sees.
                case BuildingKind.Workshop: return 5.4f;
                case BuildingKind.Survey: return 5.7f;
                case BuildingKind.Buffer: return 4.5f;
                case BuildingKind.Silo: return 9f;
                case BuildingKind.GreatStore: return 7.5f;
                case BuildingKind.CargoDock: return 6f;
                case BuildingKind.CollectorStation: return 4.2f;
                case BuildingKind.Teleporter: return 3.6f;
                case BuildingKind.Depot: return 4.8f;
                case BuildingKind.PumpHub: return 3.6f;
                case BuildingKind.Sorter: return 3.8f;
                case BuildingKind.Merger: return 3.2f;
                case BuildingKind.DroneSender:
                case BuildingKind.DroneReceiver: return 4.2f;
                case BuildingKind.Hangar: return 3.1f;
                // Tools/Blender/pumpen.
                case BuildingKind.ShorePump: return 3.4f;
                case BuildingKind.FloatPump: return 3.8f;
                case BuildingKind.SuctionTower: return 10.5f;
                case BuildingKind.BallTank: return 5.2f;
                // Tools/Blender/gebaeude g20–g29 (furniture).
                case BuildingKind.Bench: return .9f;
                case BuildingKind.Armchair: return 1f;
                case BuildingKind.Table: return .9f;
                case BuildingKind.PlantPot: return 1.15f;
                case BuildingKind.PlantTree: return 2.6f;
                case BuildingKind.FlowerBed: return .95f;
                case BuildingKind.Lamp: return 2.5f;
                case BuildingKind.Trampoline: return .5f;
                case BuildingKind.AirHockey: return 2.15f;
                case BuildingKind.Foosball: return 1.1f;
                default: return 3f;
            }
        }

        /// <summary>Model name of a kind in <see cref="BuildingModelSet"/>; null for kinds without a model.</summary>
        public static string ModelName(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Workshop: return "Building_Workshop";
                case BuildingKind.Survey: return "Building_Survey";
                case BuildingKind.Buffer: return "Building_Buffer";
                case BuildingKind.Silo: return "Building_Silo";
                case BuildingKind.GreatStore: return "Building_GreatStore";
                case BuildingKind.CargoDock: return "Building_CargoDock";
                case BuildingKind.CollectorStation: return "Building_CollectorStation";
                case BuildingKind.Teleporter: return "Building_Teleporter";
                case BuildingKind.Depot: return "Building_Depot";
                case BuildingKind.PumpHub: return "Building_PumpHub";
                case BuildingKind.Sorter: return "Building_Sorter";
                case BuildingKind.Hangar: return "Building_Hangar";
                case BuildingKind.ShorePump: return "Building_ShorePump";
                case BuildingKind.FloatPump: return "Building_FloatPump";
                case BuildingKind.SuctionTower: return "Building_SuctionTower";
                case BuildingKind.BallTank: return "Building_BallTank";
                case BuildingKind.Merger: return "Building_Merger";
                case BuildingKind.DroneSender: return "Building_DroneSender";
                case BuildingKind.DroneReceiver: return "Building_DroneReceiver";
                case BuildingKind.Bench: return "Building_Bench";
                case BuildingKind.Armchair: return "Building_Armchair";
                case BuildingKind.Table: return "Building_Table";
                case BuildingKind.PlantPot: return "Building_PlantPot";
                case BuildingKind.PlantTree: return "Building_PlantTree";
                case BuildingKind.FlowerBed: return "Building_FlowerBed";
                case BuildingKind.Lamp: return "Building_Lamp";
                case BuildingKind.Trampoline: return "Building_Trampoline";
                case BuildingKind.AirHockey: return "Building_AirHockey";
                case BuildingKind.Foosball: return "Building_Foosball";
                default: return null;
            }
        }

        /// <summary>
        /// Kinds whose Blender model is still to come: they are drawn from primitives until then (tests skip their model
        /// checks). None since phase 10 of the logistics plan (#307): silo, great store, cargo dock and collection station
        /// have their models (`Tools/Blender/gebaeude/g16`–`g19`).
        /// </summary>
        public static bool AwaitsModel(BuildingKind kind) => false;

        /// <summary>Height of the box collider of a kind.</summary>
        public static float ColliderHeight(BuildingKind kind) => Mathf.Max(MinColliderHeight, BodyHeight(kind));

        /// <summary>Size in metres (x width, y depth) of a kind's footprint.</summary>
        public static Vector2 Size(BuildingKind kind)
        {
            var entry = BuildingCatalog.Get(kind);
            return entry != null ? new Vector2(entry.Cells.x * SurfaceGrid.CellSize, entry.Cells.y * SurfaceGrid.CellSize) : Vector2.one * 4;
        }

        private static Color BodyColor(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Workshop: return new Color(.33f, .42f, .56f);
                case BuildingKind.Survey: return new Color(.22f, .62f, .62f);
                case BuildingKind.Buffer: return new Color(.52f, .36f, .8f);
                case BuildingKind.Silo: return new Color(.62f, .5f, .84f);
                case BuildingKind.GreatStore: return new Color(.42f, .32f, .7f);
                case BuildingKind.CargoDock: return new Color(.86f, .62f, .2f);
                case BuildingKind.CollectorStation: return new Color(.34f, .74f, .9f);
                case BuildingKind.Teleporter: return new Color(.2f, .55f, .78f);
                case BuildingKind.Depot: return new Color(.88f, .56f, .2f);
                case BuildingKind.PumpHub: return new Color(.25f, .5f, .88f);
                case BuildingKind.Sorter: return new Color(.38f, .8f, .64f);
                case BuildingKind.Merger: return new Color(.36f, .7f, .86f);
                case BuildingKind.DroneSender: return new Color(.92f, .56f, .2f);
                case BuildingKind.DroneReceiver: return new Color(.3f, .72f, .52f);
                case BuildingKind.Hangar: return new Color(.5f, .55f, .66f);
                case BuildingKind.ShorePump: return new Color(.98f, .6f, .16f);
                case BuildingKind.FloatPump: return new Color(.95f, .78f, .2f);
                case BuildingKind.SuctionTower: return new Color(.82f, .4f, .16f);
                case BuildingKind.BallTank: return new Color(.3f, .58f, .9f);
                default: return Steel;
            }
        }

        /// <summary>
        /// Builds the model of <paramref name="kind"/> at <paramref name="level"/> under <paramref name="parent"/> and
        /// returns its root (origin footprint centre at the foot, +z front). Named points get
        /// <paramref name="pointPrefix"/> before their names (scene: <c>Gebäude:&lt;id&gt;.</c>; ghost: empty).
        /// </summary>
        public static Transform Build(BuildingKind kind, int level, Transform parent, Material finish, ModelLibrary models,
            string pointPrefix, out BuildingPoints points) =>
            Build(kind, level, parent, finish, models, pointPrefix, false, out points);

        /// <summary>
        /// As above. With <paramref name="colliders"/> a Blender model keeps its collider proxies (scene objects);
        /// without, they are removed (ghost, icon). The primitive fallback never has colliders.
        /// </summary>
        public static Transform Build(BuildingKind kind, int level, Transform parent, Material finish, ModelLibrary models,
            string pointPrefix, bool colliders, out BuildingPoints points)
        {
            points = default;
            var root = new GameObject("Modell").transform;
            root.SetParent(parent, false);
            var set = models ? models.Buildings : null;
            var authored = set ? set.Spawn(ModelName(kind), root, finish, colliders) : null;
            if (authored)
            {
                authored.localPosition = Vector3.zero;
                authored.localRotation = Quaternion.identity;
                var lampPart = ModelLibrary.Find(authored, LampName);
                points.Lamp = lampPart ? lampPart.GetComponent<Renderer>() : null;
                for (int i = 0; i < LevelMarks; i++)
                {
                    var mark = ModelLibrary.Find(authored, LevelMarkPrefix + (i + 1));
                    if (mark) mark.gameObject.SetActive(i <= level);
                }
                points.Exit = Socket(authored, ExitName, pointPrefix, Quaternion.LookRotation(Vector3.left, Vector3.up));
                points.Bay = Socket(authored, BayName, pointPrefix, Quaternion.LookRotation(Vector3.left, Vector3.up));
                points.PortIn = Socket(authored, PortInName, pointPrefix, Quaternion.identity);
                points.PortOut = Socket(authored, PortOutName, pointPrefix, Quaternion.LookRotation(Vector3.right, Vector3.up));
                points.Console = Socket(authored, ConsoleName, pointPrefix, Quaternion.identity);
                points.Arrival = Socket(authored, ArrivalName, pointPrefix, Quaternion.identity);
                points.Launch = Socket(authored, LaunchName, pointPrefix, Quaternion.identity);
                points.OwnColliders = colliders && authored.GetComponentInChildren<Collider>(true);
                if (kind == BuildingKind.Sorter)
                {
                    points.PortOut = Socket(authored, PortOutAName, pointPrefix, Quaternion.LookRotation(Vector3.left, Vector3.up)) ?? points.PortOut;
                    points.PortOutB = Socket(authored, PortOutBName, pointPrefix, Quaternion.LookRotation(Vector3.back, Vector3.up));
                    points.PortOutC = Socket(authored, PortOutCName, pointPrefix, Quaternion.LookRotation(Vector3.right, Vector3.up));
                }
                // The Blender model of the buffer store has one outlet; its second one comes with level 2.
                if (kind == BuildingKind.Buffer && level > 0) OutletStub(root, 1, new Vector3(-Size(kind).x * .5f + .3f, 1f, 0), finish);
                AddLogisticsPorts(root, kind, pointPrefix, ref points);
                return root;
            }
            Vector2 size = Size(kind);
            float w = size.x, d = size.y, h = BodyHeight(kind);
            Color body = BodyColor(kind);
            switch (kind)
            {
                case BuildingKind.Workshop:
                    FieldProps.Part(root, "Halle", PrimitiveType.Cube, new Vector3(0, h * .5f, 0), new Vector3(w - .3f, h, d - .3f), body, finish);
                    FieldProps.Part(root, "Dach", PrimitiveType.Cube, new Vector3(0, h + .15f, 0), new Vector3(w, .3f, d), Steel, finish);
                    // The exit gate on the left side (−x), where vehicles leave.
                    FieldProps.Part(root, "Tor", PrimitiveType.Cube, new Vector3(-w * .5f + .1f, 1.9f, 0), new Vector3(.12f, 3.8f, 5.6f), Console, finish);
                    FieldProps.Part(root, "Torbalken", PrimitiveType.Cube, new Vector3(-w * .5f + .08f, 3.95f, 0), new Vector3(.16f, .3f, 5.8f), Stripe, finish);
                    break;
                case BuildingKind.Survey:
                    FieldProps.Part(root, "Sockel", PrimitiveType.Cube, new Vector3(0, h * .5f, 0), new Vector3(w * .8f, h, d * .8f), body, finish);
                    FieldProps.Part(root, "Mast", PrimitiveType.Cylinder, new Vector3(0, h + 1.5f, -.4f), new Vector3(.25f, 1.5f, .25f), Steel, finish);
                    FieldProps.Part(root, "Schüssel", PrimitiveType.Sphere, new Vector3(0, h + 3.1f, -.4f), new Vector3(1.7f, .45f, 1.7f), new Color(.85f, .88f, .9f), finish);
                    break;
                case BuildingKind.Buffer:
                    FieldProps.Part(root, "Silo", PrimitiveType.Cylinder, new Vector3(0, h * .5f, 0), new Vector3(w * .85f, h * .5f, d * .85f), body, finish);
                    FieldProps.Part(root, "Kuppel", PrimitiveType.Sphere, new Vector3(0, h, 0), new Vector3(w * .85f, 1.2f, d * .85f), body * .85f, finish);
                    FieldProps.Part(root, "Trichter", PrimitiveType.Cylinder, new Vector3(0, h + .7f, -d * .2f), new Vector3(.9f, .35f, .9f), Steel, finish);
                    FieldProps.Part(root, "Auslass", PrimitiveType.Cube, new Vector3(w * .45f, 1f, 0), new Vector3(.5f, .6f, .9f), Steel, finish);
                    break;
                case BuildingKind.Silo:
                    // A tall drum on a ring foot, level bands around it (one per level), the intake hood on top.
                    FieldProps.Part(root, "Fuß", PrimitiveType.Cylinder, new Vector3(0, .5f, 0), new Vector3(w * .92f, .5f, d * .92f), Steel, finish);
                    FieldProps.Part(root, "Trommel", PrimitiveType.Cylinder, new Vector3(0, h * .5f, 0), new Vector3(w * .78f, h * .5f - .7f, d * .78f), body, finish);
                    for (int band = 0; band < LevelMarks; band++)
                        FieldProps.Part(root, "Ring", PrimitiveType.Cylinder, new Vector3(0, 2.2f + band * 2.2f, 0), new Vector3(w * .82f, .12f, d * .82f), band <= level ? Glow : Steel, finish);
                    FieldProps.Part(root, "Haube", PrimitiveType.Cylinder, new Vector3(0, h - .5f, 0), new Vector3(w * .4f, .4f, d * .4f), Steel, finish);
                    break;
                case BuildingKind.GreatStore:
                    // Four linked drums under one roof ring on a wide plinth.
                    FieldProps.Part(root, "Sockel", PrimitiveType.Cube, new Vector3(0, .6f, 0), new Vector3(w * .94f, 1.2f, d * .94f), Steel, finish);
                    for (int drum = 0; drum < 4; drum++)
                        FieldProps.Part(root, "Trommel", PrimitiveType.Cylinder,
                            new Vector3((drum & 1) == 0 ? -w * .22f : w * .22f, 1.2f + (h - 2) * .5f, (drum & 2) == 0 ? -d * .22f : d * .22f),
                            new Vector3(w * .4f, (h - 2) * .5f, d * .4f), body, finish);
                    for (int side = 0; side < 4; side++)
                    {
                        bool across = side < 2;
                        float offset = (side & 1) == 0 ? -1 : 1;
                        FieldProps.Part(root, "Steg", PrimitiveType.Cube, across ? new Vector3(0, h - 1, offset * d * .22f) : new Vector3(offset * w * .22f, h - 1, 0),
                            across ? new Vector3(w * .5f, .3f, .7f) : new Vector3(.7f, .3f, d * .5f), Steel, finish);
                    }
                    FieldProps.Part(root, "Verteiler", PrimitiveType.Cylinder, new Vector3(0, h - .6f, 0), new Vector3(1.6f, .5f, 1.6f), level > 0 ? Glow : Steel, finish);
                    break;
                case BuildingKind.CollectorStation:
                    // A low hangar with a landing deck on its roof, a mast with a beacon and the store drum beside it.
                    FieldProps.Part(root, "Halle", PrimitiveType.Cube, new Vector3(0, (h - .6f) * .5f, 0), new Vector3(w * .86f, h - .6f, d * .86f), body, finish);
                    FieldProps.Part(root, "Deck", PrimitiveType.Cylinder, new Vector3(0, h - .45f, 0), new Vector3(w * .7f, .15f, d * .7f), Console, finish);
                    FieldProps.Part(root, "Ring", PrimitiveType.Cylinder, new Vector3(0, h - .32f, 0), new Vector3(w * .5f, .02f, d * .5f), Glow, finish);
                    FieldProps.Part(root, "Mast", PrimitiveType.Cube, new Vector3(w * .38f, h - .6f, d * .38f), new Vector3(.2f, .8f, .2f), Steel, finish);
                    for (int mark = 0; mark < LevelMarks; mark++)
                        FieldProps.Part(root, "Lampe", PrimitiveType.Cube, new Vector3(w * .44f, .8f + mark * .5f, -d * .3f), new Vector3(.1f, .3f, .3f), mark <= level ? Glow : Steel, finish);
                    break;
                case BuildingKind.CargoDock:
                    // A loading hall, its buffer drum on the roof and a loading arm at the pad side (left); level lamps on the front.
                    FieldProps.Part(root, "Halle", PrimitiveType.Cube, new Vector3(w * .1f, h * .35f, 0), new Vector3(w * .7f, h * .7f, d * .9f), body, finish);
                    FieldProps.Part(root, "Puffer", PrimitiveType.Cylinder, new Vector3(w * .18f, h * .7f + .6f, 0), new Vector3(w * .4f, .6f, d * .4f), Steel, finish);
                    for (int side = -1; side <= 1; side += 2)
                        FieldProps.Part(root, "Stütze", PrimitiveType.Cube, new Vector3(-w * .4f, h * .5f, side * d * .4f), new Vector3(.4f, h, .4f), Steel, finish);
                    FieldProps.Part(root, "Brücke", PrimitiveType.Cube, new Vector3(-w * .3f, h - .3f, 0), new Vector3(w * .38f, .5f, d * .9f), body * .85f, finish);
                    FieldProps.Part(root, "Rüssel", PrimitiveType.Cylinder, new Vector3(-w * .42f, h - 1.6f, 0), new Vector3(.8f, 1.1f, .8f), Steel, finish);
                    for (int mark = 0; mark < LevelMarks; mark++)
                        FieldProps.Part(root, "Lampe", PrimitiveType.Cube, new Vector3(w * .46f, 1.2f + mark * .6f, d * .3f), new Vector3(.1f, .35f, .35f), mark <= level ? Glow : Steel, finish);
                    break;
                case BuildingKind.Teleporter:
                    FieldProps.Part(root, "Plattform", PrimitiveType.Cylinder, new Vector3(0, .15f, 0), new Vector3(w * .9f, .15f, d * .9f), Console, finish);
                    FieldProps.Part(root, "Feld", PrimitiveType.Cylinder, new Vector3(0, .32f, 0), new Vector3(w * .6f, .02f, d * .6f), Glow, finish);
                    for (int side = -1; side <= 1; side += 2)
                        FieldProps.Part(root, "Säule", PrimitiveType.Cube, new Vector3(side * w * .4f, h * .5f, -d * .3f), new Vector3(.35f, h, .35f), body, finish);
                    FieldProps.Part(root, "Bogen", PrimitiveType.Cube, new Vector3(0, h, -d * .3f), new Vector3(w * .85f, .35f, .4f), body, finish);
                    break;
                case BuildingKind.Depot:
                    FieldProps.Part(root, "Garage", PrimitiveType.Cube, new Vector3(0, h * .5f, 0), new Vector3(w * .95f, h, d * .95f), body, finish);
                    FieldProps.Part(root, "Rolltor", PrimitiveType.Cube, new Vector3(w * .15f, h * .4f, d * .475f + .03f), new Vector3(w * .5f, h * .75f, .08f), Steel, finish);
                    FieldProps.Part(root, "Warnstreifen", PrimitiveType.Cube, new Vector3(0, h - .3f, d * .475f + .05f), new Vector3(w * .9f, .25f, .06f), Stripe, finish);
                    break;
                case BuildingKind.PumpHub:
                    FieldProps.Part(root, "Kessel", PrimitiveType.Cylinder, new Vector3(0, h * .5f, -d * .1f), new Vector3(w * .7f, h * .5f, d * .7f), body, finish);
                    var pipe = FieldProps.Part(root, "Rohr", PrimitiveType.Cylinder, new Vector3(0, 1.1f, 0), new Vector3(.35f, w * .5f, .35f), Steel, finish);
                    pipe.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    FieldProps.Part(root, "Ventil", PrimitiveType.Sphere, new Vector3(0, h + .2f, -d * .1f), new Vector3(.8f, .5f, .8f), Steel, finish);
                    break;
                case BuildingKind.Sorter:
                    var shell = new GameObject("Sortierer").transform;
                    shell.SetParent(root, false);
                    if (!Machines.MachineModels.SpawnFitted(models, GameModel.MaterialSorter, shell, finish, new Vector3(w * .9f, h, d * .9f), out _))
                    {
                        FieldProps.Part(shell, "Gehäuse", PrimitiveType.Cube, new Vector3(0, h * .5f, 0), new Vector3(w * .85f, h, d * .85f), body, finish);
                        for (int chute = -1; chute <= 1; chute++)
                            FieldProps.Part(shell, "Rutsche", PrimitiveType.Cube, new Vector3(chute * w * .28f, .7f, d * .44f),
                                new Vector3(w * .22f, .5f, .4f), chute < 0 ? new Color(.7f, .5f, .3f) : chute == 0 ? new Color(.6f, .6f, .65f) : new Color(.85f, .7f, .25f), finish);
                    }
                    FieldProps.Part(root, "Einlass", PrimitiveType.Cylinder, new Vector3(0, h + .3f, -d * .2f), new Vector3(1f, .3f, 1f), Steel, finish);
                    // Three outlet stubs A (left), B (back), C (right) in the colours of the sorter screen.
                    FieldProps.Part(root, "Auslass A", PrimitiveType.Cylinder, new Vector3(-w * .5f + .3f, 1f, 0), new Vector3(.5f, .25f, .5f), OutletColor(0), finish)
                        .transform.localRotation = Quaternion.Euler(0, 0, 90);
                    FieldProps.Part(root, "Auslass B", PrimitiveType.Cylinder, new Vector3(0, 1f, -d * .5f + .3f), new Vector3(.5f, .25f, .5f), OutletColor(1), finish)
                        .transform.localRotation = Quaternion.Euler(90, 0, 0);
                    FieldProps.Part(root, "Auslass C", PrimitiveType.Cylinder, new Vector3(w * .5f - .3f, 1f, 0), new Vector3(.5f, .25f, .5f), OutletColor(2), finish)
                        .transform.localRotation = Quaternion.Euler(0, 0, 90);
                    break;
                case BuildingKind.DroneSender:
                case BuildingKind.DroneReceiver:
                {
                    // Station body with a landing pad on its roof and a beacon mast (#240); the lamp sits below the pad.
                    float roof = h - 1.1f;
                    FieldProps.Part(root, "Halle", PrimitiveType.Cube, new Vector3(0, roof * .5f, 0), new Vector3(w * .8f, roof, d * .8f), body, finish);
                    FieldProps.Part(root, "Landeplatz", PrimitiveType.Cylinder, new Vector3(0, roof + .08f, 0), new Vector3(w * .7f, .08f, d * .7f), Steel, finish);
                    FieldProps.Part(root, "Landekreis", PrimitiveType.Cylinder, new Vector3(0, roof + .17f, 0), new Vector3(w * .4f, .02f, d * .4f), Glow, finish);
                    FieldProps.Part(root, "Leuchtfeuer", PrimitiveType.Cylinder, new Vector3(w * .38f, roof + .6f, -d * .38f), new Vector3(.12f, .6f, .12f), Steel, finish);
                    FieldProps.Part(root, kind == BuildingKind.DroneSender ? "Einlass" : "Auslass", PrimitiveType.Cylinder,
                        new Vector3(-w * .5f + .3f, 1f, 0), new Vector3(.5f, .25f, .5f), Steel, finish).transform.localRotation = Quaternion.Euler(0, 0, 90);
                    break;
                }
                case BuildingKind.Merger:
                    // Funnel body with four intake rings on top and one outlet on the right.
                    FieldProps.Part(root, "Sockel", PrimitiveType.Cube, new Vector3(0, .5f, 0), new Vector3(w * .85f, 1f, d * .85f), Steel, finish);
                    // The status lamp sits above the body: everything else stays below h − 0.7 m.
                    float top = h - .7f;
                    FieldProps.Part(root, "Trommel", PrimitiveType.Cylinder, new Vector3(0, (1 + top) * .5f, 0), new Vector3(w * .6f, (top - 1) * .5f, d * .6f), body, finish);
                    for (int ring = 0; ring < MergerRules.MaxInputs; ring++)
                    {
                        float angle = ring * Mathf.PI * .5f + Mathf.PI * .25f;
                        FieldProps.Part(root, "Einlassring", PrimitiveType.Cylinder, new Vector3(Mathf.Cos(angle) * w * .22f, top + .04f, Mathf.Sin(angle) * d * .22f),
                            new Vector3(.55f, .08f, .55f), Glow, finish);
                    }
                    FieldProps.Part(root, "Auslass", PrimitiveType.Cylinder, new Vector3(w * .5f - .3f, 1f, 0), new Vector3(.5f, .25f, .5f), Steel, finish)
                        .transform.localRotation = Quaternion.Euler(0, 0, 90);
                    break;
                case BuildingKind.Hangar:
                    FieldProps.Part(root, "Sockel", PrimitiveType.Cube, new Vector3(0, h * .5f, 0), new Vector3(w * .95f, h, d * .95f), body, finish);
                    FieldProps.Part(root, "Kuppel", PrimitiveType.Sphere, new Vector3(0, h, 0), new Vector3(w * .9f, 3.2f, d * .9f), body * 1.1f, finish);
                    FieldProps.Part(root, "Landelicht", PrimitiveType.Sphere, new Vector3(0, h + 1.65f, 0), Vector3.one * .4f, Glow, finish);
                    break;
                case BuildingKind.ShorePump:
                    FieldProps.Part(root, "Sockelplatte", PrimitiveType.Cube, new Vector3(0, .1f, 0), new Vector3(w * .95f, .2f, d * .95f), Console, finish);
                    FieldProps.Part(root, "Gehäuse", PrimitiveType.Cylinder, new Vector3(.6f, 1f, -.3f), new Vector3(1.3f, .8f, 1.3f), body, finish);
                    FieldProps.Part(root, "Glastank", PrimitiveType.Sphere, new Vector3(-.9f, 1.4f, -.3f), Vector3.one * 1.7f, new Color(.75f, .9f, 1f, .35f), finish);
                    var intake = FieldProps.Part(root, "Saugrohr", PrimitiveType.Cylinder, new Vector3(.6f, .8f, -d * .5f - .4f), new Vector3(.3f, 1.1f, .3f), Steel, finish);
                    intake.transform.localRotation = Quaternion.Euler(-65, 0, 0);
                    break;
                case BuildingKind.FloatPump:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var pontoon = FieldProps.Part(root, "Ponton", PrimitiveType.Cylinder, new Vector3(side * w * .36f, .45f, 0), new Vector3(1.1f, d * .46f, 1.1f), body, finish);
                        pontoon.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    }
                    FieldProps.Part(root, "Deck", PrimitiveType.Cube, new Vector3(0, 1.05f, 0), new Vector3(w * .92f, .2f, d * .92f), Console, finish);
                    FieldProps.Part(root, "Turbine", PrimitiveType.Cylinder, new Vector3(0, 1.9f, -.4f), new Vector3(1.6f, .8f, 1.6f), Steel, finish);
                    FieldProps.Part(root, "Glastank", PrimitiveType.Sphere, new Vector3(-1.4f, 2.1f, 1f), Vector3.one * 1.8f, new Color(.75f, .9f, 1f, .35f), finish);
                    break;
                case BuildingKind.SuctionTower:
                    FieldProps.Part(root, "Maschinenhaus", PrimitiveType.Cube, new Vector3(0, 1.6f, .4f), new Vector3(w * .8f, 3.2f, d * .6f), body, finish);
                    FieldProps.Part(root, "Turm", PrimitiveType.Cylinder, new Vector3(0, h * .5f, -d * .22f), new Vector3(1.6f, h * .5f, 1.6f), Steel, finish);
                    var boom = FieldProps.Part(root, "Ausleger", PrimitiveType.Cube, new Vector3(0, h - .6f, -d * .5f - 1.6f), new Vector3(.7f, .7f, 6f), body, finish);
                    boom.transform.localRotation = Quaternion.Euler(12, 0, 0);
                    FieldProps.Part(root, "Kessel", PrimitiveType.Sphere, new Vector3(-w * .28f, 4.1f, .6f), Vector3.one * 2.2f, new Color(.75f, .9f, 1f, .35f), finish);
                    break;
                case BuildingKind.BallTank:
                    for (int leg = 0; leg < 4; leg++)
                        FieldProps.Part(root, "Bein", PrimitiveType.Cube, new Vector3((leg & 1) == 0 ? -1.2f : 1.2f, .9f, (leg & 2) == 0 ? -1.2f : 1.2f), new Vector3(.25f, 1.8f, .25f), Steel, finish);
                    FieldProps.Part(root, "Kugel", PrimitiveType.Sphere, new Vector3(0, 2.9f, 0), Vector3.one * 3.6f, new Color(.7f, .88f, 1f, .4f), finish);
                    FieldProps.Part(root, "Ring", PrimitiveType.Cylinder, new Vector3(0, 2.9f, 0), new Vector3(3.75f, .12f, 3.75f), body, finish);
                    break;
                default:
                    FieldProps.Part(root, "Körper", PrimitiveType.Cube, new Vector3(0, h * .5f, 0), new Vector3(w * .9f, h, d * .9f), body, finish);
                    break;
            }

            // Operating side: a console in the middle of the front edge, level marks above it, the status lamp on top (its top at the
            // body height the collider and the rules assume).
            float front = d * .5f;
            FieldProps.Part(root, "Bedienpult", PrimitiveType.Cube, new Vector3(0, 1.1f, front - .1f), new Vector3(Mathf.Min(1.6f, w * .4f), 1f, .3f), Console, finish);
            if (!points.Console) points.Console = Point(root, pointPrefix + ConsoleName, new Vector3(0, 1.1f, front + .1f), Quaternion.identity);
            FieldProps.Part(root, "Anzeige", PrimitiveType.Cube, new Vector3(0, 1.3f, front + .06f), new Vector3(Mathf.Min(1.2f, w * .3f), .35f, .04f), Glow, finish);
            for (int i = 0; i <= level && i < 3; i++)
                FieldProps.Part(root, "Stufe", PrimitiveType.Cube, new Vector3((i - 1) * .35f, 1.85f, front - .05f), new Vector3(.25f, .12f, .12f), Stripe, finish);
            var lamp = FieldProps.Part(root, LampName, PrimitiveType.Sphere, new Vector3(w * .5f - .45f, Mathf.Max(h - .25f, 2.2f), front - .45f),
                Vector3.one * .5f, LampColor(BuildingLamp.Works), finish);
            points.Lamp = lamp.GetComponent<Renderer>();

            if (kind == BuildingKind.Workshop)
            {
                // Middle of the exit (WorkshopLayout: ExitDepth cells outward from the left side, centred on the depth).
                float outward = WorkshopLayout.ExitDepth * SurfaceGrid.CellSize * .5f;
                points.Exit = Point(root, pointPrefix + ExitName, new Vector3(-(w * .5f + outward), 0, 0),
                    Quaternion.LookRotation(Vector3.left, Vector3.up));
            }
            if (kind == BuildingKind.Silo || kind == BuildingKind.GreatStore)
                for (int o = 0; o < StorageRules.Outputs(kind, level); o++)
                {
                    Vector3 at = StoreOutlet(kind, o);
                    OutletStub(root, o, new Vector3(at.x - Mathf.Sign(at.x) * .55f, at.y, at.z), finish);
                }
            if (kind == BuildingKind.Buffer || kind == BuildingKind.Sorter)
                points.PortIn = Point(root, pointPrefix + PortInName, new Vector3(0, h + .8f, -d * .2f), Quaternion.identity);
            AddLogisticsPorts(root, kind, pointPrefix, ref points);
            if (kind == BuildingKind.Buffer)
                points.PortOut = Point(root, pointPrefix + PortOutName, new Vector3(w * .5f + .3f, 1f, 0), Quaternion.LookRotation(Vector3.right, Vector3.up));
            if (PumpRules.HoldsWater(kind))
                points.PortOut = Point(root, pointPrefix + PortOutName, new Vector3(w * .5f + .3f, 1.2f, 0), Quaternion.LookRotation(Vector3.right, Vector3.up));
            if (kind == BuildingKind.BallTank)
                points.PortIn = Point(root, pointPrefix + PortInName, new Vector3(0, h + .3f, 0), Quaternion.identity);
            return root;
        }

        /// <summary>Colour of sorter outlet A/B/C (model stubs, sorter screen, link preview).</summary>
        public static Color OutletColor(int outlet) => outlet == 0 ? new Color(.98f, .6f, .16f) : outlet == 1 ? new Color(.38f, .84f, .68f)
            : outlet == 2 ? new Color(.55f, .62f, 1f) : new Color(1f, .82f, .3f);

        /// <summary>Visible stub of an outlet on the left or right side, in the colour of its row in the window.</summary>
        private static void OutletStub(Transform root, int outlet, Vector3 at, Material finish) =>
            FieldProps.Part(root, "Auslass " + (char)('A' + outlet), PrimitiveType.Cylinder, at, new Vector3(.5f, .25f, .5f), OutletColor(outlet), finish)
                .transform.localRotation = Quaternion.Euler(0, 0, 90);

        /// <summary>
        /// Ports a model lacks (old Blender models, primitives): merger inlet and outlet, sorter outlets A (left), B (back) and
        /// C (right) at the body's sides, 1 m above the foot.
        /// </summary>
        private static void AddLogisticsPorts(Transform root, BuildingKind kind, string pointPrefix, ref BuildingPoints points)
        {
            Vector2 size = Size(kind);
            float w = size.x, d = size.y, h = BodyHeight(kind);
            if (kind == BuildingKind.CollectorStation)
            {
                // Pad on the roof, outlets A right and B left.
                if (!points.Launch) points.Launch = Point(root, pointPrefix + LaunchName, new Vector3(0, h - .3f, 0), Quaternion.identity);
                if (!points.PortOut)
                    points.PortOut = Point(root, pointPrefix + PortOutAName, new Vector3(w * .5f + .3f, 1f, 0), Quaternion.LookRotation(Vector3.right, Vector3.up));
                if (!points.PortOutB)
                    points.PortOutB = Point(root, pointPrefix + PortOutBName, new Vector3(-w * .5f - .3f, 1f, 0), Quaternion.LookRotation(Vector3.left, Vector3.up));
                return;
            }
            if (kind == BuildingKind.DroneSender || kind == BuildingKind.DroneReceiver)
            {
                // Landing pad on the roof, the chain connection on the left side.
                if (!points.Launch) points.Launch = Point(root, pointPrefix + LaunchName, new Vector3(0, h - .9f, 0), Quaternion.identity);
                if (kind == BuildingKind.DroneSender && !points.PortIn)
                    points.PortIn = Point(root, pointPrefix + PortInName, new Vector3(-w * .5f - .3f, 1.4f, 0), Quaternion.identity);
                if (kind == BuildingKind.DroneReceiver && !points.PortOut)
                    points.PortOut = Point(root, pointPrefix + PortOutName, new Vector3(-w * .5f - .3f, 1f, 0), Quaternion.LookRotation(Vector3.left, Vector3.up));
                return;
            }
            if (StorageRules.IsStore(kind))
            {
                if (!points.PortIn) points.PortIn = Point(root, pointPrefix + PortInName, new Vector3(0, h + .4f, 0), Quaternion.identity);
                if (!points.PortOut) points.PortOut = Point(root, pointPrefix + PortOutAName, StoreOutlet(kind, 0), Quaternion.LookRotation(Vector3.right, Vector3.up));
                points.PortOutB = StorePoint(root, kind, 1, pointPrefix + PortOutBName);
                points.PortOutC = StorePoint(root, kind, 2, pointPrefix + PortOutCName);
                points.PortOutD = StorePoint(root, kind, 3, pointPrefix + PortOutDName);
                return;
            }
            if (kind == BuildingKind.CargoDock)
            {
                // Inlet on the roof, outlets A and B on the right side, C at the back: the left side is the pad.
                if (!points.PortIn) points.PortIn = Point(root, pointPrefix + PortInName, new Vector3(w * .18f, h + .4f, 0), Quaternion.identity);
                if (!points.PortOut)
                    points.PortOut = Point(root, pointPrefix + PortOutAName, new Vector3(w * .5f + .3f, 1f, d * .25f), Quaternion.LookRotation(Vector3.right, Vector3.up));
                if (!points.PortOutB)
                    points.PortOutB = Point(root, pointPrefix + PortOutBName, new Vector3(w * .5f + .3f, 1f, -d * .25f), Quaternion.LookRotation(Vector3.right, Vector3.up));
                if (!points.PortOutC)
                    points.PortOutC = Point(root, pointPrefix + PortOutCName, new Vector3(0, 1f, -d * .5f - .3f), Quaternion.LookRotation(Vector3.back, Vector3.up));
                return;
            }
            if (kind != BuildingKind.Sorter && kind != BuildingKind.Merger) return;
            if (!points.PortIn) points.PortIn = Point(root, pointPrefix + PortInName, new Vector3(0, h + .8f, 0), Quaternion.identity);
            if (kind == BuildingKind.Merger)
            {
                if (!points.PortOut)
                    points.PortOut = Point(root, pointPrefix + PortOutName, new Vector3(w * .5f + .3f, 1f, 0), Quaternion.LookRotation(Vector3.right, Vector3.up));
                return;
            }
            if (!points.PortOut)
                points.PortOut = Point(root, pointPrefix + PortOutAName, new Vector3(-w * .5f - .3f, 1f, 0), Quaternion.LookRotation(Vector3.left, Vector3.up));
            if (!points.PortOutB)
                points.PortOutB = Point(root, pointPrefix + PortOutBName, new Vector3(0, 1f, -d * .5f - .3f), Quaternion.LookRotation(Vector3.back, Vector3.up));
            if (!points.PortOutC)
                points.PortOutC = Point(root, pointPrefix + PortOutCName, new Vector3(w * .5f + .3f, 1f, 0), Quaternion.LookRotation(Vector3.right, Vector3.up));
        }

        /// <summary>Outlet of a store at its sides, 1 m above the foot: A right, B left; the industrial store has two on each side.</summary>
        private static Vector3 StoreOutlet(BuildingKind kind, int outlet)
        {
            Vector2 size = Size(kind);
            float side = (outlet & 1) == 0 ? 1 : -1;
            float along = kind != BuildingKind.GreatStore ? 0 : outlet < 2 ? size.y * .25f : -size.y * .25f;
            return new Vector3(side * (size.x * .5f + .3f), 1f, along);
        }

        private static Transform StorePoint(Transform root, BuildingKind kind, int outlet, string name) => outlet >= StorageRules.Outputs(kind, 1) ? null
            : Point(root, name, StoreOutlet(kind, outlet), Quaternion.LookRotation((outlet & 1) == 0 ? Vector3.right : Vector3.left, Vector3.up));

        /// <summary>Sets the lamp colour (property block, no material instance).</summary>
        public static void SetLamp(Renderer lamp, BuildingLamp state, MaterialPropertyBlock block)
        {
            if (!lamp || block == null) return;
            lamp.GetPropertyBlock(block);
            block.SetColor(TintId, LampColor(state));
            lamp.SetPropertyBlock(block);
        }

        /// <summary>Named point of a Blender model: renamed with the scene prefix, rotation set in model space. Null if missing.</summary>
        private static Transform Socket(Transform model, string name, string pointPrefix, Quaternion rotation)
        {
            var point = ModelLibrary.Find(model, name);
            if (!point) return null;
            point.name = pointPrefix + name;
            point.rotation = model.rotation * rotation;
            return point;
        }

        private static Transform Point(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = position;
            point.localRotation = rotation;
            return point;
        }
    }
}
