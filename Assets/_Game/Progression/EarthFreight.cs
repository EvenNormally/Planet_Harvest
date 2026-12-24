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
        /// <summary>Version 31: the stage container the loader arm carries (<see cref="flying"/>, not <see cref="returning"/>).</summary>
        public long cabinLoad;
        /// <summary>Version 31: full stage containers waiting for the loader arm, in order (MaterialId values).</summary>
        public int[] queue;
        /// <summary>Versions 8 to 30 only (auto shipping per container). Ignored since version 31.</summary>
        public int manualShipping;
        /// <summary>Version 8: bit per MaterialId of unlocked materials (containers, HUD, inventory).</summary>
        public int unlocked;
        /// <summary>Version 8: number of arrivals in orbit and the last one (credits toast on every machine).</summary>
        public int arrivals;
        public MaterialId lastMaterial;
        public long lastVolume, lastCredits;
        /// <summary>Version 31: number of stages whose shot arrived (the current contract's index).</summary>
        public int stage;
        /// <summary>Version 31: stage containers already dropped into the barrel, by <see cref="MaterialId"/>.</summary>
        public long[] chamberByMaterial;
        /// <summary>
        /// Version 31: part of the current stage that counts as delivered already, by <see cref="MaterialId"/>. Only saves
        /// from before version 31 carry it (their progress of the running contract); it shrinks that stage's containers.
        /// </summary>
        public long[] advanceByMaterial;
        /// <summary>Version 31: part of the stage load that pays no credits per volume (device deliveries, B-06).</summary>
        public long[] unpaidByMaterial;
        /// <summary>Version 31: the shot is under way (firing sequence and flight), and how far (0 … 1).</summary>
        public bool shot;
        public float shotProgress;
        /// <summary>Version 31: credits and volume of everything sold on the spot so far.</summary>
        public long soldCredits, soldVolume;
        /// <summary>
        /// Version 33: sea water (cm³) an older save drew and sold before the sea was tied to stages (<see cref="SeaPlan"/>).
        /// It is credited to the sea stages as they begin (an advance, paid once already), so no stage asks for water
        /// the sea no longer holds.
        /// </summary>
        public long seaAdvance;
        /// <summary>Version 31: material of the latest sale on the spot (the stream to the buyer hatch), or None.</summary>
        public MaterialId soldMaterial;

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

        /// <summary>
        /// Version 30 → 31 (the cannon replaces the elevator, ENTSCHEIDUNGEN.md #362): the stage is what the totals had
        /// completed. Progress of the running contract stays delivered and paid and becomes <see cref="advanceByMaterial"/>,
        /// so that stage's containers are smaller by it. What waited in containers or rode in the cabin fills the stage
        /// containers; the rest is sold as the cabin would have delivered it. No credit is paid twice, no cm³ is lost.
        /// </summary>
        public void UpgradeToCannon(FreightProgram program)
        {
            if (program == null) throw new ArgumentNullException(nameof(program));
            int slots = HarvestInventory.MaterialSlots;
            if (deliveredByMaterial == null || loadsByMaterial == null || deliveredByMaterial.Length != slots || loadsByMaterial.Length != slots)
                throw new System.IO.InvalidDataException("Ungültiger Liftzustand (Version 30).");
            var unassigned = new long[slots];
            stage = ContractLedger.LegacyCount(program, deliveredByMaterial, unassigned);
            rewardedContracts = Math.Min(Math.Max(0, rewardedContracts), stage);
            advanceByMaterial = new long[slots];
            chamberByMaterial = new long[slots];
            unpaidByMaterial = new long[slots];
            var contract = stage < program.Contracts.Count ? program.Contracts[stage] : null;
            var ready = new List<int>();
            for (int slot = 0; slot < slots; slot++)
            {
                var material = (MaterialId)slot;
                long waiting = loadsByMaterial[slot];
                if (flying == material && !returning) waiting += cabinLoad;
                if (waiting < 0) throw new System.IO.InvalidDataException("Ungültiger Frachtbestand.");
                loadsByMaterial[slot] = 0;
                long need = 0;
                if (contract != null)
                    foreach (var requirement in contract.Requirements)
                        if (requirement.Material == material) need = requirement.Volume;
                if (need > 0)
                {
                    advanceByMaterial[slot] = Math.Min(need, unassigned[slot]);
                    long stored = Math.Min(waiting, need - advanceByMaterial[slot]);
                    loadsByMaterial[slot] = stored;
                    waiting -= stored;
                    if (stored > 0 && stored == need - advanceByMaterial[slot]) ready.Add(slot);
                }
                if (waiting > 0 && program.Contains(material)) Sell(program.Material(material), waiting, 0);
            }
            RestLoader(ready);
            manualShipping = 0;
            shot = false;
            shotProgress = 0;
        }

        /// <summary>
        /// Version 32 → 33 (12 instead of 18 stages, ENTSCHEIDUNGEN.md #487): <paramref name="legacy"/> is the frozen list
        /// the save was written with (<see cref="LegacyProgram.V32"/>), <paramref name="program"/> the running one. A shot
        /// under way arrives first, by the old list. Then the stage index moves to the new list, and what the old stage
        /// had loaded (containers, loader arm, barrel) fills the containers of the new running stage as far as it asks for
        /// it; the rest is sold on the spot. An advance stays one where the new stage asks for the material; it was
        /// delivered and paid long ago. Unpaid device deliveries never earn volume credits, kept or sold. No credit is paid
        /// twice, no cm³ is lost. Nothing happens when both programs are the same.
        /// </summary>
        public void UpgradeToStageList(FreightProgram legacy, FreightProgram program)
        {
            if (legacy == null) throw new ArgumentNullException(nameof(legacy));
            if (program == null) throw new ArgumentNullException(nameof(program));
            if (ReferenceEquals(legacy, program)) return;
            // The conversion must not turn a damaged state into a valid one.
            string error = EarthFreight.Check(legacy, this);
            if (error != null) throw new System.IO.InvalidDataException(error);
            if (shot) LandShot(legacy);
            stage = LegacyProgram.StageAfterV32(stage);
            rewardedContracts = LegacyProgram.StageAfterV32(rewardedContracts);
            var contract = stage < program.Contracts.Count ? program.Contracts[stage] : null;
            var ready = new List<int>();
            for (int slot = 0; slot < HarvestInventory.MaterialSlots; slot++)
            {
                var material = (MaterialId)slot;
                long load = loadsByMaterial[slot] + chamberByMaterial[slot] + (flying == material && !returning ? cabinLoad : 0);
                long need = 0;
                if (contract != null)
                    foreach (var requirement in contract.Requirements)
                        if (requirement.Material == material) need = requirement.Volume;
                long ahead = Math.Min(need, advanceByMaterial[slot]);
                long kept = Math.Min(load, need - ahead);
                // Unpaid volume stays with the stage first, so the volume sold here is paid as far as possible.
                long unpaid = unpaidByMaterial[slot], keptUnpaid = Math.Min(unpaid, kept);
                loadsByMaterial[slot] = kept;
                chamberByMaterial[slot] = 0;
                advanceByMaterial[slot] = ahead;
                unpaidByMaterial[slot] = keptUnpaid;
                if (kept > 0 && kept == need - ahead) ready.Add(slot);
                if (load > kept) Sell(program.Material(material), load - kept - (unpaid - keptUnpaid), unpaid - keptUnpaid);
            }
            RestLoader(ready);
            var unlocks = new MaterialUnlocks(program);
            unlocks.Restore(unlocked);
            unlocks.Refresh(stage);
            unlocked = unlocks.Mask;
        }

        /// <summary>
        /// Migration to version 33 only, after <see cref="UpgradeToStageList"/>: <paramref name="drawnFromSea"/> is what
        /// the save has drawn from the sea (cm³). What the finished sea stages and the load of the running stage do not
        /// explain was sold before the sea plan existed: it becomes an advance on the sea stage that runs, the rest waits
        /// in <see cref="seaAdvance"/> for the next ones. No credits and no volume move.
        /// </summary>
        public void CreditSeaWater(FreightProgram program, long drawnFromSea)
        {
            if (program == null) throw new ArgumentNullException(nameof(program));
            if (advanceByMaterial == null || loadsByMaterial == null || chamberByMaterial == null) return;
            int slot = (int)MaterialId.Water;
            var contracts = program.Contracts;
            long finished = 0, ahead = 0;
            for (int i = 0; i < contracts.Count; i++)
            {
                if (!SeaPlan.IsSeaStage(contracts[i])) continue;
                if (i < stage) finished += SeaPlan.WaterOf(contracts[i]);
                else if (i > stage) ahead += SeaPlan.WaterOf(contracts[i]);
            }
            long held = loadsByMaterial[slot] + chamberByMaterial[slot] + (flying == MaterialId.Water && !returning ? cabinLoad : 0);
            long credit = drawnFromSea - finished - held;
            if (credit <= 0) return;
            var contract = stage < contracts.Count ? contracts[stage] : null;
            if (SeaPlan.IsSeaStage(contract) && chamberByMaterial[slot] == 0 && !(flying == MaterialId.Water && !returning))
            {
                // Only the part the open container does not hold already: its load must still fit what is left of the stage.
                long room = SeaPlan.WaterOf(contract) - advanceByMaterial[slot] - loadsByMaterial[slot];
                long now = Math.Max(0, Math.Min(credit, room));
                advanceByMaterial[slot] += now;
                credit -= now;
            }
            seaAdvance = Math.Min(credit, ahead);
        }

        /// <summary>Migration only: the flying shot arrives by the rules of the running game (stage, load, bonus, unlocks).</summary>
        private void LandShot(FreightProgram program)
        {
            var freight = new EarthFreight(program);
            freight.Restore(this);
            freight.Advance(EarthFreight.ShotSeconds);
            var landed = freight.Capture();
            credits = landed.credits;
            stage = landed.stage;
            rewardedContracts = landed.rewardedContracts;
            deliveredByMaterial = landed.deliveredByMaterial;
            loadsByMaterial = landed.loadsByMaterial;
            chamberByMaterial = landed.chamberByMaterial;
            advanceByMaterial = landed.advanceByMaterial;
            unpaidByMaterial = landed.unpaidByMaterial;
            arrivals = landed.arrivals;
            lastMaterial = landed.lastMaterial;
            lastVolume = landed.lastVolume;
            lastCredits = landed.lastCredits;
            unlocked = landed.unlocked;
            flying = landed.flying;
            returning = landed.returning;
            progress = landed.progress;
            cabinLoad = landed.cabinLoad;
            shot = landed.shot;
            shotProgress = landed.shotProgress;
        }

        /// <summary>
        /// Migration only: books volume as sold on the spot (as <c>EarthFreight.Sell</c>). <paramref name="unpaid"/> goes up
        /// without volume credits and does not count as sold, as a device delivery beyond the stage.
        /// </summary>
        private void Sell(MaterialSpec spec, long paid, long unpaid)
        {
            int slot = (int)spec.Id;
            long before = deliveredByMaterial[slot];
            long earned = spec.CreditsFor(before + paid) - spec.CreditsFor(before);
            deliveredByMaterial[slot] = before + paid + unpaid;
            credits += earned;
            soldCredits += earned;
            soldVolume += paid;
        }

        /// <summary>Migration only: the loader arm stands empty at rest, the full containers wait for it.</summary>
        private void RestLoader(List<int> ready)
        {
            flying = MaterialId.None;
            returning = false;
            progress = 0;
            cabinLoad = 0;
            queue = ready.ToArray();
        }
    }

    /// <summary>Result of emptying a backpack at the intake hopper.</summary>
    public readonly struct UnloadResult
    {
        /// <summary>Volume that left the backpack.</summary>
        public readonly long Moved;
        /// <summary>Part of it that went into the containers of the stage.</summary>
        public readonly long Stored;
        /// <summary>Part of it that was sold on the spot, and what it paid.</summary>
        public readonly long Sold, Credits;

        public UnloadResult(long moved, long stored, long sold, long credits)
        {
            Moved = moved;
            Stored = stored;
            Sold = sold;
            Credits = credits;
        }
    }

    /// <summary>Where the container of one stage material is.</summary>
    public enum CapsuleState
    {
        /// <summary>The running stage does not ask for the material.</summary>
        None,
        Filling,
        /// <summary>Full, waits for the loader arm.</summary>
        Ready,
        /// <summary>On the loader arm on its way up.</summary>
        Lifting,
        /// <summary>In the barrel (or covered by an advance of an older save).</summary>
        Chambered
    }

    /// <summary>Answer of the firing button.</summary>
    public enum FireCheck
    {
        Ready,
        /// <summary>Every contract is fulfilled.</summary>
        NoStage,
        /// <summary>Containers of the stage are still missing in the barrel.</summary>
        Loading,
        /// <summary>The loader arm is still over the muzzle.</summary>
        Arm,
        /// <summary>The shot of this stage is already under way.</summary>
        InFlight,
        /// <summary>The platform is sinking.</summary>
        Held
    }

    /// <summary>
    /// Freight rules of the orbital cannon (ENTSCHEIDUNGEN.md #362 ff.). Every stage (contract) has one container per
    /// required material, exactly as large as the requirement. Whatever arrives (backpack, beam port, device) fills these
    /// containers first; everything else is sold on the spot and pays at once. A full container is fetched by the loader
    /// arm, carried up the rail and dropped into the barrel. Once all of them are in, the crew fires: one shot per stage.
    /// Its arrival in orbit pays the stage (volume credits and bonus), completes the contract and opens the next stage
    /// (<see cref="MaterialUnlocks"/>). Nothing carries over between stages. Pure rules without Unity objects.
    /// </summary>
    public sealed class EarthFreight
    {
        /// <summary>
        /// Loader arm (seconds): round the ring rail to the container, grab it, back, ride up and drop it / ride back down.
        /// The same for every container, wherever it stands.
        /// </summary>
        public const float LiftSeconds = 12, ReturnSeconds = 7;
        /// <summary>
        /// A shot from the button to the arrival in orbit (seconds): the firing sequence (breech locks, charge climbs the
        /// barrel), then the flight. <see cref="ShotProgress"/> runs from 0 to 1 over both; there is no way back once it began.
        /// </summary>
        public const float IgnitionSeconds = 9, FlightSeconds = 12, ShotSeconds = IgnitionSeconds + FlightSeconds;
        /// <summary>Share of the way back after which the arm is clear of the muzzle and the cannon may fire.</summary>
        public const float MuzzleClear = .25f;

        private const int Slots = HarvestInventory.MaterialSlots;

        /// <summary>
        /// Seconds from the last full container to the stage's arrival in orbit when the loader works without a pause:
        /// one way up per container, the ways back in between, then the firing sequence and the flight (balancing model).
        /// </summary>
        public static float StageLaunchSeconds(int containers) =>
            Math.Max(0, containers) * LiftSeconds + Math.Max(0, containers - 1) * ReturnSeconds + ReturnSeconds * MuzzleClear + ShotSeconds;

        /// <summary>By program index; null = the stage has no container for the material.</summary>
        private readonly HarvestInventory[] bins;
        /// <summary>By program index: the loader has fetched the container (it takes nothing more).</summary>
        private readonly bool[] taken;
        private readonly long[] chamber = new long[Slots], advance = new long[Slots], unpaid = new long[Slots];
        /// <summary>Sea water of an older save that still waits to be credited to a sea stage (<see cref="FreightSnapshot.seaAdvance"/>).</summary>
        public long SeaAdvance { get; private set; }
        /// <summary>Sold material passes through here on its way out of a backpack.</summary>
        private readonly HarvestInventory sink = new HarvestInventory(long.MaxValue / 4096);
        private readonly List<MaterialId> queue = new List<MaterialId>();
        public FreightProgram Program { get; }
        public ContractLedger Contracts { get; }
        public MaterialUnlocks Unlocks { get; }
        public int Revision { get; private set; }
        public long Credits { get; private set; }
        public int CompletedContracts => Contracts.Completed;
        /// <summary>Material of the container the loader arm handles (also on its way back), or None while it rests.</summary>
        public MaterialId Flying { get; private set; }
        /// <summary>The arm has dropped its container and rides back down.</summary>
        public bool Returning { get; private set; }
        /// <summary>Progress of the loader's current way (0 … 1; up or back).</summary>
        public float LegProgress { get; private set; }
        /// <summary>Volume of the container on the arm while it rides up.</summary>
        public long CabinLoad { get; private set; }
        /// <summary>Full containers waiting for the arm, in order (the one on the arm is not part of it).</summary>
        public IReadOnlyList<MaterialId> Queue => queue;
        /// <summary>The shot of the running stage is under way (firing sequence and flight), and how far (0 … 1).</summary>
        public bool ShotFlying { get; private set; }
        public float ShotProgress { get; private set; }
        /// <summary>The firing sequence runs, the shot has not left the barrel yet.</summary>
        public bool Igniting => ShotFlying && ShotProgress * ShotSeconds < IgnitionSeconds;
        /// <summary>Seconds until the shot leaves the barrel while <see cref="Igniting"/>, then until it arrives; 0 without a shot.</summary>
        public float ShotRemaining => !ShotFlying ? 0 : (Igniting ? IgnitionSeconds : ShotSeconds) - ShotProgress * ShotSeconds;
        /// <summary>Counts shots that arrived in orbit; <see cref="LastArrival"/> describes the latest (first material, whole volume, credits with bonus).</summary>
        public int Arrivals { get; private set; }
        public (MaterialId material, long volume, long credits) LastArrival { get; private set; }
        /// <summary>Credits and volume of everything sold on the spot so far (HUD shows the difference).</summary>
        public long SoldCredits { get; private set; }
        public long SoldVolume { get; private set; }
        /// <summary>Material of the latest sale on the spot, or None.</summary>
        public MaterialId LastSale { get; private set; }

        public EarthFreight(FreightProgram program)
        {
            Program = program ?? throw new ArgumentNullException(nameof(program));
            Contracts = new ContractLedger(program);
            Unlocks = new MaterialUnlocks(program);
            Unlocks.Refresh(0);
            bins = new HarvestInventory[program.Materials.Count];
            taken = new bool[bins.Length];
            OpenStage();
        }

        private int Index(MaterialId type)
        {
            int index = Program.IndexOf(type);
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(type));
            return index;
        }

        /// <summary>Sets up the containers of the current contract: one per requirement, as large as what is still to bring.</summary>
        private void OpenStage()
        {
            for (int i = 0; i < bins.Length; i++)
            {
                bins[i] = null;
                taken[i] = false;
            }
            var contract = Contracts.Current;
            if (contract == null) return;
            var requirements = contract.Requirements;
            for (int i = 0; i < requirements.Count; i++)
            {
                var material = requirements[i].Material;
                long capacity = requirements[i].Volume - advance[(int)material];
                if (capacity > 0) bins[Index(material)] = new HarvestInventory(capacity, material);
            }
        }

        /// <summary>Volume the running stage asks of a material (0 = none).</summary>
        public long StageRequired(MaterialId material)
        {
            var contract = Contracts.Current;
            if (contract == null) return 0;
            // Index loop: called every uplink tick, an enumerator over IReadOnlyList would allocate.
            var requirements = contract.Requirements;
            for (int i = 0; i < requirements.Count; i++)
                if (requirements[i].Material == material) return requirements[i].Volume;
            return 0;
        }

        private HarvestInventory Bin(MaterialId material)
        {
            int index = Program.IndexOf(material);
            return index < 0 ? null : bins[index];
        }

        /// <summary>Size of the material's stage container (0 = none in this stage).</summary>
        public long StageCapacity(MaterialId material) => Bin(material)?.Capacity ?? 0;

        /// <summary>Volume standing in the material's stage container on the deck.</summary>
        public long StageLoad(MaterialId material) => Bin(material)?.Amount ?? 0;

        /// <summary>Volume of a material the stage still takes (0 once its container is full or gone up).</summary>
        public long NeededForContract(MaterialId material)
        {
            int index = Program.IndexOf(material);
            if (index < 0 || bins[index] == null || taken[index]) return 0;
            return bins[index].Capacity - bins[index].Amount;
        }

        /// <summary>Volume of a material that counts for the running stage: container, arm, barrel and advance.</summary>
        public long StageProgress(MaterialId material)
        {
            long required = StageRequired(material);
            if (required == 0) return 0;
            int slot = (int)material;
            long sum = advance[slot] + chamber[slot] + StageLoad(material) + (Flying == material && !Returning ? CabinLoad : 0);
            return Math.Min(required, sum);
        }

        /// <summary>Sum of <see cref="StageProgress"/> over the stage (compare with the contract's RequiredVolume).</summary>
        public long StageProgressTotal
        {
            get
            {
                var contract = Contracts.Current;
                if (contract == null) return 0;
                long sum = 0;
                var requirements = contract.Requirements;
                for (int i = 0; i < requirements.Count; i++) sum += StageProgress(requirements[i].Material);
                return sum;
            }
        }

        /// <summary>Volume of a material already in the barrel.</summary>
        public long Chambered(MaterialId material) => HarvestInventory.IsResource(material) ? chamber[(int)material] : 0;

        public CapsuleState State(MaterialId material)
        {
            if (StageRequired(material) == 0) return CapsuleState.None;
            int index = Program.IndexOf(material);
            var bin = bins[index];
            if (bin == null || chamber[(int)material] > 0) return CapsuleState.Chambered;
            if (Flying == material && !Returning) return CapsuleState.Lifting;
            if (taken[index]) return CapsuleState.Chambered;
            return bin.Amount >= bin.Capacity ? CapsuleState.Ready : CapsuleState.Filling;
        }

        public long Delivered(MaterialId material) => Contracts.Delivered(material);
        public long TotalDelivered => Contracts.TotalDelivered;

        /// <summary>Volume on the loader arm, in the barrel and in the flying shot (left the deck, not yet in orbit).</summary>
        public long InFlight
        {
            get
            {
                long sum = Flying != MaterialId.None && !Returning ? CabinLoad : 0;
                for (int i = 0; i < chamber.Length; i++) sum += chamber[i];
                return sum;
            }
        }

        /// <summary>Volume waiting in the stage containers on the deck.</summary>
        public long AtDock
        {
            get
            {
                long sum = 0;
                foreach (var bin in bins) if (bin != null) sum += bin.Amount;
                return sum;
            }
        }

        /// <summary>Seconds until the loader arm is back and free (current way only; 0 while it rests).</summary>
        public float TripRemaining => Flying == MaterialId.None ? 0
            : Returning ? (1 - LegProgress) * ReturnSeconds : (1 - LegProgress) * LiftSeconds + ReturnSeconds;

        public bool IsQueued(MaterialId material) => queue.Contains(material);

        /// <summary>Credits the stage load of a material will earn when the shot arrives (volume credits, no bonus).</summary>
        public long ValueOf(MaterialId material)
        {
            if (!Program.Contains(material)) return 0;
            int slot = (int)material;
            long load = chamber[slot] + StageLoad(material) + (Flying == material && !Returning ? CabinLoad : 0);
            long paid = Math.Max(0, load - unpaid[slot]);
            var spec = Program.Material(material);
            long before = Contracts.Delivered(material);
            return spec.CreditsFor(before + paid) - spec.CreditsFor(before);
        }

        public FreightSnapshot Capture()
        {
            var state = new FreightSnapshot
            {
                credits = Credits, flying = Flying, returning = Returning, progress = LegProgress,
                deliveredByMaterial = Contracts.CaptureDelivered(), loadsByMaterial = new long[Slots],
                rewardedContracts = Contracts.Rewarded, stage = Contracts.Completed, cabinLoad = CabinLoad, queue = new int[queue.Count],
                unlocked = Unlocks.Mask, arrivals = Arrivals, lastMaterial = LastArrival.material,
                lastVolume = LastArrival.volume, lastCredits = LastArrival.credits,
                chamberByMaterial = (long[])chamber.Clone(), advanceByMaterial = (long[])advance.Clone(),
                unpaidByMaterial = (long[])unpaid.Clone(), shot = ShotFlying, shotProgress = ShotProgress,
                soldCredits = SoldCredits, soldVolume = SoldVolume, soldMaterial = LastSale, seaAdvance = SeaAdvance
            };
            for (int i = 0; i < queue.Count; i++) state.queue[i] = (int)queue[i];
            for (int i = 0; i < bins.Length; i++)
                if (bins[i] != null) state.loadsByMaterial[(int)Program.Materials[i].Id] = bins[i].Amount;
            return state;
        }

        /// <summary>
        /// Says what is wrong with a saved or received state, or null. A container is in exactly one place (deck, arm or
        /// barrel), only full containers leave the deck, and a flying shot carries the whole stage.
        /// </summary>
        public static string Check(FreightProgram program, FreightSnapshot state)
        {
            if (program == null) throw new ArgumentNullException(nameof(program));
            if (state?.loadsByMaterial == null || state.deliveredByMaterial == null || state.chamberByMaterial == null ||
                state.advanceByMaterial == null || state.unpaidByMaterial == null ||
                state.loadsByMaterial.Length != Slots || state.deliveredByMaterial.Length != Slots ||
                state.chamberByMaterial.Length != Slots || state.advanceByMaterial.Length != Slots || state.unpaidByMaterial.Length != Slots)
                return "Ungültiger Frachtzustand.";
            if (state.stage < 0 || state.stage > program.Contracts.Count || state.rewardedContracts < 0 || state.rewardedContracts > state.stage)
                return "Ungültiger Auftragsstand.";
            if (state.credits < 0 || state.soldCredits < 0 || state.soldVolume < 0 || state.cabinLoad < 0 || state.seaAdvance < 0 ||
                !(state.progress >= 0 && state.progress <= 1) || !(state.shotProgress >= 0 && state.shotProgress <= 1))
                return "Ungültiger Frachtzustand.";
            var contract = state.stage < program.Contracts.Count ? program.Contracts[state.stage] : null;
            bool lifting = state.flying != MaterialId.None && !state.returning;
            if (state.flying == MaterialId.None ? state.returning || state.progress != 0 || state.cabinLoad != 0
                : !program.Contains(state.flying) || (state.returning ? state.cabinLoad != 0 : state.cabinLoad == 0))
                return "Ungültiger Lader.";
            bool complete = contract != null;
            for (int slot = 0; slot < Slots; slot++)
            {
                var material = (MaterialId)slot;
                long need = 0;
                if (contract != null)
                    foreach (var requirement in contract.Requirements)
                        if (requirement.Material == material) need = requirement.Volume;
                long ahead = state.advanceByMaterial[slot], load = state.loadsByMaterial[slot], barrel = state.chamberByMaterial[slot];
                long arm = lifting && state.flying == material ? state.cabinLoad : 0;
                if (state.deliveredByMaterial[slot] < 0 || (state.deliveredByMaterial[slot] != 0 && !program.Contains(material)))
                    return "Ungültiger Frachtbestand.";
                if (ahead < 0 || ahead > need || load < 0 || barrel < 0) return "Ungültiger Frachtbestand.";
                long capacity = need - ahead;
                if (load > capacity || (barrel != 0 && barrel != capacity) || (arm != 0 && arm != capacity)) return "Ungültiger Frachtbestand.";
                if ((load > 0 ? 1 : 0) + (barrel > 0 ? 1 : 0) + (arm > 0 ? 1 : 0) > 1) return "Ungültiger Frachtbestand.";
                if (state.unpaidByMaterial[slot] < 0 || state.unpaidByMaterial[slot] > load + barrel + arm) return "Ungültiger Frachtbestand.";
                if (barrel != capacity) complete = false;
            }
            if (state.shot ? !complete : state.shotProgress != 0) return "Ungültiger Schuss.";
            if (state.queue != null)
            {
                if (state.queue.Length > program.Materials.Count) return "Ungültige Warteschlange.";
                for (int i = 0; i < state.queue.Length; i++)
                {
                    if (!program.Contains((MaterialId)state.queue[i])) return "Ungültige Warteschlange.";
                    for (int j = 0; j < i; j++) if (state.queue[j] == state.queue[i]) return "Ungültige Warteschlange.";
                }
            }
            if (!MaterialUnlocks.IsValid(program, state.unlocked)) return "Ungültige Freischaltungen.";
            return null;
        }

        public void Restore(FreightSnapshot state)
        {
            string error = Check(Program, state);
            if (error != null) throw new ArgumentException(error, nameof(state));
            Contracts.Restore(state.deliveredByMaterial, state.stage, state.rewardedContracts);
            Array.Copy(state.chamberByMaterial, chamber, Slots);
            Array.Copy(state.advanceByMaterial, advance, Slots);
            Array.Copy(state.unpaidByMaterial, unpaid, Slots);
            OpenStage();
            for (int i = 0; i < bins.Length; i++)
            {
                if (bins[i] == null) continue;
                var material = Program.Materials[i].Id;
                long load = state.loadsByMaterial[(int)material];
                if (load > 0) bins[i].TryAdd(material, load);
                taken[i] = chamber[(int)material] > 0 || (state.flying == material && !state.returning);
            }
            queue.Clear();
            if (state.queue != null) foreach (int material in state.queue) queue.Add((MaterialId)material);
            // A full container always waits for the arm, whatever the save says (older saves, damaged queues).
            for (int i = 0; i < bins.Length; i++)
            {
                if (bins[i] == null || taken[i] || bins[i].Amount < bins[i].Capacity) continue;
                var material = Program.Materials[i].Id;
                if (!queue.Contains(material)) queue.Add(material);
            }
            Credits = state.credits;
            Flying = state.flying;
            Returning = state.returning;
            LegProgress = state.progress;
            CabinLoad = state.cabinLoad;
            ShotFlying = state.shot;
            ShotProgress = state.shotProgress;
            Arrivals = state.arrivals;
            LastArrival = (state.lastMaterial, state.lastVolume, state.lastCredits);
            SoldCredits = state.soldCredits;
            SoldVolume = state.soldVolume;
            SeaAdvance = state.seaAdvance;
            LastSale = Program.Contains(state.soldMaterial) ? state.soldMaterial : MaterialId.None;
            Unlocks.Restore(state.unlocked);
            Unlocks.Refresh(Contracts.Completed);
            Revision++;
        }

        /// <summary>Developer mode only: sets the wallet.</summary>
        internal void SetCredits(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Credits = amount;
            Revision++;
        }

        /// <summary>Developer mode only: back to a fresh campaign (deliveries, credits, containers, loader and shot).</summary>
        internal void ResetCampaign()
        {
            Hold = false;
            Restore(new EarthFreight(Program).Capture());
        }

        /// <summary>
        /// Developer mode and scenarios: completes the running stage on the spot. What is missing is created (so the
        /// material balance no longer holds: <see cref="Core.DeveloperMode"/> marks the save), the loader is skipped and
        /// the shot arrives at once. False when every contract is fulfilled.
        /// </summary>
        internal bool ForceStage()
        {
            var contract = Contracts.Current;
            if (contract == null) return false;
            bool wasHeld = hold;
            hold = false;
            foreach (var requirement in contract.Requirements)
            {
                long missing = NeededForContract(requirement.Material);
                if (missing > 0) DeliverDirect(requirement.Material, missing);
            }
            StartNext();
            while (Flying != MaterialId.None) AdvanceLoader(LiftSeconds + ReturnSeconds);
            ShotFlying = true;
            Arrive();
            hold = wasHeld;
            return true;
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
        /// Takes up to <paramref name="limit"/> of one material out of a backpack or buffer (E at a container, beam port,
        /// uplink): into the stage container while it has room, the rest is sold on the spot. Returns what left the pack;
        /// it is never refused, so nothing backs up behind the cannon.
        /// </summary>
        public long Load(HarvestInventory pack, MaterialId type, long limit)
        {
            int index = Index(type);
            if (pack == null || limit <= 0) return 0;
            long stored = 0;
            var bin = bins[index];
            if (bin != null && !taken[index])
            {
                stored = pack.TransferTo(bin, type, limit);
                if (stored > 0 && bin.Amount >= bin.Capacity) Enqueue(type);
            }
            long sold = pack.TransferTo(sink, type, limit - stored);
            if (sold > 0)
            {
                sink.Empty();
                Sell(type, sold, true);
            }
            if (stored + sold == 0) return 0;
            Unlocks.Unlock(type);
            Revision++;
            StartNext();
            return stored + sold;
        }

        /// <summary>
        /// Intake hopper: takes every deliverable material of the backpack (discovering what it holds first). Stage
        /// material fills its container, everything else is sold.
        /// </summary>
        public UnloadResult Unload(HarvestInventory pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            Unlocks.Discover(pack);
            long moved = 0, soldBefore = SoldVolume, creditsBefore = SoldCredits;
            foreach (var spec in Program.Materials)
                if (pack.AmountOf(spec.Id) > 0) moved += Load(pack, spec.Id);
            long sold = SoldVolume - soldBefore;
            return new UnloadResult(moved, moved - sold, sold, SoldCredits - creditsBefore);
        }

        private long Sell(MaterialId material, long volume, bool volumeCredits)
        {
            long before = Contracts.Delivered(material);
            Contracts.RecordSale(material, volume);
            if (!volumeCredits) return 0;
            var spec = Program.Material(material);
            long earned = spec.CreditsFor(before + volume) - spec.CreditsFor(before);
            Credits += earned;
            SoldCredits += earned;
            SoldVolume += volume;
            LastSale = material;
            return earned;
        }

        private void Enqueue(MaterialId type)
        {
            if (queue.Contains(type)) return;
            queue.Add(type);
            Revision++;
        }

        /// <summary>
        /// While true, the loader fetches no further container and the cannon does not fire: the platform is sinking
        /// (ENTSCHEIDUNGEN.md #76). A container already on the arm is still brought up.
        /// </summary>
        public bool Hold
        {
            get => hold;
            set
            {
                if (hold == value) return;
                hold = value;
                Revision++;
                if (!hold) StartNext();
            }
        }
        private bool hold;

        /// <summary>
        /// Books volume that a device or the sinking platform hands over without a backpack (anchor pillar cells, dynamite
        /// overflow, singularity, large machines): into the stage container while it has room, the rest straight up.
        /// Returns the credits paid at once.
        /// </summary>
        public long DeliverDirect(MaterialId material, long volume) => DeliverDirect(material, volume, true);

        /// <summary>
        /// <paramref name="volumeCredits"/> false (B-06): deliveries a tool sends up count for the stage, its bonus and
        /// the quota, but pay no credits per volume, neither now nor when the shot arrives.
        /// </summary>
        public long DeliverDirect(MaterialId material, long volume, bool volumeCredits)
        {
            if (volume <= 0 || !Program.Contains(material)) return 0;
            int index = Index(material);
            var bin = bins[index];
            long stored = 0;
            if (bin != null && !taken[index])
            {
                stored = Math.Min(volume, bin.Capacity - bin.Amount);
                if (stored > 0 && bin.TryAdd(material, stored))
                {
                    if (!volumeCredits) unpaid[(int)material] += stored;
                    if (bin.Amount >= bin.Capacity) Enqueue(material);
                }
                else stored = 0;
            }
            long earned = volume > stored ? Sell(material, volume - stored, volumeCredits) : 0;
            Revision++;
            StartNext();
            return earned;
        }

        /// <summary>The loader fetches the next full container when it is free: the container leaves the deck.</summary>
        private void StartNext()
        {
            if (Flying != MaterialId.None || hold) return;
            while (queue.Count > 0)
            {
                var next = queue[0];
                queue.RemoveAt(0);
                int index = Program.IndexOf(next);
                if (index < 0) continue;
                var bin = bins[index];
                if (bin == null || taken[index] || bin.Amount < bin.Capacity) continue;
                Flying = next;
                Returning = false;
                LegProgress = 0;
                CabinLoad = bin.Amount;
                bin.Empty();
                taken[index] = true;
                Revision++;
                return;
            }
        }

        /// <summary>May the cannon fire now, and if not, why.</summary>
        public FireCheck CheckFire()
        {
            var contract = Contracts.Current;
            if (contract == null) return FireCheck.NoStage;
            if (ShotFlying) return FireCheck.InFlight;
            var requirements = contract.Requirements;
            for (int i = 0; i < requirements.Count; i++)
            {
                int slot = (int)requirements[i].Material;
                if (chamber[slot] + advance[slot] < requirements[i].Volume) return FireCheck.Loading;
            }
            if (Flying != MaterialId.None && !(Returning && LegProgress >= MuzzleClear)) return FireCheck.Arm;
            return hold ? FireCheck.Held : FireCheck.Ready;
        }

        /// <summary>
        /// The firing button: one shot per stage, with every container of the stage in the barrel. It starts the firing
        /// sequence, which nothing stops any more.
        /// </summary>
        public bool Fire()
        {
            if (CheckFire() != FireCheck.Ready) return false;
            ShotFlying = true;
            ShotProgress = 0;
            Revision++;
            return true;
        }

        public void Advance(float seconds)
        {
            if (!(seconds > 0)) return;
            if (ShotFlying)
            {
                ShotProgress += seconds / ShotSeconds;
                if (ShotProgress >= 1) Arrive();
            }
            AdvanceLoader(seconds);
        }

        private void AdvanceLoader(float seconds)
        {
            // A loaded save or a released hold may leave full containers waiting with the arm at rest.
            if (Flying == MaterialId.None && queue.Count > 0) StartNext();
            while (seconds > 0 && Flying != MaterialId.None)
            {
                float leg = Returning ? ReturnSeconds : LiftSeconds;
                float remaining = (1 - LegProgress) * leg;
                if (seconds < remaining)
                {
                    LegProgress += seconds / leg;
                    return;
                }
                seconds -= remaining;
                Revision++;
                LegProgress = 0;
                if (!Returning)
                {
                    // Dropped into the barrel.
                    chamber[(int)Flying] += CabinLoad;
                    CabinLoad = 0;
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

        /// <summary>The shot reaches orbit: the stage is paid and completed, the next one opens.</summary>
        private void Arrive()
        {
            var contract = Contracts.Current;
            long earned = 0, volume = 0;
            var requirements = contract.Requirements;
            for (int i = 0; i < requirements.Count; i++)
            {
                int slot = (int)requirements[i].Material;
                long load = chamber[slot];
                if (load <= 0) continue;
                volume += load;
                long paid = Math.Max(0, load - unpaid[slot]);
                var spec = Program.Material(requirements[i].Material);
                long before = Contracts.Delivered(spec.Id);
                earned += spec.CreditsFor(before + paid) - spec.CreditsFor(before);
            }
            earned += Contracts.CompleteStage(chamber);
            Credits += earned;
            LastArrival = (requirements[0].Material, volume, earned);
            Arrivals++;
            Array.Clear(chamber, 0, Slots);
            Array.Clear(advance, 0, Slots);
            Array.Clear(unpaid, 0, Slots);
            // A sea stage begins: sea water an older save sold already counts for it (SeaPlan, version 33).
            if (SeaAdvance > 0 && SeaPlan.IsSeaStage(Contracts.Current))
            {
                long credited = Math.Min(SeaAdvance, SeaPlan.WaterOf(Contracts.Current));
                advance[(int)MaterialId.Water] = credited;
                SeaAdvance -= credited;
            }
            ShotFlying = false;
            ShotProgress = 0;
            queue.Clear();
            Unlocks.Refresh(Contracts.Completed);
            OpenStage();
            Revision++;
            ContractsRewarded?.Invoke(Contracts.Rewarded);
        }

        /// <summary>
        /// Raised right after a stage was completed and its bonus paid (argument: contracts rewarded so far), in the same
        /// call as the arrival. Scene code pays one-time grants here, so they land together with the contract bonus.
        /// </summary>
        public event Action<int> ContractsRewarded;

        /// <summary>Logistics tier of the current campaign stage (<see cref="LogisticsTiers"/>).</summary>
        public int LogisticsTier => LogisticsTiers.Tier(Contracts.Completed);
    }
}
