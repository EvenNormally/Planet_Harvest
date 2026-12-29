using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Tests
{
    /// <summary>Alien tools (ENTSCHEIDUNGEN.md #118): cut shapes, swarm, levels, hotbar, save v16.</summary>
    public class AlienToolTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const int MoonRadius = 30;

        private static readonly MiningTool[] Excavating =
            { MiningTool.ResonanceFork, MiningTool.PlasmaLash, MiningTool.GravityGrapple, MiningTool.PhaseSplitter };

        private static int Run(IExcavation job, VoxelData terrain, List<Vector3Int> all = null)
        {
            var step = new List<Vector3Int>();
            for (int guard = 0; job.Running && guard < 200000; guard++)
            {
                job.Tick(.05f);
                step.Clear();
                job.Step(terrain, 211, step);
                all?.AddRange(step);
            }
            Assert.IsFalse(job.Running, "The job ends.");
            return job.Mined;
        }

        [Test]
        public void EveryAlienToolHasItsOwnShapeAndTheCatalogMeetsTheAcceptanceCase()
        {
            Assert.GreaterOrEqual(MiningTools.Count, 10);
            var shapes = new HashSet<DrillProfile>();
            for (int i = (int)MiningTool.ResonanceFork; i < MiningTools.Count; i++)
            {
                var spec = MiningTools.Spec((MiningTool)i);
                Assert.IsTrue(spec.Alien, ((MiningTool)i).ToString());
                Assert.IsTrue(shapes.Add(spec.Shape), $"{(MiningTool)i}: own cut shape");
                Assert.Greater(spec.RequiredContracts, 0);
                Assert.Greater(spec.Price, 0);
            }
            CollectionAssert.IsSubsetOf(new[] { "Slot", "Mill", "Core" }, System.Enum.GetNames(typeof(DrillProfile)));
            Assert.AreEqual(2, (int)DrillProfile.Disc, "the player's profiles keep their values");
            for (int i = 1; i < MiningTools.Count; i++)
                Assert.GreaterOrEqual(MiningTools.Spec((MiningTool)i).Price, MiningTools.Spec((MiningTool)(i - 1)).Price * (i == 6 ? 0 : 1),
                    "prices grow within each family");
        }

        [Test]
        public void ExcavatingToolsCutTheirShapeAndBookEveryCellOnce()
        {
            var volumes = new Dictionary<MiningTool, int>();
            foreach (var tool in Excavating)
            {
                var terrain = new VoxelData(MoonRadius);
                // Aim straight down into the stone from the top of the test sphere.
                var contact = new Vector3Int(0, MoonRadius - 4, 0);
                var shape = AlienToolRules.Shape(tool, 0, AlienToolRules.Centre(contact), Vector3.down);
                var pack = new HarvestInventory(100000 * Unit);
                int before = terrain.SolidCount;
                var cells = new List<Vector3Int>();
                int mined = Run(new ExcavationJob(shape, pack, null, null, AlienToolRules.MaterialScale(tool)), terrain, cells);
                Assert.Greater(mined, 0, tool.ToString());
                Assert.AreEqual(mined * Unit, pack.Amount, $"{tool}: every removed cell is in the pack");
                Assert.AreEqual(before - mined, terrain.SolidCount, $"{tool}: removed exactly once");
                Assert.AreEqual(mined, cells.Distinct().Count());
                Assert.IsTrue(cells.Contains(contact), $"{tool}: the aimed cell is cut");
                volumes[tool] = mined;
                TestContext.WriteLine($"{tool}: {mined} m³");
            }
            // Plan 3.3 stage 0: the planned tunnel is the largest cut; grapple and lash are similar small cuts.
            Assert.Greater(volumes[MiningTool.PhaseSplitter], volumes[MiningTool.GravityGrapple]);
            Assert.Greater(volumes[MiningTool.PhaseSplitter], volumes[MiningTool.PlasmaLash]);
            // The lash cuts a long narrow trench: 8 m (plus the back offset), 1.2 m wide at stage 0.
            var lash = AlienToolRules.Shape(MiningTool.PlasmaLash, 0, Vector3.zero, Vector3.forward);
            Assert.AreEqual(8 + AlienToolRules.BackOffset, (lash.To - lash.From).magnitude, .01f);
            Assert.AreEqual(.6f, lash.Radius, 1e-4);
        }

        [Test]
        public void LevelsEnlargeTheCutAndCostMore()
        {
            // Plan 3.3: absolute stage values instead of level factors.
            var a = AlienToolRules.Shape(MiningTool.PhaseSplitter, 0, Vector3.zero, Vector3.forward);
            var b = AlienToolRules.Shape(MiningTool.PhaseSplitter, 4, Vector3.zero, Vector3.forward);
            Assert.AreEqual(1.4f, a.Radius, 1e-4);
            Assert.AreEqual(2.2f, b.Radius, 1e-4);
            Assert.AreEqual(new[] { 16f, 20f, 20f, 20f, 24f },
                new[] { 0, 1, 2, 3, 4 }.Select(l => AlienToolRules.SingularityRadius(l)).ToArray());
            Assert.AreEqual(new[] { 400, 800, 800, 1600, 1600 },
                new[] { 0, 1, 2, 3, 4 }.Select(l => HandToolCatalog.Stage(MiningTool.NaniteSwarm, l).Cells).ToArray());

            var tools = new MiningTools();
            Assert.AreEqual(0, tools.UpgradePrice(MiningTool.ResonanceFork), "not owned");
            tools.Restore(1 | 1 << (int)MiningTool.ResonanceFork | 1 << (int)MiningTool.PlasmaDrill, MiningTool.ResonanceFork);
            Assert.AreEqual(1200, tools.UpgradePrice(MiningTool.PlasmaDrill), "stroke tools have stages too");
            Assert.AreEqual(1000, tools.UpgradePrice(MiningTool.ResonanceFork));
            // Fork stages 1 and 2 open with the crystal resonator, stage 3 (brittle H4) with the open pit.
            var wallet = BuildingFixture.Wallet(Gate.Resonator, 0);
            Assert.IsFalse(tools.Upgrade(MiningTool.ResonanceFork, wallet, true), "no credits");
            wallet = BuildingFixture.Wallet(Gate.Resonator, 1000 + 1800 + 3300);
            Assert.IsFalse(tools.Upgrade(MiningTool.ResonanceFork, wallet, false), "only at the bank");
            Assert.IsTrue(tools.Upgrade(MiningTool.ResonanceFork, wallet, true));
            Assert.AreEqual(1, tools.Level(MiningTool.ResonanceFork));
            Assert.AreEqual(1800, tools.UpgradePrice(MiningTool.ResonanceFork));
            Assert.IsTrue(tools.Upgrade(MiningTool.ResonanceFork, wallet, true));
            Assert.AreEqual(3300, tools.UpgradePrice(MiningTool.ResonanceFork));
            Assert.AreEqual(Gate.OpenPit, tools.NextRequiredContracts(MiningTool.ResonanceFork));
            Assert.IsFalse(tools.NextUnlocked(MiningTool.ResonanceFork, wallet));
            Assert.IsFalse(tools.Upgrade(MiningTool.ResonanceFork, wallet, true), "stage 3 waits for the open pit");
            Assert.AreEqual(3300, wallet.Credits);
            Assert.AreEqual(2, tools.Level(MiningTool.ResonanceFork));
            Assert.AreEqual(0, tools.Level(MiningTool.PlasmaDrill), "other tools keep their stage");
        }

        [Test]
        public void ResonanceForkReachesFurtherIntoBrittleRock()
        {
            Assert.AreEqual(1, AlienToolRules.ResonanceShare(MaterialId.Stone));
            Assert.Less(AlienToolRules.ResonanceShare(MaterialId.Soil), AlienToolRules.ResonanceShare(MaterialId.IronOre));
            Assert.Less(AlienToolRules.ResonanceShare(MaterialId.IronOre), 1);
            var shape = AlienToolRules.Shape(MiningTool.ResonanceFork, 0, Vector3.zero, Vector3.forward);
            // Plan 3.3 stage 0: 2 m cone, radius 0.5 → 1 m. The cell centre (0.5, 0.5, 1.5) lies 0.71 m off the axis
            // where the full radius is about 0.9 m and the soil radius about 0.45 m.
            Assert.AreEqual(1f, shape.RadiusTo, 1e-4);
            var far = new Vector3Int(0, 0, 1);
            Assert.IsTrue(shape.Contains(far, 1), "stone at the rim is cut");
            Assert.IsFalse(shape.Contains(far, AlienToolRules.SoftShare), "soil at the rim stays");
            Assert.IsNull(AlienToolRules.MaterialScale(MiningTool.PhaseSplitter));
        }

        [Test]
        public void TheSwarmEatsOnlyItsConnectedVeinAtItsPace()
        {
            var terrain = new VoxelData(MoonRadius);
            var seed = new Vector3Int(0, MoonRadius - 3, 0);
            var material = terrain.MaterialAt(seed);
            Assert.AreNotEqual(MaterialId.None, material);
            var pack = new HarvestInventory(10000 * Unit);
            var job = new VeinJob(seed, material, pack, 300, 40);
            var mined = new List<Vector3Int>();
            // One second: at most 40 cells.
            for (int i = 0; i < 20; i++) { job.Tick(.05f); job.Step(terrain, 100000, mined); }
            Assert.LessOrEqual(mined.Count, 40);
            Assert.Greater(mined.Count, 30);
            Run(job, terrain, mined);
            Assert.AreEqual(ExcavationState.Finished, job.State);
            Assert.AreEqual(300, job.Mined, "up to its limit");
            Assert.AreEqual(300 * Unit, pack.AmountOf(material), "only the vein material");
            Assert.AreEqual(mined.Count, mined.Distinct().Count());
            // Connected: every cell after the seed touches an earlier one.
            var seen = new HashSet<Vector3Int> { mined[0] };
            foreach (var cell in mined.Skip(1))
            {
                Assert.IsTrue(new[] { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) }
                    .Any(f => seen.Contains(cell + f)), "the swarm spreads through touching cells");
                seen.Add(cell);
            }
            // Wrong material at the seed: nothing happens.
            var other = new VeinJob(seed, MaterialId.Gold, pack, 300, 40);
            Run(other, terrain);
            Assert.AreEqual(0, other.Mined);
        }

        [Test]
        public void AFullPackStopsTheSwarmAndProtectedCellsStopItsSpread()
        {
            var terrain = new VoxelData(MoonRadius);
            var seed = new Vector3Int(0, MoonRadius - 3, 0);
            var material = terrain.MaterialAt(seed);
            var pack = new HarvestInventory(25 * Unit);
            var job = new VeinJob(seed, material, pack, 300, 1000);
            Run(job, terrain);
            Assert.AreEqual(ExcavationState.Full, job.State);
            Assert.AreEqual(25, job.Mined);
            var fresh = new VoxelData(MoonRadius);
            var blocked = new VeinJob(seed, material, new HarvestInventory(1000 * Unit), 300, 1000, c => c != seed);
            Run(blocked, fresh);
            Assert.AreEqual(1, blocked.Mined, "walls of protected cells keep the swarm in");
        }

        [Test]
        public void TheSchedulerDoesNotSpinOnAWaitingSwarm()
        {
            var terrain = new VoxelData(MoonRadius);
            var job = new VeinJob(new Vector3Int(0, MoonRadius - 3, 0), MaterialId.Stone, new HarvestInventory(100 * Unit), 50, 40);
            var list = new List<Vector3Int>();
            Assert.AreEqual(0, job.Step(terrain, 1000, list), "without allowance the swarm spends nothing");
            Assert.IsTrue(job.Running);
            job.Tick(float.PositiveInfinity);
            Run(job, terrain);
            Assert.AreEqual(ExcavationState.Finished, job.State);
        }

        [Test]
        public void SingularityKeepsClearOfTheElevator()
        {
            var elevator = new Vector3(0, 340, 0);
            Assert.IsFalse(AlienToolRules.ClearOfElevator(new Vector3(10, 335, 0), 16, elevator, 7.7f));
            Assert.IsFalse(AlienToolRules.ClearOfElevator(new Vector3(0, 300, 0), 16, elevator, 7.7f), "straight below the tower");
            Assert.IsTrue(AlienToolRules.ClearOfElevator(new Vector3(40, 337, 0), 16, elevator, 7.7f));
            Assert.GreaterOrEqual(AlienToolRules.CraterCapacity(16), (long)(4f / 3 * Mathf.PI * 16 * 16 * 16) * Unit);
        }

        [Test]
        public void HotbarKeepsSixToolTilesWithTheActiveOne()
        {
            var tools = new MiningTools();
            var entries = new List<HotbarEntry>();
            tools.Restore(MiningTools.AllOwned, MiningTool.Pick);
            Hotbar.ComposeFixed(tools, null, true, null, entries);
            var shown = entries.Where(e => e.Kind == HotbarKind.Tool).Select(e => e.Tool).ToList();
            Assert.AreEqual(Hotbar.MaxToolSlots, shown.Count);
            CollectionAssert.Contains(shown, MiningTool.Pick, "the active tool always has a tile");
            CollectionAssert.Contains(shown, MiningTool.SingularityLauncher, "the strongest tools follow");
            CollectionAssert.IsOrdered(shown.Select(t => (int)t), "tier order");
            Assert.AreEqual(1, entries.Count(e => e.Kind == HotbarKind.BuildTool), "the build plan never drops out (B-07)");
            Assert.AreEqual(HotbarKind.BuildTool, entries[Hotbar.BuildPlanSlot].Kind, "six tool tiles stop before key 7 (#174)");
            tools.Restore(MiningTools.AllOwned, MiningTool.PlasmaDrill);
            Hotbar.ComposeFixed(tools, null, true, null, entries);
            CollectionAssert.Contains(entries.Select(e => e.Tool).ToList(), MiningTool.PlasmaDrill);
            tools.Restore(0b111, MiningTool.Drill);
            Hotbar.ComposeFixed(tools, null, false, null, entries);
            Assert.AreEqual(3, entries.Count(e => e.Kind == HotbarKind.Tool), "few tools: all of them");
            Assert.AreEqual(HotbarKind.BuildTool, entries[Hotbar.BuildPlanSlot].Kind, "the build plan keeps key 7");
        }

        /// <summary>The inventory has no tool page any more (#561): the wheel must reach every owned tool, both ways round.</summary>
        [TestCase(1)]
        [TestCase(-1)]
        public void TheWheelReachesEveryOwnedToolAndTheOtherTiles(int step)
        {
            var tools = new MiningTools();
            var entries = new List<HotbarEntry>();
            tools.Restore(MiningTools.AllOwned, MiningTool.PlasmaDrill);
            Hotbar.ComposeFixed(tools, null, true, null, entries);
            int slot = entries.FindIndex(e => e.Tool == MiningTool.PlasmaDrill && e.Kind == HotbarKind.Tool);
            var seen = new List<MiningTool>();
            bool plan = false, scanner = false;
            for (int i = 0; i < MiningTools.Count + 2; i++)
            {
                int next = Hotbar.Step(tools, entries, slot, step, out var hidden);
                Assert.AreNotEqual(next >= 0, hidden.HasValue, "either a tile or a tool without one");
                var tool = hidden ?? entries[next].Tool;
                bool isTool = hidden.HasValue || entries[next].Kind == HotbarKind.Tool;
                if (isTool)
                {
                    seen.Add(tool);
                    Assert.IsTrue(tools.Select(tool, null, false));
                    Hotbar.ComposeFixed(tools, null, true, null, entries);
                    next = entries.FindIndex(e => e.Kind == HotbarKind.Tool && e.Tool == tool);
                }
                else if (entries[next].Kind == HotbarKind.BuildTool) plan = true;
                else if (entries[next].Kind == HotbarKind.Scanner) scanner = true;
                slot = next;
            }
            CollectionAssert.AllItemsAreUnique(seen);
            Assert.AreEqual(MiningTools.Count, seen.Count, "one round shows every tool once");
            Assert.AreEqual(MiningTool.PlasmaDrill, seen[seen.Count - 1], "and ends where it began");
            Assert.IsTrue(plan && scanner);
        }

        [Test]
        public void ToolLevelsSurviveTheSaveAndVersion15Migrates()
        {
            var catalog = new UpgradeCatalog(new[] { new UpgradeStep(0, 1) }, new[] { new UpgradeStep(0, 1) }, new[] { new UpgradeStep(0, 24) });
            var tools = new MiningTools();
            tools.Restore(1 | 1 << (int)MiningTool.PlasmaLash, MiningTool.PlasmaLash);
            tools.RestoreLevels(new[] { 0, 0, 0, 0, 0, 0, 0, 2 });
            Assert.AreEqual(2, tools.Level(MiningTool.PlasmaLash));
            var saved = MinerSnapshot.Capture(new HarvestInventory(24 * Unit), tools, new ToolUpgrades(catalog), Vector3.zero,
                Quaternion.identity, DrillProfile.Bowl);
            var loaded = JsonUtility.FromJson<MinerSnapshot>(JsonUtility.ToJson(saved));
            Assert.DoesNotThrow(() => loaded.Validate(catalog));
            var restored = new MiningTools();
            loaded.Apply(new HarvestInventory(24 * Unit), restored, new ToolUpgrades(catalog));
            Assert.AreEqual(2, restored.Level(MiningTool.PlasmaLash));
            loaded.toolLevels = new[] { 0, 0, 0, 0, 0, 0, 0, MiningTools.MaxStage + 1 };
            Assert.Throws<InvalidDataException>(() => loaded.Validate(catalog), "above the top stage");
            loaded.toolLevels = new[] { 0, 0, 0, 0, 0, 0, 1 };
            Assert.Throws<InvalidDataException>(() => loaded.Validate(catalog), "a stage for a tool not owned");
            loaded.toolLevels = new[] { 0, 1 };
            Assert.Throws<InvalidDataException>(() => loaded.Validate(catalog), "a stage for a stroke tool not owned");
            loaded.toolLevels = new[] { MiningTools.MaxStage, 0, 0, 0, 0, 0, 0, 3 };
            Assert.DoesNotThrow(() => loaded.Validate(catalog), "Plan 3.3: every owned tool has stages 0–4");

            var old = new ExpeditionSnapshot
            {
                version = 15, host = new MinerSnapshot(), guest = new MinerSnapshot(),
                freight = new EarthFreight(TestFreight.Act1()).Capture(),
                vehicles = new[] { new Vehicles.VehicleSnapshot { owned = true } }, playSeconds = 99
            };
            old.Upgrade(TestFreight.Act1());
            Assert.AreEqual(PlanetHarvest.Core.ExpeditionSnapshot.CurrentVersion, old.version, "every step up to the current version");
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, old.version);
            Assert.IsNull(old.host.toolLevels);
            Assert.AreEqual(0, old.vehicles[0].level);
            Assert.AreEqual(0, old.playSeconds, "older saves start counting at the migration");
            Assert.Throws<InvalidDataException>(() => Vehicles.VehicleBay.Validate(new[] { new Vehicles.VehicleSnapshot { owned = false, level = 1 } }));
        }

        [Test]
        public void TheSingularityNeedsDeliveredAlienAlloyBeforeTheBankSellsIt()
        {
            var spec = MiningTools.Spec(MiningTool.SingularityLauncher);
            Assert.AreEqual(MaterialId.AlienAlloy, spec.DeliveredMaterial);
            Assert.Greater(spec.DeliveredCubicMetres, 0);
            Assert.IsFalse(MiningTools.Unlocked(MiningTool.SingularityLauncher, new EarthFreight(TestFreight.Act1())));
        }
    }
}
