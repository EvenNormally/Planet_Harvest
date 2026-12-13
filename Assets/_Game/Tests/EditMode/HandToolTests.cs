using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Hand tools after Plan 3.3: the stage table, the input rule (only continuous tools repeat while held), the start cut
    /// of one cubic metre, the continuous cut, hardness in every hand path, purchase, migration and save of the per-tool
    /// stages, dynamite and the special mechanics that are pure rules. Mixed cuts run on the analytic test sphere
    /// (radius 30) with its strata map, like <see cref="MiningAccessTests"/>.
    /// </summary>
    public class HandToolTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const int MoonRadius = 30;

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Act 1 test freight with exactly <paramref name="contracts"/> fulfilled contracts (at most four) and exactly
        /// <paramref name="credits"/> in the wallet. Shared with other tool tests.
        /// </summary>
        internal static EarthFreight Wallet(int contracts, long credits)
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var program = freight.Program;
            for (int c = 0; c < contracts; c++)
                foreach (var requirement in program.Contracts[c].Requirements)
                {
                    long missing = requirement.Volume - freight.Contracts.Progress(requirement.Material);
                    if (missing > 0) TestFreight.Deliver(freight, requirement.Material, (int)(missing / Unit));
                }
            Assert.AreEqual(contracts, freight.CompletedContracts);
            var funds = freight.Capture();
            funds.credits = credits;
            freight.Restore(funds);
            Assert.AreEqual(credits, freight.Credits);
            return freight;
        }

        private static List<Vector3Int> Run(IExcavation job, VoxelData terrain)
        {
            var all = new List<Vector3Int>();
            var step = new List<Vector3Int>();
            for (int guard = 0; job.Running && guard < 200000; guard++)
            {
                job.Tick(float.PositiveInfinity);
                step.Clear();
                job.Step(terrain, 97, step);
                all.AddRange(step);
            }
            Assert.IsFalse(job.Running, "The job ends.");
            return all;
        }

        /// <summary>The cell of the column x = z = 0 in <paramref name="upper"/> right above a <paramref name="lower"/> cell.</summary>
        private static Vector3Int Above(StrataMap map, Stratum upper, Stratum lower)
        {
            for (int y = MoonRadius; y > 0; y--)
            {
                var cell = new Vector3Int(0, y, 0);
                if (map.At(cell) == upper && map.At(cell + Vector3Int.down) == lower) return cell;
            }
            Assert.Fail($"No {upper} cell above {lower} in the test column.");
            return default;
        }

        /// <summary>The 26 neighbour directions plus two oblique views.</summary>
        private static List<Vector3> Directions()
        {
            var list = new List<Vector3>();
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
                if (x != 0 || y != 0 || z != 0) list.Add(new Vector3(x, y, z).normalized);
            list.Add(new Vector3(.3f, -1, .2f).normalized);
            list.Add(new Vector3(-.7f, .1f, .4f).normalized);
            return list;
        }

        /// <summary>Removes single cells without any gate (carving test geometry).</summary>
        private static void Carve(VoxelData terrain, params Vector3Int[] cells)
        {
            var scratch = new HarvestInventory(100 * Unit);
            var changed = new List<Vector3Int>();
            foreach (var cell in cells)
            {
                DrillStroke.CutPattern(terrain, scratch, cell, Vector3.down, StrokePattern.Single, 1, CellGate.Unrestricted(null), changed);
                Assert.AreEqual(1, changed.Count, "carved " + cell);
            }
        }

        // ------------------------------------------------------------------ start cut and input rule

        [Test]
        public void StartCutIsExactlyOneCubicMetre()
        {
            var pattern = HandToolCatalog.PatternFor(MiningTool.Pick, 0, 0, 1, false, out int length);
            Assert.AreEqual(StrokePattern.Single, pattern);
            Assert.AreEqual(1, HandToolCatalog.PatternCells(pattern, length));
            Assert.AreEqual(0, MiningTools.Spec(MiningTool.Pick).Price, "the starter tool");
            var directions = Directions();
            Assert.AreEqual(28, directions.Count);
            var changed = new List<Vector3Int>();
            var open = CellGate.Unrestricted(null);
            foreach (var direction in directions)
            {
                Assert.AreNotEqual(Vector3Int.zero, DrillStroke.Step(direction), direction.ToString());
                foreach (bool edge in new[] { false, true })
                {
                    var terrain = new VoxelData(MoonRadius);
                    var contact = new Vector3Int(0, 10, 0);
                    // At an edge: the cells above, beside, diagonal and in front of the contact are air.
                    if (edge) Carve(terrain, contact + Vector3Int.up, contact + Vector3Int.right, contact + Vector3Int.up + Vector3Int.right,
                        contact + new Vector3Int(0, 0, 1));
                    int before = terrain.SolidCount;
                    var pack = new HarvestInventory(100 * Unit);
                    var result = DrillStroke.CutPattern(terrain, pack, contact, direction, pattern, length, open, changed);
                    string where = $"{direction} edge {edge}";
                    Assert.AreEqual(Access.Allowed, result.Contact, where);
                    CollectionAssert.AreEqual(new[] { contact }, changed, where);
                    Assert.AreEqual(Unit, pack.Amount, where);
                    Assert.AreEqual(before - 1, terrain.SolidCount, where);
                }
            }

            // With the real geology: stage 0 (H1) cuts one cell of topsoil and refuses sediment without cutting anything.
            var map = new StrataMap(MoonRadius, 1);
            var gate = new CellGate(map, HandToolCatalog.ClearanceAt(MiningTool.Pick, 0), null);
            var fresh = new VoxelData(MoonRadius);
            var top = new Vector3Int(0, MoonRadius, 0);
            while (!fresh.IsSolid(top)) top += Vector3Int.down;
            Assert.AreEqual(Stratum.Topsoil, map.At(top));
            var start = new HarvestInventory(100 * Unit);
            Assert.AreEqual(Access.Allowed, DrillStroke.CutPattern(fresh, start, top, Vector3.down, pattern, length, gate, changed).Contact);
            CollectionAssert.AreEqual(new[] { top }, changed);
            Assert.AreEqual(Unit, start.Amount);
            var sediment = Above(map, Stratum.Sediment, Stratum.Basalt);
            var refused = DrillStroke.CutPattern(fresh, start, sediment, Vector3.down, pattern, length, gate, changed);
            Assert.AreEqual(Access.TooHard, refused.Contact);
            Assert.AreEqual(2, refused.HardestRefused);
            Assert.AreEqual(0, changed.Count);
            Assert.AreEqual(Unit, start.Amount);
        }

        [Test]
        public void ToolTrigger_HoldFiresOnceForEveryNonContinuousMode()
        {
            const float dt = 1f / 60;
            foreach (ToolInput mode in Enum.GetValues(typeof(ToolInput)))
            {
                var trigger = new ToolTrigger();
                var counts = new int[6];
                float t = 0;
                counts[(int)trigger.Update(mode, true, true, t)]++;
                // Ten seconds of holding.
                for (int f = 0; f < 600; f++) { t += dt; counts[(int)trigger.Update(mode, false, true, t)]++; }
                t += dt;
                counts[(int)trigger.Update(mode, false, false, t)]++;
                for (int f = 0; f < 60; f++) { t += dt; counts[(int)trigger.Update(mode, false, false, t)]++; }
                int fires = counts[(int)TriggerEvent.Fire];
                switch (mode)
                {
                    case ToolInput.Continuous:
                        Assert.AreEqual(0, fires, "continuous tools cut through Hold, never Fire");
                        Assert.AreEqual(1, counts[(int)TriggerEvent.Begin]);
                        Assert.GreaterOrEqual(counts[(int)TriggerEvent.Hold], 600, "the only mode that repeats while held");
                        Assert.AreEqual(1, counts[(int)TriggerEvent.Release]);
                        break;
                    case ToolInput.Plan:
                        Assert.AreEqual(0, fires, "the first click only arms the plan");
                        Assert.IsTrue(trigger.Armed);
                        counts[(int)trigger.Update(mode, true, true, t)]++;
                        for (int f = 0; f < 600; f++) { t += dt; counts[(int)trigger.Update(mode, false, true, t)]++; }
                        counts[(int)trigger.Update(mode, false, false, t + dt)]++;
                        Assert.AreEqual(1, counts[(int)TriggerEvent.Fire], "the second click confirms once");
                        Assert.IsFalse(trigger.Armed);
                        break;
                    default:
                        Assert.AreEqual(1, fires, $"{mode}: one use per press, however long it is held");
                        Assert.AreEqual(0, counts[(int)TriggerEvent.Release], mode.ToString());
                        break;
                }
            }

            // Switching the tool during a hold cancels it; the running press never fires the new tool.
            var switched = new ToolTrigger();
            Assert.AreEqual(TriggerEvent.Begin, switched.Update(ToolInput.Charge, true, true, 0));
            Assert.AreEqual(TriggerEvent.Cancel, switched.Update(ToolInput.Tap, false, true, .1f));
            for (int f = 0; f < 60; f++) Assert.AreEqual(TriggerEvent.None, switched.Update(ToolInput.Tap, false, true, .2f + f * dt));
            Assert.AreEqual(TriggerEvent.None, switched.Update(ToolInput.Tap, false, false, 2));
            Assert.AreEqual(TriggerEvent.Fire, switched.Update(ToolInput.Tap, true, true, 3), "the next press works");

            // Cancelling (right mouse button) drops a sweep without firing it on release.
            var cancelled = new ToolTrigger();
            Assert.AreEqual(TriggerEvent.Begin, cancelled.Update(ToolInput.Sweep, true, true, 0));
            cancelled.Cancel();
            Assert.AreEqual(TriggerEvent.None, cancelled.Update(ToolInput.Sweep, false, true, .1f));
            Assert.AreEqual(TriggerEvent.None, cancelled.Update(ToolInput.Sweep, false, false, .2f));
        }

        [Test]
        public void EveryToolBeforeTheSuctionTrunkIsNotContinuous()
        {
            int trunkContracts = MiningTools.Spec(MiningTool.SuctionTrunk).RequiredContracts;
            var continuous = new List<MiningTool>();
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                bool held = HandToolCatalog.Input(tool) == ToolInput.Continuous;
                Assert.AreEqual(held, MiningTools.Spec(tool).Action == ToolAction.Continuous, tool.ToString());
                if (i < (int)MiningTool.SuctionTrunk || MiningTools.Spec(tool).RequiredContracts < trunkContracts)
                    Assert.IsFalse(held, $"{tool} comes before the suction trunk and fires once per click");
                if (held) continuous.Add(tool);
            }
            CollectionAssert.AreEquivalent(new[] { MiningTool.SuctionTrunk, MiningTool.TwinRotorDrill }, continuous);
            Assert.AreEqual(2, trunkContracts, "Plan 3.3: the suction trunk from contract 2");
            Assert.AreEqual(ToolInput.Charge, HandToolCatalog.Input(MiningTool.PlasmaDrill));
            Assert.AreEqual(ToolInput.Sweep, HandToolCatalog.Input(MiningTool.PlasmaLash));
            Assert.AreEqual(ToolInput.Charge, HandToolCatalog.Input(MiningTool.GravityGrapple));
            Assert.AreEqual(ToolInput.Plan, HandToolCatalog.Input(MiningTool.PhaseSplitter));
            Assert.AreEqual(ToolInput.Throw, HandToolCatalog.Input(MiningTool.SingularityLauncher));
        }

        // ------------------------------------------------------------------ stages, prices, hardness

        private static void AssertSameStage(HandToolStage a, HandToolStage b, string message)
        {
            Assert.AreEqual(a.Price, b.Price, message);
            Assert.AreEqual(a.Reach, b.Reach, message);
            Assert.AreEqual(a.RepeatSeconds, b.RepeatSeconds, message);
            Assert.AreEqual(a.Pattern, b.Pattern, message);
            Assert.AreEqual(a.Cells, b.Cells, message);
            Assert.AreEqual(a.Rate, b.Rate, message);
            Assert.AreEqual(a.Length, b.Length, message);
            Assert.AreEqual(a.RadiusNear, b.RadiusNear, message);
            Assert.AreEqual(a.Clearance.Max, b.Clearance.Max, message);
            Assert.AreEqual(a.Clearance.BrittleMax, b.Clearance.BrittleMax, message);
            Assert.AreEqual(a.Features, b.Features, message);
        }

        [Test]
        public void BuyingAStageAffectsOnlyThatTool()
        {
            var tools = new MiningTools();
            tools.Restore(MiningTools.AllOwned, MiningTool.Pick);
            var before = new HandToolStage[MiningTools.Count];
            for (int i = 0; i < before.Length; i++) before[i] = tools.Current((MiningTool)i);
            var wallet = Wallet(1, 1000);
            Assert.IsFalse(tools.Upgrade(MiningTool.ProspectingPick, wallet, false), "only at the bank");
            Assert.AreEqual(1000, wallet.Credits);
            int revision = tools.Revision;
            Assert.IsTrue(tools.Upgrade(MiningTool.ProspectingPick, wallet, true));
            Assert.AreNotEqual(revision, tools.Revision);
            Assert.AreEqual(1000 - 30, wallet.Credits, "exactly the stage price");
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                if (tool == MiningTool.ProspectingPick) continue;
                Assert.AreEqual(0, tools.Level(tool), tool.ToString());
                AssertSameStage(before[i], tools.Current(tool), tool.ToString());
            }
            Assert.AreEqual(1, tools.Level(MiningTool.ProspectingPick));
            Assert.AreEqual(14f, tools.Current(MiningTool.ProspectingPick).Reach, "absolute stage value");
            Assert.AreEqual(4, tools.Current(MiningTool.ProspectingPick).Cells);
            // The other crew member's tools are a separate set.
            var guest = new MiningTools();
            guest.Restore(MiningTools.AllOwned, MiningTool.Pick);
            Assert.AreEqual(0, guest.Level(MiningTool.ProspectingPick));
            // Not owned: nothing to buy, nothing charged.
            var starter = new MiningTools();
            Assert.IsFalse(starter.Upgrade(MiningTool.ProspectingPick, wallet, true));
            Assert.AreEqual(970, wallet.Credits);
            Assert.AreEqual(0, starter.UpgradePrice(MiningTool.ProspectingPick));
            // The top stage ends the purchases.
            for (int s = 1; s < MiningTools.MaxStage; s++) Assert.IsTrue(tools.Upgrade(MiningTool.Pick, wallet, true), "hand drill stage " + (s + 1));
            Assert.IsTrue(tools.Upgrade(MiningTool.Pick, wallet, true));
            Assert.AreEqual(MiningTools.MaxStage, tools.Level(MiningTool.Pick));
            Assert.IsFalse(tools.CanUpgrade(MiningTool.Pick));
            Assert.IsFalse(tools.Upgrade(MiningTool.Pick, wallet, true));
            Assert.AreEqual(970 - 15 - 40 - 90 - 160, wallet.Credits);
            Assert.AreEqual(1, tools.Level(MiningTool.ProspectingPick), "the laser pick kept its stage");
        }

        [Test]
        public void StagePricesAndEffectsRiseMonotonically()
        {
            Assert.AreEqual(5, HandToolCatalog.StageCount);
            Assert.AreEqual(MiningTools.Count, HandToolCatalog.ToolCount);
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                Assert.AreEqual(MiningTools.Spec(tool).Price, HandToolCatalog.Stage(tool, 0).Price, $"{tool}: stage 0 is the tool");
                Assert.AreEqual(MiningTools.Spec(tool).RequiredContracts, HandToolCatalog.Stage(tool, 0).RequiredContracts, tool.ToString());
                for (int s = 1; s <= HandToolCatalog.MaxStage; s++)
                {
                    var a = HandToolCatalog.Stage(tool, s - 1);
                    var b = HandToolCatalog.Stage(tool, s);
                    string at = $"{tool} stage {s}";
                    Assert.Greater(b.Price, 0, at);
                    // Stage 1 may cost less than the tool itself; the stages among themselves get dearer.
                    if (s >= 2) Assert.Greater(b.Price, a.Price, at);
                    Assert.AreEqual(b.Price, MiningTools.StagePrice(tool, s), at);
                    Assert.GreaterOrEqual(b.RequiredContracts, a.RequiredContracts, at);
                    Assert.GreaterOrEqual(b.Reach, a.Reach, at);
                    Assert.LessOrEqual(b.RepeatSeconds, a.RepeatSeconds, at);
                    Assert.LessOrEqual(b.ChargeSeconds, a.ChargeSeconds, at);
                    Assert.GreaterOrEqual(b.Cells, a.Cells, at);
                    Assert.GreaterOrEqual(HandToolCatalog.PatternCells(b.Pattern, b.Cells), HandToolCatalog.PatternCells(a.Pattern, a.Cells), at);
                    Assert.GreaterOrEqual(b.Rate, a.Rate, at);
                    Assert.GreaterOrEqual(b.Length, a.Length, at);
                    Assert.GreaterOrEqual(b.RadiusNear, a.RadiusNear, at);
                    Assert.GreaterOrEqual(b.RadiusFar, a.RadiusFar, at);
                    Assert.GreaterOrEqual(b.Cone, a.Cone, at);
                    Assert.GreaterOrEqual(b.Clearance.Max, a.Clearance.Max, at);
                    Assert.GreaterOrEqual(b.Clearance.BrittleMax, a.Clearance.BrittleMax, at);
                    Assert.AreEqual(a.Features, b.Features & a.Features, $"{at}: keeps every ability");
                    bool better = b.Reach > a.Reach || b.RepeatSeconds < a.RepeatSeconds || b.ChargeSeconds < a.ChargeSeconds ||
                        b.Cells > a.Cells || HandToolCatalog.PatternCells(b.Pattern, b.Cells) > HandToolCatalog.PatternCells(a.Pattern, a.Cells) ||
                        b.Rate > a.Rate || b.Length > a.Length || b.RadiusNear > a.RadiusNear || b.RadiusFar > a.RadiusFar ||
                        b.Cone > a.Cone || b.Clearance.Max > a.Clearance.Max || b.Clearance.BrittleMax > a.Clearance.BrittleMax ||
                        b.Features != a.Features;
                    Assert.IsTrue(better, $"{at}: every stage improves something");
                }
            }
            Assert.AreEqual(0, MiningTools.StagePrice(MiningTool.Pick, 0), "stage 0 is not bought as a stage");
            Assert.AreEqual(0, MiningTools.StagePrice(MiningTool.Pick, MiningTools.MaxStage + 1));
            Assert.AreEqual(MiningTools.MaxStage, MiningTools.MaxLevel(MiningTool.SingularityLauncher));
        }

        [Test]
        public void HardnessGatesRespectContractFloors()
        {
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                for (int s = 0; s <= HandToolCatalog.MaxStage; s++)
                {
                    var clearance = HandToolCatalog.Stage(tool, s).Clearance;
                    int top = Math.Max(clearance.Max, clearance.BrittleMax);
                    int floor = HandToolCatalog.EffectiveContracts(tool, s);
                    string at = $"{tool} stage {s}: H{top} after {floor} contracts";
                    Assert.GreaterOrEqual(top, 1, at);
                    if (top >= 3) Assert.GreaterOrEqual(floor, 5, at);
                    if (top >= 4) Assert.GreaterOrEqual(floor, 9, at);
                    if (top >= 5) Assert.GreaterOrEqual(floor, 13, at);
                    Assert.Less(top, 6, $"{at}: no hand tool opens the heart");
                }
            }
            // The plasma drill's hardness follows its heat.
            Assert.AreEqual(2, HandToolCatalog.ClearanceAt(MiningTool.PlasmaDrill, 0, .5f).Max);
            Assert.AreEqual(3, HandToolCatalog.ClearanceAt(MiningTool.PlasmaDrill, 0, .8f).Max);
            Assert.AreEqual(3, HandToolCatalog.ClearanceAt(MiningTool.PlasmaDrill, 0, 1).Max, "H4 only from stage 3");
            Assert.AreEqual(3, HandToolCatalog.ClearanceAt(MiningTool.PlasmaDrill, 3, .9f).Max);
            Assert.AreEqual(4, HandToolCatalog.ClearanceAt(MiningTool.PlasmaDrill, 3, .96f).Max);
            Assert.AreEqual(2, HandToolCatalog.ClearanceAt(MiningTool.Drill, 0, 0).Max, "other tools ignore heat");
            // Dynamite and its blast gate: hardness 2.
            Assert.AreEqual(2, HandToolCatalog.Dynamite.Max);
            Assert.AreEqual(2, DynamiteCharge.BlastGate(new StrataMap(MoonRadius, 1), null).Clearance.Max);
            // Cheapest way through a layer (HUD "needs").
            Assert.IsTrue(HandToolCatalog.CheapestFor(1, MaterialId.Soil, out var tool1, out int stage1));
            Assert.AreEqual((MiningTool.Pick, 0), (tool1, stage1));
            Assert.IsTrue(HandToolCatalog.CheapestFor(2, MaterialId.Soil, out var tool2, out int stage2));
            Assert.AreEqual((MiningTool.ProspectingPick, 0), (tool2, stage2), "25 Cr laser pick before the 145 Cr drill tip");
            Assert.IsTrue(HandToolCatalog.CheapestFor(5, MaterialId.Stone, out var tool5, out int stage5));
            Assert.AreEqual((MiningTool.SingularityLauncher, 1), (tool5, stage5));
            Assert.IsFalse(HandToolCatalog.CheapestFor(6, MaterialId.Stone, out _, out _), "the heart stays closed");
        }

        // ------------------------------------------------------------------ continuous cut

        private static readonly Vector3Int Deep = new Vector3Int(0, 15, 0);

        private static ContinuousState Hold(ContinuousCut cut, VoxelData terrain, HarvestInventory pack, in CellGate gate,
            Vector3Int contact, float rate, float dt, List<Vector3Int> removed, MaterialId only = MaterialId.None, float floor = 0,
            float radius = 2.5f, float cone = 179)
        {
            Vector3 eye = AlienToolRules.Centre(contact) + Vector3.up * 4;
            return cut.Step(null, terrain, pack, gate, eye, Vector3.down, contact, true, rate, radius, cone, dt, only, floor, removed);
        }

        [Test]
        public void ContinuousCut_BudgetIsFrameRateIndependent()
        {
            var stage = HandToolCatalog.Stage(MiningTool.SuctionTrunk, 0);
            Assert.AreEqual(4f, stage.Rate);
            var open = CellGate.Unrestricted(null);
            var results = new List<int>();
            foreach (int fps in new[] { 30, 60, 144, 240 })
            {
                var terrain = new VoxelData(MoonRadius);
                var pack = new HarvestInventory(1000 * Unit);
                var cut = new ContinuousCut();
                var removed = new List<Vector3Int>();
                for (int f = 0; f < 2 * fps; f++) Hold(cut, terrain, pack, open, Deep, stage.Rate, 1f / fps, removed);
                Assert.AreEqual(removed.Count * Unit, pack.Amount, $"{fps} fps: every cell booked once");
                Assert.AreEqual(removed.Count, removed.Distinct().Count());
                results.Add(removed.Count);
                TestContext.WriteLine($"{fps} fps: {removed.Count} m³ in 2 s");
            }
            foreach (int count in results)
            {
                Assert.GreaterOrEqual(count, 7, "about 4 m³/s for 2 s");
                Assert.LessOrEqual(count, 8);
            }
            Assert.LessOrEqual(results.Max() - results.Min(), 1, "the frame rate does not change the volume");

            // A frame spike cannot burst: the budget holds at most a quarter second of work (plus one cell).
            var spikeTerrain = new VoxelData(MoonRadius);
            var spike = new ContinuousCut();
            var spikeRemoved = new List<Vector3Int>();
            Hold(spike, spikeTerrain, new HarvestInventory(1000 * Unit), open, Deep, stage.Rate, 5, spikeRemoved);
            Assert.LessOrEqual(spikeRemoved.Count, stage.Rate * ContinuousCut.BudgetSeconds + 1);
            Assert.AreEqual(ContinuousState.Cutting, spike.State);
        }

        [Test]
        public void ContinuousCut_ReleaseDropsBudget()
        {
            var open = CellGate.Unrestricted(null);
            var removed = new List<Vector3Int>();
            // Held without a break: four frames of 0.11 s at 4 m³/s earn 1.76 m³, one cell is cut.
            var steady = new ContinuousCut();
            var steadyTerrain = new VoxelData(MoonRadius);
            var steadyPack = new HarvestInventory(100 * Unit);
            for (int f = 0; f < 4; f++) Hold(steady, steadyTerrain, steadyPack, open, Deep, 4, .11f, removed);
            Assert.AreEqual(1, removed.Count);

            // Let go after two frames: the 0.88 m³ are gone, two more frames cut nothing.
            removed.Clear();
            var terrain = new VoxelData(MoonRadius);
            var pack = new HarvestInventory(100 * Unit);
            var cut = new ContinuousCut();
            Assert.AreEqual(ContinuousState.Idle, cut.State);
            for (int f = 0; f < 2; f++) Hold(cut, terrain, pack, open, Deep, 4, .11f, removed);
            Assert.AreEqual(.88f, cut.Budget, 1e-4);
            Assert.AreEqual(0, removed.Count);
            cut.Release();
            Assert.AreEqual(0, cut.Budget);
            Assert.AreEqual(0, cut.Removed);
            Assert.AreEqual(ContinuousState.Released, cut.State);
            for (int f = 0; f < 2; f++) Hold(cut, terrain, pack, open, Deep, 4, .11f, removed);
            Assert.AreEqual(0, removed.Count, "nothing carries over to the next hold");
            Assert.AreEqual(0, pack.Amount);
            // No target drops the budget as well.
            cut.Step(null, terrain, pack, open, Vector3.zero, Vector3.down, Deep, false, 4, 1.5f, 35, .11f, MaterialId.None, 0, removed);
            Assert.AreEqual(ContinuousState.NoTarget, cut.State);
            Assert.AreEqual(0, cut.Budget);
        }

        [Test]
        public void ContinuousCut_SkipsLockedCells()
        {
            // Aimed at basalt (H3) with a stage-0 trunk (H1): nothing is cut, the HUD learns why.
            var map = new StrataMap(MoonRadius, 1);
            var terrain = new VoxelData(MoonRadius);
            var gate = new CellGate(map, HandToolCatalog.ClearanceAt(MiningTool.SuctionTrunk, 0), null);
            var basalt = Above(map, Stratum.Basalt, Stratum.Deep);
            var pack = new HarvestInventory(100 * Unit);
            var cut = new ContinuousCut();
            var removed = new List<Vector3Int>();
            int before = terrain.SolidCount;
            for (int f = 0; f < 30; f++) Hold(cut, terrain, pack, gate, basalt, 1000, .1f, removed, radius: 1.5f);
            Assert.AreEqual(ContinuousState.Locked, cut.State);
            Assert.GreaterOrEqual(cut.HardestRefused, 3);
            Assert.AreEqual(0, removed.Count);
            Assert.AreEqual(before, terrain.SolidCount);
            Assert.LessOrEqual(cut.Budget, 1, "a locked target does not pile up budget for a burst");
            // A protected cell is skipped like a hard one.
            var guarded = new CellGate(null, Clearance.Unrestricted, c => c == Deep);
            var single = new ContinuousCut();
            Hold(single, terrain, pack, guarded, Deep, 1000, .1f, removed, radius: .5f);
            Assert.AreEqual(ContinuousState.Locked, single.State);
            Assert.IsTrue(terrain.IsSolid(Deep));
        }

        [Test]
        public void ContinuousCut_StopsWhenPackIsFull()
        {
            var terrain = new VoxelData(MoonRadius);
            var pack = new HarvestInventory(5 * Unit);
            var cut = new ContinuousCut();
            var removed = new List<Vector3Int>();
            var open = CellGate.Unrestricted(null);
            int before = terrain.SolidCount;
            Assert.AreEqual(ContinuousState.PackFull, Hold(cut, terrain, pack, open, Deep, 1000, .1f, removed));
            Assert.AreEqual(5, removed.Count);
            Assert.AreEqual(0, cut.Budget);
            Assert.AreEqual(ContinuousState.PackFull, Hold(cut, terrain, pack, open, Deep, 1000, .1f, removed));
            Assert.AreEqual(5, removed.Count, "a full pack cuts nothing more");
            Assert.AreEqual(5 * Unit, pack.Amount);
            Assert.AreEqual(before - 5, terrain.SolidCount, "nothing is lost on the ground");
        }

        // ------------------------------------------------------------------ mixed cuts across a layer bound

        /// <summary>Solid cells of <paramref name="cells"/> split by hardness: allowed (≤ clearance) and refused.</summary>
        private static void Split(IEnumerable<Vector3Int> cells, VoxelData terrain, StrataMap map, Clearance clearance,
            HashSet<Vector3Int> allowed, HashSet<Vector3Int> refused, out int hardest)
        {
            hardest = 0;
            foreach (var cell in cells)
            {
                if (!terrain.IsSolid(cell) || map.At(cell) == Stratum.Heart) continue;
                int hardness = StrataMap.Hardness(map.At(cell));
                if (hardness <= clearance.For(terrain.MaterialAt(cell))) allowed.Add(cell);
                else
                {
                    refused.Add(cell);
                    hardest = Math.Max(hardest, hardness);
                }
            }
        }

        [Test]
        public void MixedCutAcrossLayerRemovesOnlyAllowed_Stroke()
        {
            var map = new StrataMap(MoonRadius, 1);
            var terrain = new VoxelData(MoonRadius);
            var contact = Above(map, Stratum.Sediment, Stratum.Basalt);
            // Drill glove stage 4 (cube of 27) with an H2 gate across the sediment / basalt bound.
            var spec = HandToolCatalog.Stage(MiningTool.Drill, 4);
            Assert.AreEqual(StrokePattern.Cube, spec.Pattern);
            var clearance = new Clearance(2);
            var cube = new List<Vector3Int>();
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) cube.Add(contact + new Vector3Int(x, y, z));
            var allowed = new HashSet<Vector3Int>();
            var refused = new HashSet<Vector3Int>();
            Split(cube, terrain, map, clearance, allowed, refused, out int hardest);
            Assert.Greater(refused.Count, 0, "the cube crosses the bound");
            var pack = new HarvestInventory(1000 * Unit);
            var changed = new List<Vector3Int>();
            var result = DrillStroke.CutPattern(terrain, pack, contact, Vector3.down, spec.Pattern, spec.Cells, new CellGate(map, clearance, null), changed);
            Assert.AreEqual(Access.Allowed, result.Contact);
            CollectionAssert.AreEquivalent(allowed, changed);
            foreach (var cell in refused) Assert.IsTrue(terrain.IsSolid(cell), cell + " stays");
            Assert.AreEqual(refused.Count, result.Refused);
            Assert.AreEqual(hardest, result.HardestRefused);
            Assert.AreEqual(changed.Count * Unit, pack.Amount);
        }

        [Test]
        public void MixedCutAcrossLayerRemovesOnlyAllowed_Continuous()
        {
            var map = new StrataMap(MoonRadius, 1);
            var terrain = new VoxelData(MoonRadius);
            var contact = Above(map, Stratum.Sediment, Stratum.Basalt);
            var clearance = HandToolCatalog.ClearanceAt(MiningTool.SuctionTrunk, 2);
            Assert.AreEqual(2, clearance.Max);
            var sphere = new List<Vector3Int>();
            for (int x = -3; x <= 3; x++) for (int y = -3; y <= 3; y++) for (int z = -3; z <= 3; z++)
                if (x * x + y * y + z * z <= 6.25f) sphere.Add(contact + new Vector3Int(x, y, z));
            var allowed = new HashSet<Vector3Int>();
            var refused = new HashSet<Vector3Int>();
            Split(sphere, terrain, map, clearance, allowed, refused, out _);
            Assert.Greater(refused.Count, 0);
            var pack = new HarvestInventory(10000 * Unit);
            var gate = new CellGate(map, clearance, null);
            var cut = new ContinuousCut();
            var removed = new List<Vector3Int>();
            for (int f = 0; f < 50 && cut.State != ContinuousState.Locked; f++) Hold(cut, terrain, pack, gate, contact, 1000, .1f, removed);
            Assert.AreEqual(ContinuousState.Locked, cut.State, "only refused cells remain in front");
            CollectionAssert.AreEquivalent(allowed, removed);
            foreach (var cell in refused) Assert.IsTrue(terrain.IsSolid(cell), cell + " stays");
            Assert.GreaterOrEqual(cut.HardestRefused, 3);
            Assert.AreEqual(removed.Count * Unit, pack.Amount);
        }

        [Test]
        public void MixedCutAcrossLayerRemovesOnlyAllowed_AlienShape()
        {
            var map = new StrataMap(MoonRadius, 1);
            var terrain = new VoxelData(MoonRadius);
            var contact = Above(map, Stratum.Sediment, Stratum.Basalt);
            // Plasma lash stage 0 (H2): an 8 m trench straight down from the sediment into the basalt.
            var clearance = HandToolCatalog.ClearanceAt(MiningTool.PlasmaLash, 0);
            var shape = AlienToolRules.Shape(MiningTool.PlasmaLash, 0, AlienToolRules.Centre(contact), Vector3.down);
            var cells = new List<Vector3Int>();
            for (int x = shape.Min.x; x <= shape.Max.x; x++)
            for (int y = shape.Min.y; y <= shape.Max.y; y++)
            for (int z = shape.Min.z; z <= shape.Max.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (shape.Contains(cell)) cells.Add(cell);
            }
            var allowed = new HashSet<Vector3Int>();
            var refused = new HashSet<Vector3Int>();
            Split(cells, terrain, map, clearance, allowed, refused, out int hardest);
            Assert.Greater(allowed.Count, 0);
            Assert.Greater(refused.Count, 0);
            var pack = new HarvestInventory(100000 * Unit);
            var job = new ExcavationJob(shape, pack, new CellGate(map, clearance, null));
            Assert.IsFalse(job.FullyRefused);
            var mined = Run(job, terrain);
            CollectionAssert.AreEquivalent(allowed, mined);
            foreach (var cell in refused) Assert.IsTrue(terrain.IsSolid(cell), cell + " stays");
            Assert.AreEqual(refused.Count, job.Refused);
            Assert.AreEqual(hardest, job.HardestRefused);
            Assert.AreEqual(mined.Count * Unit, pack.Amount);
        }

        [Test]
        public void MixedCutAcrossLayerRemovesOnlyAllowed_Swarm()
        {
            var map = new StrataMap(MoonRadius, 1);
            var terrain = new VoxelData(MoonRadius);
            // Nanite swarm stage 0 (H3) seeded in basalt right above the deep layer (H4).
            var seed = Above(map, Stratum.Basalt, Stratum.Deep);
            var material = terrain.MaterialAt(seed);
            Assert.AreNotEqual(MaterialId.None, material);
            var stage = HandToolCatalog.Stage(MiningTool.NaniteSwarm, 0);
            var pack = new HarvestInventory(10000 * Unit);
            var job = new VeinJob(seed, material, pack, stage.Cells, 100000,
                new CellGate(map, HandToolCatalog.ClearanceAt(MiningTool.NaniteSwarm, 0), null));
            var mined = Run(job, terrain);
            Assert.Greater(mined.Count, 0);
            foreach (var cell in mined) Assert.LessOrEqual(StrataMap.Hardness(map.At(cell)), 3, cell.ToString());
            Assert.Greater(job.Refused, 0, "the deep layer borders the seed");
            Assert.AreEqual(4, job.HardestRefused);
            Assert.AreEqual(mined.Count, mined.Distinct().Count());
            Assert.AreEqual(mined.Count * Unit, pack.AmountOf(material));
            Assert.IsTrue(terrain.IsSolid(seed + Vector3Int.down), "the deep cell below the seed stays");
        }

        // ------------------------------------------------------------------ save: migration and round trip

        [Test]
        public void MigrateFromV16_RefundsExactlyWhatWasPaid()
        {
            // Up to v16 the bank charged 3× the old tool price for level 1 and another 8× for level 2 (alien tools only).
            // Old prices: fork 60, lash 140, grapple 300, splitter 700, swarm 1800, singularity 12000.
            int owned = 1 | 1 << (int)MiningTool.ResonanceFork | 1 << (int)MiningTool.PlasmaLash | 1 << (int)MiningTool.SingularityLauncher;
            var levels = new[] { 0, 0, 0, 0, 0, 0, 2, 1, 2, 0, 0, 2 };
            long expected = 60 * (3 + 8) + 140 * 3 + 12000 * (3 + 8);
            long refund = MiningTools.MigrateFromV16(owned, levels);
            Assert.AreEqual(expected, refund, "grapple level 2 without owning it pays nothing back");
            CollectionAssert.AreEqual(new int[12], levels, "every stage starts at 0");
            Assert.AreEqual(0, MiningTools.MigrateFromV16(owned, null));
            var shortList = new[] { 0, 1 };
            Assert.AreEqual(0, MiningTools.MigrateFromV16(owned, shortList));
            CollectionAssert.AreEqual(new[] { 0, 0 }, shortList);
            var broken = new[] { -4, 99, 0, 0, 0, 0, 7, -1, 0, 0, 0, 0, 5, 5 };
            long brokenRefund = 0;
            Assert.DoesNotThrow(() => brokenRefund = MiningTools.MigrateFromV16(MiningTools.AllOwned, broken), "runs before validation");
            Assert.AreEqual(60 * (3 + 8), brokenRefund, "levels are clamped to the old 0–2");
            Assert.IsTrue(broken.All(v => v == 0));
            Assert.DoesNotThrow(() => MiningTools.MigrateFromV16(-1, new int[40]));

            // Through the save: the refund lands in the shared wallet once, the stages are reset.
            var old = new ExpeditionSnapshot
            {
                version = 16,
                host = new MinerSnapshot { owned = owned, toolLevels = new[] { 0, 0, 0, 0, 0, 0, 2, 1, 2, 0, 0, 2 } },
                guest = new MinerSnapshot(),
                freight = new EarthFreight(TestFreight.Act1()).Capture(),
                vehicles = new[] { new Vehicles.VehicleSnapshot { owned = true } }
            };
            long baseline = ExpeditionSnapshot.MigrateMinerFromV16(new MinerSnapshot(), null);
            long credits = old.freight.credits;
            old.Upgrade(TestFreight.Act1());
            Assert.AreEqual(24, old.version, "… → 19 → 20 (Mk IV) → 21 (robot zones) → 22 (water bodies) → 23 (crew seats) → 24 (linked logistics)");
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, old.version);
            CollectionAssert.AreEqual(new int[12], old.host.toolLevels);
            Assert.AreEqual(expected + 2 * baseline, old.migrationRefund);
            Assert.AreEqual(credits + old.migrationRefund, old.freight.credits);
            Assert.AreEqual(owned, old.host.owned, "ownership stays");
        }

        [Test]
        public void LevelsRoundTripForAllTools()
        {
            var catalog = new UpgradeCatalog(new[] { new UpgradeStep(0, 1) }, new[] { new UpgradeStep(0, 1) }, new[] { new UpgradeStep(0, 24) });
            var tools = new MiningTools();
            tools.Restore(MiningTools.AllOwned, MiningTool.PhaseSplitter);
            var levels = new int[MiningTools.Count];
            for (int i = 0; i < levels.Length; i++) levels[i] = (i + 1) % (MiningTools.MaxStage + 1);
            tools.RestoreLevels(levels);
            Assert.IsTrue(MiningTools.ValidLevels(tools.CaptureLevels(), tools.Ownership));
            var saved = MinerSnapshot.Capture(new HarvestInventory(24 * Unit), tools, new ToolUpgrades(catalog), Vector3.zero,
                Quaternion.identity, DrillProfile.Bowl);
            var loaded = JsonUtility.FromJson<MinerSnapshot>(JsonUtility.ToJson(saved));
            Assert.DoesNotThrow(() => loaded.Validate(catalog));
            var restored = new MiningTools();
            loaded.Apply(new HarvestInventory(24 * Unit), restored, new ToolUpgrades(catalog));
            Assert.AreEqual(MiningTool.PhaseSplitter, restored.Active);
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                Assert.AreEqual(levels[i], restored.Level(tool), tool.ToString());
                AssertSameStage(tools.Current(tool), restored.Current(tool), tool.ToString());
            }
            // Tools not owned never keep a stage; values are clamped.
            var partial = new MiningTools();
            partial.Restore(1 | 1 << (int)MiningTool.PlasmaDrill, MiningTool.PlasmaDrill);
            partial.RestoreLevels(new[] { 9, 3, 0, 0, 2 });
            Assert.AreEqual(MiningTools.MaxStage, partial.Level(MiningTool.Pick));
            Assert.AreEqual(0, partial.Level(MiningTool.ProspectingPick));
            Assert.AreEqual(2, partial.Level(MiningTool.PlasmaDrill));
            Assert.IsFalse(MiningTools.ValidLevels(new[] { 0, 3 }, partial.Ownership), "stage for a tool not owned");
            Assert.IsFalse(MiningTools.ValidLevels(new int[MiningTools.Count + 1], MiningTools.AllOwned));
            Assert.IsFalse(MiningTools.ValidLevels(new[] { -1 }, MiningTools.AllOwned));
            Assert.IsFalse(MiningTools.ValidLevels(new[] { MiningTools.MaxStage + 1 }, MiningTools.AllOwned));
            Assert.IsTrue(MiningTools.ValidLevels(null, 1), "older saves");
            // The scanner stage.
            tools.RestoreScanner(2);
            var copy = new MiningTools();
            copy.RestoreScanner(tools.CaptureScanner());
            Assert.AreEqual(2, copy.ScannerLevel);
            copy.RestoreScanner(99);
            Assert.AreEqual(HandToolCatalog.ScannerMaxLevel, copy.ScannerLevel);
            Assert.IsTrue(MiningTools.ValidScanner(3));
            Assert.IsFalse(MiningTools.ValidScanner(4));
            Assert.IsFalse(MiningTools.ValidScanner(-1));
        }

        // ------------------------------------------------------------------ dynamite and the scanner

        [Test]
        public void DynamiteStartsEmptyAndUnlocksAtContractThree()
        {
            var stock = new Consumables();
            Assert.AreEqual(0, stock.Count(ConsumableKind.Dynamite));
            Assert.IsFalse(stock.Has(ConsumableKind.Dynamite));
            Assert.AreEqual(12, Consumables.DynamitePrice);
            Assert.AreEqual(3, Consumables.RequiredContracts(ConsumableKind.Dynamite));
            var entries = new List<HotbarEntry>();
            Hotbar.ComposeFixed(new MiningTools(), stock, false, null, entries);
            Assert.IsFalse(entries.Any(e => e.Kind == HotbarKind.Consumable), "no tile without sticks");
            for (int contracts = 0; contracts < 3; contracts++)
            {
                var early = Wallet(contracts, 500);
                Assert.IsFalse(Consumables.Unlocked(ConsumableKind.Dynamite, early), contracts.ToString());
                Assert.IsFalse(stock.TryBuy(ConsumableKind.Dynamite, early, true), contracts.ToString());
                Assert.IsFalse(stock.TryBuyBlast(early, true), contracts.ToString());
                Assert.AreEqual(500, early.Credits);
            }
            var wallet = Wallet(3, 500);
            Assert.IsTrue(Consumables.Unlocked(ConsumableKind.Dynamite, wallet));
            Assert.IsTrue(stock.TryBuy(ConsumableKind.Dynamite, wallet, true));
            Assert.AreEqual(Consumables.BundleSize, stock.Count(ConsumableKind.Dynamite));
            Assert.AreEqual(500 - Consumables.BundleSize * 12, wallet.Credits);
            Hotbar.ComposeFixed(new MiningTools(), stock, false, null, entries);
            Assert.IsTrue(entries.Any(e => e.Kind == HotbarKind.Consumable));
        }

        [Test]
        public void ResidueScannerOpensAtContractTwelveWithALimitedRadius()
        {
            Assert.AreEqual(12, HandToolCatalog.ScannerUnlockContracts);
            var early = Wallet(1, 5000);
            Assert.IsFalse(ResidueScanner.Available(early));
            Assert.IsFalse(MiningTools.ScannerUnlocked(early));
            Assert.AreEqual(HandToolCatalog.ScannerRadius, ResidueScanner.SearchRadius(early, 0, 340));
            Assert.IsTrue(ResidueScanner.Available(early, .95), "90 % mined still opens it");
            Assert.AreEqual(680, ResidueScanner.SearchRadius(early, .95, 340), "planet-wide");
            var tools = new MiningTools();
            Assert.IsFalse(tools.UpgradeScanner(early, true), "stage 1 only after contract 12");
            Assert.AreEqual(5000, early.Credits);
            Assert.AreEqual(600, tools.ScannerUpgradePrice);
            Assert.AreEqual(new[] { 0, 600, 1200, 2400, 0 }, Enumerable.Range(0, 5).Select(HandToolCatalog.ScannerPrice).ToArray());
            // The test program has four contracts: all done means the old rule (planet-wide) holds.
            var done = Wallet(4, 5000);
            Assert.IsTrue(ResidueScanner.Available(done));
            Assert.AreEqual(680, ResidueScanner.SearchRadius(done, 0, 340));
        }

        // ------------------------------------------------------------------ special mechanics (pure rules)

        [Test]
        public void ChainRiftAllowsThreeRiftsBeforeTheRecharge()
        {
            Assert.AreEqual(1, HandToolCatalog.Charges(MiningTool.Drill, 2));
            Assert.AreEqual(3, HandToolCatalog.Charges(MiningTool.Drill, 3));
            float repeat = HandToolCatalog.Stage(MiningTool.Drill, 3).RepeatSeconds;
            var chain = new ToolCooldowns();
            for (int i = 0; i < 3; i++) Assert.IsTrue(chain.TryUse(MiningTool.Drill, 3, 10 + i * .1f), "rift " + (i + 1));
            Assert.IsFalse(chain.TryUse(MiningTool.Drill, 3, 10.3f), "fourth rift waits");
            Assert.Greater(chain.ReadyIn(MiningTool.Drill, 10.3f), 0);
            Assert.IsTrue(chain.TryUse(MiningTool.Drill, 3, 10.3f + repeat));
            var single = new ToolCooldowns();
            Assert.IsTrue(single.TryUse(MiningTool.Drill, 2, 0));
            Assert.IsFalse(single.TryUse(MiningTool.Drill, 2, .5f));
            Assert.IsTrue(single.TryUse(MiningTool.Drill, 2, repeat));
            // Recharges are per tool: the glove waiting does not block the hand drill.
            Assert.IsTrue(single.TryUse(MiningTool.Pick, 0, .5f));
            // The host's slack for network jitter.
            var host = new ToolCooldowns();
            Assert.IsTrue(host.TryUse(MiningTool.Pick, 0, 0));
            Assert.IsFalse(host.TryUse(MiningTool.Pick, 0, .2f));
            Assert.IsTrue(host.TryUse(MiningTool.Pick, 0, .21f, .05f));
        }

        [Test]
        public void PlasmaDrillHeatsOverheatsAndKeepsResidualHeat()
        {
            var stage = HandToolCatalog.Stage(MiningTool.PlasmaDrill, 0);
            var meter = new ChargeMeter();
            float t = 0;
            const float dt = .02f;
            bool cool = true;
            float overheatAt = -1;
            for (int f = 0; f < 500 && cool; f++)
            {
                t += dt;
                cool = meter.Charge(dt, stage.ChargeSeconds, t, true);
                if (!cool) overheatAt = t;
            }
            Assert.IsFalse(cool, "held at full heat it overheats");
            Assert.AreEqual(stage.ChargeSeconds + ChargeMeter.OverheatHoldSeconds, overheatAt, .1f);
            Assert.AreEqual(0, meter.Heat);
            Assert.IsTrue(meter.Locked(t + 2.9f));
            Assert.IsFalse(meter.Locked(t + ChargeMeter.OverheatLockSeconds + .01f));

            // Cells by heat at the break.
            Assert.AreEqual(StrokePattern.Single, HandToolCatalog.PatternFor(MiningTool.PlasmaDrill, 0, 0, .3f, false, out _));
            Assert.AreEqual(StrokePattern.Cross, HandToolCatalog.PatternFor(MiningTool.PlasmaDrill, 0, 0, .5f, false, out _));
            Assert.AreEqual(StrokePattern.Ball, HandToolCatalog.PatternFor(MiningTool.PlasmaDrill, 0, 0, .8f, false, out _));

            // Residual heat (stage 2): 30 % stays after the break.
            Assert.IsFalse(HandToolCatalog.Has(MiningTool.PlasmaDrill, 1, ToolFeature.ResidualHeat));
            Assert.IsTrue(HandToolCatalog.Has(MiningTool.PlasmaDrill, 2, ToolFeature.ResidualHeat));
            var warm = new ChargeMeter();
            Assert.IsTrue(warm.Charge(5, 1.1f, 0, false), "without overheating (grapple) it stays at full heat");
            Assert.AreEqual(1, warm.Heat);
            Assert.AreEqual(1, warm.Release(HandToolCatalog.ResidualHeat));
            Assert.AreEqual(.3f, warm.Heat, 1e-5);
            Assert.AreEqual(.8f, ChargeMeter.HeatAfter(warm.Heat, .55f, 1.1f), 1e-4);
            warm.Vent();
            Assert.AreEqual(0, warm.Heat);

            // Lance (stage 4, R): a deep stab of four cells.
            Assert.AreEqual(2, HandToolCatalog.Options(MiningTool.PlasmaDrill, 4));
            Assert.AreEqual(StrokePattern.Line, HandToolCatalog.PatternFor(MiningTool.PlasmaDrill, 4, 1, 1, false, out int lance));
            Assert.AreEqual(HandToolCatalog.LanceCells, lance);
            Assert.AreEqual(StrokePattern.Ball, HandToolCatalog.PatternFor(MiningTool.PlasmaDrill, 3, 1, 1, false, out _), "no lance before stage 4");
        }

        [Test]
        public void StrokePatternsCutTheirNominalCells()
        {
            var open = CellGate.Unrestricted(null);
            var changed = new List<Vector3Int>();
            foreach (var (pattern, length, axis) in new[]
                     {
                         (StrokePattern.Single, 1, Vector3.down), (StrokePattern.Line, 4, Vector3.down),
                         (StrokePattern.Line, 4, new Vector3(1, -1, 0)), (StrokePattern.WideLine, 4, Vector3.down),
                         (StrokePattern.Cross, 1, Vector3.down), (StrokePattern.Disc, 1, Vector3.forward),
                         (StrokePattern.Ball, 1, Vector3.down), (StrokePattern.Cube, 1, Vector3.down)
                     })
            {
                var terrain = new VoxelData(MoonRadius);
                var pack = new HarvestInventory(100 * Unit);
                DrillStroke.CutPattern(terrain, pack, Deep, axis, pattern, length, open, changed);
                Assert.AreEqual(HandToolCatalog.PatternCells(pattern, length), changed.Count, $"{pattern} {length} {axis}");
                Assert.AreEqual(Deep, changed[0], "the aimed cell first");
                Assert.AreEqual(changed.Count, changed.Distinct().Count());
                Assert.AreEqual(changed.Count * Unit, pack.Amount);
            }
            // Form head (hand drill stage 4, R): cross, deep line of 4, disc.
            Assert.AreEqual(3, HandToolCatalog.Options(MiningTool.Pick, 4));
            Assert.AreEqual(1, HandToolCatalog.Options(MiningTool.Pick, 3));
            Assert.AreEqual(StrokePattern.Cross, HandToolCatalog.PatternFor(MiningTool.Pick, 4, 0, 1, false, out _));
            Assert.AreEqual(StrokePattern.Line, HandToolCatalog.PatternFor(MiningTool.Pick, 4, 1, 1, false, out int deep));
            Assert.AreEqual(4, deep);
            Assert.AreEqual(StrokePattern.Disc, HandToolCatalog.PatternFor(MiningTool.Pick, 4, 2, 1, false, out _));
            Assert.AreEqual("tool.option.0.2", HandToolCatalog.OptionKey(MiningTool.Pick, 4, 5));
            Assert.IsNull(HandToolCatalog.OptionKey(MiningTool.Pick, 3, 1));
            // Laser pick: two more cells on ore; the double pulse doubles the line.
            HandToolCatalog.PatternFor(MiningTool.ProspectingPick, 0, 0, 1, false, out int rock);
            HandToolCatalog.PatternFor(MiningTool.ProspectingPick, 0, 0, 1, true, out int ore);
            Assert.AreEqual(rock + HandToolCatalog.OreBonusCells, ore);
            Assert.AreEqual(StrokePattern.WideLine, HandToolCatalog.PatternFor(MiningTool.ProspectingPick, 4, 0, 1, false, out _));
            // A full pack ends a stroke after the cell that filled it.
            var small = new HarvestInventory(3 * Unit);
            DrillStroke.CutPattern(new VoxelData(MoonRadius), small, Deep, Vector3.down, StrokePattern.Cube, 1, open, changed);
            Assert.AreEqual(3, changed.Count);
            Assert.AreEqual(3 * Unit, small.Amount);
        }

        [Test]
        public void ThroughShotCutsOnlyTheOreBehindTheRock()
        {
            // The analytic test sphere has no ore; the small procedural planet has.
            var terrain = new VoxelData(new EarthPlanetField(7219, 48, 10), 16);
            Vector3Int ore = default, contact = default;
            bool found = false;
            for (int x = -20; x <= 20 && !found; x += 2)
            for (int z = -20; z <= 20 && !found; z += 2)
            for (int y = 46; y > 4 && !found; y--)
            {
                var cell = new Vector3Int(x, y, z);
                var above = cell + Vector3Int.up;
                var material = terrain.MaterialAt(above);
                if (!OreBearing.IsOre(terrain.MaterialAt(cell)) || material == MaterialId.None || OreBearing.IsOre(material)) continue;
                ore = cell;
                contact = above;
                found = true;
            }
            if (!found) Assert.Inconclusive("No ore under rock in the searched columns of the small planet.");
            var pack = new HarvestInventory(100 * Unit);
            var changed = new List<Vector3Int>();
            var open = CellGate.Unrestricted(null);
            var result = DrillStroke.CutPattern(terrain, pack, contact, Vector3.down, StrokePattern.Line, 3, open, changed,
                HandToolCatalog.ThroughShotDepth);
            Assert.AreEqual(Access.Allowed, result.Contact);
            Assert.Greater(changed.Count, 0);
            Assert.AreEqual(ore, changed[0], "the line starts at the ore");
            Assert.IsTrue(terrain.IsSolid(contact), "the rock in front stays");
            Assert.IsTrue(HandToolCatalog.Has(MiningTool.ProspectingPick, 2, ToolFeature.ThroughShot));
            Assert.IsFalse(HandToolCatalog.Has(MiningTool.ProspectingPick, 1, ToolFeature.ThroughShot));
            foreach (var cell in changed) Assert.IsFalse(terrain.IsSolid(cell));
            Assert.AreEqual(changed.Count * Unit, pack.Amount, "only ore, booked once");
        }

        [Test]
        public void SortFlapAndSideGuideLimitTheContinuousCut()
        {
            var open = CellGate.Unrestricted(null);
            var removed = new List<Vector3Int>();
            // Sorting flap: only the aimed material; a material that is not there gives "no target".
            Assert.AreEqual(2, HandToolCatalog.Options(MiningTool.SuctionTrunk, 4));
            Assert.AreEqual(1, HandToolCatalog.Options(MiningTool.SuctionTrunk, 3));
            var terrain = new VoxelData(MoonRadius);
            var material = terrain.MaterialAt(Deep);
            // Cells of other materials in reach (the test sphere may have none down here) must all stay.
            var others = new List<Vector3Int>();
            for (int x = -3; x <= 3; x++) for (int y = -3; y <= 3; y++) for (int z = -3; z <= 3; z++)
            {
                var cell = Deep + new Vector3Int(x, y, z);
                var at = terrain.MaterialAt(cell);
                if (at != MaterialId.None && at != material) others.Add(cell);
            }
            var cut = new ContinuousCut();
            var sorted = new HarvestInventory(1000 * Unit);
            Hold(cut, terrain, sorted, open, Deep, 1000, .1f, removed, MaterialId.Gold);
            Assert.AreEqual(ContinuousState.NoTarget, cut.State);
            Assert.AreEqual(0, removed.Count);
            Hold(cut, terrain, sorted, open, Deep, 1000, .1f, removed, material);
            Assert.Greater(removed.Count, 0);
            Assert.AreEqual(removed.Count * Unit, sorted.AmountOf(material), "only the aimed material in the pack");
            foreach (var cell in others) Assert.IsTrue(terrain.IsSolid(cell), cell + " stays");
            // Side guide: nothing below the floor radius (foot height) is cut.
            Assert.AreEqual(2, HandToolCatalog.Options(MiningTool.TwinRotorDrill, 3));
            removed.Clear();
            var guided = new VoxelData(MoonRadius);
            float floor = AlienToolRules.Centre(Deep).magnitude;
            var rotor = new ContinuousCut();
            for (int f = 0; f < 5; f++) Hold(rotor, guided, new HarvestInventory(1000 * Unit), open, Deep, 1000, .1f, removed, floor: floor);
            Assert.Greater(removed.Count, 0);
            foreach (var cell in removed) Assert.GreaterOrEqual(AlienToolRules.Centre(cell).magnitude, floor - 1e-3f, cell.ToString());
            Assert.IsTrue(guided.IsSolid(Deep + Vector3Int.down), "the floor stays");
        }
    }
}
