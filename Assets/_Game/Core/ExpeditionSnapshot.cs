using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Core
{
    [Serializable]
    public sealed class MinerSnapshot
    {
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public MiningTool active;
        public int owned = 1;
        public long[] amounts = new long[HarvestInventory.MaterialSlots];
        public DrillProfile profile;
        /// <summary>Upgrade level per <see cref="UpgradeAxis"/>. Missing in older saves, which load as level 0.</summary>
        public int[] upgrades = new int[UpgradeCatalog.AxisCount];
        /// <summary>Version 14: skill tree levels by <see cref="SkillCatalog"/> index; older saves have none.</summary>
        public int[] skills;
        /// <summary>
        /// Version 15: stock per Player.ConsumableKind (dynamite …), then the Sprengladung level (layout:
        /// <see cref="Consumables.Capture"/>); null in older saves = the starter stock.
        /// </summary>
        public int[] consumables;
        /// <summary>Station.CrewLocation: 0 planet (world pose), 1 station (pose relative to the station). Missing before version 6 = planet.</summary>
        public int location;
        /// <summary>Version 16: level per MiningTool (alien tools 0–2, see <see cref="MiningTools.RestoreLevels"/>); null = all 0.</summary>
        public int[] toolLevels;
        /// <summary>Version 17: bought residue scanner stage (0–3, <see cref="MiningTools.ScannerLevel"/>); 0 in older saves.</summary>
        public int scannerLevel;
        /// <summary>
        /// Version 19: the player's build shortcuts on the hotbar (layout of <see cref="HotbarPins.Capture"/>: null/empty =
        /// none, otherwise one entry id per slot, "" = free); null in older saves.
        /// </summary>
        public string[] hotbarPins;
        /// <summary>
        /// Version 23: crew seat (0 host, 1–3 guests, <see cref="CrewRoster"/>), the member's id (Steam id as text, empty
        /// for LAN guests and version 22 guests) and its display name.
        /// </summary>
        public int seat;
        public string id, name;
        /// <summary>Network states only: the member is connected right now (saves write it, loading ignores it).</summary>
        public bool online;
        /// <summary>Network states only: what the member's hands show (holding a tool, working; loading ignores it).</summary>
        public int act;

        public static MinerSnapshot Capture(HarvestInventory pack, MiningTools tools, ToolUpgrades upgrades,
            Vector3 position, Quaternion rotation, DrillProfile profile)
        {
            var state = new MinerSnapshot { position = position, rotation = rotation, profile = profile,
                owned = tools.Ownership, active = tools.Active, upgrades = upgrades.Capture(),
                skills = upgrades.Skills.Capture(), toolLevels = tools.CaptureLevels(),
                scannerLevel = tools.CaptureScanner() };
            for (int i = 1; i < state.amounts.Length; i++) state.amounts[i] = pack.AmountOf((MaterialId)i);
            return state;
        }

        /// <summary>
        /// Largest backpack of a developer session (developer mode may overfill the pack, ENTSCHEIDUNGEN.md #87).
        /// 10⁹ m³ is more than the whole planet (r 340 m ≈ 1,6·10⁸ m³), so the endless pack always saves (#140).
        /// </summary>
        public const long DeveloperPackLimit = 1000000000L * HarvestInventory.CubicMetre;

        public void Validate(UpgradeCatalog catalog, bool developer = false)
        {
            if (upgrades == null || upgrades.Length == 0) upgrades = new int[UpgradeCatalog.AxisCount];
            if (!catalog.IsValid(upgrades)) throw new InvalidDataException("Ungültige Upgradestufen.");
            SkillSet.Validate(skills);
            Consumables.Validate(consumables);
            if (!HotbarPins.Validate(hotbarPins, out string pinProblem)) throw new InvalidDataException(pinProblem);
            if ((uint)seat >= CrewRoster.MaxPlayers || (id != null && id.Length > CrewRoster.MaxText) ||
                (name != null && name.Length > CrewRoster.MaxText))
                throw new InvalidDataException("Ungültiger Crewplatz.");
            long capacity = developer ? DeveloperPackLimit
                : catalog.CapacityAt(upgrades[(int)UpgradeAxis.Capacity]) + SkillSet.CapacityBonusOf(skills);
            if (amounts == null || amounts.Length != HarvestInventory.MaterialSlots || amounts[0] != 0 ||
                amounts[(int)MaterialId.Regolith] != 0 || owned < 1 || owned > MiningTools.AllOwned || (owned & 1) == 0 ||
                (uint)active >= MiningTools.Count || (owned & (1 << (int)active)) == 0 || (uint)profile > 2 || (uint)location > 1 ||
                !ValidPose(position, rotation) || !MiningTools.ValidLevels(toolLevels, owned) || !MiningTools.ValidScanner(scannerLevel))
                throw new InvalidDataException("Ungültiger Crewzustand.");
            // Ore compartment (skill "carry.ore"): bulk within the base capacity, everything within base plus reserve.
            int oreLevel = skills != null && SkillCatalog.CarryOre < skills.Length ? skills[SkillCatalog.CarryOre] : 0;
            long reserve = developer ? 0 : HarvestInventory.ReserveFor(capacity, SkillSet.OreCompartmentShareAt(oreLevel));
            long total = 0, bulk = 0;
            for (int i = 0; i < amounts.Length; i++)
            {
                long amount = amounts[i];
                if (amount < 0 || amount > capacity + reserve - total) throw new InvalidDataException("Ungültige Ladung.");
                total += amount;
                if (HarvestInventory.IsBulk((MaterialId)i))
                {
                    if (amount > capacity - bulk) throw new InvalidDataException("Ungültige Ladung.");
                    bulk += amount;
                }
            }
        }

        /// <summary>Plausibility bound for saved poses: beyond the 340-m coast planet's surface and orbit (was 200 m for r 150).</summary>
        public const float MaxPoseDistance = 2000;

        internal static bool ValidPose(Vector3 p, Quaternion q) => p.sqrMagnitude < MaxPoseDistance * MaxPoseDistance &&
            Quaternion.Dot(q, q) > .99f && Quaternion.Dot(q, q) < 1.01f;

        internal void PadMaterials() => amounts = ExpeditionSnapshot.Pad(amounts);

        public void Apply(HarvestInventory pack, MiningTools tools, ToolUpgrades upgrades)
        {
            pack.Empty();
            upgrades.Skills.Restore(skills);
            upgrades.Restore(this.upgrades, pack);
            // Only developer saves pass validation with more than the upgrade capacity.
            long total = 0;
            foreach (long amount in amounts) total += amount;
            if (total > pack.Capacity) pack.Resize(total);
            for (int i = 1; i < amounts.Length; i++) pack.TryAdd((MaterialId)i, amounts[i]);
            tools.Restore(owned, active);
            tools.RestoreLevels(toolLevels);
            tools.RestoreScanner(scannerLevel);
        }
    }

    [Serializable]
    public sealed class ExpeditionSnapshot
    {
        public int version;
        public string world;
        /// <summary>Network update: cells mined since the last update. Full snapshots before version 9: every mined cell.</summary>
        public Vector3Int[] removed;
        /// <summary>Version 9 full snapshots: every mined cell as a compact chunk delta (base64, <see cref="ChunkDeltaCodec"/>).</summary>
        public string terrain;
        /// <summary>Join snapshot: number of separate terrain packets that carry the chunk delta instead of <see cref="terrain"/>.</summary>
        public int terrainParts;
        /// <summary>Decoded mined cells of a full snapshot (filled on validation or from received terrain packets).</summary>
        [NonSerialized] internal Vector3Int[] terrainCells;
        public MinerSnapshot host;
        /// <summary>
        /// Versions up to 22 only: the one guest. Version 23 moves it to <see cref="guests"/> (seat 1, no id) and leaves
        /// it empty; nothing reads it afterwards (JsonUtility writes it as an empty object, which loads as a default slot).
        /// </summary>
        public MinerSnapshot guest;
        /// <summary>
        /// Version 23: every guest seat with a state (<see cref="MinerSnapshot.seat"/> 1–3, ascending), also of members
        /// that are away, so their backpacks stay in the material balance. Empty = the host alone.
        /// </summary>
        public MinerSnapshot[] guests;
        public FreightSnapshot freight;
        /// <summary>Tractor-beam chain. Absent before version 3, which means no chain.</summary>
        public BeamNetworkSnapshot logistics;
        /// <summary>
        /// Versions 4–21 only: the mountain lake and its one pump. Version 22 converts it (<see cref="Upgrade(FreightProgram, UpgradeCatalog, long)"/>)
        /// and leaves it empty; nothing reads it afterwards.
        /// </summary>
        public WaterSnapshot water;
        /// <summary>
        /// Version 22: volume drawn from every water body (mountain lake, further lakes, sea). Absent = untouched water.
        /// Pump tanks are building content (<see cref="buildings"/>).
        /// </summary>
        public WaterWorksSnapshot waterWorks;
        /// <summary>
        /// Version 33: bought licences for the stages of buildings (<see cref="UpgradeLicenses"/>), one entry per upgrade line
        /// by its text id. Null or empty = none. The beam licence stays in <see cref="logistics"/>.
        /// </summary>
        public LicenseSnapshot[] licenses;
        /// <summary>
        /// Versions 4–31 only: keys of the harvested trees, one cubic metre each. Version 32 keeps their biomass in
        /// <see cref="plantBiomass"/> and drops the keys (those trees no longer exist).
        /// </summary>
        public Vector3Int[] plants;
        /// <summary>
        /// Version 32: felled plants as one bitset per touched sector (<see cref="Planets.Flora.FloraState"/>). Null or empty
        /// after JSON = none. Full states only; running updates name the newly felled plants in the packet instead.
        /// </summary>
        public Planets.Flora.FloraSnapshot flora;
        /// <summary>
        /// Version 32: biomass (cm³) booked from plants so far, the extracted side of the material balance. What a plant
        /// yielded into a full backpack was never booked and is not part of it.
        /// </summary>
        public long plantBiomass;
        /// <summary>Orbit phase of the hub station (0..1); absent before version 6.</summary>
        public float stationPhase;
        /// <summary>Version 11: metres the elevator platform has sunk (target depth while sinking); 0 before.</summary>
        public float platformDrop;
        /// <summary>Version 12: the session used developer cheats; its saves skip the material balance check.</summary>
        public bool developer;
        /// <summary>Crew vehicles indexed by VehicleKind; absent before version 6 (none owned).</summary>
        public Vehicles.VehicleSnapshot[] vehicles;
        /// <summary>Giant mining robots; null = none. Entries hold zones of the planet grid since version 21.</summary>
        public Machines.RobotSnapshot[] fleet;
        /// <summary>Version 15: the core was collected in the finale (the expedition is over).</summary>
        public bool finaleDone;
        /// <summary>Version 16: total play time of the expedition in seconds (ending screen, B-16); 0 before.</summary>
        public double playSeconds;
        /// <summary>
        /// Version 18: build sites (Plan 3.2, ascending id, site 0 at the elevator); since version 35 also the frames of the
        /// players' constructions (<see cref="Planets.Placement.BuildSiteSnapshot.kind"/>). Null or empty = site 0 is created at
        /// the elevator on load. Network updates leave it empty while the sites did not change.
        /// </summary>
        public Planets.Placement.BuildSiteSnapshot[] sites;
        /// <summary>
        /// Version 18: salvage capsules (Plan 3.4), a line of their own in the material balance. Null = none. Network
        /// updates leave it out (null, or <c>nextId</c> 0 after JSON) while the capsules did not change.
        /// </summary>
        public SalvageCapsulesSnapshot capsules;
        /// <summary>Version 18: the workshop grant (<see cref="WorkshopGrantCredits"/> Cr after <see cref="WorkshopGrantContracts"/> contracts) was paid.</summary>
        public bool workshopGrant;
        /// <summary>
        /// Version 18 (optional): id counter of the build sites, so ids of removed sites are never reused (0 = highest id
        /// + 1, older version 18 saves).
        /// </summary>
        public int nextSite;
        /// <summary>
        /// Version 18 (optional): grid buildings (Plan 3.3) with their stored material (a line of the material balance).
        /// Null, or <c>nextId</c> 0 after JSON, = none in a save; in network updates = unchanged since the last update.
        /// </summary>
        public Buildings.BuildingsSnapshot buildings;
        /// <summary>Precision robots; null = none (zones like <see cref="fleet"/>).</summary>
        public Machines.RobotSnapshot[] precision;
        /// <summary>Area sweepers; null = none (zones like <see cref="fleet"/>).</summary>
        public Machines.RobotSnapshot[] sweepers;
        /// <summary>
        /// Version 18 (optional): salvage drones of the hangars (Plan §7) with their buffers (a line of the material
        /// balance) and target locks. Null, or empty after JSON, = no drones; network updates leave it empty (the guest
        /// gets the compact drone views instead), only full states (save, join) carry it.
        /// </summary>
        public global::PlanetHarvest.Drones.DroneFleetSnapshot drones;
        // Version 18: the beam tiers and licence (logistics), vehicle orders (vehicles[]) and robot fields of the first
        // wave are optional and load without a migration step.
        /// <summary>
        /// Version 19 (optional): construction modules, packed like <see cref="Construction.ModuleLedger.Capture"/>
        /// (<see cref="Construction.ModuleLedger.PackedStride"/> ints each). Carried only with <see cref="nextModule"/> &gt; 0.
        /// </summary>
        public int[] modules;
        /// <summary>
        /// Version 19 (optional): id counter of the construction modules. 0 = not carried: none in a save, unchanged in a
        /// network update (same convention as <c>buildings.nextId</c>).
        /// </summary>
        public int nextModule;
        /// <summary>
        /// Version 32: excavation sites that were dug free (index into <see cref="Planets.BakedWorld.Structures"/>, ascending,
        /// <see cref="Progression.ExcavationSites"/>). Null or empty = none. The progress of the others is not saved: it is
        /// counted again from the mined ground. Network updates carry it only with <see cref="excavatedSent"/>.
        /// </summary>
        public int[] excavated;
        /// <summary>
        /// Version 32: <see cref="excavated"/> is carried. False in an update = unchanged since the last one (JSON turns a
        /// missing list into an empty one). Always true in full states.
        /// </summary>
        public bool excavatedSent;

        /// <summary>
        /// Guest updates: the receiver's current build sites, used to check buildings of an update that leaves the
        /// (unchanged) sites out. Not saved.
        /// </summary>
        [NonSerialized] internal Planets.Placement.BuildSiteSnapshot[] knownSites;
        /// <summary>
        /// Updates between host and guest: layout number of the beam network, and the packed content of its chains when the
        /// layout itself did not change (<see cref="logistics"/> is null then). Travels in the packet, never in a save.
        /// </summary>
        [NonSerialized] internal int beamStamp;
        [NonSerialized] internal string beamContent;

        /// <summary>
        /// Version 34 changes no field. It exists because a sorter's rules grew from 16 to 20 numbers (mode and split parts,
        /// ENTSCHEIDUNGEN.md #511) and the sea bed carries plants and finds: a build of version 33 would refuse such rules as
        /// invalid and stand in a different world, so save and crew handshake keep the two apart by the number.
        /// <para>Version 35: every construction of the players has a frame of its own among <see cref="sites"/> (new field
        /// <c>kind</c>, 0 = ground site as before). Constructions of older saves stay in their ground site, pose for pose; a
        /// build of version 34 would refuse the overlapping circles.</para>
        /// <para>Version 36: furniture (<see cref="Buildings.BuildingKind"/> 20–29) and the doors, the gate and the window of
        /// the construction kit (<see cref="Construction.ModuleKind"/> 9–12) may stand in a save. Nothing moves in older
        /// saves; the number rises so that an older build refuses such a save instead of dropping what it does not know.</para>
        /// <para>Version 37 changes no field: construction frames reach 64 instead of 32 m and down to the planet heart (#568).
        /// Everything stays where it stands; the number keeps crews apart whose builds would allow different places.</para>
        /// </summary>
        public const int CurrentVersion = 37;
        /// <summary>Volume of the mountain lake (cm³) in the shipped settings of versions 4–21 (migration without settings).</summary>
        public const long LegacyLakeVolume = 400 * HarvestInventory.CubicMetre;
        /// <summary>Biomass (cm³) of one harvested plant in versions 4–31 (migration to <see cref="plantBiomass"/>).</summary>
        public const long LegacyPlantVolume = HarvestInventory.CubicMetre;

        /// <summary>Stages after which the workshop grant is paid once (the stage that unlocks the workshop).</summary>
        public const int WorkshopGrantContracts = StageGate.Workshop;
        /// <summary>The same for the version 17 → 18 step, in stages of the old list (<see cref="LegacyProgram.V32"/>).</summary>
        private const int LegacyWorkshopGrantContracts = 2;
        /// <summary>Credits of the workshop grant (the workshop costs the same, Plan 4.1).</summary>
        public const int WorkshopGrantCredits = 120;

        /// <summary>
        /// Credits the version 16 → 17 migration paid back during this load (shared mining boni and old tool levels at
        /// 100 % of their price). Not saved: the loader shows it once.
        /// </summary>
        [NonSerialized] public long migrationRefund;

        /// <summary>
        /// Credits of the workshop grant the version 17 → 18 migration paid during this load (saves with at least
        /// <see cref="LegacyWorkshopGrantContracts"/> contracts of the old list). Not saved: the loader shows it once.
        /// </summary>
        [NonSerialized] public long migrationGrant;

        // Prices as they were sold up to version 16 (ScriptableObjects/ToolUpgrades.asset before the per-tool stages).
        private static readonly int[] LegacyRadiusPrices = { 25, 60, 120 };
        private static readonly int[] LegacySpeedPrices = { 20, 50, 100 };
        /// <summary>Backpack sizes of the bank levels 0–3 up to version 16, in m³.</summary>
        private static readonly int[] LegacyPackCubicMetres = { 24, 32, 44, 60 };
        /// <summary>Backpack sizes of version 17, in m³ (fallback when a load has no catalog at hand, e.g. pure tests).</summary>
        private static readonly int[] PackCubicMetresV17 = { 24, 32, 44, 60, 85, 120, 170, 250, 400, 650, 1100, 2000 };

        private static long PaidFor(int level, int[] prices)
        {
            long sum = 0;
            for (int i = 0; i < level && i < prices.Length; i++) sum += prices[i];
            return sum;
        }

        /// <summary>
        /// Version 16 → 17 for one crew member: the shared radius and speed levels, the retired tool skills and the old
        /// tool levels are refunded in full and reset; the backpack keeps at least its old size (bank level plus the
        /// retired carry.pack skill); the old remote unload becomes uplink U1 with the price difference refunded.
        /// Ownership, cargo and every other skill stay. Returns the credits to refund.
        /// </summary>
        public static long MigrateMinerFromV16(MinerSnapshot miner, UpgradeCatalog catalog)
        {
            if (miner == null) return 0;
            long refund = 0;
            var levels = miner.upgrades;
            if (levels == null || levels.Length < UpgradeCatalog.AxisCount)
            {
                var padded = new int[UpgradeCatalog.AxisCount];
                if (levels != null) Array.Copy(levels, padded, levels.Length);
                miner.upgrades = levels = padded;
            }
            refund += PaidFor(Math.Max(0, levels[(int)UpgradeAxis.Radius]), LegacyRadiusPrices);
            refund += PaidFor(Math.Max(0, levels[(int)UpgradeAxis.Speed]), LegacySpeedPrices);
            levels[(int)UpgradeAxis.Radius] = 0;
            levels[(int)UpgradeAxis.Speed] = 0;

            refund += SkillSet.RefundFor(miner.skills);
            if (miner.skills != null && miner.skills.Length > SkillCatalog.CarryRemote && miner.skills[SkillCatalog.CarryRemote] > 0)
                refund += SkillSet.RemoteUplinkRefund;
            int oldLevel = Math.Max(0, Math.Min(levels[(int)UpgradeAxis.Capacity], LegacyPackCubicMetres.Length - 1));
            long oldPack = (LegacyPackCubicMetres[oldLevel] + SkillSet.LegacyPackBonusCubicMetres(miner.skills)) * HarvestInventory.CubicMetre;
            SkillSet.MigrateFromV16(miner.skills);
            // Smallest new level that is at least as large as the old pack (84 m³ → level 4 with 85 m³). Developer saves
            // may carry more than any level; they keep their cargo through the developer limit, not through a free level.
            int level = oldLevel;
            if (catalog != null) level = Math.Max(level, catalog.CapacityLevelFor(oldPack));
            else
                while (level < PackCubicMetresV17.Length - 1 && PackCubicMetresV17[level] * HarvestInventory.CubicMetre < oldPack) level++;
            levels[(int)UpgradeAxis.Capacity] = level;

            refund += MiningTools.MigrateFromV16(miner.owned, miner.toolLevels);
            miner.scannerLevel = 0;
            return refund;
        }

        /// <summary>World keys of the 48-m prototype planet (generator 4); such saves are recognised and refused.</summary>
        public const string PrototypeWorldPrefix = "earth-starter/4/";

        public static bool IsPrototypeWorld(string key) => key != null && key.StartsWith(PrototypeWorldPrefix, StringComparison.Ordinal);

        /// <summary>Migrates older save layouts in place to <see cref="CurrentVersion"/>.</summary>
        public void Upgrade(FreightProgram program) => Upgrade(program, null);

        /// <summary>
        /// Migrates older save layouts in place to <see cref="CurrentVersion"/>. <paramref name="upgrades"/> is the bank
        /// catalog of the running game (backpack sizes for the version 17 step); null uses the shipped version 17 table.
        /// </summary>
        public void Upgrade(FreightProgram program, UpgradeCatalog upgrades) => Upgrade(program, upgrades, LegacyLakeVolume);

        /// <summary>
        /// As above; <paramref name="lakeVolume"/> is the mountain lake's volume (cm³) of the running game, which the
        /// version 22 step needs to turn the lake's saved rest into the drawn volume.
        /// </summary>
        /// <param name="seaBody">
        /// Index of the sea among the water bodies of the running world, or -1 (no sea, or unknown as in tests). The
        /// version 33 step needs it to credit sea water an older save sold already to the sea stages.
        /// </param>
        public void Upgrade(FreightProgram program, UpgradeCatalog upgrades, long lakeVolume, int seaBody = -1)
        {
            // Network updates pass here as well: nothing to do and nothing to build for them.
            if (version >= CurrentVersion) return;
            // Every step up to version 32 counts with the stage list of its time, never with the running one.
            var legacy = LegacyProgram.V32(program);
            if (version == 1)
            {
                if (freight == null) throw new InvalidDataException("Liftzustand fehlt.");
                freight.UpgradeFromVersionOne(legacy);
                version = 2;
            }
            if (version == 2)
            {
                logistics = null;
                version = 3;
            }
            if (version == 3)
            {
                // Water and biomass extend the per-material arrays; older arrays end after quartz.
                host?.PadMaterials();
                guest?.PadMaterials();
                if (freight != null)
                {
                    freight.deliveredByMaterial = Pad(freight.deliveredByMaterial);
                    freight.loadsByMaterial = Pad(freight.loadsByMaterial);
                }
                if (logistics?.chain != null) logistics.chain.hopper = Pad(logistics.chain.hopper);
                water = null;
                plants = null;
                version = 4;
            }
            if (version == 4)
            {
                // Crystal extends the per-material arrays once more.
                host?.PadMaterials();
                guest?.PadMaterials();
                if (freight != null)
                {
                    freight.deliveredByMaterial = Pad(freight.deliveredByMaterial);
                    freight.loadsByMaterial = Pad(freight.loadsByMaterial);
                }
                if (logistics?.chain != null) logistics.chain.hopper = Pad(logistics.chain.hopper);
                version = 5;
            }
            if (version == 5)
            {
                // The orbital hub arrives: everyone stands on the planet, the station starts at its first phase.
                if (host != null) host.location = 0;
                if (guest != null) guest.location = 0;
                // Gold, titanium, alien alloy and core material extend the per-material arrays (ids 10-13).
                host?.PadMaterials();
                guest?.PadMaterials();
                if (freight != null)
                {
                    freight.deliveredByMaterial = Pad(freight.deliveredByMaterial);
                    freight.loadsByMaterial = Pad(freight.loadsByMaterial);
                }
                if (logistics?.chain != null) logistics.chain.hopper = Pad(logistics.chain.hopper);
                stationPhase = 0;
                version = 6;
            }
            if (version == 6)
            {
                // Placement system: masts store their confirmed pose (yaw, foundation). Older chains carry only the
                // aimed ground points; BeamNetwork.Restore settles them once with the current rules.
                if (logistics != null)
                {
                    logistics.yaws = null;
                    logistics.foundations = null;
                }
                version = 7;
            }
            if (version == 7)
            {
                // Shipping and unlocks: the cabin load leaves its container at departure, trips wait in a queue, auto
                // shipping is on everywhere, and every material already in play counts as unlocked.
                if (freight != null && freight.loadsByMaterial != null && freight.deliveredByMaterial != null)
                {
                    int flying = (int)freight.flying;
                    freight.cabinLoad = 0;
                    if (freight.flying != MaterialId.None && !freight.returning && flying < freight.loadsByMaterial.Length)
                    {
                        freight.cabinLoad = freight.loadsByMaterial[flying];
                        freight.loadsByMaterial[flying] = 0;
                    }
                    var stored = (long[])freight.loadsByMaterial.Clone();
                    if (freight.cabinLoad > 0) stored[flying] += freight.cabinLoad;
                    freight.queue = Array.Empty<int>();
                    freight.manualShipping = 0;
                    freight.arrivals = 0;
                    freight.lastMaterial = MaterialId.None;
                    freight.lastVolume = freight.lastCredits = 0;
                    int completed = ContractLedger.CountCompleted(legacy, freight.deliveredByMaterial);
                    freight.unlocked = MaterialUnlocks.Migrate(legacy, freight.deliveredByMaterial, stored, completed,
                        host?.amounts, guest?.amounts, logistics?.chain?.hopper);
                }
                version = 8;
            }
            if (version == 8)
            {
                // Chunk storage: version 8 lists every mined cell in `removed`; it stays there (Cells reads it) until
                // the next save writes the compact delta.
                version = 9;
            }
            if (version == 9)
            {
                // Several chains with ports: the single chain becomes chain 1. Its port (-1) is assigned on load from the
                // material it carries most, if its last mast reaches that port (BeamNetwork.MigratedPort).
                if (logistics != null && logistics.lines == null)
                {
                    var nodes = logistics.nodes ?? Array.Empty<Vector3>();
                    logistics.lines = nodes.Length == 0 ? Array.Empty<BeamLineSnapshot>() : new[]
                    {
                        new BeamLineSnapshot { nodes = nodes, yaws = logistics.yaws, foundations = logistics.foundations,
                            chain = logistics.chain, port = -1 }
                    };
                    logistics.active = nodes.Length > 0 ? 0 : -1;
                    logistics.nodes = Array.Empty<Vector3>();
                    logistics.yaws = null;
                    logistics.foundations = null;
                    logistics.chain = null;
                }
                version = 10;
            }
            if (version == 10)
            {
                // Sinking platform: every older save stands at its landing height.
                platformDrop = 0;
                version = 11;
            }
            if (version == 11)
            {
                // Developer flag: older saves were made without cheats.
                developer = false;
                version = 12;
            }
            if (version == 12)
            {
                // The single robot stored its confirmed facing here; robots start anew in version 21.
                version = 13;
            }
            if (version == 13)
            {
                // The skill tree arrives: nothing is bought in older saves.
                if (host != null) host.skills = null;
                if (guest != null) guest.skills = null;
                version = 14;
            }
            if (version == 14)
            {
                // Consumables, robot fleet and finale arrive: starter stock, no extra robots, finale not reached.
                if (host != null) host.consumables = null;
                if (guest != null) guest.consumables = null;
                fleet = Array.Empty<Machines.RobotSnapshot>();
                finaleDone = false;
                version = 15;
            }
            if (version == 15)
            {
                // Alien tools and vehicle levels arrive: everything at level 0; the play time starts counting now.
                if (host != null) host.toolLevels = null;
                if (guest != null) guest.toolLevels = null;
                if (vehicles != null) foreach (var vehicle in vehicles) if (vehicle != null) vehicle.level = 0;
                playSeconds = 0;
                version = 16;
            }
            if (version == 16)
            {
                // Per-tool and per-vehicle stages replace the shared mining boni (Gameplay-Progression): what was paid
                // for them comes back once, ownership stays, vehicles keep their levels and get the new fields.
                long refund = MigrateMinerFromV16(host, upgrades) + MigrateMinerFromV16(guest, upgrades);
                Vehicles.VehicleBay.MigrateFromV16(vehicles);
                if (freight != null && refund > 0) freight.credits += refund;
                migrationRefund = refund;
                version = 17;
            }
            if (version == 17)
            {
                // Build mode and logistics (Plan 9.3): build site 0 is created at the elevator on load, there are no salvage
                // capsules yet. Beam tiers, vehicle orders and robot fields of this version are optional (missing = Mk I,
                // no order, old robot). Saves with at least two contracts get the workshop grant once, with a notice.
                sites = null;
                capsules = null;
                nextSite = 0;
                buildings = null;
                precision = null;
                sweepers = null;
                drones = null;
                int completed = freight?.deliveredByMaterial != null && legacy != null
                    ? ContractLedger.CountCompleted(legacy, freight.deliveredByMaterial) : 0;
                long grant = 0;
                if (freight != null && completed >= LegacyWorkshopGrantContracts)
                {
                    grant = WorkshopGrantCredits;
                    freight.credits += grant;
                }
                workshopGrant = grant > 0;
                migrationGrant = grant;
                version = 18;
            }
            if (version == 18)
            {
                // Construction kit, hotbar pins and the walk-in workshop hall: nobody has pins or modules yet, and nothing
                // stands on a deck. Every workshop keeps its old 4 × 5 footprint for now (BuildingFlags.LegacyWorkshop, so the
                // validator still sees the old cells and exit) with an empty support baseline. A later step converts each
                // flagged workshop after the load: in place when the new 14 × 12 m hall and its apron are valid there,
                // otherwise it is removed with a full refund. Open vehicle orders deliver at the base parking site with the
                // time they still had as their total. Credits, unlocks, built objects and stored content stay untouched.
                if (host != null) host.hotbarPins = null;
                if (guest != null) guest.hotbarPins = null;
                modules = null;
                nextModule = 0;
                if (buildings?.buildings != null)
                    foreach (var building in buildings.buildings)
                    {
                        if (building == null) continue;
                        building.onDeck = false;
                        building.deckLevel = 0;
                        if (building.kind != (int)Buildings.BuildingKind.Workshop) continue;
                        building.flags |= (int)Buildings.BuildingFlags.LegacyWorkshop;
                        building.baseline = 0;
                    }
                if (vehicles != null)
                    foreach (var vehicle in vehicles)
                    {
                        if (vehicle == null || !Vehicles.VehicleOrders.Open(vehicle)) continue;
                        vehicle.orderAtBase = true;
                        vehicle.orderWorkshop = 0;
                        vehicle.orderTotal = Math.Max(vehicle.orderSeconds, .01f);
                        vehicle.orderPlaced = false;
                        vehicle.orderPosition = Vector3.zero;
                        vehicle.orderRotation = default;
                    }
                version = 19;
            }
            if (version == 19)
            {
                // Beam tier Mk IV (hover node, ENTSCHEIDUNGEN.md #197): tier 3 and licence 3 are valid from version 20 on.
                // Older saves never hold them, so nothing changes; the step only marks that a v19 build must refuse v20.
                version = 20;
            }
            if (version == 20)
            {
                // Robots work in zones of the planet grid instead of free boxes, and every robot is an entry of a fleet
                // (ENTSCHEIDUNGEN.md #201, #202). The larger core came with a new world id before this step, so no save of
                // this world holds an older robot: there is nothing to convert. A save that still held a loaded one would
                // fail the material balance instead of losing material silently.
                fleet = precision = sweepers = null;
                version = 21;
            }
            if (version == 21)
            {
                // Pumps are grid buildings and every water body has a reservoir (ENTSCHEIDUNGEN.md #208, #209). The one
                // pump of older saves stood on a fixed site that is no building address: it is refunded, and what its tank
                // held counts as never drawn (it flows back into the lake), so the material balance stays exact.
                if (water != null && water.reservoirRemaining >= 0)
                {
                    long rest = Math.Min(lakeVolume, water.reservoirRemaining + Math.Max(0, water.tank));
                    waterWorks = new WaterWorksSnapshot { drawn = new[] { Math.Max(0, lakeVolume - rest) } };
                    if (water.pump != PumpState.NotBuilt && freight != null)
                        freight.credits += Buildings.BuildingCatalog.Get(Buildings.BuildingKind.ShorePump).Price(0);
                }
                water = null;
                version = 22;
            }
            if (version == 22)
            {
                // Crew of up to four (ENTSCHEIDUNGEN.md): the one guest becomes seat 1 without an id, so the first member
                // who joins without a seat of its own carries on with its backpack. The host stays seat 0.
                MigrateGuestsToV23();
                version = 23;
            }
            if (version == 23)
            {
                // Linked logistics (ENTSCHEIDUNGEN.md #235-#241). The new fields are optional and read as their legacy meaning,
                // so the snapshot itself needs no rewrite: chains without `linked` link the sources in reach once after loading
                // (BeamNetwork.AdoptLegacyFeeders), robots without id/box get both from their fleet (the box at the zone edge),
                // sorters without rules send everything to outlet A, and water waiting in the old water container goes up at
                // once (EarthFreight.Restore, #239). The material balance stays as it was saved.
                version = 24;
            }
            if (version == 24)
            {
                // Water lines carry packets up to 200 m³ (#244). Every version 24 state is valid as it is; the number keeps
                // older builds from loading (or joining) a state whose packets they would refuse.
                version = 25;
            }
            if (version == 25)
            {
                // Heavy vehicles get modes and dig patterns (vehicles[].mode, .pattern, .aim, #254). Missing fields load as
                // drive mode with the first pattern; the number keeps older builds from joining with the old controls.
                version = 26;
            }
            if (version == 26)
            {
                // Stable ids of the beam chains (logistics.lines[].id, nextLine, #291): numbered in their order, nothing else
                // changes. A single chain from before version 10 gets its id when the network takes it over.
                logistics?.AssignIds();
                version = 27;
            }
            if (version == 27)
            {
                // Storage rules, silo and industrial store (buildings.buildings[].config, kinds 16 and 17, #297, #298). A buffer
                // store without rules works as before; the number keeps older builds from loading rules they do not know.
                version = 28;
            }
            if (version == 28)
            {
                // Cargo dock (kind 18, its mode and material in buildings.buildings[].config, #305) and the collection drone
                // station (plan LOGISTIKNETZ §10): nothing to convert; the number keeps older builds from loading them.
                version = 29;
            }
            if (version == 29)
            {
                // Chains that start at a mast (logistics.lines[].mastStart, missing = false). Every standing chain keeps its
                // funnel and its sources; the number keeps older builds from taking a first mast for a funnel.
                version = 30;
            }
            if (version == 30)
            {
                // The orbital cannon replaces the elevator (ENTSCHEIDUNGEN.md #362 ff.): stages complete by a shot, their
                // containers are as large as the stage, everything else is sold on the spot. The stage is what the old
                // totals had completed; progress of the running contract stays delivered and shrinks its containers.
                freight?.UpgradeToCannon(legacy);
                version = 31;
            }
            if (version == 31)
            {
                UpgradeToV32();
                version = 32;
            }
            if (version == 32)
            {
                UpgradeToV33(legacy, program, seaBody);
                version = 33;
            }
            // 33 → 34: nothing to move. Shorter sorter rules stay valid and are lifted when they are next changed.
            if (version == 33) version = 34;
            // 34 → 35: nothing to move. Sites without a kind are ground sites, and the constructions in them stay where they are.
            if (version == 34) version = 35;
            // 35 → 36: nothing to move. Furniture, doors, gate and window are new kinds an older save cannot hold.
            if (version == 35) version = 36;
            // 36 → 37: nothing to move. The frames of the constructions only grew.
            if (version == 36) version = 37;
        }

        /// <summary>
        /// Version 32 → 33 (the campaign has 12 instead of 18 stages, ENTSCHEIDUNGEN.md #487). Called once by
        /// <see cref="Upgrade(FreightProgram, UpgradeCatalog, long)"/>, which sets the version. <paramref name="legacy"/> is
        /// the stage list of the save, <paramref name="program"/> the running one. What the crew owns (tools, vehicles,
        /// buildings, skills) stays, whatever stage it asks for now. <see cref="workshopGrant"/> stays as well, so a save
        /// whose grant was paid by the old rule never gets it again at the new threshold.
        /// </summary>
        private void UpgradeToV33(FreightProgram legacy, FreightProgram program, int seaBody)
        {
            // 1. Stage list first: from here on freight.stage counts the new stages.
            freight?.UpgradeToStageList(legacy, program);
            // 2. The sea empties in stages now (#490): what was drawn from it before counts for those stages.
            if (freight != null && waterWorks?.drawn != null && seaBody >= 0 && seaBody < waterWorks.drawn.Length &&
                LegacyProgram.IsCampaign(program))
                freight.CreditSeaWater(program, waterWorks.drawn[seaBody]);
            // 3. Licences for the stages of buildings, new in version 33.
            GrantLegacyLicenses();
            // 4. The station is a new one (#497): whoever was aboard stands on its teleporter.
            MoveStationCrewToPad();
        }

        /// <summary>
        /// Part of version 32 → 33: the round deck became a station of rooms, so a pose saved aboard would lie in a wall or
        /// in space. The teleporter is the origin of the station model (contract of Tools/Blender/station), so everyone
        /// aboard arrives there: centre of the body <see cref="Station.StationLayout.StandHeight"/> above the floor.
        /// </summary>
        private void MoveStationCrewToPad()
        {
            void Move(MinerSnapshot member)
            {
                if (member == null || member.location != (int)Station.CrewLocation.Station) return;
                member.position = Vector3.up * Station.StationLayout.StandHeight;
                member.rotation = Quaternion.identity;
            }
            Move(host);
            Move(guest);
            if (guests != null) foreach (var member in guests) Move(member);
        }

        /// <summary>
        /// Part of version 32 → 33: every stage a standing building has reached counts as licensed, with all stages below
        /// (<see cref="UpgradeLicenses.FromStanding"/>). No credits move; the beam licence stays as saved.
        /// </summary>
        private void GrantLegacyLicenses() => licenses = UpgradeLicenses.FromStanding(buildings?.buildings);

        /// <summary>
        /// Version 31 → 32 (excavation sites and wild flora). Sites: nobody had dug one free, the ground tells how far each
        /// one is. Called once by <see cref="Upgrade(FreightProgram, UpgradeCatalog, long)"/>, which sets the version.
        /// </summary>
        private void UpgradeToV32()
        {
            excavated = Array.Empty<int>();
            excavatedSent = true;
            // Wild flora: every plant stands anew. The old trees are gone, their biomass stays booked as extracted.
            flora = null;
            plantBiomass = (plants != null ? plants.Length : 0) * LegacyPlantVolume;
            plants = null;
        }

        /// <summary>Version 22 → 23: <see cref="guest"/> becomes <see cref="guests"/>[0] (seat 1, no id, no name).</summary>
        public void MigrateGuestsToV23()
        {
            if (host != null) host.seat = CrewRoster.HostSeat;
            if (guest != null && (guests == null || guests.Length == 0))
            {
                guest.seat = 1;
                guest.id = string.Empty;
                guest.name = string.Empty;
                guest.online = false;
                guests = new[] { guest };
            }
            guests ??= Array.Empty<MinerSnapshot>();
            guest = null;
        }

        /// <summary>The saved state of guest seat <paramref name="seat"/>, or null.</summary>
        public MinerSnapshot GuestAt(int seat)
        {
            if (guests == null) return null;
            foreach (var member in guests)
                if (member != null && member.seat == seat) return member;
            return null;
        }

        /// <summary>Mined cells of this snapshot: the decoded chunk delta, or the cell list of updates and older saves.</summary>
        public Vector3Int[] Cells(VoxelPlanet moon)
        {
            if (terrainCells != null) return terrainCells;
            if (string.IsNullOrEmpty(terrain)) return removed;
            try { terrainCells = moon.Data.DecodeRemoved(Convert.FromBase64String(terrain)); }
            catch (FormatException) { throw new InvalidDataException("Ungültige Terraindaten."); }
            return terrainCells;
        }

        internal static long[] Pad(long[] values)
        {
            if (values == null || values.Length >= HarvestInventory.MaterialSlots) return values;
            var padded = new long[HarvestInventory.MaterialSlots];
            Array.Copy(values, padded, values.Length);
            return padded;
        }

        public void Validate(VoxelPlanet moon, ExpeditionRules rules, bool full)
        {
            var program = rules.Program;
            var upgrades = rules.Upgrades;
            var beams = rules.Beams;
            var robots = rules.Robots;
            if (world != moon.WorldKey && IsPrototypeWorld(world) && !IsPrototypeWorld(moon.WorldKey))
                throw new LocalizedException("save.prototypeWorld", "Spielstand der Prototyp-Welt.");
            // Same planet, older ore layout (#257): the untouched cells would hold other materials than when it was saved.
            if (Planets.OreDistribution.OnlyOresDiffer(world, moon.WorldKey))
                throw new LocalizedException("save.oreLayout", "Spielstand mit älterer Erzverteilung.");
            // Saves of another (older) base world keep their file; the menu shows why they do not load.
            if (world != null && world != moon.WorldKey && moon.Earth != null && moon.Earth.Baked != null)
                throw new LocalizedException("save.otherBase", "Spielstand einer anderen Planetenbasis.");
            // Older versions were migrated by Upgrade; a higher one comes from a newer build (B-19: its own reason).
            if (version > CurrentVersion)
                throw new LocalizedException("save.newer", $"Spielstandversion {version} ist neuer als {CurrentVersion}.");
            if (version != CurrentVersion || world != moon.WorldKey)
                throw new LocalizedException("save.mismatch", "Spielstand oder Planetenversion passt nicht.");
            // The old guest slot is not read from version 23 on (JsonUtility writes a null slot as an empty object).
            if (host == null || freight == null)
                throw new InvalidDataException("Spielstand oder Planetenversion passt nicht.");
            ValidateCrew();
            if (float.IsNaN(stationPhase) || stationPhase < 0 || stationPhase > 1) throw new InvalidDataException("Ungültige Stationsbahn.");
            if (!(platformDrop >= 0 && platformDrop < moon.Data.Radius * 2)) throw new InvalidDataException("Ungültige Plattformhöhe.");
            if (!(playSeconds >= 0 && playSeconds < 1e9)) throw new InvalidDataException("Ungültige Spielzeit.");
            Vehicles.VehicleBay.Validate(vehicles);
            if (logistics != null && logistics.nodes == null && logistics.chain == null && logistics.lines == null) logistics = null;
            BeamNetwork.Validate(logistics, beams, moon.Data.Radius, program.Materials.Count + 8);
            // Robots of every type: type limits, zone addresses of this planet's grid, and no zone held twice.
            fleet ??= Array.Empty<Machines.RobotSnapshot>();
            precision ??= Array.Empty<Machines.RobotSnapshot>();
            sweepers ??= Array.Empty<Machines.RobotSnapshot>();
            var grid = new Machines.ZoneGrid(moon.Earth != null ? moon.Earth.CoreRadius
                : Planets.EarthPlanetField.CoreRadiusFor(moon.Data.Radius));
            Machines.MiningRobot.ValidateFleet(fleet, Machines.RobotCatalog.Giant, grid);
            Machines.MiningRobot.ValidateFleet(precision, Machines.RobotCatalog.From(robots), grid);
            Machines.MiningRobot.ValidateFleet(sweepers, Machines.RobotCatalog.Sweeper, grid);
            Machines.MiningRobot.ValidateZones(fleet, precision, sweepers);
            WaterWorks.Validate(waterWorks, rules.WaterCapacities(moon.Earth));
            UpgradeLicenses.Validate(licenses);
            ValidateBuildState(moon.Data.Radius, program, full);
            string siteError = Progression.ExcavationSites.Check(excavated, moon.Earth?.Baked?.Structures);
            if (siteError != null) throw new InvalidDataException("Ungültige Grabungsstätten: " + siteError);
            if (!Planets.Flora.FloraState.IsValid(flora) || plantBiomass < 0) throw new InvalidDataException("Ungültige Pflanzenernte.");
            host.Validate(upgrades, developer);
            foreach (var member in guests) member.Validate(upgrades, developer);
            int slots = HarvestInventory.MaterialSlots;
            if (freight.arrivals < 0 || freight.lastVolume < 0 || freight.lastCredits < 0 ||
                (freight.lastMaterial != MaterialId.None && !program.Contains(freight.lastMaterial)))
                throw new InvalidDataException("Ungültiger Liftzustand.");
            freight.queue ??= Array.Empty<int>();
            // Containers as large as the stage, each in one place, a flying shot carries the whole stage (pure rule).
            string freightError = EarthFreight.Check(program, freight);
            if (freightError != null) throw new InvalidDataException(freightError);
            long planetVolume = moon.Data.InitialCount * HarvestInventory.CubicMetre;
            for (int slot = 0; slot < slots; slot++)
                if (freight.deliveredByMaterial[slot] > planetVolume) throw new InvalidDataException("Ungültiger Frachtbestand.");
            var cells = Cells(moon);
            if (full && cells == null) throw new InvalidDataException("Unvollständiger Weltstand.");
            if (cells == null) return;
            if (cells.Length > moon.Data.InitialCount) throw new InvalidDataException("Ungültige Terrainmenge.");
            var quantities = full ? new long[slots] : null;
            var unique = full ? new HashSet<Vector3Int>() : null;
            foreach (var cell in cells)
            {
                if (cell.x < -moon.Data.Radius || cell.y < -moon.Data.Radius || cell.z < -moon.Data.Radius ||
                    cell.x >= moon.Data.Radius || cell.y >= moon.Data.Radius || cell.z >= moon.Data.Radius ||
                    !moon.Data.IsOriginalSolid(cell)) throw new InvalidDataException("Ungültige Terrainänderung.");
                if (!full) continue;
                if (!unique.Add(cell)) throw new InvalidDataException("Doppelte Terrainänderung.");
                quantities[(int)moon.Data.OriginalMaterial(cell)] += HarvestInventory.CubicMetre;
            }
            if (!full || developer) return;
            // Extracted per material: mined cells, water drawn from the lakes and the sea, harvested plants.
            quantities[(int)MaterialId.Water] += WaterWorks.Drawn(waterWorks);
            quantities[(int)MaterialId.Biomass] += plantBiomass;
            ValidateBalance(program, quantities);
        }

        /// <summary>
        /// Version 18 and 19 parts of a save or network state: build sites (<see cref="Planets.Placement.BuildSites.Validate"/>)
        /// and salvage capsules (<see cref="SalvageCapsules.Validate"/>). Throws <see cref="InvalidDataException"/>.
        /// Buildings (<see cref="Buildings.BuildingLedger.Validate"/>) and construction modules
        /// (<see cref="Construction.ModuleLedger.Validate"/>) are checked after the sites against them (an update without
        /// sites against <see cref="knownSites"/>); when both are carried, no building volume may cut into a module and every
        /// building on a deck needs a floor under all its cells at its deck level. A <paramref name="full"/> state (save,
        /// join) without modules has no building on a deck. Then the drones
        /// (<see cref="global::PlanetHarvest.Drones.DroneFleetState.Validate"/>).
        /// </summary>
        public void ValidateBuildState(float planetRadius, FreightProgram program, bool full = false)
        {
            if (!Planets.Placement.BuildSites.Validate(sites, planetRadius, out string error))
                throw new InvalidDataException("Ungültige Baufelder: " + error);
            if (nextSite < 0) throw new InvalidDataException("Ungültige Baufelder: negative id counter");
            var against = sites != null && sites.Length > 0 ? sites : knownSites;
            bool buildingsCarried = buildings != null && buildings.nextId > 0;
            if (buildingsCarried)
            {
                if (!Buildings.BuildingLedger.Validate(buildings, against, program, out error))
                    throw new InvalidDataException("Ungültige Gebäude: " + error);
            }
            else if (buildings != null && buildings.buildings != null && buildings.buildings.Length > 0)
                throw new InvalidDataException("Ungültige Gebäude: missing id counter");
            // Version 19: construction modules on the same sites (nextModule 0 = not carried).
            if (nextModule < 0) throw new InvalidDataException("Ungültige Bauteile: negative id counter");
            bool modulesCarried = nextModule > 0;
            if (modulesCarried)
            {
                if (!Construction.ModuleLedger.Validate(modules, nextModule, site => HasSite(against, site), out error))
                    throw new InvalidDataException("Ungültige Bauteile: " + error);
            }
            else if (modules != null && modules.Length > 0)
                throw new InvalidDataException("Ungültige Bauteile: missing id counter");
            if (buildingsCarried) ValidateDecks(modulesCarried, full);
            SalvageCapsules.Validate(capsules, planetRadius, program);
            if (!global::PlanetHarvest.Drones.DroneFleetState.Validate(drones, planetRadius, program, out error))
                throw new InvalidDataException("Ungültige Drohnen: " + error);
        }

        /// <summary>
        /// Buildings (already validated and carried) against the construction modules: with modules carried, no building
        /// volume (<c>BuildVolumes.Interval</c> from its foot) cuts
        /// into a module and a building on a deck has a floor under every cell at its deck level; without modules a full
        /// state has no building on a deck (an update leaves the unchanged modules out).
        /// </summary>
        private void ValidateDecks(bool modulesCarried, bool full)
        {
            if (buildings?.buildings == null || buildings.buildings.Length == 0) return;
            Construction.ModuleLedger ledger = null;
            if (modulesCarried && modules != null && modules.Length > 0)
            {
                ledger = new Construction.ModuleLedger();
                ledger.Restore(modules, nextModule);
            }
            foreach (var building in buildings.buildings)
            {
                var kind = (Buildings.BuildingKind)building.kind;
                RectInt cells = Buildings.BuildingLedger.OccupiedCells(building);
                if (!modulesCarried)
                {
                    if (full && building.onDeck) throw new InvalidDataException($"Ungültige Gebäude: building {building.id} stands on a deck without modules");
                    continue;
                }
                if (ledger != null)
                {
                    Buildings.BuildVolumes.Interval(kind, building.foot, out float bottom, out float top);
                    if (ledger.OverlapsBox(building.address.Site, cells, bottom, top, 0))
                        throw new InvalidDataException($"Ungültige Gebäude: building {building.id} cuts into a module");
                }
                if (building.onDeck && (ledger == null || !ledger.FloorCovers(building.address.Site, cells, building.deckLevel)))
                    throw new InvalidDataException($"Ungültige Gebäude: building {building.id} stands on a deck without a floor");
            }
        }

        private static bool HasSite(Planets.Placement.BuildSiteSnapshot[] list, int id)
        {
            if (list == null) return false;
            foreach (var site in list)
                if (site != null && site.id == id) return true;
            return false;
        }

        /// <summary>
        /// Volume of a material booked in this state: backpacks, stage containers, deliveries, loader arm and barrel, beam chains, robots (every
        /// fleet), vehicle holds, salvage capsules, building stores (pump tanks and ball tanks among them) and drone
        /// buffers (one line per container of the material balance).
        /// </summary>
        public long Booked(MaterialId material)
        {
            long total = 0;
            for (int pool = 0; pool < LiveLedger.Pools; pool++) total += Booked(material, (BalancePool)pool);
            return total;
        }

        /// <summary>One line of the material balance. Every new kind of container needs its line here (or belongs to one).</summary>
        public long Booked(MaterialId material, BalancePool pool)
        {
            int id = (int)material;
            switch (pool)
            {
                case BalancePool.Backpacks:
                    long packs = At(host?.amounts, id) + (version < 23 ? At(guest?.amounts, id) : 0);
                    if (guests != null) foreach (var member in guests) packs += At(member?.amounts, id);
                    return packs;
                case BalancePool.Containers: return At(freight?.loadsByMaterial, id);
                // Loader arm, barrel and the flying shot: left the deck, not yet in orbit.
                case BalancePool.Cabin:
                    return (freight != null && freight.flying == material ? freight.cabinLoad : 0) + At(freight?.chamberByMaterial, id);
                case BalancePool.Orbit: return At(freight?.deliveredByMaterial, id);
                case BalancePool.Beams: return BeamNetwork.Holding(logistics, material);
                case BalancePool.Robots:
                    return Machines.MiningRobot.Holding(fleet, material) + Machines.MiningRobot.Holding(precision, material) +
                        Machines.MiningRobot.Holding(sweepers, material);
                case BalancePool.Vehicles: return Vehicles.VehicleBay.Holding(vehicles, material);
                case BalancePool.Capsules: return SalvageCapsules.Holding(capsules, material);
                case BalancePool.Buildings: return Buildings.BuildingLedger.Holding(buildings, material);
                case BalancePool.Drones: return global::PlanetHarvest.Drones.DroneFleetState.Holding(drones, material);
                default: throw new ArgumentOutOfRangeException(nameof(pool));
            }
        }

        /// <summary>Version 23 crew: the host is seat 0, guests hold distinct seats 1–3 and distinct non-empty ids.</summary>
        private void ValidateCrew()
        {
            guests ??= Array.Empty<MinerSnapshot>();
            if (host.seat != CrewRoster.HostSeat || guests.Length > CrewRoster.MaxPlayers - 1)
                throw new InvalidDataException("Ungültige Crew.");
            for (int i = 0; i < guests.Length; i++)
            {
                var member = guests[i];
                if (member == null || !CrewRoster.IsGuestSeat(member.seat)) throw new InvalidDataException("Ungültige Crew.");
                for (int j = 0; j < i; j++)
                    if (guests[j].seat == member.seat ||
                        (!string.IsNullOrEmpty(member.id) && guests[j].id == member.id))
                        throw new InvalidDataException("Ungültige Crew.");
            }
        }

        private static long At(long[] values, int index) => values != null && index >= 0 && index < values.Length ? values[index] : 0;

        /// <summary>
        /// The material balance: for every material of the program the booked volume (<see cref="Booked"/>) must equal
        /// the extracted volume (<paramref name="extracted"/> indexed by <see cref="MaterialId"/>). Throws
        /// <see cref="InvalidDataException"/> otherwise.
        /// </summary>
        public void ValidateBalance(FreightProgram program, long[] extracted)
        {
            foreach (var spec in program.Materials)
                if (Booked(spec.Id) != At(extracted, (int)spec.Id)) throw new InvalidDataException("Materialbilanz stimmt nicht.");
        }

        /// <summary>Writes a save at once: beside the old file first, then swapped in (the old one stays as ".bak").</summary>
        public static void Write(string path, ExpeditionSnapshot state)
        {
            WriteTemp(path, state);
            Commit(path);
        }

        /// <summary>
        /// First half of <see cref="Write"/>: the packed state beside <paramref name="path"/>, which stays untouched. May run
        /// on a background thread (so may JsonUtility) as long as nobody changes <paramref name="state"/> meanwhile.
        /// </summary>
        internal static void WriteTemp(string path, ExpeditionSnapshot state)
        {
            string temp = path + ".tmp";
            try
            {
                using (var file = File.Create(temp))
                using (var zip = new GZipStream(file, System.IO.Compression.CompressionLevel.Fastest))
                using (var writer = new StreamWriter(zip, Encoding.UTF8)) writer.Write(JsonUtility.ToJson(state));
            }
            catch
            {
                if (File.Exists(temp)) File.Delete(temp);
                throw;
            }
        }

        /// <summary>Second half of <see cref="Write"/>: swaps the finished file in (a rename) and keeps the old one as ".bak".</summary>
        internal static void Commit(string path)
        {
            string temp = path + ".tmp";
            try
            {
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public static ExpeditionSnapshot Read(string path)
        {
            using var file = File.OpenRead(path);
            using var zip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new StreamReader(zip, Encoding.UTF8);
            return JsonUtility.FromJson<ExpeditionSnapshot>(reader.ReadToEnd()) ?? throw new InvalidDataException("Leerer Spielstand.");
        }
    }
}
