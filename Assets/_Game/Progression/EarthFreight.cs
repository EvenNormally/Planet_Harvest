using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    [Serializable]
    public sealed class FreightSnapshot
    {
        /// <summary>Material order of the version 1 save format, which stored arrays per order index.</summary>
        private static readonly MaterialId[] VersionOneOrder =
            { MaterialId.Soil, MaterialId.Stone, MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Quartz };

        public long credits;
        /// <summary>Version 1 only: per order index. Empty from version 2 on.</summary>
        public long[] delivered, loads;
        /// <summary>Version 2: indexed by <see cref="MaterialId"/>, length <see cref="HarvestInventory.MaterialSlots"/>.</summary>
        public long[] deliveredByMaterial, loadsByMaterial;
        public int rewardedContracts;
        public MaterialId flying;
        public bool returning;
        public float progress;
        /// <summary>Version 8: volume riding in the cabin (taken out of its container at departure).</summary>
        public long cabinLoad;
        /// <summary>Version 8: waiting cabin trips in order (MaterialId values).</summary>
        public int[] queue;
        /// <summary>Version 8: bit per MaterialId whose container does not ship automatically when full.</summary>
        public int manualShipping;
        /// <summary>Version 8: bit per MaterialId of unlocked materials (containers, HUD, inventory).</summary>
        public int unlocked;
        /// <summary>Version 8: number of cabin arrivals and the last one (credits toast on every machine).</summary>
        public int arrivals;
        public MaterialId lastMaterial;
        public long lastVolume, lastCredits;

        /// <summary>
        /// Converts the version 1 layout. Contracts already satisfied by the old totals count as rewarded:
        /// the old save never paid completion bonuses, and loading must not mint credits retroactively.
        /// </summary>
        public void UpgradeFromVersionOne(FreightProgram program)
        {
            if (delivered == null || loads == null || delivered.Length != VersionOneOrder.Length || loads.Length != VersionOneOrder.Length)
                throw new System.IO.InvalidDataException("Ungültiger Liftzustand (Version 1).");
            deliveredByMaterial = new long[HarvestInventory.MaterialSlots];
            loadsByMaterial = new long[HarvestInventory.MaterialSlots];
            for (int i = 0; i < VersionOneOrder.Length; i++)
            {
                if (delivered[i] < 0 || loads[i] < 0) throw new System.IO.InvalidDataException("Ungültiger Frachtbestand.");
                deliveredByMaterial[(int)VersionOneOrder[i]] = delivered[i];
                loadsByMaterial[(int)VersionOneOrder[i]] = loads[i];
            }
            delivered = loads = null;
            rewardedContracts = ContractLedger.CountCompleted(program, deliveredByMaterial);
        }
    }

    /// <summary>Result of emptying a backpack at the intake hopper.</summary>
    public readonly struct UnloadResult
    {
        /// <summary>Volume sorted into containers.</summary>
        public readonly long Moved;
        /// <summary>Deliverable volume that stayed in the backpack because its container is full.</summary>
        public readonly long Left;
        /// <summary>First material whose container ran full, or None.</summary>
        public readonly MaterialId Full;

        public UnloadResult(long moved, long left, MaterialId full)
        {
            Moved = moved;
            Left = left;
            Full = full;
        }
    }

    /// <summary>
    /// Elevator logistics: one container per deliverable material, a single lift cabin with a queue of trips and the
    /// orbit ledger. The intake hopper sorts a whole backpack into the containers; full containers queue themselves
    /// (auto shipping, per container switchable), the terminal sends single containers or everything the current
    /// contract still needs. At departure the container load moves into the cabin, so the container takes new
    /// material during the trip. Credits are paid per delivered volume on arrival plus a one-time bonus per
    /// completed contract; reaching a contract stage unlocks its materials (<see cref="MaterialUnlocks"/>).
    /// </summary>
    public sealed class EarthFreight
    {
        public const float LegSeconds = 3;
        /// <summary>Smallest container load the terminal sends on its own (a nearly empty cabin is not worth a trip).</summary>
        public const long MinimumShipment = HarvestInventory.CubicMetre;

        private readonly HarvestInventory[] bins;
        private readonly bool[] manual;
        private readonly List<MaterialId> queue = new List<MaterialId>();
        public FreightProgram Program { get; }
        public ContractLedger Contracts { get; }
        public MaterialUnlocks Unlocks { get; }
        public int Revision { get; private set; }
        public long Credits { get; private set; }
        public int CompletedContracts => Contracts.Completed;
        public MaterialId Flying { get; private set; }
        public bool Returning { get; private set; }
        public float LegProgress { get; private set; }
        /// <summary>Volume in the cabin while it carries a load up.</summary>
        public long CabinLoad { get; private set; }
        /// <summary>Waiting trips in order (the flying one is not part of it).</summary>
        public IReadOnlyList<MaterialId> Queue => queue;
        /// <summary>Counts cabin arrivals in orbit; <see cref="LastArrival"/> describes the latest.</summary>
        public int Arrivals { get; private set; }
        public (MaterialId material, long volume, long credits) LastArrival { get; private set; }

        public EarthFreight(FreightProgram program)
        {
            Program = program ?? throw new ArgumentNullException(nameof(program));
            Contracts = new ContractLedger(program);
            Unlocks = new MaterialUnlocks(program);
            Unlocks.Refresh(0);
            bins = new HarvestInventory[program.Materials.Count];
            manual = new bool[bins.Length];
            for (int i = 0; i < bins.Length; i++)
                bins[i] = new HarvestInventory(program.Materials[i].ContainerCapacity, program.Materials[i].Id);
        }

        private int Index(MaterialId type)
        {
            int index = Program.IndexOf(type);
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(type));
            return index;
        }

        public HarvestInventory Container(MaterialId type) => bins[Index(type)];

        public long Delivered(MaterialId material) => Contracts.Delivered(material);
        public long TotalDelivered => Contracts.TotalDelivered;

        /// <summary>Volume currently travelling up in the cabin (not yet in orbit).</summary>
        public long InFlight => Flying != MaterialId.None && !Returning ? CabinLoad : 0;

        /// <summary>Volume waiting in containers at the elevator, excluding the cabin load.</summary>
        public long AtDock
        {
            get { long sum = 0; foreach (var bin in bins) sum += bin.Amount; return sum; }
        }

        /// <summary>Seconds until the cabin is back and free (current trip only; 0 when idle).</summary>
        public float TripRemaining => Flying == MaterialId.None ? 0
            : (Returning ? 1 - LegProgress : 2 - LegProgress) * LegSeconds;

        public bool AutoShip(MaterialId material) => !manual[Index(material)];

        public bool IsQueued(MaterialId material) => queue.Contains(material);

        /// <summary>Volume of a material still missing for the current contract (after deliveries and the cabin load).</summary>
        public long NeededForContract(MaterialId material)
        {
            var contract = Contracts.Current;
            if (contract == null) return 0;
            // Index loop: called every uplink tick, an enumerator over IReadOnlyList would allocate.
            var requirements = contract.Requirements;
            for (int i = 0; i < requirements.Count; i++)
            {
                var requirement = requirements[i];
                if (requirement.Material == material)
                    return Math.Max(0, requirement.Volume - Contracts.Progress(material) - (Flying == material ? InFlight : 0));
            }
            return 0;
        }

        /// <summary>Credits the current container load would earn on arrival (volume credits, no bonus).</summary>
        public long ValueOf(MaterialId material)
        {
            var spec = Program.Material(material);
            long before = Contracts.Delivered(material) + (Flying == material ? InFlight : 0);
            return spec.CreditsFor(before + Container(material).Amount) - spec.CreditsFor(before);
        }

        public FreightSnapshot Capture()
        {
            var state = new FreightSnapshot
            {
                credits = Credits, flying = Flying, returning = Returning, progress = LegProgress,
                deliveredByMaterial = Contracts.CaptureDelivered(), loadsByMaterial = new long[HarvestInventory.MaterialSlots],
                rewardedContracts = Contracts.Rewarded, cabinLoad = CabinLoad, queue = new int[queue.Count],
                unlocked = Unlocks.Mask, arrivals = Arrivals, lastMaterial = LastArrival.material,
                lastVolume = LastArrival.volume, lastCredits = LastArrival.credits
            };
            for (int i = 0; i < queue.Count; i++) state.queue[i] = (int)queue[i];
            for (int i = 0; i < bins.Length; i++)
            {
                state.loadsByMaterial[(int)Program.Materials[i].Id] = bins[i].Amount;
                if (manual[i]) state.manualShipping |= 1 << (int)Program.Materials[i].Id;
            }
            return state;
        }

        public void Restore(FreightSnapshot state)
        {
            if (state?.loadsByMaterial == null || state.loadsByMaterial.Length != HarvestInventory.MaterialSlots)
                throw new ArgumentException("Ungültiger Liftzustand.", nameof(state));
            // Checked before anything changes: a container may hold at most its logistics tier (nothing is dropped).
            int stage = state.deliveredByMaterial != null ? ContractLedger.CountCompleted(Program, state.deliveredByMaterial) : 0;
            for (int i = 0; i < bins.Length; i++)
            {
                long load = state.loadsByMaterial[(int)Program.Materials[i].Id];
                if (load < 0 || load > LogisticsTiers.Capacity(Program.Materials[i], stage))
                    throw new ArgumentException("Ungültiger Liftzustand.", nameof(state));
            }
            Contracts.Restore(state.deliveredByMaterial, state.rewardedContracts);
            for (int i = 0; i < bins.Length; i++)
            {
                var material = Program.Materials[i].Id;
                bins[i].Empty();
                bins[i].Resize(LogisticsTiers.Capacity(Program.Materials[i], Contracts.Completed));
                long load = state.loadsByMaterial[(int)material];
                if (load > 0) bins[i].TryAdd(material, load);
                manual[i] = (state.manualShipping & (1 << (int)material)) != 0;
            }
            queue.Clear();
            if (state.queue != null) foreach (int material in state.queue) queue.Add((MaterialId)material);
            Credits = state.credits;
            Flying = state.flying;
            Returning = state.returning;
            LegProgress = state.progress;
            CabinLoad = state.cabinLoad;
            Arrivals = state.arrivals;
            LastArrival = (state.lastMaterial, state.lastVolume, state.lastCredits);
            Unlocks.Restore(state.unlocked);
            Unlocks.Refresh(Contracts.Completed);
            // Saves before version 24 kept water in a container: it goes up now (#239). A cabin already under way lands normally.
            for (int i = 0; i < bins.Length; i++)
            {
                var material = Program.Materials[i].Id;
                if (!IsDirect(material)) continue;
                queue.Remove(material);
                long waiting = bins[i].Amount;
                if (waiting <= 0) continue;
                bins[i].Empty();
                DeliverDirect(material, waiting);
            }
            Revision++;
        }

        /// <summary>Developer mode only: sets the wallet.</summary>
        internal void SetCredits(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Credits = amount;
            Revision++;
        }

        /// <summary>Developer mode only: back to a fresh campaign (deliveries, credits, containers, queue and cabin).</summary>
        internal void ResetCampaign()
        {
            Hold = false;
            Restore(new EarthFreight(Program).Capture());
        }

        internal bool Spend(int amount)
        {
            if (amount < 0 || Credits < amount) return false;
            Credits -= amount;
            Revision++;
            return true;
        }

        /// <summary>Gives back the price of a dismantled build (game currency only).</summary>
        internal void Refund(int amount)
        {
            if (amount <= 0) return;
            Credits += amount;
            Revision++;
        }

        public long Load(HarvestInventory pack, MaterialId type) => Load(pack, type, long.MaxValue);

        /// <summary>
        /// Materials that go straight up without a container (#239): water. The elevator has one water connection and no
        /// water container on the platform; whatever arrives there counts at once like a cabin arrival.
        /// </summary>
        public static bool IsDirect(MaterialId material) => material == MaterialId.Water;

        /// <summary>
        /// Loads up to <paramref name="limit"/> of one material into its container (E at a container, beam intake).
        /// A container that runs full queues itself when auto shipping is on.
        /// </summary>
        public long Load(HarvestInventory pack, MaterialId type, long limit)
        {
            var bin = Container(type);
            if (IsDirect(type))
            {
                // Through the (always empty) container straight into the delivery: no cm³ is booked twice.
                long direct = pack.TransferTo(bin, type, limit);
                if (direct <= 0) return 0;
                bin.Empty();
                Unlocks.Unlock(type);
                DeliverDirect(type, direct);
                return direct;
            }
            long moved = pack.TransferTo(bin, type, limit);
            if (moved > 0)
            {
                Unlocks.Unlock(type);
                Revision++;
                if (bin.Free == 0 && AutoShip(type)) Enqueue(type);
                StartNext();
            }
            return moved;
        }

        /// <summary>
        /// Intake hopper: sorts every deliverable material of the backpack into its container (discovering what it
        /// holds first). What does not fit stays in the backpack.
        /// </summary>
        public UnloadResult Unload(HarvestInventory pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            Unlocks.Discover(pack);
            long moved = 0, left = 0;
            var full = MaterialId.None;
            foreach (var spec in Program.Materials)
            {
                if (pack.AmountOf(spec.Id) == 0) continue;
                moved += Load(pack, spec.Id);
                long rest = pack.AmountOf(spec.Id);
                if (rest == 0) continue;
                left += rest;
                if (full == MaterialId.None) full = spec.Id;
            }
            return new UnloadResult(moved, left, full);
        }

        /// <summary>Terminal: sends one container (also partly filled, at least <see cref="MinimumShipment"/>).</summary>
        public bool Ship(MaterialId type)
        {
            if (!Program.Contains(type) || queue.Contains(type)) return false;
            var bin = Container(type);
            if (bin.Amount == 0 || bin.Amount < Math.Min(MinimumShipment, bin.Capacity)) return false;
            Enqueue(type);
            StartNext();
            return true;
        }

        /// <summary>Terminal: sends every container whose material the current contract still needs. Returns the number queued.</summary>
        public int ShipContract()
        {
            var contract = Contracts.Current;
            if (contract == null) return 0;
            int sent = 0;
            var requirements = contract.Requirements;
            for (int i = 0; i < requirements.Count; i++)
            {
                var requirement = requirements[i];
                long need = NeededForContract(requirement.Material);
                var bin = Container(requirement.Material);
                if (need <= 0 || queue.Contains(requirement.Material) || bin.Amount == 0) continue;
                if (bin.Amount < Math.Min(MinimumShipment, need)) continue;
                Enqueue(requirement.Material);
                sent++;
            }
            StartNext();
            return sent;
        }

        /// <summary>Auto shipping of one container; switching it on sends a full container at once.</summary>
        public void SetAutoShip(MaterialId type, bool on)
        {
            int index = Index(type);
            if (manual[index] == !on) return;
            manual[index] = !on;
            Revision++;
            if (on && bins[index].Free == 0) { Enqueue(type); StartNext(); }
        }

        private void Enqueue(MaterialId type)
        {
            if (queue.Contains(type)) return;
            queue.Add(type);
            Revision++;
        }

        /// <summary>Starts the next waiting trip when the cabin is free: the container load moves into the cabin.</summary>
        /// <summary>
        /// While true, no new cabin trip starts (trips wait in the queue): the platform is sinking (ENTSCHEIDUNGEN.md #76).
        /// </summary>
        public bool Hold
        {
            get => hold;
            set
            {
                if (hold == value) return;
                hold = value;
                if (!hold) StartNext();
            }
        }
        private bool hold;

        /// <summary>
        /// Books terrain that went straight up the tower without a cabin trip (the anchor pillar cells the sinking platform
        /// sweeps through): counts for contracts, credits and the planet quota exactly like a cabin arrival.
        /// </summary>
        public long DeliverDirect(MaterialId material, long volume) => DeliverDirect(material, volume, true);

        /// <summary>
        /// <paramref name="volumeCredits"/> false (B-06): deliveries that a tool sends straight up (dynamite overflow,
        /// singularity) count for contracts, their bonus and the quota, but pay no credits per volume.
        /// </summary>
        public long DeliverDirect(MaterialId material, long volume, bool volumeCredits)
        {
            if (volume <= 0 || !Program.Contains(material)) return 0;
            var spec = Program.Material(material);
            long before = Contracts.Delivered(material);
            int rewarded = Contracts.Rewarded;
            long bonus = Contracts.Record(material, volume);
            long earned = (volumeCredits ? spec.CreditsFor(before + volume) - spec.CreditsFor(before) : 0) + bonus;
            Credits += earned;
            Revision++;
            Unlocks.Refresh(Contracts.Completed);
            ApplyTier();
            if (Contracts.Rewarded != rewarded) ContractsRewarded?.Invoke(Contracts.Rewarded);
            return earned;
        }

        private void StartNext()
        {
            if (Flying != MaterialId.None || hold) return;
            while (queue.Count > 0)
            {
                var next = queue[0];
                queue.RemoveAt(0);
                var bin = Container(next);
                if (bin.Amount == 0) continue;
                Flying = next;
                Returning = false;
                LegProgress = 0;
                CabinLoad = bin.Amount;
                bin.Empty();
                Revision++;
                return;
            }
        }

        public void Advance(float seconds)
        {
            while (seconds > 0 && Flying != MaterialId.None)
            {
                float remaining = (1 - LegProgress) * LegSeconds;
                if (seconds < remaining)
                {
                    LegProgress += seconds / LegSeconds;
                    return;
                }
                seconds -= remaining;
                Revision++;
                LegProgress = 0;
                if (!Returning)
                {
                    Arrive();
                    Returning = true;
                }
                else
                {
                    Returning = false;
                    Flying = MaterialId.None;
                    StartNext();
                }
            }
        }

        private void Arrive()
        {
            var spec = Program.Material(Flying);
            long before = Contracts.Delivered(spec.Id);
            int rewarded = Contracts.Rewarded;
            long bonus = Contracts.Record(spec.Id, CabinLoad);
            long earned = spec.CreditsFor(before + CabinLoad) - spec.CreditsFor(before) + bonus;
            Credits += earned;
            LastArrival = (spec.Id, CabinLoad, earned);
            Arrivals++;
            CabinLoad = 0;
            Unlocks.Refresh(Contracts.Completed);
            ApplyTier();
            if (Contracts.Rewarded != rewarded) ContractsRewarded?.Invoke(Contracts.Rewarded);
        }

        /// <summary>
        /// Raised right after contract bonuses were paid (argument: contracts rewarded so far), in the same call as the
        /// delivery. Scene code pays one-time grants here, so they land together with the contract bonus.
        /// </summary>
        public event Action<int> ContractsRewarded;

        /// <summary>Logistics tier of the current campaign stage (<see cref="LogisticsTiers"/>).</summary>
        public int LogisticsTier => LogisticsTiers.Tier(Contracts.Completed);

        /// <summary>Containers grow with the logistics tier (never shrink: stages only advance).</summary>
        private void ApplyTier()
        {
            for (int i = 0; i < bins.Length; i++) bins[i].Expand(LogisticsTiers.Capacity(Program.Materials[i], Contracts.Completed));
        }
    }
}
