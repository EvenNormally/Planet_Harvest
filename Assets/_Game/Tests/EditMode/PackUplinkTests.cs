using System;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    /// <summary>Backpack uplink: budget per tick, order, partial acceptance, booking only through Load, clock.</summary>
    public class PackUplinkTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static HarvestInventory Pack(params (MaterialId material, long cubicMetres)[] contents)
        {
            var pack = new HarvestInventory(10000 * Unit);
            foreach (var (material, cubicMetres) in contents) Assert.IsTrue(pack.TryAdd(material, cubicMetres * Unit));
            return pack;
        }

        /// <summary>Every cm³ that was in play: backpack, containers, cabin load on the way up, orbit.</summary>
        private static long Total(HarvestInventory pack, EarthFreight freight) =>
            pack.Amount + freight.AtDock + freight.CabinLoad + freight.TotalDelivered;

        [Test]
        public void StagesHaveTheirRatesAndBudgets()
        {
            float[] rates = { 0, .5f, 2, 5, 12.5f, 40 };
            long[] budgets = { 0, Unit / 8, Unit / 2, 5 * Unit / 4, 25 * Unit / 8, 10 * Unit };
            for (int level = 0; level <= PackUplink.MaxLevel; level++)
            {
                Assert.AreEqual(rates[level], PackUplink.RateCubicMetresPerSecond(level), 1e-6f, $"U{level}");
                Assert.AreEqual(budgets[level], PackUplink.BudgetPerTick(level), $"U{level}");
                Assert.AreEqual((long)Math.Round(rates[level] * PackUplink.TickSeconds * Unit), PackUplink.BudgetPerTick(level));
            }
            Assert.AreEqual(0, PackUplink.BudgetPerTick(-1));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void MovesExactlyTheBudgetPerTick(int level)
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 50));
            long budget = PackUplink.BudgetPerTick(level);
            var result = PackUplink.Step(pack, freight, budget, PackUplink.CreateScratch());
            Assert.AreEqual(budget, result.Moved);
            Assert.AreEqual(50 * Unit - budget, pack.AmountOf(MaterialId.Soil));
            Assert.AreEqual(budget, freight.Container(MaterialId.Soil).Amount);
            Assert.AreEqual(MaterialId.None, result.Blocked);
            Assert.IsFalse(result.NothingDeliverable);
        }

        [Test]
        public void PartialAcceptanceLeavesRestInPack()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            freight.SetAutoShip(MaterialId.IronOre, false);
            var pack = Pack((MaterialId.IronOre, 6));
            var result = PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(5), PackUplink.CreateScratch());
            Assert.AreEqual(4 * Unit, result.Moved, "the iron container takes 4 m³");
            Assert.AreEqual(2 * Unit, pack.AmountOf(MaterialId.IronOre), "the rest stays in the backpack");
            Assert.AreEqual(4 * Unit, freight.Container(MaterialId.IronOre).Amount);
            Assert.AreEqual(MaterialId.IronOre, result.Blocked);
            Assert.AreEqual(UplinkStatus.Backlog, PackUplink.Status(pack, freight, 5));
        }

        [Test]
        public void BlockedMaterialDoesNotStallOthers()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            freight.SetAutoShip(MaterialId.IronOre, false);
            var scratch = PackUplink.CreateScratch();
            var pack = Pack((MaterialId.IronOre, 6));
            PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(5), scratch);
            Assert.AreEqual(0, freight.Container(MaterialId.IronOre).Free, "iron is blocked");
            Assert.IsTrue(pack.TryAdd(MaterialId.CopperOre, 2 * Unit));
            var result = PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(3), scratch);
            Assert.AreEqual(PackUplink.BudgetPerTick(3), result.Moved, "copper flows past the full iron container");
            Assert.AreEqual(PackUplink.BudgetPerTick(3), freight.Container(MaterialId.CopperOre).Amount);
            Assert.AreEqual(2 * Unit, pack.AmountOf(MaterialId.IronOre));
            Assert.AreEqual(MaterialId.IronOre, result.Blocked);
        }

        [Test]
        public void ContractMaterialsGoFirst()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.Soil, 20);
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            Assert.AreEqual("tragwerk", freight.Contracts.Current.Id, "iron and stone are wanted now");
            var scratch = PackUplink.CreateScratch();
            var pack = Pack((MaterialId.Soil, 3), (MaterialId.CopperOre, 3), (MaterialId.IronOre, 3));
            long budget = PackUplink.BudgetPerTick(2);
            Assert.AreEqual(budget, PackUplink.Step(pack, freight, budget, scratch).Moved);
            Assert.AreEqual(budget, freight.Container(MaterialId.IronOre).Amount, "the contract material goes first");
            Assert.AreEqual(0, freight.Container(MaterialId.Soil).Amount, "program order only after the contract");
            Assert.AreEqual(0, freight.Container(MaterialId.CopperOre).Amount);

            // Requirement order (iron, stone) before program order (soil, …).
            var second = Pack((MaterialId.Soil, 3), (MaterialId.Stone, 3));
            Assert.IsTrue(second.TryAdd(MaterialId.IronOre, Unit / 4));
            Assert.AreEqual(budget, PackUplink.Step(second, freight, budget, scratch).Moved);
            Assert.AreEqual(budget + Unit / 4, freight.Container(MaterialId.IronOre).Amount);
            Assert.AreEqual(budget - Unit / 4, freight.Container(MaterialId.Stone).Amount);
            Assert.AreEqual(0, freight.Container(MaterialId.Soil).Amount);
        }

        [Test]
        public void MaterialsOutsideTheProgramNeverMove()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Gold, 5));
            var result = PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(5), PackUplink.CreateScratch());
            Assert.AreEqual(0, result.Moved);
            Assert.IsTrue(result.NothingDeliverable);
            Assert.AreEqual(5 * Unit, pack.AmountOf(MaterialId.Gold));
            Assert.AreEqual(UplinkStatus.NothingDeliverable, PackUplink.Status(pack, freight, 1));
            Assert.AreEqual(UplinkStatus.Off, PackUplink.Status(pack, freight, 0));
        }

        [Test]
        public void NeverCreditsOrRecordsDeliveries()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 20), (MaterialId.Stone, 12));
            var scratch = PackUplink.CreateScratch();
            for (int tick = 0; tick < 200 && pack.Amount > 0; tick++)
            {
                PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(3), scratch);
                Assert.AreEqual(0, freight.Credits, "no credits before a cabin arrives");
                Assert.AreEqual(0, freight.TotalDelivered, "no delivery before a cabin arrives");
                Assert.AreEqual(0, freight.Contracts.CurrentProgress);
                Assert.AreEqual(0, freight.CompletedContracts);
            }
            Assert.AreEqual(0, pack.Amount);
            freight.Advance(200);
            // The same as the hopper path: 20 soil × 1 + 12 stone × 2.5 + landing bonus 10.
            var hopper = new EarthFreight(TestFreight.Act1());
            hopper.Unload(Pack((MaterialId.Soil, 20), (MaterialId.Stone, 12)));
            hopper.Advance(200);
            Assert.AreEqual(60, freight.Credits);
            Assert.AreEqual(hopper.Credits, freight.Credits);
            Assert.AreEqual(hopper.TotalDelivered, freight.TotalDelivered);
            Assert.AreEqual(1, freight.CompletedContracts);
        }

        [Test]
        public void AndManualUnloadConserveVolume()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 15), (MaterialId.Stone, 20), (MaterialId.IronOre, 3), (MaterialId.CopperOre, 2),
                (MaterialId.Gold, 1));
            var scratch = PackUplink.CreateScratch();
            long total = Total(pack, freight);
            for (int round = 0; round < 6; round++)
            {
                PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(3), scratch);
                Assert.AreEqual(total, Total(pack, freight), $"tick {round}");
                freight.Unload(pack);
                Assert.AreEqual(total, Total(pack, freight), $"unload {round}");
                PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(4), scratch);
                Assert.AreEqual(total, Total(pack, freight), $"second tick {round}");
                freight.Advance(1.7f);
                Assert.AreEqual(total, Total(pack, freight), $"cabin {round}");
                Assert.IsTrue(pack.TryAdd(MaterialId.Stone, 3 * Unit));
                total += 3 * Unit;
            }
            Assert.AreEqual(Unit, pack.AmountOf(MaterialId.Gold), "never moved, never lost");
        }

        [Test]
        public void ContractBonusPaidOnceWithMixedDelivery()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.AreEqual(0, freight.Unload(Pack((MaterialId.Soil, 10))).Left);
            var pack = Pack((MaterialId.Soil, 10), (MaterialId.Stone, 12));
            var scratch = PackUplink.CreateScratch();
            for (int tick = 0; tick < 100 && pack.Amount > 0; tick++) PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(2), scratch);
            freight.Advance(200);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(1, freight.Contracts.Rewarded);
            Assert.AreEqual(20 + 30 + 10, freight.Credits, "volume credits plus the landing bonus once");
            // Later deliveries over the uplink pay volume credits, never the bonus again.
            var more = Pack((MaterialId.Soil, 1));
            PackUplink.Step(more, freight, PackUplink.BudgetPerTick(5), scratch);
            Assert.IsTrue(freight.Ship(MaterialId.Soil));
            freight.Advance(200);
            Assert.AreEqual(61, freight.Credits);
            Assert.AreEqual(1, freight.Contracts.Rewarded);
        }

        [Test]
        public void RespectsLogisticsTierCapacity()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Stone, 200));
            var scratch = PackUplink.CreateScratch();
            var stone = freight.Container(MaterialId.Stone);
            long budget = PackUplink.BudgetPerTick(5);
            for (int tick = 0; tick < 80; tick++)
            {
                var result = PackUplink.Step(pack, freight, budget, scratch);
                Assert.LessOrEqual(result.Moved, budget);
                Assert.LessOrEqual(stone.Amount, stone.Capacity);
                Assert.AreEqual(LogisticsTiers.Capacity(freight.Program.Material(MaterialId.Stone), freight.CompletedContracts),
                    stone.Capacity, "the container follows the logistics tier");
                freight.Advance(PackUplink.TickSeconds);
            }
            Assert.Greater(freight.TotalDelivered, 0);
        }

        [Test]
        public void ShipsContractRemainder()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.Soil, 18);
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            Assert.AreEqual(2 * Unit, freight.NeededForContract(MaterialId.Soil));
            Assert.AreEqual(MaterialId.None, PackUplink.ContractRemainderReady(freight));
            var pack = Pack((MaterialId.Soil, 5));
            var scratch = PackUplink.CreateScratch();
            for (int tick = 0; tick < 3; tick++) PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(2), scratch);
            Assert.AreEqual(3 * Unit / 2, freight.Container(MaterialId.Soil).Amount);
            Assert.AreEqual(MaterialId.None, PackUplink.ContractRemainderReady(freight), "1.5 m³ do not cover the 2 m³ rest");
            PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(2), scratch);
            Assert.AreEqual(MaterialId.Soil, PackUplink.ContractRemainderReady(freight), "the partial container covers the rest");
            Assert.IsTrue(freight.Ship(MaterialId.Soil));
            Assert.AreEqual(MaterialId.None, PackUplink.ContractRemainderReady(freight), "never queued twice");
            freight.Advance(200);
            Assert.AreEqual(1, freight.CompletedContracts);

            // A manually shipped container stays with the player.
            var manual = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(manual, MaterialId.Soil, 18);
            TestFreight.Deliver(manual, MaterialId.Stone, 12);
            manual.SetAutoShip(MaterialId.Soil, false);
            PackUplink.Step(Pack((MaterialId.Soil, 3)), manual, 3 * Unit, scratch);
            Assert.AreEqual(MaterialId.None, PackUplink.ContractRemainderReady(manual));
        }

        [Test]
        public void DriverShipsTheContractRemainderOnce()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.Soil, 18);
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            var pack = Pack((MaterialId.Soil, 2));
            var driver = new PackUplinkDriver();
            var shipped = 0;
            for (int frame = 0; frame < 40; frame++)
            {
                driver.Tick(PackUplink.TickSeconds, true, 3, pack, freight);
                if (driver.LastShipped == MaterialId.Soil) shipped++;
            }
            Assert.AreEqual(1, shipped);
            freight.Advance(200);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(2 * Unit, driver.TotalMoved);
        }

        [Test]
        public void DriverPausesOffThePlanetAndStopsAtStageZero()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 10));
            var driver = new PackUplinkDriver();
            Assert.AreEqual(UplinkStatus.Paused, driver.Tick(.2f, false, 1, pack, freight));
            Assert.AreEqual(UplinkStatus.Off, driver.Tick(.2f, true, 0, pack, freight));
            Assert.AreEqual(UplinkStatus.Conveying, driver.Tick(.2f, true, 1, pack, freight));
            Assert.AreEqual(0, driver.LastMoved, "no time carried over from the pause");
            driver.Tick(.05f, true, 1, pack, freight);
            Assert.AreEqual(PackUplink.BudgetPerTick(1), driver.LastMoved);
            Assert.AreEqual(10 * Unit - PackUplink.BudgetPerTick(1), pack.Amount);
        }

        [Test]
        public void UplinkClock_FrameRateIndependent()
        {
            int Run(Func<int, float> frameTime, int frames)
            {
                var clock = new UplinkClock();
                int ticks = 0;
                for (int i = 0; i < frames; i++)
                {
                    int now = clock.Ticks(frameTime(i));
                    Assert.LessOrEqual(now, PackUplink.MaxTicksPerCall);
                    ticks += now;
                }
                return ticks;
            }
            float[] pattern = { .01f, .05f, .02f, .12f };
            int at30 = Run(_ => 1f / 30, 300);
            int at144 = Run(_ => 1f / 144, 1440);
            int varying = Run(i => pattern[i % pattern.Length], 200); // 50 × 0.2 s
            Assert.AreEqual(40, at30);
            Assert.AreEqual(40, at144);
            Assert.AreEqual(40, varying);
        }

        [Test]
        public void UplinkClock_ResetPreventsBurst()
        {
            var clock = new UplinkClock();
            Assert.AreEqual(0, clock.Ticks(.2f));
            clock.Reset();
            Assert.AreEqual(0, clock.Ticks(.1f), "the time before the reset is gone");
            Assert.AreEqual(1, clock.Ticks(.15f));
            Assert.AreEqual(PackUplink.MaxTicksPerCall, clock.Ticks(5), "a hitch gives at most four ticks");
            Assert.AreEqual(0, clock.Ticks(.01f), "the excess of the hitch is dropped");
            Assert.AreEqual(0, clock.Ticks(0));
            Assert.AreEqual(0, clock.Ticks(float.NaN));
        }

        [Test]
        public void StepAllocatesNothing()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 500), (MaterialId.Stone, 500), (MaterialId.IronOre, 50), (MaterialId.Gold, 5));
            var scratch = PackUplink.CreateScratch();
            var clock = new UplinkClock();
            long budget = PackUplink.BudgetPerTick(1);
            // Warm-up: comparers, JIT, first queue use.
            for (int i = 0; i < 4; i++)
            {
                PackUplink.Step(pack, freight, budget, scratch);
                PackUplink.Status(pack, freight, 1);
                PackUplink.ContractRemainderReady(freight);
                clock.Ticks(.25f);
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            long moved = 0;
            for (int i = 0; i < 100; i++)
            {
                moved += PackUplink.Step(pack, freight, budget, scratch).Moved;
                PackUplink.Status(pack, freight, 1);
                PackUplink.ContractRemainderReady(freight);
                clock.Ticks(.25f);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(100 * budget, moved, "the measured ticks moved material");
            Assert.AreEqual(0, allocated, "bytes allocated by 100 uplink ticks");
        }
    }
}
