using System;
using System.IO;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>Drivable vehicles. Values are save and network data: append only.</summary>
    public enum VehicleKind
    {
        HoverBike = 0,
        HoverHauler = 1,
        /// <summary>Giant tunnel borer (model DrillTank): bores an 8-m tube along its pitched heading.</summary>
        GiantDrill = 2,
        /// <summary>Bucket-wheel strip excavator: levels the ground ahead in wide benches.</summary>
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

    public readonly struct VehicleSpec
    {
        private readonly string name, description;
        /// <summary>Display name in the current language (authored in German).</summary>
        public string Name => UI.Localization.Data(name);
        public string Description => UI.Localization.Data(description);
        public readonly int Price, RequiredContracts;
        /// <summary>Walking speed factor while riding (hover vehicles).</summary>
        public readonly float SpeedFactor;
        public readonly GameModel Model;
        /// <summary>Heavy vehicles: how they dig, cargo hold, body size (x width, y height, z length), speeds and cut radius.</summary>
        public readonly VehicleDig Dig;
        public readonly int CargoCubicMetres;
        public readonly Vector3 Size;
        public readonly float DriveSpeed, DigSpeed, CutRadius;
        /// <summary>Alien vehicles: delivery threshold before the bank sells it (a threshold, nothing is used up).</summary>
        public readonly MaterialId DeliveredMaterial;
        public readonly int DeliveredCubicMetres;
        /// <summary>Drift collector: full backpacks within this distance empty into the hold (m), 0 for other vehicles.</summary>
        public readonly float CollectRange;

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
        }

        /// <summary>Mining vehicle: driven kinematically, digs into its cargo hold, unloads at beam hoppers.</summary>
        public bool Heavy => Dig != VehicleDig.None;
        /// <summary>Hover vehicle with a hold that gathers full backpacks (drift collector).</summary>
        public bool Collector => CollectRange > 0;
        public bool HasCargo => CargoCubicMetres > 0;
        public long CargoCapacity => CargoCubicMetres * HarvestInventory.CubicMetre;
        /// <summary>Hold at an upgrade level: doubled per level (alien vehicles).</summary>
        public long CargoCapacityAt(int level) => CargoCapacity << Mathf.Clamp(level, 0, VehicleBay.MaxLevel);
        /// <summary>Only the alien vehicles take upgrades (bigger hold).</summary>
        public bool Upgradable => Collector || Dig == VehicleDig.Field || Dig == VehicleDig.Maw;
        /// <summary>Leviathan: the maw sends its mass straight to orbit, there is no hold.</summary>
        public bool OrbitSuction => Dig == VehicleDig.Maw;
        /// <summary>Cut radius at an upgrade level: the leviathan's maw grows by a quarter per level (16 / 20 / 24 m).</summary>
        public float CutRadiusAt(int level) => OrbitSuction ? CutRadius * (1 + .25f * Mathf.Clamp(level, 0, VehicleBay.MaxLevel)) : CutRadius;
        /// <summary>Credits for the next level (×3, then ×8 the price), 0 when maxed or not upgradable.</summary>
        public int UpgradePrice(int level) => !Upgradable || level >= VehicleBay.MaxLevel ? 0 : Price * (level == 0 ? 3 : 8);
        /// <summary>Distance from the parked pose within which a rider can board.</summary>
        public float MountReach => Heavy || Collector ? Mathf.Max(Size.x, Size.z) * .5f + 3 : VehicleBay.MountReach;
        /// <summary>Beam hoppers within this distance take the cargo (heavy vehicles).</summary>
        public float UnloadRange => Mathf.Max(Size.x, Size.z) * .5f + 8;
    }

    [Serializable]
    public sealed class VehicleSnapshot
    {
        public bool owned;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        /// <summary>-1 parked, 0 host, 1 guest. A save always stores parked vehicles.</summary>
        public int rider = -1;
        /// <summary>
        /// Version 15: cargo hold of a heavy vehicle indexed by <see cref="MaterialId"/>; null or empty (older saves,
        /// hover vehicles) = empty hold. Part of the material balance.
        /// </summary>
        public long[] cargo;
        /// <summary>Version 16: upgrade level (0–<see cref="VehicleBay.MaxLevel"/>); 0 in older saves.</summary>
        public int level;
    }

    /// <summary>
    /// The crew's vehicles: bought at the station bank with shared credits, parked beside the base pad, ridden with E.
    /// Hover vehicles use the player's own radial-gravity physics with a speed boost; the model hovers under the rider.
    /// Heavy mining vehicles (<see cref="VehicleSpec.Heavy"/>) are driven by <see cref="HeavyVehicleDriver"/>: the rider
    /// sits on the roof, the host simulates pose, digging and unloading. The host owns the state; a guest asks to mount
    /// and drive and follows the host's decision.
    /// </summary>
    public sealed class VehicleBay : MonoBehaviour
    {
        public const float MountReach = 3.6f;
        /// <summary>Highest vehicle level (save v16; the alien vehicles use it for their cargo hold).</summary>
        public const int MaxLevel = 2;
        private static readonly VehicleSpec[] Catalog =
        {
            new VehicleSpec("HoverBike", "Schwebe-Bike · 2,6× Tempo", 150, 2, 2.6f, GameModel.HoverBike),
            new VehicleSpec("HoverHauler", "Schwerer Schwebe-Transporter · 2× Tempo", 420, 10, 2f, GameModel.HoverHauler),
            new VehicleSpec("Riesenbohrer", "Tunnelbohrer · 1500 m³",
                900, 5, 1, GameModel.DrillTank, VehicleDig.Tunnel, 1500, new Vector3(5.5f, 4.5f, 10f), 6, 2.5f, 4),
            new VehicleSpec("Schaufelradbagger", "Tagebau-Bagger · 4000 m³",
                1600, 8, 1, GameModel.BucketWheelDrill, VehicleDig.Strip, 4000, new Vector3(8f, 7f, 14f), 4.5f, 2.2f, 7),
            new VehicleSpec("Schwebe-Sammler", "Sammelt Rucksäcke · 2,4× Tempo",
                350, 4, 2.4f, GameModel.AlienDriftCollector, VehicleDig.None, 400, new Vector3(4.4f, .9f, 3.6f), 0, 0, 0,
                collectRange: CollectRange),
            new VehicleSpec("Kristall-Krabbler", "Läufer · Schneise 14 m · 6000 m³",
                2400, 10, 1, GameModel.AlienCrystalCrawler, VehicleDig.Field, 6000, new Vector3(9f, 4.5f, 10f), 5, 3, 2.5f,
                MaterialId.Crystal, 200),
            new VehicleSpec("Leviathan", "Schwimmt durch Fels · Schlund",
                60000, 16, 1, GameModel.AlienLeviathan, VehicleDig.Maw, 0, new Vector3(26f, 18f, 60f), 12, 8, 16,
                MaterialId.CoreMaterial, 200),
        };
        /// <summary>Drift collector: reach of the gathering beam (m), backpack share that counts as full, seconds per check.</summary>
        public const float CollectRange = 30, CollectShare = .75f, CollectInterval = .5f, CallSeconds = 2.2f;
        private float nextCollect;
        private int calling = -1;
        private float callStart;
        private Vector3 callFrom;
        public static int Count => Catalog.Length;
        public static VehicleSpec Spec(VehicleKind kind) => Catalog[(int)kind];

        private readonly VehicleSnapshot[] state = new VehicleSnapshot[Catalog.Length];
        private readonly Transform[] bodies = new Transform[Catalog.Length];
        private readonly Transform[][] spinners = new Transform[Catalog.Length][];
        /// <summary>Legs of walking vehicles (crawler "Bein0".."Bein5"), swung while it moves.</summary>
        private readonly Transform[][] walkers = new Transform[Catalog.Length][];
        private readonly Vector3[] lastBodyPosition = new Vector3[Catalog.Length];
        private readonly float[] stride = new float[Catalog.Length];
        /// <summary>Cargo holds of heavy vehicles (null for hover vehicles).</summary>
        private readonly HarvestInventory[] holds = new HarvestInventory[Catalog.Length];
        private readonly HeavyVehicleDriver[] drivers = new HeavyVehicleDriver[Catalog.Length];
        private VoxelPlanet planet;
        private Transform basePad;
        private ModelLibrary models;
        private Material finish;
        private EarthMining miner;
        public int Revision { get; private set; }
        /// <summary>Returns the transform of a rider (0 host, 1 guest) on this machine, or null if not present.</summary>
        public Func<int, Transform> RiderTransform { get; set; }

        private Planets.Placement.PlanetPlacement placement;
        private Func<Planets.Placement.PlacementResult, Planets.Placement.PlacementResult> heavyParking;

        public void Initialize(VoxelPlanet moon, Transform pad, ModelLibrary library, Planets.Placement.PlanetPlacement placement)
        {
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            planet = moon;
            basePad = pad;
            models = library;
            finish = FieldProps.Finish();
            heavyParking = HeavyParking;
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
        public int Rider(VehicleKind kind) => state[(int)kind].rider;
        public Transform Body(VehicleKind kind) => bodies[(int)kind];
        /// <summary>Cargo hold of a heavy vehicle, null for hover vehicles.</summary>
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

        /// <summary>Vehicle ridden by a rider, or null.</summary>
        public VehicleKind? RiddenBy(int rider)
        {
            for (int i = 0; i < state.Length; i++) if (state[i].owned && state[i].rider == rider) return (VehicleKind)i;
            return null;
        }

        public int Level(VehicleKind kind) => state[(int)kind].level;

        public static bool Unlocked(VehicleKind kind, EarthFreight wallet)
        {
            var spec = Spec(kind);
            if (wallet == null || wallet.CompletedContracts < spec.RequiredContracts) return false;
            return spec.DeliveredMaterial == MaterialId.None ||
                wallet.Delivered(spec.DeliveredMaterial) >= spec.DeliveredCubicMetres * HarvestInventory.CubicMetre;
        }

        /// <summary>Bank: next level of an owned alien vehicle (bigger hold), host decides.</summary>
        public bool TryUpgrade(VehicleKind kind, EarthFreight wallet, bool atBank)
        {
            if ((uint)kind >= (uint)Catalog.Length || !atBank || !Owned(kind) || wallet == null) return false;
            var s = state[(int)kind];
            int price = Catalog[(int)kind].UpgradePrice(s.level);
            if (price <= 0 || !wallet.Spend(price)) return false;
            s.level++;
            holds[(int)kind]?.Expand(Catalog[(int)kind].CargoCapacityAt(s.level));
            Revision++;
            return true;
        }

        /// <summary>Bank purchase (host decides). The vehicle appears parked beside the base pad.</summary>
        public bool TryBuy(VehicleKind kind, EarthFreight wallet, bool atBank)
        {
            if ((uint)kind >= (uint)Catalog.Length || !atBank || Owned(kind) || !Unlocked(kind, wallet)) return false;
            if (!wallet.Spend(Spec(kind).Price)) return false;
            var s = state[(int)kind];
            s.owned = true;
            s.rider = -1;
            ParkingSpot((int)kind, out s.position, out s.rotation);
            Revision++;
            Show();
            return true;
        }

        /// <summary>Developer mode only: adds a parked vehicle without credits or contracts, or removes it.</summary>
        internal void SetOwned(VehicleKind kind, bool owned)
        {
            var s = state[(int)kind];
            if (s.owned == owned) return;
            s.owned = owned;
            s.rider = -1;
            if (owned) ParkingSpot((int)kind, out s.position, out s.rotation);
            // A removed vehicle takes its cargo along: only developer sessions (no material balance) get here.
            else holds[(int)kind]?.Empty();
            Revision++;
            Show();
        }

        /// <summary>Parking pose beside the base pad through the shared placement rules (slope, overlap, base zones).</summary>
        private void ParkingSpot(int index, out Vector3 position, out Quaternion rotation)
        {
            Vector3 up = (basePad.position - planet.transform.position).normalized;
            Vector3 side = Vector3.Cross(up, basePad.forward).normalized;
            if (Catalog[index].Heavy)
            {
                // Giant machines park further out, facing away from the base, clear of every base zone.
                Vector3 far = basePad.position + side * (24 + (index - 2) * 16);
                var heavy = placement.Site(Planets.Placement.PlaceableKind.Vehicle,
                    planet.transform.InverseTransformDirection(far - planet.transform.position), side, 0, 12, heavyParking);
                position = heavy.Pose.position;
                rotation = heavy.Pose.rotation;
                return;
            }
            Vector3 guess = basePad.position + side * (3.6f + index * 3.4f) - basePad.forward * 1.5f;
            var site = placement.Site(Planets.Placement.PlaceableKind.Vehicle, planet.transform.InverseTransformDirection(guess - planet.transform.position),
                basePad.forward, 0, 3);
            position = site.Pose.position;
            rotation = site.Pose.rotation;
        }

        /// <summary>Heavy parking: keep the protected radius of elevator and pad free (the machines are large).</summary>
        private Planets.Placement.PlacementResult HeavyParking(Planets.Placement.PlacementResult result) =>
            miner != null && miner.NearBase(result.Pose.position) ? result.Reject("place.robotBase") : result;

        /// <summary>Mount request of a rider standing at a world position (host decides).</summary>
        public bool TryMount(VehicleKind kind, int rider, Vector3 position)
        {
            if ((uint)kind >= (uint)Catalog.Length || (uint)rider > 1 || RiddenBy(rider) != null) return false;
            var s = state[(int)kind];
            float reach = Catalog[(int)kind].MountReach;
            if (!s.owned || s.rider >= 0 || (s.position - position).sqrMagnitude > reach * reach) return false;
            s.rider = rider;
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
            // Park on the ground below the rider (same rules as every placement); the rider never blocks itself.
            var site = placement.Site(Planets.Placement.PlaceableKind.Vehicle, planet.transform.InverseTransformDirection(position - planet.transform.position),
                rotation * Vector3.forward, 0, 1.5f, null, RiderTransform?.Invoke(rider));
            if (site.Contacts > 0)
            {
                s.position = site.Pose.position;
                s.rotation = site.Pose.rotation;
            }
            else
            {
                Vector3 up = (position - planet.transform.position).normalized;
                s.position = position - up * 1.1f;
                s.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(rotation * Vector3.forward, up), up);
            }
            Revision++;
            Show();
            return true;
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
            if (NearIntake(bodies[(int)kind.Value] ? bodies[(int)kind.Value].position : state[(int)kind.Value].position, Catalog[(int)kind.Value]) &&
                holds[(int)kind.Value].Amount > 0)
                return miner.UnloadAt(holds[(int)kind.Value]);
            Dismount(rider, Vector3.zero, Quaternion.identity);
            return UI.Localization.Text("heavy.parked");
        }

        /// <summary>
        /// E while riding (host decides for both riders): heavy vehicles see <see cref="UseHeavy"/>; the drift collector
        /// unloads its hold at the elevator intake or a beam hopper, otherwise the rider gets off. Null when the rider got off
        /// without a message.
        /// </summary>
        public string Use(int rider, Vector3 position, Quaternion rotation)
        {
            var kind = RiddenBy(rider);
            if (kind == null) return null;
            var spec = Catalog[(int)kind.Value];
            if (spec.Heavy) return UseHeavy(rider);
            var hold = holds[(int)kind.Value];
            if (spec.Collector && hold != null && hold.Amount > 0 && miner != null)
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
            Vector3.Distance(world, miner.Elevator.transform.position) < miner.Elevator.PlatformRadius + Mathf.Max(spec.Size.x, spec.Size.z) * .5f + 6;

        /// <summary>
        /// V: a parked drift collector flies to the rider (host decides). It lands beside the given world position through
        /// the shared placement rules; the body flies there in <see cref="CallSeconds"/>.
        /// </summary>
        public bool TryCall(int rider, Vector3 position, Quaternion rotation)
        {
            if ((uint)rider > 1 || RiddenBy(rider) != null) return false;
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                if (!Catalog[i].Collector || !s.owned || s.rider >= 0) continue;
                Vector3 up = (position - planet.transform.position).normalized;
                Vector3 side = Vector3.Cross(up, rotation * Vector3.forward).normalized;
                var site = placement.Site(Planets.Placement.PlaceableKind.Vehicle,
                    planet.transform.InverseTransformDirection(position + side * 4 - planet.transform.position), rotation * Vector3.forward, 0, 4,
                    null, RiderTransform?.Invoke(rider));
                if (site.Contacts == 0) return false;
                callFrom = bodies[i] ? bodies[i].position : s.position;
                s.position = site.Pose.position;
                s.rotation = site.Pose.rotation;
                calling = i;
                callStart = Time.time;
                Revision++;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Host: the drift collector gathers backpacks that are at least <see cref="CollectShare"/> full within its
        /// reach (its own rider, the partner, anyone near it parked). Returns the moved volume of the local player's pack.
        /// </summary>
        private void Collect()
        {
            if (miner == null || (miner.Crew != null && miner.Crew.IsGuest) || Time.time < nextCollect) return;
            nextCollect = Time.time + CollectInterval;
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                if (!Catalog[i].Collector || !s.owned || holds[i] == null) continue;
                var riderBody = s.rider >= 0 ? RiderTransform?.Invoke(s.rider) : null;
                Vector3 at = riderBody ? riderBody.position : s.position;
                if (miner.Location == Station.CrewLocation.Planet)
                {
                    long moved = Gather(miner.Inventory, miner.transform.position, at, holds[i]);
                    if (moved > 0) miner.Notify(UI.Localization.Format("collector.took", moved / HarvestInventory.CubicMetre));
                }
                Vector3 partnerAt = Vector3.zero;
                var partner = miner.Crew != null ? miner.Crew.PartnerPackOnPlanet(out partnerAt) : null;
                if (partner != null)
                {
                    long moved = Gather(partner, partnerAt, at, holds[i]);
                    if (moved > 0) miner.Crew.NoticeGuest("collector.took", (moved / HarvestInventory.CubicMetre).ToString());
                }
            }
        }

        /// <summary>Moves a nearly full pack into the collector hold, material by material. Pure rule, also for tests.</summary>
        public static long Gather(HarvestInventory pack, Vector3 packAt, Vector3 collectorAt, HarvestInventory hold)
        {
            if (pack == null || hold == null || pack.Capacity <= 0 || pack.Amount < pack.Capacity * CollectShare) return 0;
            if ((packAt - collectorAt).sqrMagnitude > CollectRange * CollectRange) return 0;
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) moved += pack.TransferTo(hold, (MaterialId)m);
            return moved;
        }

        private void Update()
        {
            Collect();
            SettleParked();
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
                s.position = planet.transform.TransformPoint(point);
                Revision++;
            }
        }

        /// <summary>Host: drive input of a guest riding a heavy vehicle (steer, throttle, pitch/floor axes and the dig flag).</summary>
        public void RemoteDrive(int rider, Vector3 axes, bool dig)
        {
            var kind = RiddenBy(rider);
            if (kind == null || !drivers[(int)kind.Value]) return;
            if (float.IsNaN(axes.x) || float.IsNaN(axes.y) || float.IsNaN(axes.z)) return;
            drivers[(int)kind.Value].Remote(new Vector2(Mathf.Clamp(axes.x, -1, 1), Mathf.Clamp(axes.y, -1, 1)), Mathf.Clamp(axes.z, -1, 1), dig);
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
                float d = (s.position - position).sqrMagnitude;
                float reach = Catalog[i].MountReach;
                if (d <= reach * reach && d < best) { best = d; found = (VehicleKind)i; }
            }
            return found;
        }

        private void Show()
        {
            for (int i = 0; i < state.Length; i++)
            {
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
                    bodies[i] = root;
                    if (spec.Heavy) root.SetPositionAndRotation(state[i].position, state[i].rotation);
                }
                if (bodies[i]) bodies[i].gameObject.SetActive(state[i].owned);
            }
        }

        /// <summary>Heavy body: the model fitted to the spec size, a hit box and the driver.</summary>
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
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            // Ignore Raycast: build previews, placement overlap and the driver's own blocker ray look through it.
            root.gameObject.layer = 2;
            var driver = root.gameObject.AddComponent<HeavyVehicleDriver>();
            driver.Initialize(this, (VehicleKind)index, holds[index], planet, bounds.size.y);
            if (miner) driver.Connect(miner);
            drivers[index] = driver;
        }

        private void LateUpdate()
        {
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
                float hover = Mathf.Sin(Time.time * 2.2f + i) * .05f;
                var rider = s.rider >= 0 ? RiderTransform?.Invoke(s.rider) : null;
                if (rider)
                {
                    // The model hovers under the rider's feet (capsule centre 1.1 m above the ground).
                    body.SetPositionAndRotation(rider.position - rider.up * (1.05f - hover), rider.rotation);
                }
                else body.SetPositionAndRotation(s.position + s.rotation * Vector3.up * (.12f + hover), s.rotation);
                if (spinners[i] != null)
                    foreach (var part in spinners[i]) part.localRotation = Quaternion.Euler(0, Time.time * (s.rider >= 0 ? 360 : 60), 0);
            }
        }

        /// <summary>Heavy bodies: rings turn while digging, legs swing while the body moves.</summary>
        private void AnimateHeavy(int i, Transform body)
        {
            float dt = Time.deltaTime;
            bool digging = drivers[i] && drivers[i].Digging;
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
                var c = new VehicleSnapshot { owned = s.owned, position = s.position, rotation = s.rotation, rider = parkRiders ? -1 : s.rider, level = s.level };
                if (parkRiders && s.rider >= 0 && bodies[i] && !Catalog[i].Heavy)
                {
                    c.position = bodies[i].position;
                    c.rotation = bodies[i].rotation;
                }
                if (calling == i) calling = -1;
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
        /// digs, seat) without moving the local player, who is placed by the snapshot itself.
        /// </summary>
        public void Restore(VehicleSnapshot[] saved, bool full = false)
        {
            for (int i = 0; i < state.Length; i++)
            {
                var s = saved != null && i < saved.Length && saved[i] != null ? saved[i] : new VehicleSnapshot();
                state[i] = new VehicleSnapshot { owned = s.owned, position = s.position, rotation = s.rotation, rider = s.owned ? s.rider : -1, level = s.owned ? s.level : 0 };
                var hold = holds[i];
                if (hold == null) continue;
                if (full && drivers[i]) drivers[i].ResetAfterLoad();
                hold.Empty();
                hold.Resize(Catalog[i].CargoCapacityAt(state[i].level));
                if (s.owned && s.cargo != null)
                    for (int m = 1; m < s.cargo.Length && m < HarvestInventory.MaterialSlots; m++)
                        if (s.cargo[m] > 0) hold.TryAdd((MaterialId)m, s.cargo[m]);
            }
            Revision++;
            Show();
            if (full)
                for (int i = 0; i < state.Length; i++)
                    if (drivers[i] && bodies[i]) bodies[i].SetPositionAndRotation(state[i].position, state[i].rotation);
        }

        public static void Validate(VehicleSnapshot[] saved)
        {
            if (saved == null) return;
            if (saved.Length > Catalog.Length) throw new InvalidDataException("Ungültige Fahrzeuge.");
            bool hostRides = false, guestRides = false;
            for (int i = 0; i < saved.Length; i++)
            {
                var s = saved[i];
                if (s == null) continue;
                if (s.level < 0 || s.level > MaxLevel || (s.level > 0 && (!s.owned || !Catalog[i].Upgradable))) throw new InvalidDataException("Ungültige Fahrzeugstufe.");
                ValidateCargo(s, Catalog[i]);
                if (!s.owned) { if (s.rider >= 0) throw new InvalidDataException("Ungültiges Fahrzeug."); continue; }
                if (s.rider < -1 || s.rider > 1 || (!s.owned && s.rider >= 0) || s.position.sqrMagnitude > Core.MinerSnapshot.MaxPoseDistance * Core.MinerSnapshot.MaxPoseDistance ||
                    !(Quaternion.Dot(s.rotation, s.rotation) > .99f && Quaternion.Dot(s.rotation, s.rotation) < 1.01f))
                    throw new InvalidDataException("Ungültiges Fahrzeug.");
                if (s.rider == 0) { if (hostRides) throw new InvalidDataException("Doppelter Fahrer."); hostRides = true; }
                if (s.rider == 1) { if (guestRides) throw new InvalidDataException("Doppelter Fahrer."); guestRides = true; }
            }
        }

        /// <summary>Version 15 cargo: only owned heavy vehicles carry material, at most their hold.</summary>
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
            if (total > 0 && (!s.owned || !spec.HasCargo)) throw new InvalidDataException("Fahrzeugladung ohne Fahrzeug.");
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
            if (finish) Destroy(finish);
        }
    }
}
