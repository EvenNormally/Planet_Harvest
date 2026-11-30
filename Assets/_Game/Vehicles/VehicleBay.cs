using System;
using System.IO;
using PlanetHarvest.Art;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>Drivable vehicles. Values are save and network data: append only.</summary>
    public enum VehicleKind
    {
        HoverBike = 0,
        HoverHauler = 1
    }

    public readonly struct VehicleSpec
    {
        private readonly string name, description;
        /// <summary>Display name in the current language (authored in German).</summary>
        public string Name => UI.Localization.Data(name);
        public string Description => UI.Localization.Data(description);
        public readonly int Price, RequiredContracts;
        /// <summary>Walking speed factor while riding.</summary>
        public readonly float SpeedFactor;
        public readonly GameModel Model;

        public VehicleSpec(string name, string description, int price, int requiredContracts, float speedFactor, GameModel model)
        {
            this.name = name; this.description = description; Price = price; RequiredContracts = requiredContracts;
            SpeedFactor = speedFactor; Model = model;
        }
    }

    [Serializable]
    public sealed class VehicleSnapshot
    {
        public bool owned;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        /// <summary>-1 parked, 0 host, 1 guest. A save always stores parked vehicles.</summary>
        public int rider = -1;
    }

    /// <summary>
    /// The crew's vehicles: bought at the station bank with shared credits, parked beside the base pad, ridden with E.
    /// Riding uses the player's own radial-gravity physics with a speed boost; the model hovers under the rider.
    /// The host owns the state; a guest asks to mount and follows the host's decision.
    /// </summary>
    public sealed class VehicleBay : MonoBehaviour
    {
        public const float MountReach = 3.6f;
        private static readonly VehicleSpec[] Catalog =
        {
            new VehicleSpec("HoverBike", "Schwebe-Bike · 2,6× Tempo", 150, 2, 2.6f, GameModel.HoverBike),
            new VehicleSpec("HoverHauler", "Schwerer Schwebe-Transporter · 2× Tempo", 420, 10, 2f, GameModel.HoverHauler),
        };
        public static int Count => Catalog.Length;
        public static VehicleSpec Spec(VehicleKind kind) => Catalog[(int)kind];

        private readonly VehicleSnapshot[] state = new VehicleSnapshot[Catalog.Length];
        private readonly Transform[] bodies = new Transform[Catalog.Length];
        private readonly Transform[][] spinners = new Transform[Catalog.Length][];
        private VoxelPlanet planet;
        private Transform basePad;
        private ModelLibrary models;
        private Material finish;
        public int Revision { get; private set; }
        /// <summary>Returns the transform of a rider (0 host, 1 guest) on this machine, or null if not present.</summary>
        public Func<int, Transform> RiderTransform { get; set; }

        private Planets.Placement.PlanetPlacement placement;

        public void Initialize(VoxelPlanet moon, Transform pad, ModelLibrary library, Planets.Placement.PlanetPlacement placement)
        {
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            planet = moon;
            basePad = pad;
            models = library;
            finish = FieldProps.Finish();
            for (int i = 0; i < state.Length; i++) state[i] = new VehicleSnapshot();
        }

        public bool Owned(VehicleKind kind) => state[(int)kind].owned;
        public int Rider(VehicleKind kind) => state[(int)kind].rider;
        public Transform Body(VehicleKind kind) => bodies[(int)kind];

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

        /// <summary>Parking pose beside the base pad through the shared placement rules (slope, overlap, base zones).</summary>
        private void ParkingSpot(int index, out Vector3 position, out Quaternion rotation)
        {
            Vector3 up = (basePad.position - planet.transform.position).normalized;
            Vector3 side = Vector3.Cross(up, basePad.forward).normalized;
            Vector3 guess = basePad.position + side * (3.6f + index * 3.4f) - basePad.forward * 1.5f;
            var site = placement.Site(Planets.Placement.PlaceableKind.Vehicle, planet.transform.InverseTransformDirection(guess - planet.transform.position),
                basePad.forward, 0, 3);
            position = site.Pose.position;
            rotation = site.Pose.rotation;
        }

        /// <summary>Mount request of a rider standing at a world position (host decides).</summary>
        public bool TryMount(VehicleKind kind, int rider, Vector3 position)
        {
            if ((uint)kind >= (uint)Catalog.Length || (uint)rider > 1 || RiddenBy(rider) != null) return false;
            var s = state[(int)kind];
            if (!s.owned || s.rider >= 0 || (s.position - position).sqrMagnitude > MountReach * MountReach) return false;
            s.rider = rider;
            Revision++;
            Show();
            return true;
        }

        /// <summary>Parks the rider's vehicle at the given ground pose.</summary>
        public bool Dismount(int rider, Vector3 position, Quaternion rotation)
        {
            var kind = RiddenBy(rider);
            if (kind == null) return false;
            var s = state[(int)kind.Value];
            s.rider = -1;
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

        /// <summary>Nearest owned, parked vehicle within reach of a world position.</summary>
        public VehicleKind? Nearby(Vector3 position)
        {
            float best = MountReach * MountReach;
            VehicleKind? found = null;
            for (int i = 0; i < state.Length; i++)
            {
                var s = state[i];
                if (!s.owned || s.rider >= 0) continue;
                float d = (s.position - position).sqrMagnitude;
                if (d < best) { best = d; found = (VehicleKind)i; }
            }
            return found;
        }

        private void Show()
        {
            for (int i = 0; i < state.Length; i++)
            {
                if (state[i].owned && !bodies[i])
                {
                    var root = new GameObject(Catalog[i].Name).transform;
                    root.SetParent(transform, false);
                    var model = models ? models.Spawn(Catalog[i].Model, root, finish) : null;
                    if (!model) FieldProps.Part(root, "Rumpf", PrimitiveType.Capsule, Vector3.up * .8f, new Vector3(.8f, .5f, 2f),
                        new Color(.13f, .6f, .62f), finish).transform.localRotation = Quaternion.Euler(90, 0, 0);
                    var parts = new System.Collections.Generic.List<Transform>();
                    foreach (Transform part in root.GetComponentsInChildren<Transform>())
                        if (part.name.StartsWith("Schweber") || part.name.StartsWith("Schwebekissen")) parts.Add(part);
                    spinners[i] = parts.ToArray();
                    bodies[i] = root;
                }
                if (bodies[i]) bodies[i].gameObject.SetActive(state[i].owned);
            }
        }

        private void LateUpdate()
        {
            for (int i = 0; i < state.Length; i++)
            {
                var body = bodies[i];
                if (!body || !state[i].owned) continue;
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
                var c = new VehicleSnapshot { owned = s.owned, position = s.position, rotation = s.rotation, rider = parkRiders ? -1 : s.rider };
                if (parkRiders && s.rider >= 0 && bodies[i])
                {
                    c.position = bodies[i].position;
                    c.rotation = bodies[i].rotation;
                }
                copy[i] = c;
            }
            return copy;
        }

        public void Restore(VehicleSnapshot[] saved)
        {
            for (int i = 0; i < state.Length; i++)
            {
                var s = saved != null && i < saved.Length && saved[i] != null ? saved[i] : new VehicleSnapshot();
                state[i] = new VehicleSnapshot { owned = s.owned, position = s.position, rotation = s.rotation, rider = s.owned ? s.rider : -1 };
            }
            Revision++;
            Show();
        }

        public static void Validate(VehicleSnapshot[] saved)
        {
            if (saved == null) return;
            if (saved.Length > Catalog.Length) throw new InvalidDataException("Ungültige Fahrzeuge.");
            bool hostRides = false, guestRides = false;
            foreach (var s in saved)
            {
                if (s == null) continue;
                if (!s.owned) { if (s.rider >= 0) throw new InvalidDataException("Ungültiges Fahrzeug."); continue; }
                if (s.rider < -1 || s.rider > 1 || (!s.owned && s.rider >= 0) || s.position.sqrMagnitude > 200 * 200 ||
                    !(Quaternion.Dot(s.rotation, s.rotation) > .99f && Quaternion.Dot(s.rotation, s.rotation) < 1.01f))
                    throw new InvalidDataException("Ungültiges Fahrzeug.");
                if (s.rider == 0) { if (hostRides) throw new InvalidDataException("Doppelter Fahrer."); hostRides = true; }
                if (s.rider == 1) { if (guestRides) throw new InvalidDataException("Doppelter Fahrer."); guestRides = true; }
            }
        }

        private void OnDestroy()
        {
            if (finish) Destroy(finish);
        }
    }
}
