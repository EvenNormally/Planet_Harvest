using System;
using System.Collections.Generic;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>Where a collection drone is (save data: append only).</summary>
    public enum CollectorPhase
    {
        /// <summary>Flying to its robot box.</summary>
        Out = 0,
        /// <summary>Docked at the box, the load goes aboard.</summary>
        Loading = 1,
        /// <summary>Flying home (with a load, or empty when the box went away).</summary>
        Back = 2,
        /// <summary>On the station's pad, the load goes into its store.</summary>
        Unloading = 3
    }

    /// <summary>A collection drone away from its station (saved with the buildings; its load is a line of the material balance).</summary>
    [Serializable]
    public sealed class CollectorSnapshot
    {
        public int station, drone, phase, crate;
        /// <summary>Progress of the current phase, 0 … 1.</summary>
        public float progress;
        public long[] cargo;
    }

    /// <summary>A collection drone away from its station (host simulation; guests show the replicated state).</summary>
    public sealed class Collector
    {
        internal Collector(int station, int drone, int crate, long capacity)
        {
            Station = station;
            Drone = drone;
            Crate = crate;
            Cargo = new HarvestInventory(capacity);
        }

        public int Station { get; }
        /// <summary>Drone number at its station (0 … drones − 1).</summary>
        public int Drone { get; }
        /// <summary>Link id of the robot box it flies to (<see cref="RobotBox.LinkId"/>); 0 once it turned back empty.</summary>
        public int Crate { get; internal set; }
        public CollectorPhase Phase { get; internal set; }
        public float Progress { get; internal set; }
        public HarvestInventory Cargo { get; }
        /// <summary>Length of the current flight in metres (runtime, computed again after loading).</summary>
        public float Distance { get; internal set; }
        /// <summary>Last known box position (planet-local, runtime): the drone follows a moved box.</summary>
        internal Vector3? Target;
        /// <summary>Start of a flight home from where the drone turned back (runtime).</summary>
        internal Vector3? Origin;
    }

    /// <summary>A robot box as the collection drones see it (filled by the scene every step, reused).</summary>
    public struct Crate
    {
        public int Key;
        public RobotClass Class;
        /// <summary>Planet-local foot of the box.</summary>
        public Vector3 Local;
        public HarvestInventory Hopper;
    }

    /// <summary>
    /// Docking places at the robot boxes, shared by every station (pure, plan LOGISTIKNETZ §10.2): a precision box and a
    /// sweeper box take one drone at a time, a giant's box two. Derived from the drones under way, nothing is saved.
    /// </summary>
    public static class CrateClaims
    {
        public static int Slots(RobotClass kind) => kind == RobotClass.Giant ? 2 : 1;

        /// <summary>Drones flying to or docked at a box.</summary>
        public static int Claimed(IReadOnlyList<Collector> collectors, int crate)
        {
            int claimed = 0;
            for (int i = 0; i < collectors.Count; i++)
                if (collectors[i].Crate == crate && (collectors[i].Phase == CollectorPhase.Out || collectors[i].Phase == CollectorPhase.Loading)) claimed++;
            return claimed;
        }

        public static bool Free(IReadOnlyList<Collector> collectors, in Crate crate) => Claimed(collectors, crate.Key) < Slots(crate.Class);

        /// <summary>Room of the drones already on their way to a box: a second drone only flies for what is left.</summary>
        public static long Promised(IReadOnlyList<Collector> collectors, int crate)
        {
            long promised = 0;
            for (int i = 0; i < collectors.Count; i++)
                if (collectors[i].Crate == crate && collectors[i].Phase == CollectorPhase.Out) promised += collectors[i].Cargo.Capacity;
            return promised;
        }

        /// <summary>Highest number of drones at one docking place (tests: must never exceed the slots).</summary>
        public static int Crowding(IReadOnlyList<Collector> collectors, IReadOnlyList<Crate> crates)
        {
            int worst = 0;
            for (int c = 0; c < crates.Count; c++) worst = Math.Max(worst, Claimed(collectors, crates[c].Key) - Slots(crates[c].Class) + 1);
            return worst;
        }
    }

    /// <summary>
    /// Collection drone station (pure, plan LOGISTIKNETZ §10 and §11.5, ENTSCHEIDUNGEN.md #306). Its drones empty robot boxes
    /// in a circle around it into the station's store; chains the player built draw from its outlets. Every drone belongs
    /// to its station and delivers only there; it takes only from robot boxes, never from stores, hoppers or capsules, and
    /// never outside the circle. Settings in <see cref="Building.Config"/>: radius (0 = the level's), threshold (fill in
    /// percent a box needs), one material or all, and either every box in the circle except the listed ones or only the
    /// listed ones (up to <see cref="MaxListed"/> box ids). A start reserves room for a full load in the store, so a load
    /// always fits on return; at the box the drone takes <c>min(content, load, filter)</c> with one TransferTo per
    /// material. The load in the air is part of the buildings' balance line. A station with drones away cannot be taken
    /// down; switched off it starts no drone, those under way still deliver.
    /// </summary>
    public static class CollectorRules
    {
        public const int RadiusField = 0, ThresholdField = 1, MaterialField = 2, ModeField = 3, ListStart = 4;
        public const int MaxListed = 16;
        public const int Limit = 3, LateLimit = 4, LateLimitContracts = Progression.StageGate.DrySea;
        public const int DefaultThreshold = 50;
        /// <summary>Flight height above the higher end of a leg (m).</summary>
        public const float CruiseHeight = 10;

        private static readonly int[] drones = { 3, 4, 6 }, loads = { 20, 50, 110 }, radii = { 40, 70, 110 }, outlets = { 1, 2, 2 };
        private static readonly float[] speeds = { 12, 16, 22 }, docks = { 2, 1.5f, 1 };

        private static int Level(int level) => Mathf.Clamp(level, 0, drones.Length - 1);
        public static int DronesOf(int level) => drones[Level(level)];
        public static int LoadOf(int level) => loads[Level(level)];
        public static long Capacity(int level) => LoadOf(level) * HarvestInventory.CubicMetre;
        public static float SpeedOf(int level) => speeds[Level(level)];
        public static float DockSeconds(int level) => docks[Level(level)];
        public static int RadiusOf(int level) => radii[Level(level)];
        public static int Outlets(int level) => outlets[Level(level)];
        public static int MaxRadius => radii[radii.Length - 1];

        public static int StationLimit(int completedContracts) => completedContracts >= LateLimitContracts ? LateLimit : Limit;

        // ------------------------------------------------------------------ settings

        public static int[] Default() => new[] { 0, DefaultThreshold, (int)MaterialId.None, 0 };

        public static bool Valid(int[] config)
        {
            if (config == null || config.Length < ListStart || config.Length > ListStart + MaxListed) return false;
            if (config[RadiusField] < 0 || config[RadiusField] > MaxRadius) return false;
            if (config[ThresholdField] < 0 || config[ThresholdField] > 100) return false;
            int material = config[MaterialField];
            if (material != 0 && (material < 0 || material >= HarvestInventory.MaterialSlots || material == (int)MaterialId.Water ||
                                  !HarvestInventory.IsResource((MaterialId)material))) return false;
            if (config[ModeField] != 0 && config[ModeField] != 1) return false;
            for (int i = ListStart; i < config.Length; i++)
            {
                if (config[i] <= 0) return false;
                for (int j = ListStart; j < i; j++) if (config[j] == config[i]) return false;
            }
            return true;
        }

        public static int[] OrDefault(int[] config) => Valid(config) ? config : Default();

        /// <summary>Radius the drones work in at <paramref name="level"/> (the setting, at most the level's).</summary>
        public static int Radius(int[] config, int level)
        {
            int set = OrDefault(config)[RadiusField];
            return set > 0 ? Math.Min(set, RadiusOf(level)) : RadiusOf(level);
        }

        public static int Threshold(int[] config) => OrDefault(config)[ThresholdField];
        public static MaterialId Material(int[] config) => (MaterialId)OrDefault(config)[MaterialField];
        /// <summary>True: only the listed boxes; false: every box in the circle except the listed ones.</summary>
        public static bool OnlyListed(int[] config) => OrDefault(config)[ModeField] == 1;
        public static int ListedCount(int[] config) => OrDefault(config).Length - ListStart;

        public static bool Listed(int[] config, int crate)
        {
            var c = OrDefault(config);
            for (int i = ListStart; i < c.Length; i++) if (c[i] == crate) return true;
            return false;
        }

        /// <summary>The station works this box (selection only, without radius and fill).</summary>
        public static bool Selected(int[] config, int crate) => OnlyListed(config) == Listed(config, crate);

        public static int[] With(int[] config, int field, int value)
        {
            var copy = (int[])OrDefault(config).Clone();
            copy[field] = value;
            return copy;
        }

        /// <summary>Puts a box on the list or takes it off; null when the list is full.</summary>
        public static int[] WithListed(int[] config, int crate, bool listed)
        {
            var c = OrDefault(config);
            if (Listed(c, crate) == listed) return (int[])c.Clone();
            if (listed)
            {
                if (c.Length - ListStart >= MaxListed || crate <= 0) return null;
                var grown = new int[c.Length + 1];
                Array.Copy(c, grown, c.Length);
                grown[c.Length] = crate;
                return grown;
            }
            var shrunk = new int[c.Length - 1];
            for (int i = 0, k = 0; i < c.Length; i++) if (i < ListStart || c[i] != crate) shrunk[k++] = c[i];
            return shrunk;
        }

        // ------------------------------------------------------------------ choosing

        /// <summary>Volume of a box the station's filter takes.</summary>
        public static long Takeable(FreightProgram program, int[] config, HarvestInventory hopper)
        {
            if (hopper == null) return 0;
            var only = Material(config);
            long total = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if ((only == MaterialId.None || only == material) && BufferRules.Takes(program, material)) total += hopper.AmountOf(material);
            }
            return total;
        }

        /// <summary>The box lies in the station's circle (straight distance between pad and box foot).</summary>
        public static bool InReach(Vector3 pad, in Crate crate, int radius) => (crate.Local - pad).sqrMagnitude <= (float)radius * radius;

        /// <summary>Room of the store not yet promised to its drones under way.</summary>
        public static long FreeRoom(Building station, IReadOnlyList<Collector> collectors)
        {
            if (station?.Content == null) return 0;
            long room = station.Content.Free;
            for (int i = 0; i < collectors.Count; i++)
            {
                var c = collectors[i];
                if (c.Station != station.Id) continue;
                room -= c.Phase == CollectorPhase.Out || c.Phase == CollectorPhase.Loading ? c.Cargo.Capacity : c.Cargo.Amount;
            }
            return Math.Max(0, room);
        }

        /// <summary>
        /// The best box for a free drone, or -1: in the circle, selected, filled to the threshold, something left after the
        /// drones already on their way there, a docking place free. Fuller boxes first, nearer ones break ties.
        /// </summary>
        public static int Choose(Building station, Vector3 pad, IReadOnlyList<Crate> crates, IReadOnlyList<Collector> collectors, FreightProgram program)
        {
            int radius = Radius(station.Config, station.Level), threshold = Threshold(station.Config), best = -1;
            float bestScore = float.MinValue;
            for (int i = 0; i < crates.Count; i++)
            {
                var crate = crates[i];
                if (crate.Hopper == null || crate.Hopper.Capacity <= 0 || !Selected(station.Config, crate.Key) || !InReach(pad, crate, radius)) continue;
                long takeable = Takeable(program, station.Config, crate.Hopper);
                float fill = (float)((double)crate.Hopper.Amount / crate.Hopper.Capacity);
                if (takeable <= 0 || fill * 100 < threshold) continue;
                if (!CrateClaims.Free(collectors, crate) || takeable <= CrateClaims.Promised(collectors, crate.Key)) continue;
                float score = fill - .5f * (crate.Local - pad).magnitude / Mathf.Max(radius, 1);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        // ------------------------------------------------------------------ flying

        public static float FlightLength(Vector3 from, Vector3 to) => CourierRules.FlightLength(from, to, CruiseHeight);

        /// <summary>
        /// One host step of every station and collection drone. <paramref name="crates"/> are the robot boxes now,
        /// <paramref name="padOf"/> gives a station's landing point (planet-local) or null. Returns true when a load moved
        /// or a drone changed phase.
        /// </summary>
        public static bool Step(BuildingLedger ledger, FreightProgram program, IReadOnlyList<Crate> crates, Func<int, Vector3?> padOf, float seconds)
        {
            if (ledger == null || program == null || crates == null || padOf == null || !(seconds > 0)) return false;
            bool changed = false;
            var collectors = ledger.CollectorList;
            for (int i = collectors.Count - 1; i >= 0; i--)
            {
                var c = collectors[i];
                var station = ledger.Find(c.Station);
                if (station == null || station.Kind != BuildingKind.CollectorStation) continue; // cannot happen: the station stays
                var home = padOf(station.Id);
                if (!home.HasValue) continue;
                int level = station.Level;
                int at = c.Crate > 0 ? IndexOf(crates, c.Crate) : -1;
                if (c.Crate > 0 && (at < 0 || !InReach(home.Value, crates[at], Radius(station.Config, level))))
                {
                    // The box was taken down or moved out of the circle: home without a load, from where the drone is.
                    var here = Position(c, padOf) ?? home.Value;
                    c.Crate = 0;
                    c.Origin = here;
                    c.Phase = CollectorPhase.Back;
                    c.Progress = 0;
                    c.Distance = Mathf.Max(1, FlightLength(here, home.Value));
                    ledger.CollectorChanged();
                    changed = true;
                    continue;
                }
                if (at >= 0)
                {
                    if (c.Target.HasValue && c.Phase == CollectorPhase.Out && (c.Target.Value - crates[at].Local).sqrMagnitude > .01f)
                        c.Distance = Mathf.Max(1, FlightLength(home.Value, crates[at].Local));
                    c.Target = crates[at].Local;
                }
                switch (c.Phase)
                {
                    case CollectorPhase.Out:
                        if (c.Distance <= 0) c.Distance = Mathf.Max(1, FlightLength(home.Value, c.Target ?? home.Value));
                        c.Progress += seconds * SpeedOf(level) / c.Distance;
                        if (c.Progress < 1) break;
                        c.Phase = CollectorPhase.Loading;
                        c.Progress = 0;
                        ledger.CollectorChanged();
                        changed = true;
                        break;
                    case CollectorPhase.Loading:
                        c.Progress += seconds / DockSeconds(level);
                        if (c.Progress < 1) break;
                        // Whatever is there now: the player or a chain may have taken some meanwhile (then less, or nothing).
                        var hopper = crates[at].Hopper;
                        var only = Material(station.Config);
                        for (int m = 1; m < HarvestInventory.MaterialSlots && c.Cargo.Free > 0; m++)
                        {
                            var material = (MaterialId)m;
                            if ((only == MaterialId.None || only == material) && BufferRules.Takes(program, material))
                                hopper.TransferTo(c.Cargo, material, c.Cargo.Free);
                        }
                        c.Origin = crates[at].Local;
                        c.Crate = 0;
                        c.Phase = CollectorPhase.Back;
                        c.Progress = 0;
                        c.Distance = Mathf.Max(1, FlightLength(c.Origin.Value, home.Value));
                        ledger.CollectorChanged();
                        changed = true;
                        break;
                    case CollectorPhase.Back:
                        if (c.Distance <= 0) c.Distance = Mathf.Max(1, FlightLength(c.Origin ?? home.Value, home.Value));
                        c.Progress += seconds * SpeedOf(level) / c.Distance;
                        if (c.Progress < 1) break;
                        c.Phase = CollectorPhase.Unloading;
                        c.Progress = 0;
                        ledger.CollectorChanged();
                        changed = true;
                        break;
                    case CollectorPhase.Unloading:
                        c.Progress += seconds / DockSeconds(level);
                        if (c.Progress < 1) break;
                        // The room was reserved at the start; a paused station still takes what was promised.
                        for (int m = 1; m < HarvestInventory.MaterialSlots && c.Cargo.Amount > 0; m++)
                            c.Cargo.TransferTo(station.Content, (MaterialId)m, long.MaxValue);
                        if (c.Cargo.Amount > 0) { c.Progress = 1; break; }
                        collectors.RemoveAt(i);
                        ledger.CollectorChanged();
                        changed = true;
                        break;
                }
            }
            for (int b = 0; b < ledger.Count; b++)
            {
                var station = ledger[b];
                if (station.Kind != BuildingKind.CollectorStation || station.Paused) continue;
                var pad = padOf(station.Id);
                if (!pad.HasValue) continue;
                long capacity = Capacity(station.Level);
                for (int drone = FreeDrone(collectors, station); drone >= 0 && FreeRoom(station, collectors) >= capacity; drone = FreeDrone(collectors, station))
                {
                    int pick = Choose(station, pad.Value, crates, collectors, program);
                    if (pick < 0) break;
                    var c = new Collector(station.Id, drone, crates[pick].Key, capacity) { Target = crates[pick].Local };
                    c.Distance = Mathf.Max(1, FlightLength(pad.Value, crates[pick].Local));
                    collectors.Add(c);
                    ledger.CollectorChanged();
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>Guest: moves the shown drones on without booking anything (the host's state replaces it).</summary>
        public static void Animate(BuildingLedger ledger, float seconds)
        {
            if (ledger == null || !(seconds > 0)) return;
            var collectors = ledger.CollectorList;
            for (int i = 0; i < collectors.Count; i++)
            {
                var c = collectors[i];
                int level = ledger.Find(c.Station)?.Level ?? 0;
                float rate = c.Phase == CollectorPhase.Out || c.Phase == CollectorPhase.Back
                    ? SpeedOf(level) / Mathf.Max(c.Distance, 1) : 1 / DockSeconds(level);
                c.Progress = Mathf.Min(1, c.Progress + seconds * rate);
            }
        }

        /// <summary>Box positions and flight lengths a restored or replicated state does not carry.</summary>
        public static void Measure(BuildingLedger ledger, IReadOnlyList<Crate> crates, Func<int, Vector3?> padOf)
        {
            if (ledger == null || crates == null || padOf == null) return;
            var collectors = ledger.CollectorList;
            for (int i = 0; i < collectors.Count; i++)
            {
                var c = collectors[i];
                int at = c.Crate > 0 ? IndexOf(crates, c.Crate) : -1;
                if (at >= 0) c.Target = crates[at].Local;
                if (c.Distance > 0) continue;
                var home = padOf(c.Station);
                if (!home.HasValue) continue;
                var away = c.Phase == CollectorPhase.Back ? c.Origin ?? c.Target : c.Target;
                // A restored drone without its box or start point flies from its pad (a short flight home).
                c.Distance = away.HasValue ? Mathf.Max(1, FlightLength(away.Value, home.Value)) : 1;
            }
        }

        /// <summary>Planet-local position of a drone, or null when its pad is unknown.</summary>
        public static Vector3? Position(Collector c, Func<int, Vector3?> padOf)
        {
            var home = padOf(c.Station);
            if (!home.HasValue) return null;
            switch (c.Phase)
            {
                case CollectorPhase.Out: return c.Target.HasValue ? CourierRules.FlightPoint(home.Value, c.Target.Value, c.Progress, CruiseHeight) : home;
                case CollectorPhase.Loading: return c.Target ?? home;
                case CollectorPhase.Back:
                    var from = c.Origin ?? c.Target;
                    return from.HasValue ? CourierRules.FlightPoint(from.Value, home.Value, c.Progress, CruiseHeight) : home;
                default: return home;
            }
        }

        /// <summary>Drones of a station away now.</summary>
        /// <summary>
        /// The station's content and everything its drones carry fit into <paramref name="into"/> together (removal without a
        /// capsule, E8 of the plan).
        /// </summary>
        public static bool FitsWith(Building station, IReadOnlyList<Collector> collectors, HarvestInventory into)
        {
            if (station == null || into == null) return false;
            long total = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long need = station.Content?.AmountOf(material) ?? 0;
                for (int i = 0; i < collectors.Count; i++)
                    if (collectors[i].Station == station.Id) need += collectors[i].Cargo.AmountOf(material);
                if (need == 0) continue;
                if (need > into.FreeFor(material)) return false;
                total += need;
            }
            return total <= into.Free;
        }

        /// <summary>
        /// Removal of a station with drones away (E8, #306): every drone of <paramref name="station"/> lands at once, its load goes
        /// into <paramref name="pack"/> as far as it fits and the rest into a capsule at <paramref name="capsulePosition"/>; the
        /// drones are gone. Callers check first: <paramref name="capsules"/> can drop there, or <see cref="FitsWith"/> the pack.
        /// </summary>
        public static void Recall(BuildingLedger ledger, int station, HarvestInventory pack, Logistics.SalvageCapsules capsules, Vector3 capsulePosition)
        {
            var list = ledger.CollectorList;
            bool changed = false;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Station != station) continue;
                var cargo = list[i].Cargo;
                if (pack != null)
                    for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                        if (cargo.AmountOf((MaterialId)m) > 0) cargo.TransferTo(pack, (MaterialId)m);
                if (cargo.Amount > 0 && capsules != null) capsules.Drop(capsulePosition, cargo);
                if (cargo.Amount > 0) continue; // never lose a load: this drone flies on (callers checked, so this does not happen)
                list.RemoveAt(i);
                changed = true;
            }
            if (changed) ledger.CollectorChanged();
        }

        public static int Away(IReadOnlyList<Collector> collectors, int station)
        {
            int away = 0;
            for (int i = 0; i < collectors.Count; i++) if (collectors[i].Station == station) away++;
            return away;
        }

        /// <summary>Why a station's drones do not fly (localization key), or null.</summary>
        public static string Problem(Building station, IReadOnlyList<Collector> collectors)
        {
            if (station == null) return null;
            if (FreeRoom(station, collectors) < Capacity(station.Level) && Away(collectors, station.Id) == 0) return "collector.full";
            return null;
        }

        public static int IndexOf(IReadOnlyList<Crate> crates, int key)
        {
            for (int i = 0; i < crates.Count; i++) if (crates[i].Key == key) return i;
            return -1;
        }

        private static int FreeDrone(IReadOnlyList<Collector> collectors, Building station)
        {
            int count = DronesOf(station.Level);
            for (int d = 0; d < count; d++)
            {
                bool busy = false;
                for (int i = 0; i < collectors.Count && !busy; i++) busy = collectors[i].Station == station.Id && collectors[i].Drone == d;
                if (!busy) return d;
            }
            return -1;
        }
    }
}
