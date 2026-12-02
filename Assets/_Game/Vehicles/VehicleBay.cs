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
        BucketWheel = 3
    }

    /// <summary>How a vehicle digs; hover vehicles do not (they only speed up the rider).</summary>
    public enum VehicleDig { None, Tunnel, Strip }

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

        public VehicleSpec(string name, string description, int price, int requiredContracts, float speedFactor, GameModel model)
            : this(name, description, price, requiredContracts, speedFactor, model, VehicleDig.None, 0, new Vector3(1.6f, 1.2f, 2.6f), 0, 0, 0) { }

        public VehicleSpec(string name, string description, int price, int requiredContracts, float speedFactor, GameModel model,
            VehicleDig dig, int cargoCubicMetres, Vector3 size, float driveSpeed, float digSpeed, float cutRadius)
        {
            this.name = name; this.description = description; Price = price; RequiredContracts = requiredContracts;
            SpeedFactor = speedFactor; Model = model; Dig = dig; CargoCubicMetres = cargoCubicMetres; Size = size;
            DriveSpeed = driveSpeed; DigSpeed = digSpeed; CutRadius = cutRadius;
        }

        /// <summary>Mining vehicle: driven kinematically, digs into its cargo hold, unloads at beam hoppers.</summary>
        public bool Heavy => Dig != VehicleDig.None;
        public long CargoCapacity => CargoCubicMetres * HarvestInventory.CubicMetre;
        /// <summary>Distance from the parked pose within which a rider can board.</summary>
        public float MountReach => Heavy ? Mathf.Max(Size.x, Size.z) * .5f + 3 : VehicleBay.MountReach;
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
        };
        public static int Count => Catalog.Length;
        public static VehicleSpec Spec(VehicleKind kind) => Catalog[(int)kind];

        private readonly VehicleSnapshot[] state = new VehicleSnapshot[Catalog.Length];
        private readonly Transform[] bodies = new Transform[Catalog.Length];
        private readonly Transform[][] spinners = new Transform[Catalog.Length][];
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
                if (Catalog[i].Heavy) holds[i] = new HarvestInventory(Catalog[i].CargoCapacity);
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

        public static bool Unlocked(VehicleKind kind, EarthFreight wallet) =>
            wallet != null && wallet.CompletedContracts >= Spec(kind).RequiredContracts;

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
            Dismount(rider, Vector3.zero, Quaternion.identity);
            return UI.Localization.Text("heavy.parked");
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
                    foreach (Transform part in root.GetComponentsInChildren<Transform>())
                        if (part.name.StartsWith("Schweber") || part.name.StartsWith("Schwebekissen")) parts.Add(part);
                    spinners[i] = parts.ToArray();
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
                // Heavy vehicles are placed by their driver.
                if (!body || !state[i].owned || Catalog[i].Heavy) continue;
                var s = state[i];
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
                if (s.level < 0 || s.level > MaxLevel || (s.level > 0 && !s.owned)) throw new InvalidDataException("Ungültige Fahrzeugstufe.");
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
            long total = 0;
            foreach (long amount in s.cargo)
            {
                if (amount < 0 || amount > spec.CargoCapacity - total) throw new InvalidDataException("Ungültige Fahrzeugladung.");
                total += amount;
            }
            if (total > 0 && (!s.owned || !spec.Heavy)) throw new InvalidDataException("Fahrzeugladung ohne Fahrzeug.");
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
