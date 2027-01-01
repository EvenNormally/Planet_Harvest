using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>When a drone sender starts a flight (ENTSCHEIDUNGEN.md #240).</summary>
    public enum CourierStart
    {
        /// <summary>As soon as a full drone load waits (or the receiver has room for no more).</summary>
        Full = 0,
        /// <summary>As soon as at least <c>threshold</c> m³ wait.</summary>
        MinLoad = 1,
        /// <summary>Every <c>threshold</c> seconds with whatever waits.</summary>
        Interval = 2
    }

    /// <summary>Where a courier drone is.</summary>
    public enum CourierPhase
    {
        /// <summary>At the sender, the load goes aboard.</summary>
        Loading = 0,
        /// <summary>Flying to the receiver.</summary>
        Out = 1,
        /// <summary>At the receiver, the load goes into its store.</summary>
        Unloading = 2,
        /// <summary>Flying back (empty, or with a load whose receiver was taken down).</summary>
        Back = 3
    }

    /// <summary>A courier drone away from its sender (saved with the buildings; its load is a line of the material balance).</summary>
    [Serializable]
    public sealed class CourierSnapshot
    {
        public int sender, receiver, drone, phase;
        /// <summary>Progress of the current phase, 0 … 1.</summary>
        public float progress;
        public long[] cargo;
    }

    /// <summary>A courier drone away from its sender (host simulation; guests show the replicated state).</summary>
    public sealed class Courier
    {
        internal Courier(int sender, int receiver, int drone, long capacity)
        {
            Sender = sender;
            Receiver = receiver;
            Drone = drone;
            Cargo = new HarvestInventory(capacity);
        }

        public int Sender { get; }
        /// <summary>Receiver building id (0 once it was taken down while the drone was under way).</summary>
        public int Receiver { get; internal set; }
        /// <summary>Drone number at its sender (0 … drones − 1).</summary>
        public int Drone { get; }
        public CourierPhase Phase { get; internal set; }
        public float Progress { get; internal set; }
        public HarvestInventory Cargo { get; }
        /// <summary>Length of the current flight in metres (computed when the flight starts, not saved).</summary>
        public float Distance { get; internal set; }
        /// <summary>Last known receiver pad (runtime): the drone still knows where it flew when the receiver went down.</summary>
        internal Vector3? AwayPad;
        /// <summary>Start of a flight home without receiver (runtime; a restored one starts at home).</summary>
        internal Vector3? Origin;
    }

    /// <summary>
    /// Drone sender and receiver (pure, ENTSCHEIDUNGEN.md #240). A sender takes chains like a store and sends what waits
    /// in it by courier drones to one receiver anywhere on the planet; the receiver hands it out like a store (chain
    /// source). Settings of a sender live in <see cref="Building.Config"/>: receiver id, material mask (0 = everything),
    /// start rule, threshold, on/off. A flight books its load out of the sender at the start, carries it as its own
    /// balance line and books it into the receiver on arrival; room there is reserved at the start, so a load always fits.
    /// A receiver taken down sends its drones home with their load; a sender with drones under way cannot be taken down.
    /// One drone stands on a deck at a time, so that one can watch it being loaded and unloaded (#639): a sender loads its
    /// drones one after the other, and drones that arrive over a busy deck wait above it in a column
    /// (<see cref="Ceiling"/>). Which drone waits follows from the drones alone, so host and guests reckon the same.
    /// </summary>
    public static class CourierRules
    {
        public const int ConfigLength = 5;
        /// <summary>Config fields.</summary>
        public const int TargetField = 0, MaskField = 1, StartField = 2, ThresholdField = 3, EnabledField = 4;
        public const int MaxThreshold = 600;
        public const int SenderLimit = 6, ReceiverLimit = 6;
        /// <summary>Store sizes per level (m³).</summary>
        public static readonly int[] SenderStorage = { 80, 240, 480 }, ReceiverStorage = { 120, 400, 800 };
        /// <summary>Drones and load per drone (m³) per sender level.</summary>
        private static readonly int[] Drones = { 1, 2, 3 }, Loads = { 20, 30, 40 };
        /// <summary>Cruise speed (m/s), height of the cruise above both pads (m), loading and unloading time (s).</summary>
        public const float Speed = 22, CruiseHeight = 18, DockSeconds = 5;
        /// <summary>Height above a busy deck at which the next drone waits (m); the one after it waits as much higher again.</summary>
        public const float HoldMetres = 6;

        public static int DronesOf(int level) => Drones[Mathf.Clamp(level, 0, Drones.Length - 1)];
        public static int LoadOf(int level) => Loads[Mathf.Clamp(level, 0, Loads.Length - 1)];
        public static long Capacity(int level) => LoadOf(level) * HarvestInventory.CubicMetre;

        public static int[] Default() => new[] { 0, 0, (int)CourierStart.Full, 10, 1 };

        public static int[] OrDefault(int[] config) => Valid(config) ? config : Default();

        public static bool Valid(int[] config)
        {
            if (config == null || config.Length != ConfigLength) return false;
            if (config[TargetField] < 0 || (config[MaskField] & ~SorterRules.ValidMask) != 0) return false;
            if (config[StartField] < 0 || config[StartField] > (int)CourierStart.Interval) return false;
            if (config[ThresholdField] < 0 || config[ThresholdField] > MaxThreshold) return false;
            return config[EnabledField] == 0 || config[EnabledField] == 1;
        }

        public static int Target(int[] config) => OrDefault(config)[TargetField];
        public static int Mask(int[] config) => OrDefault(config)[MaskField];
        public static CourierStart Start(int[] config) => (CourierStart)OrDefault(config)[StartField];
        public static int Threshold(int[] config) => OrDefault(config)[ThresholdField];
        public static bool Enabled(int[] config) => OrDefault(config)[EnabledField] == 1;

        /// <summary>A copy with one field changed (no validation; the ledger checks).</summary>
        public static int[] With(int[] config, int field, int value)
        {
            var copy = (int[])OrDefault(config).Clone();
            if (field >= 0 && field < copy.Length) copy[field] = value;
            return copy;
        }

        /// <summary>Materials the sender takes and sends: the program's solids in its mask (0 = all of them).</summary>
        public static bool Carries(FreightProgram program, int[] config, MaterialId material)
        {
            if (program == null || !HarvestInventory.IsResource(material) || !program.Contains(material) || material == MaterialId.Water) return false;
            int mask = Mask(config);
            return mask == 0 || (mask & SorterRules.Bit(material)) != 0;
        }

        /// <summary>Flight length between two pads (planet-local): climb, great circle at cruise height, descent.</summary>
        public static float FlightLength(Vector3 from, Vector3 to) => FlightLength(from, to, CruiseHeight);

        /// <summary>Flight length at <paramref name="height"/> above the higher pad (collection drones, #306).</summary>
        public static float FlightLength(Vector3 from, Vector3 to, float height)
        {
            float radius = Mathf.Max(from.magnitude, to.magnitude) + height;
            float angle = Vector3.Angle(from, to) * Mathf.Deg2Rad;
            return (radius - from.magnitude) + radius * angle + (radius - to.magnitude);
        }

        /// <summary>
        /// Position of a courier on its flight (planet-local), for <paramref name="t"/> 0 … 1 of the flight from
        /// <paramref name="from"/> to <paramref name="to"/>: radial climb, great circle, radial descent (world Y is never up).
        /// </summary>
        public static Vector3 FlightPoint(Vector3 from, Vector3 to, float t) => FlightPoint(from, to, t, CruiseHeight);

        public static Vector3 FlightPoint(Vector3 from, Vector3 to, float t, float height)
        {
            float radius = Mathf.Max(from.magnitude, to.magnitude) + height;
            float climb = radius - from.magnitude, descent = radius - to.magnitude;
            float angle = Vector3.Angle(from, to) * Mathf.Deg2Rad;
            float total = Mathf.Max(climb + radius * angle + descent, .01f);
            float travelled = Mathf.Clamp01(t) * total;
            Vector3 a = from.sqrMagnitude > 1e-6f ? from.normalized : Vector3.up, b = to.sqrMagnitude > 1e-6f ? to.normalized : a;
            if (travelled <= climb) return a * (from.magnitude + travelled);
            travelled -= climb;
            float arc = radius * angle;
            if (travelled <= arc) return Vector3.Slerp(a, b, arc > 1e-4f ? travelled / arc : 1) * radius;
            travelled -= arc;
            return b * (radius - Mathf.Min(travelled, descent));
        }

        /// <summary>Volume waiting in a sender for its drones (only what it carries).</summary>
        public static long Waiting(Building sender, FreightProgram program)
        {
            if (sender?.Content == null) return 0;
            long total = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (Carries(program, sender.Config, (MaterialId)m)) total += sender.Content.AmountOf((MaterialId)m);
            return total;
        }

        /// <summary>Room of a receiver not yet promised to drones under way.</summary>
        public static long FreeRoom(Building receiver, IReadOnlyList<Courier> couriers)
        {
            if (receiver?.Content == null) return 0;
            long room = receiver.Content.Free;
            for (int i = 0; i < couriers.Count; i++)
                if (couriers[i].Receiver == receiver.Id && (couriers[i].Phase == CourierPhase.Out || couriers[i].Phase == CourierPhase.Unloading ||
                        couriers[i].Phase == CourierPhase.Loading))
                    room -= couriers[i].Cargo.Amount;
            return Math.Max(0, room);
        }

        /// <summary>Whether the start rule lets a sender launch now with <paramref name="load"/> (cm³) ready to fly.</summary>
        public static bool MayStart(int[] config, long load, long capacity, bool timerDue)
        {
            if (load <= 0) return false;
            switch (Start(config))
            {
                case CourierStart.MinLoad: return load >= Math.Min(capacity, Math.Max(1, Threshold(config)) * HarvestInventory.CubicMetre);
                case CourierStart.Interval: return timerDue;
                default: return load >= capacity;
            }
        }

        /// <summary>Why a sender sends nothing right now (localization key), or null.</summary>
        public static string Problem(BuildingLedger ledger, Building sender)
        {
            if (sender == null) return null;
            if (!Enabled(sender.Config)) return "courier.off";
            var receiver = ledger.Find(Target(sender.Config));
            if (receiver == null || receiver.Kind != BuildingKind.DroneReceiver) return "courier.noReceiver";
            if (receiver.Paused) return "courier.receiverPaused";
            return null;
        }

        /// <summary>
        /// One host step of every sender and courier. <paramref name="padOf"/> gives a building's landing point
        /// (planet-local) or null when it has none yet; <paramref name="now"/> drives interval starts. Returns true when a
        /// load moved or a drone changed phase (the network then sends the buildings again).
        /// </summary>
        public static bool Step(BuildingLedger ledger, FreightProgram program, Func<int, Vector3?> padOf, float seconds, float now)
        {
            if (ledger == null || program == null || padOf == null || !(seconds > 0)) return false;
            bool changed = false;
            var couriers = ledger.CourierList;
            // Drones under way.
            for (int i = couriers.Count - 1; i >= 0; i--)
            {
                var courier = couriers[i];
                var sender = ledger.Find(courier.Sender);
                if (sender == null || sender.Kind != BuildingKind.DroneSender)
                {
                    // Cannot happen through the rules (a sender with drones away stays); a load would be lost otherwise.
                    continue;
                }
                var receiver = courier.Receiver > 0 ? ledger.Find(courier.Receiver) : null;
                if (receiver != null && receiver.Kind != BuildingKind.DroneReceiver) receiver = null;
                if (receiver != null) courier.AwayPad = padOf(receiver.Id) ?? courier.AwayPad;
                if (receiver == null && courier.Receiver > 0)
                {
                    // The receiver went down: home with the load, from where the drone is, on a new flight.
                    var here = Position(courier, padOf);
                    var home = padOf(sender.Id);
                    courier.Receiver = 0;
                    courier.Origin = here ?? home;
                    courier.Phase = CourierPhase.Back;
                    courier.Progress = 0;
                    courier.Distance = here.HasValue && home.HasValue ? Mathf.Max(1, FlightLength(here.Value, home.Value)) : 1;
                    ledger.CourierChanged();
                    changed = true;
                }
                switch (courier.Phase)
                {
                    case CourierPhase.Loading:
                        courier.Progress += seconds / DockSeconds;
                        if (courier.Progress < 1) break;
                        courier.Phase = CourierPhase.Out;
                        courier.Progress = 0;
                        courier.Distance = Length(padOf, courier.Sender, courier.Receiver);
                        ledger.CourierChanged();
                        changed = true;
                        break;
                    case CourierPhase.Out:
                        if (courier.Distance <= 0) break; // the pads are not standing yet
                        courier.Progress = Advance(couriers, i, seconds);
                        if (courier.Progress < 1) break;
                        courier.Phase = CourierPhase.Unloading;
                        courier.Progress = 0;
                        ledger.CourierChanged();
                        changed = true;
                        break;
                    case CourierPhase.Unloading:
                        courier.Progress += seconds / DockSeconds;
                        if (courier.Progress < 1) break;
                        // The room was reserved at the start; a paused receiver still takes what was promised.
                        for (int m = 1; m < HarvestInventory.MaterialSlots && courier.Cargo.Amount > 0; m++)
                            courier.Cargo.TransferTo(receiver.Content, (MaterialId)m, long.MaxValue);
                        if (courier.Cargo.Amount > 0) { courier.Progress = 1; break; }
                        courier.Phase = CourierPhase.Back;
                        courier.Progress = 0;
                        courier.Distance = Length(padOf, courier.Receiver, courier.Sender);
                        ledger.CourierChanged();
                        changed = true;
                        break;
                    case CourierPhase.Back:
                        if (courier.Distance <= 0) break;
                        courier.Progress = Advance(couriers, i, seconds);
                        if (courier.Progress < 1) break;
                        courier.Progress = 1;
                        // A load that came back goes into the sender's store (waits while it is full).
                        for (int m = 1; m < HarvestInventory.MaterialSlots && courier.Cargo.Amount > 0; m++)
                            courier.Cargo.TransferTo(sender.Content, (MaterialId)m, long.MaxValue);
                        if (courier.Cargo.Amount > 0) break;
                        couriers.RemoveAt(i);
                        ledger.CourierChanged();
                        changed = true;
                        break;
                }
            }
            // Senders that may start a drone.
            for (int b = 0; b < ledger.Count; b++)
            {
                var sender = ledger[b];
                if (sender.Kind != BuildingKind.DroneSender || sender.Paused || Problem(ledger, sender) != null) continue;
                bool due = now >= sender.CourierTimer;
                if (Start(sender.Config) != CourierStart.Interval) sender.CourierTimer = 0;
                int drone = FreeDrone(couriers, sender);
                if (drone < 0 || !DeckFree(couriers, sender.Id, drone)) continue;
                var receiver = ledger.Find(Target(sender.Config));
                if (!padOf(sender.Id).HasValue || !padOf(receiver.Id).HasValue) continue;
                long capacity = Capacity(sender.Level);
                long load = Math.Min(Math.Min(capacity, Waiting(sender, program)), FreeRoom(receiver, couriers));
                bool full = load >= capacity || (load > 0 && load >= FreeRoom(receiver, couriers) && Waiting(sender, program) > load);
                if (!MayStart(sender.Config, full ? capacity : load, capacity, due)) continue;
                var courier = new Courier(sender.Id, receiver.Id, drone, capacity);
                for (int m = 1; m < HarvestInventory.MaterialSlots && courier.Cargo.Amount < load; m++)
                {
                    var material = (MaterialId)m;
                    if (!Carries(program, sender.Config, material)) continue;
                    sender.Content.TransferTo(courier.Cargo, material, load - courier.Cargo.Amount);
                }
                if (courier.Cargo.Amount == 0) continue;
                couriers.Add(courier);
                if (Start(sender.Config) == CourierStart.Interval) sender.CourierTimer = now + Math.Max(1, Threshold(sender.Config));
                ledger.CourierChanged();
                changed = true;
            }
            return changed;
        }

        /// <summary>Guest: moves the shown drones on without booking anything (the host's state replaces it).</summary>
        public static void Animate(BuildingLedger ledger, float seconds)
        {
            if (ledger == null || !(seconds > 0)) return;
            var couriers = ledger.CourierList;
            for (int i = 0; i < couriers.Count; i++)
            {
                var courier = couriers[i];
                bool flying = courier.Phase == CourierPhase.Out || courier.Phase == CourierPhase.Back;
                courier.Progress = flying ? Advance(couriers, i, seconds) : Mathf.Min(1, courier.Progress + seconds / DockSeconds);
            }
        }

        /// <summary>Metres a flying courier still has to its pad.</summary>
        public static float Remaining(Courier courier) => (1 - Mathf.Clamp01(courier.Progress)) * Mathf.Max(courier.Distance, 0);

        /// <summary>A drone of this sender stands on its deck and takes its load.</summary>
        public static bool Loading(IReadOnlyList<Courier> couriers, int sender)
        {
            for (int i = 0; i < couriers.Count; i++)
                if (couriers[i].Sender == sender && couriers[i].Phase == CourierPhase.Loading) return true;
            return false;
        }

        /// <summary>
        /// Whether drone <paramref name="drone"/> of a sender may go onto the deck to load now: no other one loads there, and
        /// the first drone, whose place at home is the deck itself, is not just coming down onto it.
        /// </summary>
        public static bool DeckFree(IReadOnlyList<Courier> couriers, int sender, int drone)
        {
            for (int i = 0; i < couriers.Count; i++)
            {
                var other = couriers[i];
                if (other.Sender != sender) continue;
                if (other.Phase == CourierPhase.Loading) return false;
                if (drone > 0 && other.Drone == 0 && other.Phase == CourierPhase.Back && other.Distance > 0 && Remaining(other) < HoldMetres) return false;
            }
            return true;
        }

        /// <summary>
        /// Drones that come before courier <paramref name="index"/> at the deck it flies to. Out: every drone that unloads at
        /// its receiver or is closer to it (of two equally close the earlier in the list). Back: only the first drone of a
        /// sender comes home to the deck, the others to their perches; it waits while another one loads there.
        /// </summary>
        public static int Ahead(IReadOnlyList<Courier> couriers, int index)
        {
            var courier = couriers[index];
            int ahead = 0;
            if (courier.Phase == CourierPhase.Back) return courier.Drone == 0 && Loading(couriers, courier.Sender) ? 1 : 0;
            if (courier.Phase != CourierPhase.Out || courier.Receiver <= 0) return 0;
            float remaining = Remaining(courier);
            for (int i = 0; i < couriers.Count; i++)
            {
                var other = couriers[i];
                if (i == index || other.Receiver != courier.Receiver) continue;
                if (other.Phase == CourierPhase.Unloading) ahead++;
                else if (other.Phase == CourierPhase.Out && other.Distance > 0)
                {
                    float theirs = Remaining(other);
                    if (theirs < remaining || (theirs == remaining && i < index)) ahead++;
                }
            }
            return ahead;
        }

        /// <summary>
        /// The furthest a flying courier may be on its way now (progress 0 … 1): 1 with a free deck, else the place in the
        /// column above it, <see cref="HoldMetres"/> for every drone that comes first.
        /// </summary>
        public static float Ceiling(IReadOnlyList<Courier> couriers, int index)
        {
            int ahead = Ahead(couriers, index);
            return ahead == 0 ? 1 : Mathf.Clamp01(1 - ahead * HoldMetres / Mathf.Max(couriers[index].Distance, 1));
        }

        /// <summary>Progress of a flying courier after <paramref name="seconds"/>: on at cruise speed up to its ceiling, never back.</summary>
        private static float Advance(IReadOnlyList<Courier> couriers, int index, float seconds)
        {
            var courier = couriers[index];
            float next = Mathf.Min(1, courier.Progress + seconds * Speed / Mathf.Max(courier.Distance, 1));
            return Mathf.Max(courier.Progress, Mathf.Min(next, Ceiling(couriers, index)));
        }

        /// <summary>Computes the flight lengths a restored state does not carry.</summary>
        public static void Measure(BuildingLedger ledger, Func<int, Vector3?> padOf)
        {
            if (ledger == null || padOf == null) return;
            var couriers = ledger.CourierList;
            for (int i = 0; i < couriers.Count; i++)
            {
                var courier = couriers[i];
                if (courier.Distance > 0) continue;
                courier.Distance = courier.Phase == CourierPhase.Back
                    ? Length(padOf, courier.Receiver > 0 ? courier.Receiver : courier.Sender, courier.Sender)
                    : Length(padOf, courier.Sender, courier.Receiver);
                // Restored without the receiver's pad yet: measured again once both pads stand.
                if (courier.Receiver > 0 && !padOf(courier.Receiver).HasValue) courier.Distance = 0;
            }
        }

        /// <summary>Planet-local position of a courier, or null when its pads are unknown.</summary>
        public static Vector3? Position(Courier courier, Func<int, Vector3?> padOf)
        {
            var home = padOf(courier.Sender);
            if (!home.HasValue) return null;
            var away = courier.Receiver > 0 ? padOf(courier.Receiver) ?? courier.AwayPad : courier.Origin;
            switch (courier.Phase)
            {
                case CourierPhase.Loading: return home.Value;
                case CourierPhase.Out: return away.HasValue ? FlightPoint(home.Value, away.Value, courier.Progress) : home;
                case CourierPhase.Unloading: return away ?? home;
                default: return away.HasValue ? FlightPoint(away.Value, home.Value, courier.Progress) : home;
            }
        }

        /// <summary>Drones of a sender away now.</summary>
        public static int Away(IReadOnlyList<Courier> couriers, int sender)
        {
            int away = 0;
            for (int i = 0; i < couriers.Count; i++) if (couriers[i].Sender == sender) away++;
            return away;
        }

        private static int FreeDrone(IReadOnlyList<Courier> couriers, Building sender)
        {
            int drones = DronesOf(sender.Level);
            for (int d = 0; d < drones; d++)
            {
                bool busy = false;
                for (int i = 0; i < couriers.Count && !busy; i++) busy = couriers[i].Sender == sender.Id && couriers[i].Drone == d;
                if (!busy) return d;
            }
            return -1;
        }

        private static float Length(Func<int, Vector3?> padOf, int from, int to)
        {
            var a = padOf(from);
            var b = padOf(to);
            return a.HasValue && b.HasValue ? Mathf.Max(1, FlightLength(a.Value, b.Value)) : 1;
        }

        /// <summary>Sender settings as network text "target,mask,start,threshold,enabled" (guest → host).</summary>
        public static string Format(int[] config) => SorterConfigText.Format(config);

        /// <summary>Sender settings from network text, or null when invalid.</summary>
        public static int[] Parse(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 96) return null;
            var parts = text.Split(',');
            if (parts.Length != ConfigLength) return null;
            var config = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out config[i]))
                    return null;
            return Valid(config) ? config : null;
        }
    }
}
