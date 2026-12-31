using System;
using System.IO;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Vehicles
{
    /// <summary>Drivable vehicles. Values are save and network data: append only.</summary>
    public enum VehicleKind
    {
        HoverBike = 0,
        HoverHauler = 1,
        /// <summary>Giant tunnel borer (model DrillTank): bores an 8-m tube along its pitched heading.</summary>
        GiantDrill = 2,
        /// <summary>Bucket-wheel strip excavator: cuts benches down to a fixed working level while its wheel slews.</summary>
        BucketWheel = 3,
        /// <summary>Alien drift collector: fast glider with a cargo hold that gathers full backpacks nearby.</summary>
        DriftCollector = 4,
        /// <summary>Alien crystal crawler: six-legged walker that dissolves a wide swath ahead.</summary>
        CrystalCrawler = 5,
        /// <summary>Endgame leviathan: swims freely through rock, its maw sends everything it swallows straight to orbit.</summary>
        Leviathan = 6
    }

    /// <summary>How a vehicle digs; hover vehicles do not (they only speed up the rider).</summary>
    public enum VehicleDig { None, Tunnel, Strip, Field, Maw }

    /// <summary>
    /// A vehicle type as bought (stage 0). What changes with the upgrade stages (hold, speeds, cut, hardness, slew,
    /// transfer) comes from <see cref="VehicleUpgrades"/>; the level-dependent members here read that table.
    /// </summary>
    public readonly struct VehicleSpec
    {
        private readonly string name, description;
        /// <summary>Display name in the current language (authored in German).</summary>
        public string Name => UI.Localization.Data(name);
        public string Description => UI.Localization.Data(description);
        public readonly int Price, RequiredContracts;
        /// <summary>Walking speed factor while riding (hover vehicles, stage 0; see <see cref="VehicleBay.SpeedFactor"/>).</summary>
        public readonly float SpeedFactor;
        public readonly GameModel Model;
        /// <summary>Heavy vehicles: how they dig, cargo hold, body size (x width, y height, z length), speeds and cut radius.</summary>
        public readonly VehicleDig Dig;
        public readonly int CargoCubicMetres;
        public readonly Vector3 Size;
        public readonly float DriveSpeed, DigSpeed, CutRadius;
        /// <summary>Alien vehicles: delivery threshold before it is sold (a threshold, nothing is used up).</summary>
        public readonly MaterialId DeliveredMaterial;
        public readonly int DeliveredCubicMetres;
        /// <summary>Drift collector: full backpacks within this distance empty into the hold (m), 0 for other vehicles.</summary>
        public readonly float CollectRange;
        /// <summary>Type of this entry (index into the upgrade table).</summary>
        public readonly VehicleKind Kind;
        /// <summary>Track footprint (x gauge, y length, m) where it differs from the body; zero = the body's base.</summary>
        public readonly Vector2 Tracks;
        /// <summary>Highest step the tracks drive up (m); 0 = the driver's default.</summary>
        public readonly float Climb;

        public VehicleSpec(string name, string description, int price, int requiredContracts, float speedFactor, GameModel model)
            : this(name, description, price, requiredContracts, speedFactor, model, VehicleDig.None, 0, new Vector3(1.6f, 1.2f, 2.6f), 0, 0, 0) { }

        public VehicleSpec(string name, string description, int price, int requiredContracts, float speedFactor, GameModel model,
            VehicleDig dig, int cargoCubicMetres, Vector3 size, float driveSpeed, float digSpeed, float cutRadius,
            MaterialId deliveredMaterial = MaterialId.None, int deliveredCubicMetres = 0, float collectRange = 0)
        {
            this.name = name; this.description = description; Price = price; RequiredContracts = requiredContracts;
            SpeedFactor = speedFactor; Model = model; Dig = dig; CargoCubicMetres = cargoCubicMetres; Size = size;
            DriveSpeed = driveSpeed; DigSpeed = digSpeed; CutRadius = cutRadius;
            DeliveredMaterial = deliveredMaterial; DeliveredCubicMetres = deliveredCubicMetres; CollectRange = collectRange;
            Kind = VehicleKind.HoverBike; Tracks = Vector2.zero; Climb = 0;
        }

        private VehicleSpec(VehicleSpec source, VehicleKind kind, Vector2 tracks, float climb)
        {
            name = source.name; description = source.description; Price = source.Price; RequiredContracts = source.RequiredContracts;
            SpeedFactor = source.SpeedFactor; Model = source.Model; Dig = source.Dig; CargoCubicMetres = source.CargoCubicMetres;
            Size = source.Size; DriveSpeed = source.DriveSpeed; DigSpeed = source.DigSpeed; CutRadius = source.CutRadius;
            DeliveredMaterial = source.DeliveredMaterial; DeliveredCubicMetres = source.DeliveredCubicMetres;
            CollectRange = source.CollectRange;
            Kind = kind; Tracks = tracks; Climb = climb;
        }

        /// <summary>Copy with its type, track footprint and step height (catalog entries).</summary>
        public VehicleSpec With(VehicleKind kind, Vector2 tracks = default, float climb = 0) => new VehicleSpec(this, kind, tracks, climb);

        /// <summary>Mining vehicle: driven kinematically, digs into its cargo hold, unloads at beam hoppers.</summary>
        public bool Heavy => Dig != VehicleDig.None;
        /// <summary>Hover vehicle with a hold that gathers full backpacks (drift collector).</summary>
        public bool Collector => CollectRange > 0;
        /// <summary>The hold can be reached by hand: stow the backpack into it and take material out (<see cref="HoldAccess"/>, #475).</summary>
        public bool OpenHold => Kind == VehicleKind.HoverHauler;
        /// <summary>Has a cargo hold as bought (the hover bike gets saddlebags at stage 2, see <see cref="CargoCapacityAt"/>).</summary>
        public bool HasCargo => CargoCubicMetres > 0;
        public long CargoCapacity => CargoCubicMetres * HarvestInventory.CubicMetre;
        /// <summary>Ground footprint of the tracks or body (x width, y length, m).</summary>
        public Vector2 Footprint => Tracks.x > 0 && Tracks.y > 0 ? Tracks : new Vector2(Size.x, Size.z);
        /// <summary>Hold at an upgrade stage (<see cref="VehicleUpgrades"/>); 0 without a hold.</summary>
        public long CargoCapacityAt(int level) => VehicleUpgrades.Stage(Kind, level).CargoCapacity;
        /// <summary>Highest upgrade stage of this type.</summary>
        public int MaxLevel => VehicleUpgrades.MaxLevel(Kind);
        /// <summary>Every type has upgrade stages (Plan 3.4).</summary>
        public bool Upgradable => MaxLevel > 0;
        /// <summary>Leviathan: the maw sends its mass straight to orbit, there is no hold.</summary>
        public bool OrbitSuction => Dig == VehicleDig.Maw;
        /// <summary>Cut radius at an upgrade stage (heavy vehicles; the leviathan's maw 16 / 20 / 24 m).</summary>
        public float CutRadiusAt(int level)
        {
            float radius = VehicleUpgrades.Stage(Kind, level).CutRadius;
            return radius > 0 ? radius : CutRadius;
        }
        /// <summary>Credits for the stage after <paramref name="level"/>, 0 when maxed.</summary>
        public int UpgradePrice(int level) => level < 0 || level >= MaxLevel ? 0 : VehicleUpgrades.Stage(Kind, level + 1).Price;
        /// <summary>Fulfilled contracts the stage after <paramref name="level"/> needs (0 when maxed).</summary>
        public int UpgradeContracts(int level) => level < 0 || level >= MaxLevel ? 0 : VehicleUpgrades.Stage(Kind, level + 1).RequiredContracts;
        /// <summary>Distance from the parked pose within which a rider can board.</summary>
        public float MountReach => Heavy || Collector ? Mathf.Max(Footprint.x, Footprint.y) * .5f + 3 : VehicleBay.MountReach;
        /// <summary>Beam hoppers within this distance take the cargo (heavy vehicles).</summary>
        public float UnloadRange => Mathf.Max(Footprint.x, Footprint.y) * .5f + 8;
    }

    [Serializable]
    public sealed class VehicleSnapshot
    {
        public bool owned;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        /// <summary>-1 parked, else the crew seat of the rider (0 host, 1 to 3 guests). A save always stores parked vehicles.</summary>
        public int rider = -1;
        /// <summary>
        /// Version 15: cargo hold of a heavy vehicle indexed by <see cref="MaterialId"/>; null or empty (older saves,
        /// hover vehicles) = empty hold. Part of the material balance.
        /// </summary>
        public long[] cargo;
        /// <summary>Version 16: upgrade level; version 17: per type 0–<see cref="VehicleUpgrades.MaxLevel"/>.</summary>
        public int level;
        /// <summary>
        /// Version 17, bucket-wheel excavator: working level as distance from the planet centre (m, planet-local);
        /// 0 = not set yet.
        /// </summary>
        public float workLevel;
        /// <summary>Version 17, bucket-wheel excavator: slew angle in degrees (display only, 0 after loading).</summary>
        public float slew;
        /// <summary>
        /// Version 26: operating mode of a heavy vehicle (<see cref="HeavyMode"/>; drill and bucket wheel drive or work).
        /// A save stores it settled (a change-over counts as finished); invalid values load as drive.
        /// </summary>
        public int mode;
        /// <summary>Version 26: dig pattern of a heavy vehicle (<see cref="DigPattern"/>); invalid or locked values load as the type's first.</summary>
        public int pattern;
        /// <summary>
        /// Version 26: setting of the pattern. Bucket wheel: cut height above the working level (m, 0 … 6). Leviathan
        /// layer: distance from the planet centre it holds (m, planet-local; 0 = not set). Otherwise 0.
        /// </summary>
        public float aim;
        /// <summary>
        /// Optional build order (<see cref="VehicleOrderState"/>; 0 when absent = no order). Only for vehicles not owned
        /// yet; see <see cref="VehicleOrders"/>.
        /// </summary>
        public int order;
        /// <summary>Optional: build seconds left (building) or seconds to the next site check (waiting).</summary>
        public float orderSeconds;
        /// <summary>Optional: credits paid for the open order (refunded in full on cancel).</summary>
        public int orderPaid;
        /// <summary>Optional: the order came from the station bank and delivers at the base parking site.</summary>
        public bool orderAtBase;
        /// <summary>Version 19 (optional): building id of the workshop that builds the order; 0 = base (bank) or none.</summary>
        public int orderWorkshop;
        /// <summary>
        /// Version 19 (optional): total seconds of the order (progress = 1 − <see cref="orderSeconds"/> / total), at most
        /// <see cref="VehicleOrders.MaxTotalSeconds"/>; 0 = not known (older orders, which keep the short build times).
        /// </summary>
        public float orderTotal;
        /// <summary>Version 19 (optional): the assembly place of the order is fixed (<see cref="orderPosition"/>, <see cref="orderRotation"/>).</summary>
        public bool orderPlaced;
        /// <summary>Version 19 (optional): position of the assembly place while <see cref="orderPlaced"/> (same frame as <see cref="position"/>).</summary>
        public Vector3 orderPosition;
        /// <summary>
        /// Version 19 (optional): rotation of the assembly place while <see cref="orderPlaced"/>. A missing value arrives as
        /// (0, 0, 0, 0), which is never a valid pose: such an order counts as not placed.
        /// </summary>
        public Quaternion orderRotation;
        /// <summary>Set by <see cref="VehicleBay.MigrateFromV16"/>: the host checks the new track footprint after loading.</summary>
        [NonSerialized] public bool migrated;
    }

    /// <summary>
    /// What a hover vehicle shows of its hold (presentation, no Unity objects): it grows = material comes in, it shrinks = an
    /// intake empties it. Host and guests read the same replicated hold, so no extra network data. <c>default</c> has seen
    /// nothing yet: the first look only notes the amount.
    /// </summary>
    public struct HoldWatch
    {
        /// <summary>How long one intake shows (s), one swallowed pack, and one unloading step (bridges the steps of a cargo dock).</summary>
        public const float GatherSeconds = 1, GulpSeconds = .4f, EmptySeconds = 1.2f;
        private long amount;
        private bool known;
        private float gatherUntil, gulpUntil, nextGulp, emptyUntil;

        /// <summary>Notes the hold's amount now. Growth in quick steps (a dock loads the hold) counts as one gulp.</summary>
        public void See(long held, float now)
        {
            if (known && held > amount)
            {
                gatherUntil = now + GatherSeconds;
                if (now >= nextGulp) gulpUntil = now + GulpSeconds;
                nextGulp = now + GulpSeconds;
            }
            else if (known && held < amount) emptyUntil = now + EmptySeconds;
            amount = held;
            known = true;
        }

        public bool Gathering(float now) => now < gatherUntil;
        /// <summary>1 while a pack goes down, otherwise 0.</summary>
        public float Gulp(float now) => now < gulpUntil ? 1 : 0;
        public bool Emptying(float now) => now < emptyUntil;
    }

    /// <summary>
    /// The crew's vehicles: ordered at a workshop with shared credits, their stages sold aboard the station, parked beside the base pad, ridden with E.
    /// Hover vehicles use the player's own radial-gravity physics with a speed boost; the model hovers under the rider.
    /// Heavy mining vehicles (<see cref="VehicleSpec.Heavy"/>) are driven by <see cref="HeavyVehicleDriver"/>: the rider
    /// sits on the roof, the host simulates pose, digging and unloading. Each type has its own upgrade stages
    /// (<see cref="VehicleUpgrades"/>). Holds move material only by <see cref="HarvestInventory.TransferTo"/> (collector,
    /// saddlebags, transfer beam, beam throw), so every cubic metre stays booked exactly once. The host owns the state;
    /// a guest asks to mount, drive and upgrade and follows the host's decision.
    /// </summary>
    public sealed class VehicleBay : MonoBehaviour
    {
        public const float MountReach = 3.6f;
        /// <summary>Highest stage of any type (the per-type limit is <see cref="VehicleUpgrades.MaxLevel"/>).</summary>
        public const int MaxLevel = 4;
        private static readonly VehicleSpec[] Catalog =
        {
            new VehicleSpec("HoverBike", "Schwebe-Bike · 2,6× Tempo", 150, Gate.Workshop, 2.6f, GameModel.HoverBike).With(VehicleKind.HoverBike),
            new VehicleSpec("HoverHauler", "Schwerer Schwebe-Transporter · 2× Tempo", 420, Gate.GreatEbb, 2f, GameModel.HoverHauler,
                VehicleDig.None, 1500, new Vector3(3.3f, 1.9f, 6.3f), 0, 0, 0).With(VehicleKind.HoverHauler),
            new VehicleSpec("Riesenbohrer", "Tunnelbohrer · 1500 m³",
                900, Gate.OpenPit, 1, GameModel.DrillTank, VehicleDig.Tunnel, 1500, new Vector3(5.5f, 4.5f, 10f), 6, 2.5f, 4).With(VehicleKind.GiantDrill),
            new VehicleSpec("Schaufelradbagger", "Tagebau-Bagger · 6000 m³",
                6000, Gate.OpenPit, 1, GameModel.BucketWheelDrill, VehicleDig.Strip, 6000, new Vector3(12f, 15f, 30f), 3, .5f, 5)
                .With(VehicleKind.BucketWheel, new Vector2(9, 12), 2),
            new VehicleSpec("Schwebe-Sammler", "Sammelt Rucksäcke · 2,4× Tempo",
                350, Gate.Workshop, 2.4f, GameModel.AlienDriftCollector, VehicleDig.None, 400, new Vector3(4.4f, .9f, 3.6f), 0, 0, 0,
                collectRange: CollectRange).With(VehicleKind.DriftCollector),
            new VehicleSpec("Kristall-Krabbler", "Läufer · Schneise 14 m · 6000 m³",
                2400, Gate.Resonator, 1, GameModel.AlienCrystalCrawler, VehicleDig.Field, 6000, new Vector3(9f, 4.5f, 10f), 5, 3, 2.5f,
                MaterialId.Crystal, 200).With(VehicleKind.CrystalCrawler, default, HeavyVehicleDriver.CrawlerClimb),
            new VehicleSpec("Leviathan", "Schwimmt durch Fels · Schlund",
                60000, Gate.CoreBore, 1, GameModel.AlienLeviathan, VehicleDig.Maw, 0, new Vector3(26f, 18f, 60f), 12, 8, 16,
                MaterialId.CoreMaterial, 200).With(VehicleKind.Leviathan),
        };
        /// <summary>Drift collector at stage 0: reach of the gathering beam (m), backpack share that counts as full, seconds per check.</summary>
        public const float CollectRange = 30, CollectShare = .75f, CollectInterval = .5f, CallSeconds = 2.2f;
        /// <summary>Hover bike and hauler: the rider's pack from this share on goes into the vehicle's own hold.</summary>
        public const float StowShare = .75f;
        /// <summary>Transfer beam and beam throw: seconds between two transfers (the volume follows the rate).</summary>
        public const float TransferInterval = .25f;
        /// <summary>Bucket-wheel excavator: parking distance from the base pad and the search radius for a level site (m).</summary>
        public const float ExcavatorParking = 70, ExcavatorSearch = 30;
        private float nextCollect, nextTransfer;
        private int calling = -1;
        private float callStart;
        private Vector3 callFrom;
        public static int Count => Catalog.Length;
        public static VehicleSpec Spec(VehicleKind kind) => Catalog[(int)kind];

        private readonly VehicleSnapshot[] state = new VehicleSnapshot[Catalog.Length];
        private readonly Transform[] bodies = new Transform[Catalog.Length];
        private readonly Transform[][] spinners = new Transform[Catalog.Length][];
        /// <summary>Movement tables of rebuilt models (null = the older spinning parts only).</summary>
        private readonly VehicleRig[] rigs = new VehicleRig[Catalog.Length];
        /// <summary>Frame in which a heavy body was last animated: its driver asks for it before it places the camera.</summary>
        private readonly int[] animated = new int[Catalog.Length];
        /// <summary>The local rider whose eyes ride on the suspension of a hover vehicle.</summary>
        private Player.RadialPlayer sprungRider;
        private static readonly VehicleRig.GroundProbe groundBelow = GroundBelow;

        /// <summary>Ground of the terrain mesh below a point (suspension, claws): what one sees the vehicle stand on.</summary>
        private static bool GroundBelow(Vector3 origin, Vector3 down, float reach, out float distance)
        {
            bool hit = Physics.Raycast(origin, down, out var found, reach, Planets.Placement.GroundLayer.GroundMask & ~(1 << 2), QueryTriggerInteraction.Ignore);
            distance = hit ? found.distance : 0;
            return hit;
        }

        /// <summary>Where the sprung body of a vehicle stands above its chassis in this frame (world), zero without suspension.</summary>
        internal Vector3 SprungLift(VehicleKind kind) => rigs[(int)kind] != null ? rigs[(int)kind].SprungLift : Vector3.zero;

        /// <summary>The sprung pose of a vehicle's model in the frame of its body (<see cref="VehicleRig.Sprung"/>); false without one.</summary>
        internal bool Sprung(VehicleKind kind, out Vector3 pivot, out Vector3 lift, out Quaternion tilt)
        {
            pivot = lift = Vector3.zero;
            tilt = Quaternion.identity;
            return rigs[(int)kind] != null && rigs[(int)kind].Sprung(out pivot, out lift, out tilt);
        }

        /// <summary>
        /// Animates a heavy body now if this frame has not done so yet: its camera and its slewing superstructure need the
        /// sprung pose of the same frame, whatever order the scripts run in.
        /// </summary>
        internal void AnimateNow(VehicleKind kind)
        {
            int i = (int)kind;
            var body = bodies[i];
            if (body && state[i].owned && Catalog[i].Heavy) AnimateHeavy(i, body);
        }
        /// <summary>Legs of walking vehicles (crawler "Bein0".."Bein5"), swung while it moves.</summary>
        private readonly Transform[][] walkers = new Transform[Catalog.Length][];
        private readonly Vector3[] lastBodyPosition = new Vector3[Catalog.Length];
        private readonly float[] stride = new float[Catalog.Length];
        /// <summary>Cargo holds (heavy vehicles, hauler, collector, bike from stage 2); null without a hold.</summary>
        private readonly HarvestInventory[] holds = new HarvestInventory[Catalog.Length];
        /// <summary>Hover vehicles: what their bodies show of the hold.</summary>
        private readonly HoldWatch[] watches = new HoldWatch[Catalog.Length];
        private readonly HeavyVehicleDriver[] drivers = new HeavyVehicleDriver[Catalog.Length];
        private readonly float[] fitProbes = new float[StripBench.ProbeCount];
        private readonly float[] fitScratch = new float[StripBench.ProbeCount];
        private VoxelPlanet planet;
        private Transform basePad;
        private ModelLibrary models;
        private Material finish;
        private EarthMining miner;
        public int Revision { get; private set; }
        /// <summary>Whole states taken over so far (load, join): who watches for changes starts anew after one.</summary>
        public int Loads { get; private set; }
        /// <summary>Returns the transform of a rider (crew seat: 0 host, 1–3 guests) on this machine, or null if not present.</summary>
        public Func<int, Transform> RiderTransform { get; set; }
        /// <summary>Metres a ridden hover vehicle floats over the ground (the rider's capsule rides a spring, <see cref="Player.RadialPlayer.HoverRide"/>).</summary>
        public const float HoverClearance = .3f;
        /// <summary>Planet the vehicles drive on (rig, benchmark).</summary>
        public VoxelPlanet Planet => planet;

        private Planets.Placement.PlanetPlacement placement;
        private Func<Planets.Placement.PlacementResult, Planets.Placement.PlacementResult> heavyParking, hoverParking;
        /// <summary>Type whose base parking site is searched right now (<see cref="HoverParking"/>), -1 outside.</summary>
        private int parkingFor = -1;
        private Func<VehicleKind, Planets.Placement.PlacementResult> orderSite;

        /// <summary>
        /// Guest bay (or forced in tests): never charges, orders or delivers; it shows the host's replicated state. A
        /// guest session counts as replica as well (<c>Crew.IsGuest</c>).
        /// </summary>
        public bool Replica { get; set; }
        private bool Guest => Replica || (miner != null && miner.Crew != null && miner.Crew.IsGuest);

        /// <summary>
        /// Delivery site of workshop orders (workshop exit, delivery field of heavy vehicles …); null = the base parking
        /// site (<see cref="ParkingSite"/>). Only a <see cref="Planets.Placement.PlacementResult.Valid"/> result
        /// delivers. Bank orders always deliver at the base parking site.
        /// </summary>
        public Func<VehicleKind, Planets.Placement.PlacementResult> DeliverySite { get; set; }

        /// <summary>
        /// Host: place of a workshop order at workshop building <c>id</c> — the bay pose inside the hall for small
        /// vehicles, the first free assembly zone in front of it for heavy ones. Only a valid result starts the build;
        /// its reason names why the order still waits. Set by the building registry.
        /// </summary>
        public Func<VehicleKind, int, Planets.Placement.PlacementResult> AssemblySite { get; set; }
        /// <summary>Host: the place of a finished workshop order can be released (no player stands inside, nothing parks there).</summary>
        public Func<VehicleKind, int, Pose, bool> AssemblyClear { get; set; }
        /// <summary>Host: workshop building <c>id</c> still stands and works (not removed, not being moved).</summary>
        public Func<int, bool> WorkshopExists { get; set; }

        /// <summary>
        /// Host: workshop <paramref name="id"/> was moved to a new place. Its open orders finish at the base, as for a
        /// removed one (starting a move and cancelling it changes nothing: a moving workshop only lets its orders wait).
        /// </summary>
        public void WorkshopMoved(int id)
        {
            bool any = false;
            for (int i = 0; i < state.Length; i++)
                if (!state[i].owned && VehicleOrders.Open(state[i]) && VehicleOrders.AtWorkshop(state[i]) && state[i].orderWorkshop == id)
                    any |= VehicleOrders.ToBase(state[i]);
            if (any) Revision++;
        }
        /// <summary>
        /// A collider that carries parked hover vehicles (hall floor of a workshop, a construction deck): a vehicle
        /// standing on one is not settled onto the terrain below.
        /// </summary>
        public Func<Collider, bool> Structure { get; set; }
        /// <summary>Picture of the workshop orders being built (bay, drone assembly); same on host and guest.</summary>
        public AssemblyView Assembly { get; private set; }
        private readonly float[] placeRetry = new float[Catalog.Length];
        private Func<VehicleKind, bool> placeClear;

        public void Initialize(VoxelPlanet moon, Transform pad, ModelLibrary library, Planets.Placement.PlanetPlacement placement)
        {
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            planet = moon;
            basePad = pad;
            models = library;
            finish = FieldProps.Finish();
            heavyParking = HeavyParking;
            hoverParking = HoverParking;
            orderSite = OrderSite;
            placeClear = PlaceClear;
            Assembly = new AssemblyView(this, transform, models, finish);
            for (int i = 0; i < state.Length; i++)
            {
                state[i] = new VehicleSnapshot();
                if (Catalog[i].HasCargo) holds[i] = new HarvestInventory(Catalog[i].CargoCapacity);
                lastBodyPosition[i] = Vector3.zero;
            }
        }

        /// <summary>Gives heavy vehicles the game they dig in (scheduler, protection, beams, rider and camera).</summary>
        public void Connect(EarthMining mining)
        {
            miner = mining;
            foreach (var driver in drivers) if (driver) driver.Connect(mining);
        }

        public bool Owned(VehicleKind kind) => state[(int)kind].owned;
        /// <summary>World position of an owned vehicle nobody rides (parked); false otherwise.</summary>
        public bool ParkedPosition(VehicleKind kind, out Vector3 position)
        {
            var s = (uint)kind < (uint)state.Length ? state[(int)kind] : null;
            position = s != null ? s.position : default;
            return s != null && s.owned && s.rider == -1;
        }
        public int Rider(VehicleKind kind) => state[(int)kind].rider;
        public Transform Body(VehicleKind kind) => bodies[(int)kind];
        /// <summary>Moving parts of a vehicle with their signals, null without a body or a movement table.</summary>
        internal VehicleRig Rig(VehicleKind kind) => rigs[(int)kind];
        /// <summary>A parked drift collector is flying to the rider who called it (host; its rig stands still meanwhile).</summary>
        public bool Called(VehicleKind kind) => calling == (int)kind && state[(int)kind].owned && state[(int)kind].rider < 0;
        /// <summary>Cargo hold of a vehicle, null without one (bike below stage 2, leviathan).</summary>
        public HarvestInventory Cargo(VehicleKind kind) => holds[(int)kind];
        /// <summary>Driver of a heavy vehicle once its body exists, otherwise null.</summary>
        public HeavyVehicleDriver Driver(VehicleKind kind) => drivers[(int)kind];

        /// <summary>Confirmed pose of a vehicle (parked pose, or the driven pose of a heavy vehicle).</summary>
        internal void Pose(VehicleKind kind, out Vector3 position, out Quaternion rotation)
        {
            var s = state[(int)kind];
            position = s.position;
            rotation = s.rotation;
        }

        /// <summary>Heavy vehicles: the host's driver moves the confirmed pose every frame (no revision change).</summary>
        internal void SetPose(VehicleKind kind, Vector3 position, Quaternion rotation)
        {
            var s = state[(int)kind];
            s.position = position;
            s.rotation = rotation;
        }

        /// <summary>Bucket-wheel excavator: working level (distance from the planet centre, m); 0 while none is set.</summary>
        public float WorkLevel(VehicleKind kind) => state[(int)kind].workLevel;

        /// <summary>Host: the excavator set or confirmed a new working level (saved and replicated).</summary>
        internal void SetWorkLevel(VehicleKind kind, float level)
        {
            var s = state[(int)kind];
            float value = StripBench.IsPlausible(level) ? level : 0;
            if (s.workLevel == value) return;
            s.workLevel = value;
            Revision++;
        }

        /// <summary>Bucket-wheel excavator: slew angle in degrees (replicated for display, 0 after loading).</summary>
        public float Slew(VehicleKind kind) => state[(int)kind].slew;

        /// <summary>Host: slew of the excavator this frame (no revision change, it travels with the pose updates).</summary>
        internal void SetSlew(VehicleKind kind, float degrees) => state[(int)kind].slew = degrees;

        /// <summary>Operating mode of a heavy vehicle (types without modes always drive).</summary>
        public HeavyMode Mode(VehicleKind kind) => (uint)kind < (uint)state.Length ? HeavyControl.Sanitize(kind, state[(int)kind].mode) : HeavyMode.Drive;

        /// <summary>Host: the driver changed the mode (saved and replicated).</summary>
        internal void SetMode(VehicleKind kind, HeavyMode mode)
        {
            var s = state[(int)kind];
            if (s.mode == (int)mode) return;
            s.mode = (int)mode;
            Revision++;
        }

        /// <summary>Dig pattern of a heavy vehicle at its stage (a locked or foreign value reads as the type's first).</summary>
        public DigPattern Pattern(VehicleKind kind) =>
            (uint)kind < (uint)state.Length ? HeavyControl.Sanitize(kind, state[(int)kind].pattern, Stage(kind)) : DigPattern.Tube;

        /// <summary>Host: the rider chose another pattern (saved and replicated).</summary>
        internal void SetPattern(VehicleKind kind, DigPattern pattern)
        {
            var s = state[(int)kind];
            if (s.pattern == (int)pattern) return;
            s.pattern = (int)pattern;
            Revision++;
        }

        /// <summary>Setting of the pattern (bucket wheel cut height, leviathan layer radius), see <see cref="VehicleSnapshot.aim"/>.</summary>
        public float Aim(VehicleKind kind) => (uint)kind < (uint)state.Length ? state[(int)kind].aim : 0;

        /// <summary>Host: setting of the pattern this frame (no revision change, it travels with the pose updates).</summary>
        internal void SetAim(VehicleKind kind, float value) => state[(int)kind].aim = PlausibleAim(value);

        private static float PlausibleAim(float value) => float.IsNaN(value) || float.IsInfinity(value) || value < 0 ? 0 : value;

        /// <summary>Current stage of a type.</summary>
        public VehicleStage Stage(VehicleKind kind) => VehicleUpgrades.Stage(kind, Level(kind));

        /// <summary>Walking speed factor while riding a hover vehicle at its stage (1 for heavy vehicles).</summary>
        public float SpeedFactor(VehicleKind kind)
        {
            float factor = Stage(kind).SpeedFactor;
            return factor > 0 ? factor : Catalog[(int)kind].Heavy ? 1 : Catalog[(int)kind].SpeedFactor;
        }

        /// <summary>
        /// Handling of a hover vehicle (#254): how fast it follows the input (m/s²). The bike reacts at once like a rider
        /// on foot, the drift collector glides, the heavy hauler pushes on and needs a long way to stop. Heavy vehicles
        /// carry the rider on a seat (no effect).
        /// </summary>
        public static float Handling(VehicleKind kind) => kind switch
        {
            VehicleKind.HoverHauler => HaulerAcceleration,
            VehicleKind.DriftCollector => CollectorAcceleration,
            _ => Player.RadialPlayer.WalkAcceleration
        };

        /// <summary>Acceleration of the hauler and the drift collector (m/s²), see <see cref="Handling"/>.</summary>
        public const float HaulerAcceleration = 8, CollectorAcceleration = 14;

        /// <summary>Sprint factor while riding (hover bike stage 3); 0 = the rider's normal sprint.</summary>
        public float SprintFactor(VehicleKind kind) => Stage(kind).SprintFactor;

        /// <summary>
        /// B-09: parked vehicles standing on the sinking platform move with it (host; guests get the poses with the next
        /// vehicle update). <paramref name="carried"/> says whether a parked position lies on the deck.
        /// </summary>
        public void ShiftParked(Func<Vector3, bool> carried, Vector3 delta)
        {
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                if (s == null || !s.owned || s.rider != -1 || !carried(s.position)) continue;
                s.position += delta;
                if (bodies[i]) bodies[i].position += delta;
            }
        }

        /// <summary>
        /// B-09 (host): vehicles the sinking slab would crush go onto the deck above them: every parked vehicle and every
        /// heavy vehicle (driven ones too; the host simulates them and the driver sits on the roof). Light vehicles under
        /// a rider follow their rider, whom the elevator lifts. Returns the number moved.
        /// </summary>
        public int LiftOutFromUnder(Logistics.EarthElevator elevator)
        {
            if (elevator == null) return 0;
            int moved = 0;
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                var spec = Catalog[i];
                if (s == null || !s.owned || (s.rider >= 0 && !spec.Heavy)) continue;
                Vector3 up = s.rotation * Vector3.up;
                float height = Mathf.Max(1, spec.Size.y);
                float half = Mathf.Max(spec.Footprint.x, spec.Footprint.y) * .5f;
                if (!elevator.DeckRescue(s.position, height, half, .15f, out var target, out var newUp)) continue;
                Vector3 forward = Logistics.PlatformLowering.SafeHeading(newUp, s.rotation * Vector3.forward, up);
                s.position = target;
                s.rotation = Quaternion.LookRotation(forward, newUp);
                if (bodies[i]) bodies[i].SetPositionAndRotation(s.position, s.rotation);
                moved++;
            }
            if (moved > 0) Revision++;
            return moved;
        }

        /// <summary>Vehicle ridden by a rider, or null.</summary>
        public VehicleKind? RiddenBy(int rider)
        {
            for (int i = 0; i < state.Length; i++) if (state[i].owned && state[i].rider == rider) return (VehicleKind)i;
            return null;
        }

        public int Level(VehicleKind kind) => state[(int)kind].level;

        /// <summary>Highest stage of a type (bank cards).</summary>
        public static int MaxLevelOf(VehicleKind kind) => VehicleUpgrades.MaxLevel(kind);

        public static bool Unlocked(VehicleKind kind, EarthFreight wallet)
        {
            var spec = Spec(kind);
            if (wallet == null || wallet.CompletedContracts < spec.RequiredContracts) return false;
            return spec.DeliveredMaterial == MaterialId.None ||
                wallet.Delivered(spec.DeliveredMaterial) >= spec.DeliveredCubicMetres * HarvestInventory.CubicMetre;
        }

        /// <summary>Bank card state of the next stage of a type (why it cannot be bought, or Ok).</summary>
        public UpgradeBlock UpgradeState(VehicleKind kind, EarthFreight wallet, bool atShop) =>
            (uint)kind < (uint)Catalog.Length ? VehicleUpgrades.Check(kind, state[(int)kind], wallet, atShop) : UpgradeBlock.NotOwned;

        /// <summary>Station: next stage of an owned vehicle at its current level (host decides).</summary>
        public bool TryUpgrade(VehicleKind kind, EarthFreight wallet, bool atShop) =>
            (uint)kind < (uint)Catalog.Length && TryUpgrade(kind, wallet, atShop, state[(int)kind].level);

        /// <summary>
        /// Vehicle desk of the station or guest intent <c>vehicle_upgrade</c>: buys the stage after <paramref name="expectedLevel"/> if the
        /// vehicle is still at that level (a repeated click or a stale request buys nothing), the contract gate is met
        /// and the credits suffice. Only this type changes; its hold grows to the new stage.
        /// </summary>
        public bool TryUpgrade(VehicleKind kind, EarthFreight wallet, bool atShop, int expectedLevel)
        {
            if ((uint)kind >= (uint)Catalog.Length) return false;
            if (!VehicleUpgrades.TryPurchase(kind, state[(int)kind], wallet, atShop, expectedLevel)) return false;
            PrepareHold((int)kind);
            Revision++;
            return true;
        }

        /// <summary>Creates or grows the hold to the vehicle's stage (never shrinks; heavy holds are kept by reference).</summary>
        private void PrepareHold(int index)
        {
            long capacity = Catalog[index].CargoCapacityAt(state[index].level);
            if (capacity <= 0) return;
            if (holds[index] == null) holds[index] = new HarvestInventory(capacity);
            else holds[index].Expand(capacity);
        }

        // ------------------------------------------------------------------ build orders (Plan 4.1)

        /// <summary>State of the build order of a type (none, building, waiting for a free site).</summary>
        public VehicleOrderState OrderState(VehicleKind kind) =>
            (uint)kind < (uint)Catalog.Length ? VehicleOrders.State(state[(int)kind]) : VehicleOrderState.None;

        /// <summary>An order of this type is open: its buy button is locked.</summary>
        public bool OrderOpen(VehicleKind kind) => (uint)kind < (uint)Catalog.Length && VehicleOrders.Open(state[(int)kind]);

        /// <summary>Build seconds left (0 while waiting or without an order).</summary>
        public float OrderRemaining(VehicleKind kind) => (uint)kind < (uint)Catalog.Length ? VehicleOrders.Remaining(state[(int)kind]) : 0;

        /// <summary>Built, but the delivery site is blocked ("exit blocked", amber lamp).</summary>
        public bool OrderWaiting(VehicleKind kind) => (uint)kind < (uint)Catalog.Length && VehicleOrders.Waiting(state[(int)kind]);

        /// <summary>The order delivers at the base parking site (bank orders of older saves, orders without a workshop).</summary>
        public bool OrderAtBase(VehicleKind kind) => (uint)kind < (uint)Catalog.Length && state[(int)kind].orderAtBase;

        /// <summary>Shop card state of an order (why it cannot be bought now, or Ok).</summary>
        public OrderBlock OrderCheck(VehicleKind kind, EarthFreight wallet, bool atShop) =>
            (uint)kind < (uint)Catalog.Length ? VehicleOrders.Check(kind, state[(int)kind], wallet, atShop) : OrderBlock.Invalid;

        /// <summary>Workshop order (host decides): charged now, delivered after <see cref="VehicleOrders.Duration(VehicleKind)"/>.</summary>
        public bool TryOrder(VehicleKind kind, EarthFreight wallet, bool atShop) =>
            TryOrder(kind, wallet, atShop, VehicleOrders.Duration(kind));

        /// <summary>
        /// Order with an explicit build time (host decides; a replica never orders). <paramref name="atBase"/> delivers
        /// at the base parking site instead of <see cref="DeliverySite"/>. A second call while the order is open
        /// charges nothing and returns false.
        /// </summary>
        public bool TryOrder(VehicleKind kind, EarthFreight wallet, bool atShop, float duration, bool atBase = false)
        {
            if ((uint)kind >= (uint)Catalog.Length || Guest) return false;
            if (!VehicleOrders.TryOrder(kind, state[(int)kind], wallet, atShop, duration, atBase)) return false;
            Revision++;
            return true;
        }

        /// <summary>
        /// Order at workshop building <paramref name="workshop"/> (host decides; a replica never orders): charged once
        /// now, built in the bay or by drones in front of the hall (<see cref="VehicleOrders.TryOrderAt"/>). The place
        /// is looked for at once, so a free bay or zone starts the build in the same frame.
        /// </summary>
        public bool TryOrderAt(VehicleKind kind, EarthFreight wallet, bool atShop, int workshop)
        {
            if ((uint)kind >= (uint)Catalog.Length || Guest) return false;
            if (!VehicleOrders.TryOrderAt(kind, state[(int)kind], wallet, atShop, workshop)) return false;
            placeRetry[(int)kind] = 0;
            Revision++;
            TickOrder((int)kind, 0);
            return true;
        }

        /// <summary>Workshop building of an open order, 0 for none or a base order.</summary>
        public int OrderWorkshop(VehicleKind kind) =>
            (uint)kind < (uint)Catalog.Length && VehicleOrders.AtWorkshop(state[(int)kind]) ? state[(int)kind].orderWorkshop : 0;

        /// <summary>Paid at a workshop and waiting for a free bay or assembly zone.</summary>
        public bool OrderQueued(VehicleKind kind) => (uint)kind < (uint)Catalog.Length && VehicleOrders.Queued(state[(int)kind]);

        /// <summary>Progress 0..1 of a workshop order (<see cref="VehicleOrders.Progress"/>).</summary>
        public float OrderProgress(VehicleKind kind) => (uint)kind < (uint)Catalog.Length ? VehicleOrders.Progress(state[(int)kind]) : 0;

        /// <summary>Total build seconds of an open order (0 = unknown, older orders).</summary>
        public float OrderTotal(VehicleKind kind) => (uint)kind < (uint)Catalog.Length ? state[(int)kind].orderTotal : 0;

        /// <summary>Fixed place of a workshop order (bay or assembly zone) while it has one.</summary>
        public bool OrderPlace(VehicleKind kind, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if ((uint)kind >= (uint)Catalog.Length) return false;
            var s = state[(int)kind];
            if (!VehicleOrders.AtWorkshop(s) || !s.orderPlaced) return false;
            position = s.orderPosition;
            rotation = s.orderRotation;
            return true;
        }

        /// <summary>
        /// Text key of the visible state of an open order: queued for its place, being built, or finished and waiting
        /// for a free place. A pure function of the replicated state, so host and guest read the same.
        /// </summary>
        public string OrderStatusKey(VehicleKind kind)
        {
            if ((uint)kind >= (uint)Catalog.Length) return null;
            var s = state[(int)kind];
            if (!VehicleOrders.Open(s)) return null;
            bool bay = VehicleOrders.BuiltInBay(kind);
            if (VehicleOrders.AtWorkshop(s))
            {
                if (s.order == (int)VehicleOrderState.Queued) return bay ? "order.queuedBay" : "order.queuedZone";
                if (s.order == (int)VehicleOrderState.Waiting) return bay ? "order.blockedBay" : "order.blockedZone";
                return bay ? "order.buildingBay" : "order.assembling";
            }
            return s.order == (int)VehicleOrderState.Waiting ? "order.blockedBase" : "order.buildingBase";
        }

        /// <summary>Cancels an open order before delivery and refunds 100 % (host decides).</summary>
        public bool Cancel(VehicleKind kind, EarthFreight wallet)
        {
            if ((uint)kind >= (uint)Catalog.Length || Guest) return false;
            if (!VehicleOrders.Cancel(state[(int)kind], wallet)) return false;
            Revision++;
            return true;
        }

        /// <summary>Host: advances every open order (build time, site checks every 0.5 s while waiting).</summary>
        private void TickOrders(float seconds)
        {
            if (Guest)
            {
                // A replica never decides; it only lets the build time of placed workshop orders run for the picture
                // until the host's next vehicle update corrects it.
                for (int i = 0; i < state.Length; i++)
                {
                    var s = state[i];
                    if (s.order == (int)VehicleOrderState.Building && s.orderPlaced && VehicleOrders.AtWorkshop(s))
                        s.orderSeconds = Mathf.Max(.01f, s.orderSeconds - seconds);
                }
                return;
            }
            if (placement == null) return;
            for (int i = 0; i < state.Length; i++)
                if (VehicleOrders.Open(state[i])) TickOrder(i, seconds);
        }

        private void TickOrder(int index, float seconds)
        {
            var step = VehicleOrders.AtWorkshop(state[index]) && !state[index].owned
                ? TickWorkshopOrder(index, seconds)
                : VehicleOrders.Advance((VehicleKind)index, state[index], seconds, orderSite);
            if (step == OrderStep.None) return;
            Revision++;
            if (step != OrderStep.Delivered) return;
            Show();
            // A body that already exists (developer removal and new order) jumps to the delivery site.
            if (bodies[index] && Catalog[index].Heavy) bodies[index].SetPositionAndRotation(state[index].position, state[index].rotation);
        }

        /// <summary>
        /// Workshop order (version 19): without a workshop it moves to the base; without a place it asks for one every
        /// <see cref="VehicleOrders.RetrySeconds"/>; with a place the build time runs and the release is checked.
        /// </summary>
        private OrderStep TickWorkshopOrder(int index, float seconds)
        {
            var kind = (VehicleKind)index;
            var s = state[index];
            if (WorkshopExists != null && !WorkshopExists(s.orderWorkshop))
                return VehicleOrders.ToBase(s) ? OrderStep.MovedToBase : OrderStep.None;
            if (!s.orderPlaced)
            {
                placeRetry[index] -= seconds;
                if (placeRetry[index] > 0) return OrderStep.None;
                placeRetry[index] = VehicleOrders.RetrySeconds;
                if (AssemblySite == null) return OrderStep.None;
                var site = AssemblySite(kind, s.orderWorkshop);
                return site.Valid && VehicleOrders.Assign(s, site.Pose) ? OrderStep.Placed : OrderStep.None;
            }
            return VehicleOrders.AdvancePlaced(kind, s, seconds, placeClear);
        }

        private bool PlaceClear(VehicleKind kind)
        {
            var s = state[(int)kind];
            return AssemblyClear == null || AssemblyClear(kind, s.orderWorkshop, new Pose(s.orderPosition, s.orderRotation));
        }

        /// <summary>
        /// Finale (Plan §8 F1, host): every open build order is delivered now (<see cref="VehicleOrders.Complete"/>), on its
        /// delivery site or, when that is blocked, on the base parking site. Returns the number of delivered vehicles.
        /// </summary>
        public int CompleteOrders()
        {
            if (Guest || placement == null) return 0;
            int delivered = 0, mask = 0;
            for (int i = 0; i < state.Length; i++)
            {
                if (!VehicleOrders.Open(state[i])) continue;
                var kind = (VehicleKind)i;
                Planets.Placement.PlacementResult site;
                if (VehicleOrders.AtWorkshop(state[i]) && state[i].orderPlaced)
                    site = new Planets.Placement.PlacementResult
                        { Valid = true, Pose = new Pose(state[i].orderPosition, state[i].orderRotation) };
                else
                {
                    site = VehicleOrders.AtWorkshop(state[i]) ? ParkingSite(kind) : OrderSite(kind);
                    if (!site.Valid) site = ParkingSite(kind);
                }
                if (!VehicleOrders.Complete(state[i], site.Pose)) continue;
                delivered++;
                mask |= 1 << i;
            }
            if (delivered == 0) return 0;
            Revision++;
            Show();
            // A body that already exists (developer removal and new order) jumps to the delivery site.
            for (int i = 0; i < state.Length; i++)
                if ((mask & (1 << i)) != 0 && bodies[i] && Catalog[i].Heavy)
                    bodies[i].SetPositionAndRotation(state[i].position, state[i].rotation);
            return delivered;
        }

        /// <summary>Delivery site of an open order: bank orders park at the base, workshop orders use <see cref="DeliverySite"/>.</summary>
        private Planets.Placement.PlacementResult OrderSite(VehicleKind kind)
        {
            if (!state[(int)kind].orderAtBase && DeliverySite != null) return DeliverySite(kind);
            return ParkingSite(kind);
        }

        /// <summary>Developer mode only: adds a parked vehicle without credits or contracts, or removes it.</summary>
        /// <summary>Benchmarks only (no price, no contract gate): sets the stage of an owned vehicle and grows its hold.</summary>
        internal void SetLevel(VehicleKind kind, int level)
        {
            var s = state[(int)kind];
            if (!s.owned) return;
            s.level = Mathf.Clamp(level, 0, VehicleUpgrades.MaxLevel(kind));
            PrepareHold((int)kind);
            Revision++;
        }

        internal void SetOwned(VehicleKind kind, bool owned)
        {
            var s = state[(int)kind];
            if (s.owned == owned) return;
            s.owned = owned;
            s.rider = -1;
            // One vehicle per type: a developer vehicle replaces an open order (developer sessions skip the balance).
            if (owned) VehicleOrders.Clear(s);
            if (owned) ParkingSpot((int)kind, out s.position, out s.rotation);
            // A removed vehicle takes its cargo along: only developer sessions (no material balance) get here.
            else
            {
                holds[(int)kind]?.Empty();
                // The stage goes with the vehicle: a stage on a vehicle nobody owns is no valid state (QA-035 F-08).
                s.level = 0;
                s.workLevel = 0;
                s.slew = 0;
                s.mode = 0;
                s.pattern = 0;
                s.aim = 0;
            }
            Revision++;
            Show();
        }

        /// <summary>Placement rules of a vehicle type (delivery sites of the workshop buildings use the same footprint).</summary>
        public static Planets.Placement.PlaceableKind PlaceableOf(VehicleKind kind) =>
            (uint)kind < (uint)Catalog.Length ? PlacementKind((int)kind) : Planets.Placement.PlaceableKind.Vehicle;

        /// <summary>Placement rules of a vehicle's parking site (heavy vehicles use their own footprint).</summary>
        private static Planets.Placement.PlaceableKind PlacementKind(int index) => Catalog[index].Dig switch
        {
            VehicleDig.Tunnel => Planets.Placement.PlaceableKind.TunnelBorer,
            VehicleDig.Strip => Planets.Placement.PlaceableKind.Excavator,
            VehicleDig.Field => Planets.Placement.PlaceableKind.Crawler,
            VehicleDig.Maw => Planets.Placement.PlaceableKind.Leviathan,
            _ => Planets.Placement.PlaceableKind.Vehicle
        };

        /// <summary>Parking pose beside the base pad through the shared placement rules (slope, overlap, base zones).</summary>
        private void ParkingSpot(int index, out Vector3 position, out Quaternion rotation)
        {
            var site = ParkingSite((VehicleKind)index);
            position = site.Pose.position;
            rotation = site.Pose.rotation;
        }

        /// <summary>
        /// Base parking site of a type through the shared placement rules (slope, overlap, base zones); the default
        /// delivery site of orders. <see cref="Planets.Placement.PlacementResult.Valid"/> is false when the spot and
        /// its surroundings are blocked (the pose is then only a fallback, orders wait instead of using it).
        /// </summary>
        public Planets.Placement.PlacementResult ParkingSite(VehicleKind kind)
        {
            int index = (int)kind;
            Vector3 up = (basePad.position - planet.transform.position).normalized;
            Vector3 side = Vector3.Cross(up, basePad.forward).normalized;
            if (Catalog[index].Heavy)
            {
                // Giant machines park further out, facing away from the base, clear of every base zone. The excavator
                // (tracks 9 × 12 m, slewing wheel) parks 70 m out on the other side, on a level site within 30 m.
                bool excavator = Catalog[index].Dig == VehicleDig.Strip;
                Vector3 far = excavator ? basePad.position - side * ExcavatorParking : basePad.position + side * (24 + (index - 2) * 16);
                Vector3 facing = excavator ? -side : side;
                return placement.Site(PlacementKind(index),
                    planet.transform.InverseTransformDirection(far - planet.transform.position), facing, 0,
                    excavator ? ExcavatorSearch : 12, heavyParking);
            }
            Vector3 guess = basePad.position + side * (3.6f + index * 3.4f) - basePad.forward * 1.5f;
            Vector3 direction = planet.transform.InverseTransformDirection(guess - planet.transform.position);
            parkingFor = index;
            try
            {
                var site = placement.Site(Planets.Placement.PlaceableKind.Vehicle, direction, basePad.forward, 0, 3, hoverParking);
                // Blocked close to the pad (a player, another vehicle): look a little further out before an order waits.
                if (!site.Valid)
                {
                    var wider = placement.Site(Planets.Placement.PlaceableKind.Vehicle, direction, basePad.forward, 0,
                        ParkingWiderSearch, hoverParking);
                    if (wider.Valid) return wider;
                }
                return site;
            }
            finally
            {
                parkingFor = -1;
            }
        }

        /// <summary>Second search radius (m) of the base parking site of hover vehicles when the first (3 m) is blocked.</summary>
        public const float ParkingWiderSearch = 4.5f;

        /// <summary>Gap kept between hover vehicles parked side by side at the base (m).</summary>
        public const float ParkingGap = .6f;

        /// <summary>
        /// Hover parking: the site may not overlap another parked hover vehicle. The search only knows the terrain and
        /// building colliders, so without this two vehicles could be put on the same free spot (bike inside the hauler).
        /// </summary>
        private Planets.Placement.PlacementResult HoverParking(Planets.Placement.PlacementResult result)
        {
            if (parkingFor < 0 || !result.Valid) return result;
            Vector2 mine = Catalog[parkingFor].Footprint;
            var frame = Quaternion.Inverse(result.Pose.rotation);
            for (int j = 0; j < state.Length; j++)
            {
                var other = state[j];
                if (j == parkingFor || Catalog[j].Heavy || other == null || !other.owned || other.rider >= 0) continue;
                Vector3 offset = frame * (other.position - result.Pose.position);
                Vector2 size = Catalog[j].Footprint;
                if (Mathf.Abs(offset.x) < (mine.x + size.x) * .5f + ParkingGap && Mathf.Abs(offset.z) < (mine.y + size.y) * .5f + ParkingGap)
                    return result.Reject("place.tooClose");
            }
            return result;
        }

        /// <summary>Heavy parking: keep the protected radius of elevator and pad free (the machines are large).</summary>
        private Planets.Placement.PlacementResult HeavyParking(Planets.Placement.PlacementResult result) =>
            miner != null && miner.NearBase(result.Pose.position) ? result.Reject("place.robotBase") : result;

        /// <summary>Mount request of a rider standing at a world position (host decides).</summary>
        public bool TryMount(VehicleKind kind, int rider, Vector3 position)
        {
            if ((uint)kind >= (uint)Catalog.Length || (uint)rider >= Core.CrewRoster.MaxPlayers || RiddenBy(rider) != null) return false;
            var s = state[(int)kind];
            if (!s.owned || s.rider >= 0 || !InReach((int)kind, position, out _)) return false;
            s.rider = rider;
            // Boarded in flight: the call is over, getting off again must not replay its arc.
            if (calling == (int)kind) calling = -1;
            Revision++;
            Show();
            return true;
        }

        /// <summary>Parks the rider's vehicle at the given ground pose (heavy vehicles stay where they were driven).</summary>
        public bool Dismount(int rider, Vector3 position, Quaternion rotation)
        {
            var kind = RiddenBy(rider);
            if (kind == null) return false;
            var s = state[(int)kind.Value];
            s.rider = -1;
            if (Catalog[(int)kind.Value].Heavy)
            {
                // The driver already keeps the pose; the rider climbs down behind it (HeavyVehicleDriver).
                Revision++;
                return true;
            }
            // Park where the rider is: on the floor that carries them, on a free site at their own height, else right below them.
            Rest((int)kind.Value, rider, position, rotation, out s.position, out s.rotation);
            Revision++;
            Show();
            return true;
        }

        /// <summary>Search radius for the resting place of a hover vehicle round its rider, and how far below a rider a carrying floor counts (m).</summary>
        public const float RestSearch = 6, FloorReach = 3;

        /// <summary>
        /// Where a hover vehicle comes to rest when its rider gets off at a world pose (QA-035 F-02 to F-05): on the deck, hall
        /// floor or cannon platform under the rider; else on the nearest free site at the rider's own height (a cave or tunnel
        /// is the ground it is, another parked vehicle is no site); else on the ground straight below. Never a pose without
        /// a rotation, never the outermost terrain far above a rider underground.
        /// </summary>
        private void Rest(int index, int rider, Vector3 at, Quaternion facing, out Vector3 position, out Quaternion rotation)
        {
            Vector3 centre = planet.transform.position;
            Vector3 radial = (at - centre).normalized;
            // On a deck "down" is square to the deck (#567): the rider's own up, unless it is no up at all (an empty pose).
            Vector3 up = facing * Vector3.up;
            if (!(Vector3.Dot(up, radial) > .5f)) up = radial;
            Vector3 forward = Logistics.PlatformLowering.SafeHeading(up, facing * Vector3.forward, facing * Vector3.right);
            if (FloorUnder(at, up, forward, out position, out rotation)) return;
            var site = FreeSite(index, at, forward, RiderTransform?.Invoke(rider));
            if (site.Valid)
            {
                position = site.Pose.position;
                rotation = site.Pose.rotation;
                return;
            }
            if (placement.Ground.Cast(at, -radial, 80, out float below, out _))
            {
                position = at - radial * below;
                rotation = Planets.Placement.PlacementService.Frame(position, centre, forward, 0);
                return;
            }
            // No ground at all below (a hole through the mesh): it hangs under the rider until SettleParked finds ground.
            position = at - radial * (1.1f + HoverClearance);
            rotation = Quaternion.LookRotation(Logistics.PlatformLowering.SafeHeading(radial, forward, facing * Vector3.right), radial);
        }

        /// <summary>The floor that carries a point (<see cref="Structure"/>: deck, hall floor, cannon platform) within <see cref="FloorReach"/> below it.</summary>
        private bool FloorUnder(Vector3 at, Vector3 up, Vector3 forward, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (Structure == null || !Physics.Raycast(at, -up, out var floor, FloorReach, Planets.Placement.PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore) ||
                !Structure(floor.collider)) return false;
            position = floor.point;
            rotation = Quaternion.LookRotation(forward, up);
            return true;
        }

        /// <summary>Free site for a hover vehicle beside a world point at that point's height; other parked hover vehicles are no site.</summary>
        private Planets.Placement.PlacementResult FreeSite(int index, Vector3 at, Vector3 forward, Transform ignored)
        {
            parkingFor = index;
            try
            {
                return placement.SiteNear(Planets.Placement.PlaceableKind.Vehicle, at, forward, RestSearch, hoverParking, ignored);
            }
            finally
            {
                parkingFor = -1;
            }
        }

        /// <summary>
        /// E while riding a heavy vehicle (host decides for both riders): near a beam hopper with cargo it starts
        /// unloading, otherwise the rider climbs off. Returns the message for the rider.
        /// </summary>
        public string UseHeavy(int rider)
        {
            var kind = RiddenBy(rider);
            if (kind == null) return string.Empty;
            var driver = drivers[(int)kind.Value];
            if (driver && driver.TryStartUnload(out long moved))
                return UI.Localization.Format("heavy.unloading", moved / HarvestInventory.CubicMetre);
            // B-05: at the elevator the intake sorts every material of the hold into the containers.
            var hold = holds[(int)kind.Value];
            if (hold != null && hold.Amount > 0 &&
                NearIntake(bodies[(int)kind.Value] ? bodies[(int)kind.Value].position : state[(int)kind.Value].position, Catalog[(int)kind.Value]))
                return miner.UnloadAt(hold);
            Dismount(rider, Vector3.zero, Quaternion.identity);
            return UI.Localization.Text("heavy.parked");
        }

        /// <summary>
        /// E while riding (host decides for both riders): heavy vehicles see <see cref="UseHeavy"/>; a hover vehicle with
        /// a hold (collector, hauler, bike saddlebags) unloads it at the elevator intake or a beam hopper, otherwise the
        /// rider gets off. Null when the rider got off without a message.
        /// </summary>
        public string Use(int rider, Vector3 position, Quaternion rotation)
        {
            var kind = RiddenBy(rider);
            if (kind == null) return null;
            var spec = Catalog[(int)kind.Value];
            if (spec.Heavy) return UseHeavy(rider);
            var hold = holds[(int)kind.Value];
            if (hold != null && hold.Amount > 0 && miner != null)
            {
                if (NearIntake(position, spec)) return miner.UnloadAt(hold);
                long fed = miner.Beams != null ? miner.Beams.Feed(hold, position, spec.UnloadRange) : 0;
                if (fed > 0) return UI.Localization.Format("heavy.unloading", fed / HarvestInventory.CubicMetre);
            }
            Dismount(rider, position, rotation);
            return null;
        }

        /// <summary>Within the elevator platform plus a margin that grows with the vehicle (the intake sorts there).</summary>
        private bool NearIntake(Vector3 world, VehicleSpec spec) => miner != null && miner.Elevator &&
            Vector3.Distance(world, miner.Elevator.transform.position) < miner.Elevator.PlatformRadius + Mathf.Max(spec.Footprint.x, spec.Footprint.y) * .5f + 6;

        /// <summary>True if the crew owns a drift collector that could be called (HUD key list).</summary>
        public bool OwnsCollector
        {
            get
            {
                for (int i = 0; i < state.Length; i++) if (Catalog[i].Collector && state[i].owned) return true;
                return false;
            }
        }

        /// <summary>
        /// V: a parked drift collector flies to the rider (host decides). It lands beside the given world position through
        /// the shared placement rules; the body flies there in <see cref="CallSeconds"/>.
        /// </summary>
        public bool TryCall(int rider, Vector3 position, Quaternion rotation)
        {
            if ((uint)rider >= Core.CrewRoster.MaxPlayers || RiddenBy(rider) != null) return false;
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                if (!Catalog[i].Collector || !s.owned || s.rider >= 0) continue;
                Vector3 up = (position - planet.transform.position).normalized;
                Vector3 forward = Logistics.PlatformLowering.SafeHeading(up, rotation * Vector3.forward, rotation * Vector3.right);
                Vector3 side = Vector3.Cross(up, forward).normalized;
                // Beside the caller, at the caller's own height (a cave is the ground it is, QA-035 F-02); with rock in
                // between, at the caller's own place. On a deck or the cannon platform it lands on that floor.
                Vector3 target = placement.Ground.Cast(position, side, 4, out _, out _) ? position : position + side * 4;
                if (!FloorUnder(target, up, forward, out var landing, out var turn))
                {
                    var site = FreeSite(i, target, forward, RiderTransform?.Invoke(rider));
                    // A site that is only too steep or too close still takes it; one without ground under it does not.
                    if (site.Contacts == 0 || site.Contacts < site.Samples) return false;
                    landing = site.Pose.position;
                    turn = site.Pose.rotation;
                }
                callFrom = bodies[i] ? bodies[i].position : s.position;
                s.position = landing;
                s.rotation = turn;
                calling = i;
                callStart = Time.time;
                Revision++;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Host: the drift collector gathers backpacks that are full enough for its stage within its stage's reach (its
        /// own rider, the partner, anyone near it parked); the hover bike (saddlebags) and the hauler take their own
        /// rider's pack from <see cref="StowShare"/> on.
        /// </summary>
        private void Collect()
        {
            if (miner == null || (miner.Crew != null && miner.Crew.IsGuest) || Time.time < nextCollect) return;
            nextCollect = Time.time + CollectInterval;
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                if (!s.owned || holds[i] == null || Catalog[i].Heavy) continue;
                var riderBody = s.rider >= 0 ? RiderTransform?.Invoke(s.rider) : null;
                Vector3 at = riderBody ? riderBody.position : s.position;
                bool collector = Catalog[i].Collector;
                if (!collector && s.rider < 0) continue;
                var stage = VehicleUpgrades.Stage((VehicleKind)i, s.level);
                float share = collector ? stage.CollectShare : StowShare;
                float range = collector ? stage.CollectRange : float.MaxValue;
                if (miner.Location == Station.CrewLocation.Planet && (collector || s.rider == miner.RiderId) &&
                    !LeftAlone(miner.RiderId, miner.Inventory, share))
                {
                    long moved = Gather(miner.Inventory, miner.transform.position, at, holds[i], share, range);
                    if (moved > 0)
                        miner.Notify(UI.Localization.Format(collector ? "collector.took" : "vehicle.stowed", moved / HarvestInventory.CubicMetre));
                }
                // Every linked guest on the planet: the collector takes any full pack in reach, a ridden vehicle its rider's.
                for (int seat = 1; miner.Crew != null && seat < Core.CrewRoster.MaxPlayers; seat++)
                {
                    if (!collector && s.rider != seat) continue;
                    var partner = miner.Crew.PackOnPlanet(seat, out Vector3 partnerAt);
                    if (partner == null || LeftAlone(seat, partner, share)) continue;
                    long moved = Gather(partner, partnerAt, collector ? at : partnerAt, holds[i], share, range);
                    if (moved > 0) miner.Crew.NoticeTo(seat, collector ? "collector.took" : "vehicle.stowed", (moved / HarvestInventory.CubicMetre).ToString());
                }
            }
        }

        /// <summary>
        /// A backpack its owner filled from a hold by hand is not gathered again: taking out from the saddle would be undone
        /// half a second later. The automatic comes back once the pack has been below <paramref name="share"/> (#485).
        /// </summary>
        private bool LeftAlone(int seat, HarvestInventory pack, float share)
        {
            if ((uint)seat >= (uint)filledByHand.Length || !filledByHand[seat]) return false;
            if (pack.Capacity <= 0 || pack.Amount < pack.Capacity * share) filledByHand[seat] = false;
            return filledByHand[seat];
        }

        /// <summary>Seats whose backpack was filled from a hold by hand (host only, not saved: it lasts until the pack empties).</summary>
        private readonly bool[] filledByHand = new bool[Core.CrewRoster.MaxPlayers];

        /// <summary>Moves a nearly full pack into the collector hold, material by material (stage 0 rule). Pure, also for tests.</summary>
        public static long Gather(HarvestInventory pack, Vector3 packAt, Vector3 collectorAt, HarvestInventory hold) =>
            Gather(pack, packAt, collectorAt, hold, CollectShare, CollectRange);

        /// <summary>Moves a pack that is at least <paramref name="share"/> full within <paramref name="range"/> into a hold. Pure.</summary>
        public static long Gather(HarvestInventory pack, Vector3 packAt, Vector3 collectorAt, HarvestInventory hold, float share, float range)
        {
            if (pack == null || hold == null || pack.Capacity <= 0 || pack.Amount < pack.Capacity * share) return 0;
            if ((packAt - collectorAt).sqrMagnitude > range * range) return 0;
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) moved += pack.TransferTo(hold, (MaterialId)m);
            return moved;
        }

        /// <summary>
        /// Transfer beam and beam throw (pure, also for tests): moves up to <paramref name="cubicMetresPerSecond"/> ×
        /// <paramref name="seconds"/> from one hold to another within <paramref name="range"/>, material by material.
        /// Returns the moved volume (cm³ units of <see cref="HarvestInventory"/>).
        /// </summary>
        public static long Transload(HarvestInventory source, Vector3 sourceAt, HarvestInventory target, Vector3 targetAt,
            float range, float cubicMetresPerSecond, float seconds)
        {
            if (source == null || target == null || ReferenceEquals(source, target) || source.Amount == 0 || !(range > 0)) return 0;
            if ((sourceAt - targetAt).sqrMagnitude > range * range) return 0;
            long budget = (long)((double)Math.Max(0, cubicMetresPerSecond) * Math.Max(0, seconds) * HarvestInventory.CubicMetre);
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots && budget > moved; m++)
                moved += source.TransferTo(target, (MaterialId)m, budget - moved);
            return moved;
        }

        /// <summary>
        /// Host: the hauler's transfer beam (stage 2+, ridden) pulls the holds of heavy vehicles within its reach; the
        /// excavator's beam throw (stage 4) feeds a hauler within reach that is ridden or has passive intake (stage 4).
        /// </summary>
        private void Transfer()
        {
            if (miner == null || (miner.Crew != null && miner.Crew.IsGuest) || Time.time < nextTransfer) return;
            nextTransfer = Time.time + TransferInterval;
            int h = (int)VehicleKind.HoverHauler;
            var hauler = state[h];
            var hold = holds[h];
            if (!hauler.owned || hold == null || hold.Free <= 0) return;
            var stage = VehicleUpgrades.Stage(VehicleKind.HoverHauler, hauler.level);
            Vector3 haulerAt = WorldPosition(h);
            if (stage.TransferRate > 0 && hauler.rider >= 0)
                for (int i = 0; i < state.Length; i++)
                    if (Catalog[i].Heavy && state[i].owned && holds[i] != null)
                        Transload(holds[i], WorldPosition(i), hold, haulerAt, stage.TransferRange, stage.TransferRate, TransferInterval);
            int b = (int)VehicleKind.BucketWheel;
            var excavator = VehicleUpgrades.Stage(VehicleKind.BucketWheel, state[b].level);
            if (state[b].owned && holds[b] != null && excavator.TransferRate > 0 && (hauler.rider >= 0 || stage.PassiveIntake))
                Transload(holds[b], WorldPosition(b), hold, haulerAt, excavator.TransferRange, excavator.TransferRate, TransferInterval);
        }

        /// <summary>
        /// The vehicle whose hold this crew member can reach by hand (<see cref="HoldAccess"/>): the one they ride, else the
        /// nearest one in reach on foot; null when there is none.
        /// </summary>
        public VehicleKind? HoldInReach(int seat, Vector3 at)
        {
            float best = float.MaxValue;
            VehicleKind? found = null;
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                if (!s.owned || holds[i] == null || !Catalog[i].OpenHold) continue;
                if (s.rider == seat) return (VehicleKind)i;
                Vector3 vehicle = WorldPosition(i);
                float d = (vehicle - at).sqrMagnitude;
                if (d < best && HoldAccess.InReach((VehicleKind)i, false, at, vehicle)) { best = d; found = (VehicleKind)i; }
            }
            return found;
        }

        /// <summary>
        /// Host: a crew member moves material between their backpack and an open hold, one material or everything
        /// (<see cref="MaterialId.None"/>). The same check for the local player and for a guest's request: owned, open, in
        /// reach. Returns the moved volume and the text key that says what happened.
        /// </summary>
        public long MoveHold(VehicleKind kind, int seat, HarvestInventory pack, Vector3 at, MaterialId material, bool stow, out string result)
        {
            result = "hold.far";
            if ((uint)kind >= (uint)state.Length || pack == null || (uint)material >= HarvestInventory.MaterialSlots) return 0;
            var s = state[(int)kind];
            var hold = holds[(int)kind];
            if (!s.owned || hold == null || !HoldAccess.InReach(kind, s.rider == seat, at, WorldPosition((int)kind))) return 0;
            long moved = stow ? HoldAccess.Stow(pack, hold, material) : HoldAccess.Take(hold, pack, material);
            if (moved > 0 && (uint)seat < (uint)filledByHand.Length) filledByHand[seat] = !stow;
            result = HoldAccess.ResultKey(moved, stow, pack, hold);
            return moved;
        }

        /// <summary>Where a vehicle is now, also while someone rides it (cargo docks, hold access).</summary>
        public Vector3 LivePosition(VehicleKind kind) => WorldPosition((int)kind);

        /// <summary>Where a vehicle is now: its rider for ridden hover vehicles, else the confirmed pose.</summary>
        private Vector3 WorldPosition(int index)
        {
            var s = state[index];
            if (!Catalog[index].Heavy && s.rider >= 0)
            {
                var rider = RiderTransform?.Invoke(s.rider);
                if (rider) return rider.position;
            }
            return s.position;
        }

        private void Update()
        {
            TickOrders(Time.deltaTime);
            Assembly?.Sync();
            Collect();
            Transfer();
            SettleParked();
            CrushPlants();
        }

        private float nextCrush;
        private readonly Vector3[] crushedAt = new Vector3[Catalog.Length];
        /// <summary>Host: plants run over by vehicles since the scene started, and the vehicle that took the last ones (sound).</summary>
        public int PlantsCrushed { get; private set; }
        public VehicleKind CrushedBy { get; private set; }

        /// <summary>
        /// Ridden vehicles make their way through the forest (no yield): hover vehicles flatten the undergrowth and must go
        /// round the trees, the heavy machines on tracks or legs push the trees over as well. Host only, a few times a second
        /// and only after a real step near the ground; the guests get the fallen plants with the next update.
        /// </summary>
        private void CrushPlants()
        {
            if (miner == null || planet == null || (miner.Crew != null && miner.Crew.IsGuest) || Time.time < nextCrush) return;
            nextCrush = Time.time + .15f;
            for (int i = 0; i < state.Length; i++)
            {
                if (!state[i].owned || state[i].rider < 0) continue;
                Vector3 at = WorldPosition(i);
                if ((at - crushedAt[i]).sqrMagnitude < .25f) continue;
                crushedAt[i] = at;
                var spec = Catalog[i];
                // A tunnelling machine deep below leaves the forest above alone.
                Vector3 local = planet.transform.InverseTransformPoint(at);
                if (Mathf.Abs(local.magnitude - planet.Earth.SurfaceRadius(local.normalized)) > Mathf.Max(2, spec.Size.y * .5f)) continue;
                Vector2 size = spec.Footprint;
                float radius = Mathf.Min(size.x, size.y) * .5f + .4f;
                int crushed = miner.ClearPlants(at, radius, !spec.Heavy);
                // Long machines: the circle at the bow as well.
                float bow = size.y * .5f - radius;
                if (spec.Heavy && bow > .5f) crushed += miner.ClearPlants(at + state[i].rotation * Vector3.forward * bow, radius, false);
                if (crushed <= 0) continue;
                PlantsCrushed += crushed;
                CrushedBy = (VehicleKind)i;
            }
        }

        private float nextSettle;

        /// <summary>
        /// B-17: a parked hover vehicle whose ground was dug away sinks onto the new ground (voxel ray, sees fresh cells at
        /// once). Host only; guests get the pose with the next vehicle update.
        /// </summary>
        private void SettleParked()
        {
            if (miner == null || planet == null || (miner.Crew != null && miner.Crew.IsGuest) || Time.time < nextSettle) return;
            nextSettle = Time.time + 1;
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                if (!s.owned || s.rider >= 0 || Catalog[i].Heavy || calling == i) continue;
                Vector3 up = (s.position - planet.transform.position).normalized;
                Vector3 origin = planet.transform.InverseTransformPoint(s.position + up * .5f);
                Vector3 down = planet.transform.InverseTransformDirection(-up);
                if (!planet.TryVoxelRay(origin, down, 80, out var point, out _, out _)) continue;
                float drop = Vector3.Dot(point - origin, down) - .5f;
                if (drop < .8f) continue;
                // Parked on a hall floor or a construction deck: that carries the vehicle, whatever was dug below.
                if (Structure != null && Physics.Raycast(s.position + up * .5f, -up, out var floor, 1.3f, Planets.Placement.PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore) &&
                    Structure(floor.collider)) continue;
                s.position = planet.transform.TransformPoint(point);
                Revision++;
            }
        }

        /// <summary>
        /// Host: drive input of a guest riding a heavy vehicle (steer, throttle, pitch/floor axes and the flags of
        /// <see cref="HeavyControl.Flags"/>: dig, strafe left, strafe right).
        /// </summary>
        public void RemoteDrive(int rider, Vector3 axes, int flags)
        {
            var kind = RiddenBy(rider);
            if (kind == null || !drivers[(int)kind.Value]) return;
            if (float.IsNaN(axes.x) || float.IsNaN(axes.y) || float.IsNaN(axes.z)) return;
            drivers[(int)kind.Value].Remote(new Vector2(Mathf.Clamp(axes.x, -1, 1), Mathf.Clamp(axes.y, -1, 1)), Mathf.Clamp(axes.z, -1, 1), flags);
        }

        /// <summary>Nearest owned, parked vehicle within its boarding reach of a world position.</summary>
        public VehicleKind? Nearby(Vector3 position)
        {
            float best = float.MaxValue;
            VehicleKind? found = null;
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                if (!s.owned || s.rider >= 0) continue;
                if (InReach(i, position, out float d) && d < best) { best = d; found = (VehicleKind)i; }
            }
            return found;
        }

        /// <summary>
        /// Whether a rider at a world point can board a vehicle: within its <see cref="VehicleSpec.MountReach"/> of the
        /// middle, and for a heavy machine also as near to its long axis as to its flank. The middle of the leviathan lies
        /// 30 m behind its maw: who got off into its last bite stood out of reach of a circle round the middle (QA-035 F-10).
        /// <paramref name="sqrDistance"/> is the squared distance that put the point in reach.
        /// </summary>
        private bool InReach(int index, Vector3 position, out float sqrDistance)
        {
            var s = state[index];
            var spec = Catalog[index];
            Vector3 offset = position - s.position;
            sqrDistance = offset.sqrMagnitude;
            float reach = spec.MountReach;
            if (sqrDistance <= reach * reach) return true;
            if (!spec.Heavy) return false;
            Vector2 size = spec.Footprint;
            Vector3 axis = s.rotation * Vector3.forward;
            float along = Mathf.Clamp(Vector3.Dot(offset, axis), -size.y * .5f, size.y * .5f);
            float flank = size.x * .5f + 3;
            sqrDistance = (offset - axis * along).sqrMagnitude;
            return sqrDistance <= flank * flank;
        }

        private void Show()
        {
            for (int i = 0; i < state.Length; i++)
            {
                bool appears = state[i].owned && (!bodies[i] || !bodies[i].gameObject.activeSelf);
                if (state[i].owned && !bodies[i])
                {
                    var spec = Catalog[i];
                    var root = new GameObject(spec.Name).transform;
                    root.SetParent(transform, false);
                    if (spec.Heavy) BuildHeavy(i, root);
                    else
                    {
                        var model = models ? models.Spawn(spec.Model, root, finish) : null;
                        if (!model) FieldProps.Part(root, "Rumpf", PrimitiveType.Capsule, Vector3.up * .8f, new Vector3(.8f, .5f, 2f),
                            new Color(.13f, .6f, .62f), finish).transform.localRotation = Quaternion.Euler(90, 0, 0);
                    }
                    var parts = new System.Collections.Generic.List<Transform>();
                    var legs = new System.Collections.Generic.List<Transform>();
                    foreach (Transform part in root.GetComponentsInChildren<Transform>())
                    {
                        if (part.name.StartsWith("Schweber") || part.name.StartsWith("Schwebekissen") || part.name.StartsWith("Ring")) parts.Add(part);
                        if (part.name.StartsWith("Bein")) legs.Add(part);
                    }
                    spinners[i] = parts.ToArray();
                    walkers[i] = legs.ToArray();
                    if (!spec.Heavy && root.childCount > 0) rigs[i] = VehicleRig.Create((VehicleKind)i, root, root.GetChild(0));
                    if (rigs[i] != null) rigs[i].Probe = groundBelow;
                    bodies[i] = root;
                    if (spec.Heavy) root.SetPositionAndRotation(state[i].position, state[i].rotation);
                }
                // A parked vehicle starts in the pose its assembly ended with, instead of easing into it.
                if (appears && rigs[i] != null && state[i].rider < 0)
                    rigs[i].Settle(Catalog[i].Dig, Assembly != null ? Assembly.LastTotal((VehicleKind)i) : VehicleOrders.AssemblyDuration((VehicleKind)i),
                        state[i].level, Catalog[i].Heavy ? 0 : HoldShare(i));
                // A vehicle that is gone took its cargo along: that is no unloading.
                if (!state[i].owned) watches[i] = default;
                if (bodies[i]) bodies[i].gameObject.SetActive(state[i].owned);
            }
        }

        /// <summary>
        /// The bare model of a type under <paramref name="root"/> as the parked vehicle shows it (heavy: fitted to the
        /// spec size, the excavator shifted onto its undercarriage), without hit boxes or driver: the assembly picture.
        /// </summary>
        internal Transform SpawnModel(VehicleKind kind, Transform root)
        {
            var spec = Catalog[(int)kind];
            if (!spec.Heavy)
            {
                var hover = models ? models.Spawn(spec.Model, root, finish) : null;
                if (!hover)
                    hover = FieldProps.Part(root, "Rumpf", PrimitiveType.Capsule, Vector3.up * .8f, new Vector3(.8f, .5f, 2f),
                        new Color(.13f, .6f, .62f), finish).transform;
                return hover;
            }
            var model = Machines.MachineModels.SpawnFitted(models, spec.Model, root, finish, spec.Size, out _);
            if (!model)
                return FieldProps.Part(root, "Rumpf", PrimitiveType.Cube, Vector3.up * spec.Size.y * .45f,
                    new Vector3(spec.Size.x, spec.Size.y * .6f, spec.Size.z * .8f), new Color(.98f, .6f, .16f), finish).transform;
            if (spec.Dig == VehicleDig.Strip)
            {
                var under = ModelLibrary.Find(model, "Unterwagen");
                if (under)
                {
                    Vector3 offset = root.InverseTransformPoint(under.position);
                    offset.y = 0;
                    model.localPosition -= offset;
                }
            }
            return model;
        }

        /// <summary>
        /// Heavy body: the model fitted to the spec size, hit boxes and the driver. The excavator gets a box for its
        /// tracks and one for the slewing machine house (none on the wheel) and its rig; its model is shifted so the
        /// undercarriage ("Unterwagen") sits on the vehicle origin.
        /// </summary>
        private void BuildHeavy(int index, Transform root)
        {
            var spec = Catalog[index];
            var model = Machines.MachineModels.SpawnFitted(models, spec.Model, root, finish, spec.Size, out var bounds);
            if (!model)
            {
                FieldProps.Part(root, "Rumpf", PrimitiveType.Cube, Vector3.up * spec.Size.y * .45f,
                    new Vector3(spec.Size.x, spec.Size.y * .6f, spec.Size.z * .8f), new Color(.98f, .6f, .16f), finish);
                FieldProps.Part(root, "Bohrkopf", PrimitiveType.Cylinder, new Vector3(0, spec.Size.y * .5f, spec.Size.z * .45f),
                    new Vector3(spec.Size.x * .8f, .6f, spec.Size.x * .8f), new Color(.62f, .38f, .95f), finish)
                    .transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            bool excavator = spec.Dig == VehicleDig.Strip;
            Transform house = null;
            if (excavator)
            {
                var under = model ? ModelLibrary.Find(model, "Unterwagen") : null;
                if (under)
                {
                    Vector3 offset = root.InverseTransformPoint(under.position);
                    offset.y = 0;
                    model.localPosition -= offset;
                }
                var tracks = root.gameObject.AddComponent<BoxCollider>();
                tracks.center = new Vector3(0, 1.75f, 0);
                tracks.size = new Vector3(spec.Footprint.x, 3.5f, spec.Footprint.y);
                house = new GameObject("Maschinenhaus").transform;
                house.SetParent(root, false);
                house.gameObject.layer = 2;
                var box = house.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0, 7.5f, -2f);
                box.size = new Vector3(10f, 8f, 14f);
            }
            else
            {
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
            }
            // Ignore Raycast: build previews, placement overlap and the driver's own blocker ray look through it.
            root.gameObject.layer = 2;
            var driver = root.gameObject.AddComponent<HeavyVehicleDriver>();
            driver.Initialize(this, (VehicleKind)index, holds[index], planet, excavator ? spec.Size.y : bounds.size.y);
            if (miner) driver.Connect(miner);
            drivers[index] = driver;
            if (model) rigs[index] = VehicleRig.Create((VehicleKind)index, root, model);
            // A walker or the leviathan with a saddle: the rider sits in it. The camera orbits its anchor, which leaves the
            // body: the view must not bob with every step. The borer has a cab and no camera anchor: its camera keeps to the roof.
            if (model && (spec.Dig == VehicleDig.Field || spec.Dig == VehicleDig.Maw || spec.Dig == VehicleDig.Tunnel) && ModelLibrary.Find(model, "Sitzpunkt") is { } saddle)
            {
                var view = ModelLibrary.Find(model, "Kamerapunkt");
                if (view) view.SetParent(root, true);
                driver.SetAnchors(saddle, view);
            }
            if (excavator)
            {
                var rig = root.gameObject.AddComponent<BucketWheelRig>();
                rig.Initialize(this, (VehicleKind)index, driver, house);
                driver.SetAnchors(rig.Seat, rig.CameraAnchor);
                driver.SetSlewRig(rig);
            }
        }

        private void LateUpdate()
        {
            Player.RadialPlayer sprungNow = null;
            for (int i = 0; i < state.Length; i++)
            {
                var body = bodies[i];
                if (body && state[i].owned && Catalog[i].Heavy) { AnimateHeavy(i, body); continue; }
                // Heavy vehicles are placed by their driver.
                if (!body || !state[i].owned || Catalog[i].Heavy) continue;
                var s = state[i];
                if (calling == i && s.rider < 0)
                {
                    // Called: an arc from where it was to the landing spot beside the rider.
                    float t = Mathf.Clamp01((Time.time - callStart) / CallSeconds);
                    Vector3 up = (s.position - planet.transform.position).normalized;
                    Vector3 at = Vector3.Lerp(callFrom, s.position, t * t * (3 - 2 * t)) + up * (Mathf.Sin(t * Mathf.PI) * 12);
                    body.SetPositionAndRotation(at, s.rotation);
                    if (t >= 1) calling = -1;
                    continue;
                }
                float hover = Bob(i);
                var rider = s.rider >= 0 ? RiderTransform?.Invoke(s.rider) : null;
                if (rider)
                {
                    // The model hovers under the rider's feet (capsule centre 1.1 m above its lower end). The local rider
                    // turns with the view, which moves every frame; the body itself turns in physics steps (#472).
                    Quaternion facing = rider.TryGetComponent<Player.RadialPlayer>(out var local) ? local.ViewRotation : rider.rotation;
                    body.SetPositionAndRotation(rider.position - facing * Vector3.up * (RiderRise - hover), facing);
                    if (local && rigs[i] != null && rigs[i].Springs != null) sprungNow = local;
                }
                else body.SetPositionAndRotation(s.position + s.rotation * Vector3.up * ((.12f + hover) * (rigs[i] != null ? rigs[i].Lift : 1)), s.rotation);
                float now = Time.time;
                watches[i].See(holds[i] != null ? holds[i].Amount : 0, now);
                // Taking material in shows on the mouth of the collector and on the dish of the parked hauler (passive intake);
                // what the others take in shows as load.
                bool collector = Catalog[i].Collector;
                bool taking = watches[i].Gathering(now) &&
                    (collector || (s.rider < 0 && VehicleUpgrades.Stage((VehicleKind)i, s.level).PassiveIntake));
                if (rigs[i] != null)
                    rigs[i].Step(Time.deltaTime, body.up, s.rider >= 0, (float)Progression.Balancing.ProgressionBalance.WalkSpeed * SpeedFactor((VehicleKind)i), s.level,
                        taking, collector ? watches[i].Gulp(now) : 0, HoldShare(i), watches[i].Emptying(now));
                else if (spinners[i] != null)
                    foreach (var part in spinners[i]) part.localRotation = Quaternion.Euler(0, Time.time * (s.rider >= 0 ? 360 : 60), 0);
                // The rider sits on the sprung body, not on the capsule that the hover spring carries over the ground.
                if (sprungNow && rider && sprungNow.transform == rider) sprungNow.LiftEyes(rigs[i].Springs.Heave);
            }
            if (sprungRider && sprungRider != sprungNow) sprungRider.LiftEyes(0);
            sprungRider = sprungNow;
        }

        /// <summary>Middle of the rider's capsule over the origin of a hover vehicle (m).</summary>
        private const float RiderRise = 1.05f;

        private static float Bob(int index) => Mathf.Sin(Time.time * 2.2f + index) * .05f;

        /// <summary>
        /// Hover vehicles: the model's seat ("Sitzpunkt", on the sprung body) in the frame of the rider's capsule, for the figure
        /// of a crew member. False for heavy vehicles, whose driver places the rider on the seat itself.
        /// </summary>
        public bool Saddle(VehicleKind kind, out Vector3 seat)
        {
            int i = (int)kind;
            seat = default;
            var body = bodies[i];
            if (!body || Catalog[i].Heavy) return false;
            if (!saddles[i] && !(saddles[i] = ModelLibrary.Find(body, "Sitzpunkt"))) return false;
            seat = body.InverseTransformPoint(saddles[i].position) + Vector3.up * (Bob(i) - RiderRise);
            return true;
        }

        private readonly Transform[] saddles = new Transform[Catalog.Length];

        /// <summary>Share of a hold in use (0 … 1), 0 without a hold.</summary>
        private float HoldShare(int index)
        {
            var hold = holds[index];
            return hold != null && hold.Capacity > 0 ? Mathf.Clamp01((float)((double)hold.Amount / hold.Capacity)) : 0;
        }

        /// <summary>Heavy bodies: rings turn while digging, legs swing while the body moves.</summary>
        private void AnimateHeavy(int i, Transform body)
        {
            if (animated[i] == Time.frameCount) return;
            animated[i] = Time.frameCount;
            float dt = Time.deltaTime;
            // Also on a guest, which reads the work of borer and leviathan from the replicated state.
            bool digging = drivers[i] && drivers[i].ShownDigging;
            if (rigs[i] != null)
            {
                var stage = Stage((VehicleKind)i);
                var driver = drivers[i];
                bool field = driver && driver.Spec.Dig == VehicleDig.Field, maw = driver && driver.Spec.Dig == VehicleDig.Maw;
                // Shows its hold: the crawler's load, ore heap, level pointer and bunker doors of the borer and the bucket wheel.
                bool hold = field || (driver && (driver.Spec.Dig == VehicleDig.Tunnel || driver.Spec.Dig == VehicleDig.Strip));
                // The leviathan has no hold: its petals wind up from bite to bite, the gullet fills with them and the layers go to orbit.
                rigs[i].Step(dt, body.up, state[i].rider >= 0, stage.DriveSpeed > 0 ? stage.DriveSpeed : 6, state[i].level,
                    field ? driver.ShownDigging && !driver.Charging : digging, maw ? driver.BiteProgress : field ? driver.ChargeShare : 0,
                    maw ? driver.GulletShare : hold ? driver.LoadShare : 0, maw ? driver.ShownSwallowing : hold && driver.ShownUnloading,
                    maw ? driver.ShownClimb : 0, field ? driver.ShownDischarge : 0, field ? driver.ShownCooldown : 0, hold && driver.Full);
                return;
            }
            if (spinners[i] != null && digging)
                for (int k = 0; k < spinners[i].Length; k++) spinners[i][k].Rotate(0, 0, (k % 2 == 0 ? 180 : -140) * dt, Space.Self);
            float moved = (body.position - lastBodyPosition[i]).magnitude;
            lastBodyPosition[i] = body.position;
            if (walkers[i] == null || walkers[i].Length == 0 || moved > 5) return;
            stride[i] += moved * 2.2f;
            for (int k = 0; k < walkers[i].Length; k++)
            {
                float phase = stride[i] + (k % 2 == 0 ? 0 : Mathf.PI) + k * .5f;
                walkers[i][k].localRotation = Quaternion.Euler(Mathf.Sin(phase) * (moved > 1e-4f ? 18 : 0), 0, 0);
            }
        }

        public VehicleSnapshot[] Capture(bool parkRiders)
        {
            var copy = new VehicleSnapshot[state.Length];
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                var c = new VehicleSnapshot
                {
                    owned = s.owned, position = s.position, rotation = s.rotation, rider = parkRiders ? -1 : s.rider, level = s.level,
                    workLevel = s.workLevel, slew = parkRiders ? 0 : s.slew,
                    mode = parkRiders ? (int)HeavyControl.Settled((VehicleKind)i, (HeavyMode)s.mode) : s.mode, pattern = s.pattern, aim = s.aim,
                    order = s.order, orderSeconds = s.orderSeconds, orderPaid = s.orderPaid, orderAtBase = s.orderAtBase,
                    orderWorkshop = s.orderWorkshop, orderTotal = s.orderTotal, orderPlaced = s.orderPlaced,
                    orderPosition = s.orderPosition, orderRotation = s.orderRotation
                };
                if (parkRiders && s.rider >= 0 && bodies[i] && !Catalog[i].Heavy)
                {
                    c.position = bodies[i].position;
                    c.rotation = bodies[i].rotation;
                }
                if (holds[i] != null && holds[i].Amount > 0)
                {
                    c.cargo = new long[HarvestInventory.MaterialSlots];
                    for (int m = 1; m < c.cargo.Length; m++) c.cargo[m] = holds[i].AmountOf((MaterialId)m);
                }
                copy[i] = c;
            }
            return copy;
        }

        /// <summary>
        /// Applies a validated state. <paramref name="full"/> (load, join) also resets the heavy drivers (running
        /// digs, seat) without moving the local player, who is placed by the snapshot itself, and sets the slew to 0.
        /// After a migrated save (v16) the host moves an excavator whose new track footprint does not fit its old place
        /// to its parking site, together with its cargo; the terrain is not changed.
        /// </summary>
        public void Restore(VehicleSnapshot[] saved, bool full = false)
        {
            if (full) Loads++;
            // A loaded or joined state knows no flight of the collector; reading the state (save, crew update) leaves it alone.
            if (full) calling = -1;
            for (int i = 0; i < state.Length; i++)
            {
                var s = saved != null && i < saved.Length && saved[i] != null ? saved[i] : new VehicleSnapshot();
                state[i] = new VehicleSnapshot
                {
                    owned = s.owned, position = s.position, rotation = s.rotation, rider = s.owned ? s.rider : -1, level = s.owned ? s.level : 0,
                    workLevel = s.owned && StripBench.IsPlausible(s.workLevel) ? s.workLevel : 0,
                    slew = full || !s.owned || float.IsNaN(s.slew) ? 0 : s.slew,
                    mode = !s.owned ? 0 : (int)(full ? HeavyControl.Settled((VehicleKind)i, HeavyControl.Sanitize((VehicleKind)i, s.mode))
                        : HeavyControl.Sanitize((VehicleKind)i, s.mode)),
                    pattern = s.owned ? (int)HeavyControl.Sanitize((VehicleKind)i, s.pattern, VehicleUpgrades.Stage((VehicleKind)i, s.level)) : 0,
                    aim = s.owned ? PlausibleAim(s.aim) : 0
                };
                // An open build order travels with the entry (validated: only for vehicles not owned yet). It is paid,
                // so loading never charges again; it delivers once on the host.
                if (!s.owned && VehicleOrders.Open(s))
                {
                    state[i].order = s.order;
                    state[i].orderSeconds = s.orderSeconds;
                    state[i].orderPaid = s.orderPaid;
                    state[i].orderAtBase = s.orderAtBase;
                    state[i].orderWorkshop = s.orderWorkshop;
                    state[i].orderTotal = s.orderTotal;
                    state[i].orderPlaced = s.orderPlaced;
                    state[i].orderPosition = s.orderPosition;
                    state[i].orderRotation = s.orderRotation;
                }
                if (full && drivers[i]) drivers[i].ResetAfterLoad();
                if (full) watches[i] = default;
                long capacity = Catalog[i].CargoCapacityAt(state[i].level);
                if (holds[i] == null && capacity > 0 && !Catalog[i].Heavy) holds[i] = new HarvestInventory(capacity);
                var hold = holds[i];
                if (hold == null) continue;
                hold.Empty();
                if (capacity <= 0)
                {
                    // Hover bike below stage 2: no saddlebags (heavy holds are never dropped, their driver keeps them).
                    if (!Catalog[i].Heavy) holds[i] = null;
                    continue;
                }
                hold.Resize(capacity);
                if (s.owned && s.cargo != null)
                    for (int m = 1; m < s.cargo.Length && m < HarvestInventory.MaterialSlots; m++)
                        if (s.cargo[m] > 0) hold.TryAdd((MaterialId)m, s.cargo[m]);
            }
            if (full && saved != null && (miner == null || miner.Crew == null || !miner.Crew.IsGuest))
                for (int i = 0; i < saved.Length && i < state.Length; i++)
                {
                    if (saved[i] == null || !saved[i].migrated) continue;
                    saved[i].migrated = false;
                    if (Catalog[i].Dig == VehicleDig.Strip) Relocate(i);
                }
            Revision++;
            Show();
            if (full)
                for (int i = 0; i < state.Length; i++)
                    if (drivers[i] && bodies[i]) bodies[i].SetPositionAndRotation(state[i].position, state[i].rotation);
        }

        /// <summary>
        /// Host: if the parked excavator's track footprint does not stand on even ground (fewer than four probes, a
        /// spread above its step height, or buried), it moves to its parking site with its cargo. Returns whether it moved.
        /// </summary>
        public bool RelocateExcavatorIfBlocked()
        {
            bool moved = Relocate((int)VehicleKind.BucketWheel);
            if (!moved) return false;
            var body = bodies[(int)VehicleKind.BucketWheel];
            var s = state[(int)VehicleKind.BucketWheel];
            if (body) body.SetPositionAndRotation(s.position, s.rotation);
            Revision++;
            return true;
        }

        private bool Relocate(int index)
        {
            var s = state[index];
            if (!s.owned || s.rider >= 0 || planet == null || basePad == null || placement == null || Fits(index)) return false;
            ParkingSpot(index, out s.position, out s.rotation);
            s.workLevel = 0;
            s.slew = 0;
            return true;
        }

        /// <summary>The track footprint of a parked vehicle stands on even, free ground (voxel probes, no allocation).</summary>
        private bool Fits(int index)
        {
            var spec = Catalog[index];
            var s = state[index];
            float climb = spec.Climb > 0 ? spec.Climb : 1.6f;
            Vector3 local = planet.transform.InverseTransformPoint(s.position);
            Vector3 heading = planet.transform.InverseTransformDirection(s.rotation * Vector3.forward);
            StripBench.Measure(planet.Data, planet.CellSize, local, heading, spec.Footprint, climb + .5f, climb + 2, fitProbes);
            StripBench.Decide(0, fitProbes, fitProbes.Length, false, fitScratch, out float stand, out float spread, out int hits);
            return hits >= StripBench.MinProbes && spread <= climb && Mathf.Abs(stand - local.magnitude) <= climb;
        }

        /// <summary>
        /// Save v16 → v17 (called by <see cref="Core.ExpeditionSnapshot"/> before validation; never throws): the drift
        /// collector, crystal crawler and leviathan keep their levels (same stages as before), every other type starts
        /// at stage 0; working level and slew are unset. An owned excavator is marked so the host checks its larger
        /// track footprint after loading. Null arrays and entries are skipped; cargo stays as it was (every stage-0 hold
        /// is at least as large as in v16).
        /// </summary>
        public static void MigrateFromV16(VehicleSnapshot[] vehicles)
        {
            if (vehicles == null) return;
            for (int i = 0; i < vehicles.Length; i++)
            {
                var s = vehicles[i];
                if (s == null) continue;
                bool keeps = i == (int)VehicleKind.DriftCollector || i == (int)VehicleKind.CrystalCrawler || i == (int)VehicleKind.Leviathan;
                if (!keeps) s.level = 0;
                s.workLevel = 0;
                s.slew = 0;
                s.migrated = s.owned && i == (int)VehicleKind.BucketWheel;
            }
        }

        public static void Validate(VehicleSnapshot[] saved)
        {
            if (saved == null) return;
            if (saved.Length > Catalog.Length) throw new InvalidDataException("Ungültige Fahrzeuge.");
            // One vehicle per crew seat at most (bit per seat).
            int riding = 0;
            for (int i = 0; i < saved.Length; i++)
            {
                var s = saved[i];
                if (s == null) continue;
                if (s.level < 0 || s.level > VehicleUpgrades.MaxLevel((VehicleKind)i) || (s.level > 0 && !s.owned))
                    throw new InvalidDataException("Ungültige Fahrzeugstufe.");
                if (!StripBench.IsPlausible(s.workLevel) || s.workLevel > Core.MinerSnapshot.MaxPoseDistance ||
                    (s.workLevel != 0 && (!s.owned || Catalog[i].Dig != VehicleDig.Strip)))
                    throw new InvalidDataException("Ungültige Arbeitsebene.");
                if (float.IsNaN(s.slew) || Mathf.Abs(s.slew) > 180.01f) throw new InvalidDataException("Ungültiger Schwenkwinkel.");
                VehicleOrders.Validate(s);
                ValidateCargo(s, Catalog[i]);
                if (!s.owned) { if (s.rider >= 0) throw new InvalidDataException("Ungültiges Fahrzeug."); continue; }
                if (s.rider < -1 || s.rider >= Core.CrewRoster.MaxPlayers || (!s.owned && s.rider >= 0) || s.position.sqrMagnitude > Core.MinerSnapshot.MaxPoseDistance * Core.MinerSnapshot.MaxPoseDistance ||
                    !(Quaternion.Dot(s.rotation, s.rotation) > .99f && Quaternion.Dot(s.rotation, s.rotation) < 1.01f))
                    throw new InvalidDataException("Ungültiges Fahrzeug.");
                if (s.rider < 0) continue;
                if ((riding & (1 << s.rider)) != 0) throw new InvalidDataException("Doppelter Fahrer.");
                riding |= 1 << s.rider;
            }
        }

        /// <summary>Cargo (v15, holds per stage since v17): only owned vehicles carry material, at most their stage's hold.</summary>
        private static void ValidateCargo(VehicleSnapshot s, VehicleSpec spec)
        {
            if (s.cargo == null || s.cargo.Length == 0) return;
            if (s.cargo.Length != HarvestInventory.MaterialSlots || s.cargo[0] != 0) throw new InvalidDataException("Ungültige Fahrzeugladung.");
            long total = 0, capacity = spec.CargoCapacityAt(s.level);
            foreach (long amount in s.cargo)
            {
                if (amount < 0 || amount > capacity - total) throw new InvalidDataException("Ungültige Fahrzeugladung.");
                total += amount;
            }
            if (total > 0 && (!s.owned || capacity <= 0)) throw new InvalidDataException("Fahrzeugladung ohne Fahrzeug.");
        }

        /// <summary>Material in the cargo holds of all vehicles (material balance).</summary>
        public static long Holding(VehicleSnapshot[] saved, MaterialId material)
        {
            if (saved == null) return 0;
            long total = 0;
            foreach (var s in saved)
                if (s?.cargo != null && (int)material < s.cargo.Length) total += s.cargo[(int)material];
            return total;
        }

        private void OnDestroy()
        {
            Assembly?.Dispose();
            if (finish) Destroy(finish);
        }
    }
}
