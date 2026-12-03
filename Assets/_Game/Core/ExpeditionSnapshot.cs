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
        public MinerSnapshot host, guest;
        public FreightSnapshot freight;
        /// <summary>Tractor-beam chain. Absent before version 3, which means no chain.</summary>
        public BeamNetworkSnapshot logistics;
        /// <summary>Drill robot; absent in older saves, which means no robot.</summary>
        public Machines.RobotSnapshot robot;
        /// <summary>Lake and pump; absent before version 4, which means a full lake and no pump.</summary>
        public WaterSnapshot water;
        /// <summary>Keys of harvested plants; absent before version 4.</summary>
        public Vector3Int[] plants;
        /// <summary>Orbit phase of the hub station (0..1); absent before version 6.</summary>
        public float stationPhase;
        /// <summary>Version 11: metres the elevator platform has sunk (target depth while sinking); 0 before.</summary>
        public float platformDrop;
        /// <summary>Version 12: the session used developer cheats; its saves skip the material balance check.</summary>
        public bool developer;
        /// <summary>Crew vehicles indexed by VehicleKind; absent before version 6 (none owned).</summary>
        public Vehicles.VehicleSnapshot[] vehicles;
        /// <summary>Version 15: additional robots (giant mining robots …) beyond <see cref="robot"/>; empty before.</summary>
        public Machines.RobotSnapshot[] fleet;
        /// <summary>Version 15: the core was collected in the finale (the expedition is over).</summary>
        public bool finaleDone;
        /// <summary>Version 16: total play time of the expedition in seconds (ending screen, B-16); 0 before.</summary>
        public double playSeconds;

        public const int CurrentVersion = 17;

        /// <summary>
        /// Credits the version 16 → 17 migration paid back during this load (shared mining boni and old tool levels at
        /// 100 % of their price). Not saved: the loader shows it once.
        /// </summary>
        [NonSerialized] public long migrationRefund;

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
        public void Upgrade(FreightProgram program, UpgradeCatalog upgrades)
        {
            if (version == 1)
            {
                if (freight == null) throw new InvalidDataException("Liftzustand fehlt.");
                freight.UpgradeFromVersionOne(program);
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
                if (robot != null) robot.hopper = Pad(robot.hopper);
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
                if (robot != null) robot.hopper = Pad(robot.hopper);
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
                if (robot != null) robot.hopper = Pad(robot.hopper);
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
                    int completed = ContractLedger.CountCompleted(program, freight.deliveredByMaterial);
                    freight.unlocked = MaterialUnlocks.Migrate(program, freight.deliveredByMaterial, stored, completed,
                        host?.amounts, guest?.amounts, logistics?.chain?.hopper, robot?.hopper);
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
                // The robot stores its confirmed facing; older robots keep facing along their work area.
                if (robot != null) robot.facing = Vector3.zero;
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
            long lake = rules.Water.LakeCubicMetres * HarvestInventory.CubicMetre;
            if (world != moon.WorldKey && IsPrototypeWorld(world) && !IsPrototypeWorld(moon.WorldKey))
                throw new InvalidDataException(UI.Localization.Text("save.prototypeWorld"));
            // Saves of another (older) base world keep their file; the menu shows why they do not load.
            if (world != null && world != moon.WorldKey && moon.Earth != null && moon.Earth.Baked != null)
                throw new InvalidDataException(UI.Localization.Text("save.otherBase"));
            if (version != CurrentVersion || world != moon.WorldKey || host == null || guest == null || freight == null)
                throw new InvalidDataException("Spielstand oder Planetenversion passt nicht.");
            if (float.IsNaN(stationPhase) || stationPhase < 0 || stationPhase > 1) throw new InvalidDataException("Ungültige Stationsbahn.");
            if (!(platformDrop >= 0 && platformDrop < moon.Data.Radius * 2)) throw new InvalidDataException("Ungültige Plattformhöhe.");
            if (!(playSeconds >= 0 && playSeconds < 1e9)) throw new InvalidDataException("Ungültige Spielzeit.");
            Vehicles.VehicleBay.Validate(vehicles);
            if (logistics != null && logistics.nodes == null && logistics.chain == null && logistics.lines == null) logistics = null;
            BeamNetwork.Validate(logistics, beams, moon.Data.Radius, program.Materials.Count + 8);
            if (robot != null && robot.hopper == null && !robot.placed) robot = null;
            Machines.DrillRobot.Validate(robot, robots.HopperCubicMetres * HarvestInventory.CubicMetre, robots.StrokeSeconds);
            // Version 15: giant robots of the fleet (code-defined hopper, Machines.GiantRobotSpec).
            fleet ??= Array.Empty<Machines.RobotSnapshot>();
            Machines.GiantRobot.ValidateFleet(fleet, Machines.GiantRobotSpec.HopperCapacity);
            WaterPump.Validate(water, lake, rules.Water.TankCubicMetres * HarvestInventory.CubicMetre, rules.Water.PumpSeconds);
            plants ??= Array.Empty<Vector3Int>();
            if (plants.Length > 0)
            {
                var distinct = new HashSet<Vector3Int>();
                foreach (var plant in plants)
                    if (!rules.IsPlant(plant) || !distinct.Add(plant)) throw new InvalidDataException("Ungültige Pflanzenernte.");
            }
            host.Validate(upgrades, developer);
            guest.Validate(upgrades, developer);
            int slots = HarvestInventory.MaterialSlots;
            if (freight.loadsByMaterial?.Length != slots || freight.deliveredByMaterial?.Length != slots || freight.credits < 0 ||
                !(freight.progress >= 0 && freight.progress <= 1) || freight.rewardedContracts < 0 ||
                (freight.flying != MaterialId.None && !program.Contains(freight.flying)) || freight.cabinLoad < 0 ||
                freight.arrivals < 0 || freight.lastVolume < 0 || freight.lastCredits < 0 ||
                (freight.lastMaterial != MaterialId.None && !program.Contains(freight.lastMaterial)) ||
                !MaterialUnlocks.IsValid(program, freight.unlocked) || !MaterialUnlocks.IsValid(program, freight.manualShipping))
                throw new InvalidDataException("Ungültiger Liftzustand.");
            freight.queue ??= Array.Empty<int>();
            if (freight.queue.Length > program.Materials.Count) throw new InvalidDataException("Ungültige Warteschlange.");
            for (int i = 0; i < freight.queue.Length; i++)
            {
                if (!program.Contains((MaterialId)freight.queue[i])) throw new InvalidDataException("Ungültige Warteschlange.");
                for (int j = 0; j < i; j++) if (freight.queue[j] == freight.queue[i]) throw new InvalidDataException("Ungültige Warteschlange.");
            }
            int completed = ContractLedger.CountCompleted(program, freight.deliveredByMaterial);
            bool validFlight = freight.flying == MaterialId.None
                ? !freight.returning && freight.progress == 0 && freight.cabinLoad == 0
                : freight.returning ? freight.cabinLoad == 0
                : freight.cabinLoad > 0 && freight.cabinLoad <= LogisticsTiers.Capacity(program.Material(freight.flying), completed);
            long planetVolume = moon.Data.InitialCount * HarvestInventory.CubicMetre;
            for (int slot = 0; slot < slots; slot++)
            {
                var material = (MaterialId)slot;
                long capacity = program.Contains(material) ? LogisticsTiers.Capacity(program.Material(material), completed) : 0;
                if (freight.loadsByMaterial[slot] < 0 || freight.loadsByMaterial[slot] > capacity ||
                    freight.deliveredByMaterial[slot] < 0 || freight.deliveredByMaterial[slot] > planetVolume ||
                    (capacity == 0 && freight.deliveredByMaterial[slot] != 0))
                    throw new InvalidDataException("Ungültiger Frachtbestand.");
            }
            if (freight.rewardedContracts > ContractLedger.CountCompleted(program, freight.deliveredByMaterial))
                throw new InvalidDataException("Ungültiger Auftragsstand.");
            var cells = Cells(moon);
            if (!validFlight || (full && cells == null)) throw new InvalidDataException("Unvollständiger Weltstand.");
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
            foreach (var spec in program.Materials)
            {
                int id = (int)spec.Id;
                long booked = host.amounts[id] + guest.amounts[id] + freight.loadsByMaterial[id] + freight.deliveredByMaterial[id]
                    + (freight.flying == spec.Id ? freight.cabinLoad : 0)
                    + BeamNetwork.Holding(logistics, spec.Id) + Machines.DrillRobot.Holding(robot, spec.Id)
                    + Machines.GiantRobot.Holding(fleet, spec.Id) + Vehicles.VehicleBay.Holding(vehicles, spec.Id)
                    + (spec.Id == MaterialId.Water ? water?.tank ?? 0 : 0);
                long extracted = quantities[id] + (spec.Id == MaterialId.Water ? WaterPump.Drawn(water, lake) : 0)
                    + (spec.Id == MaterialId.Biomass ? plants.Length * (long)rules.Water.BiomassPerPlant * HarvestInventory.CubicMetre : 0);
                if (booked != extracted) throw new InvalidDataException("Materialbilanz stimmt nicht.");
            }
        }

        public static void Write(string path, ExpeditionSnapshot state)
        {
            string temp = path + ".tmp";
            try
            {
                using (var file = File.Create(temp))
                using (var zip = new GZipStream(file, System.IO.Compression.CompressionLevel.Fastest))
                using (var writer = new StreamWriter(zip, Encoding.UTF8)) writer.Write(JsonUtility.ToJson(state));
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
