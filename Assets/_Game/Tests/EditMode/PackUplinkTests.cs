using System;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    /// <summary>Backpack uplink: budget per tick, stage material first, sale of the rest (it never backs up), clock.</summary>
    public class PackUplinkTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static HarvestInventory Pack(params (MaterialId material, long cubicMetres)[] contents)
        {
            var pack = new HarvestInventory(10000 * Unit);
            foreach (var (material, cubicMetres) in contents) Assert.IsTrue(pack.TryAdd(material, cubicMetres * Unit));
            return pack;
        }

        /// <summary>Every cm³ that was in play: backpack, stage containers, loader arm, barrel, orbit.</summary>
        private static long Total(HarvestInventory pack, EarthFreight freight) => pack.Amount + TestFreight.Booked(freight);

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
            long budget = PackUplink.BudgetPerTick(level); // at most 10 m³, the soil container holds 20
            var result = PackUplink.Step(pack, freight, budget, PackUplink.CreateScratch());
            Assert.AreEqual(budget, result.Moved);
            Assert.AreEqual(50 * Unit - budget, pack.AmountOf(MaterialId.Soil));
            Assert.AreEqual(budget, freight.StageLoad(MaterialId.Soil));
            Assert.AreEqual(MaterialId.None, result.Blocked);
            Assert.IsFalse(result.NothingDeliverable);
        }

        [Test]
        public void NeverBacksUpWhatTheStageDoesNotTakeIsSold()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var scratch = PackUplink.CreateScratch();
            var pack = Pack((MaterialId.Stone, 24), (MaterialId.IronOre, 6));
            long budget = PackUplink.BudgetPerTick(5);
            for (int tick = 0; tick < 3; tick++)
            {
                Assert.AreEqual(UplinkStatus.Conveying, PackUplink.Status(pack, freight, 5), $"tick {tick}");
                var result = PackUplink.Step(pack, freight, budget, scratch);
                Assert.AreEqual(budget, result.Moved, $"tick {tick}: the full budget, whatever the stage needs");
                Assert.AreEqual(MaterialId.None, result.Blocked, $"tick {tick}");
            }
            Assert.AreEqual(0, pack.Amount);
            Assert.AreEqual(12 * Unit, freight.CabinLoad, "the stage's stone hangs on the arm");
            Assert.AreEqual(18 * Unit, freight.SoldVolume, "12 m³ surplus stone and 6 m³ iron");
            Assert.AreEqual(30 + 67, freight.Credits, "sales pay at once");
        }

        [Test]
        public void SurplusOfOneMaterialDoesNotStallTheStageContainers()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.Soil, 20);
            var pack = Pack((MaterialId.Soil, 6), (MaterialId.Stone, 2));
            var result = PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(4), PackUplink.CreateScratch());
            Assert.AreEqual(PackUplink.BudgetPerTick(4), result.Moved);
            Assert.AreEqual(2 * Unit, freight.StageLoad(MaterialId.Stone), "stone goes into its container before any soil is sold");
            Assert.AreEqual(PackUplink.BudgetPerTick(4) - 2 * Unit, freight.SoldVolume, "the rest of the budget sells soil");
            Assert.AreEqual(1, freight.Credits);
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
            Assert.AreEqual(budget, freight.StageLoad(MaterialId.IronOre), "the stage material goes first");
            Assert.AreEqual(0, freight.SoldVolume, "nothing is sold while the stage takes the whole budget");
            Assert.AreEqual(3 * Unit, pack.AmountOf(MaterialId.Soil));
            Assert.AreEqual(3 * Unit, pack.AmountOf(MaterialId.CopperOre));

            // Requirement order (iron, stone) before program order (soil, …).
            var second = Pack((MaterialId.Soil, 3), (MaterialId.Stone, 3));
            Assert.IsTrue(second.TryAdd(MaterialId.IronOre, Unit / 4));
            Assert.AreEqual(budget, PackUplink.Step(second, freight, budget, scratch).Moved);
            Assert.AreEqual(budget + Unit / 4, freight.StageLoad(MaterialId.IronOre));
            Assert.AreEqual(budget - Unit / 4, freight.StageLoad(MaterialId.Stone));
            Assert.AreEqual(0, freight.SoldVolume);

            // Only what the stage does not ask for is left: sold in program order (soil before copper).
            var rest = Pack((MaterialId.CopperOre, 3), (MaterialId.Soil, 3));
            Assert.AreEqual(4 * Unit, PackUplink.Step(rest, freight, 4 * Unit, scratch).Moved);
            Assert.AreEqual(0, rest.AmountOf(MaterialId.Soil));
            Assert.AreEqual(2 * Unit, rest.AmountOf(MaterialId.CopperOre));
            Assert.AreEqual(4 * Unit, freight.SoldVolume);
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
        public void StageMaterialPaysOnlyWithTheShotLikeAtTheHopper()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 20), (MaterialId.Stone, 12));
            var scratch = PackUplink.CreateScratch();
            for (int tick = 0; tick < 200 && pack.Amount > 0; tick++)
            {
                PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(3), scratch);
                Assert.AreEqual(0, freight.Credits, "no credits before the shot arrives");
                Assert.AreEqual(0, freight.TotalDelivered, "no delivery before the shot arrives");
                Assert.AreEqual(32 * Unit - pack.Amount, freight.StageProgressTotal, "but the stage fills up");
                Assert.AreEqual(0, freight.CompletedContracts);
            }
            Assert.AreEqual(0, pack.Amount);
            TestFreight.Settle(freight);
            // The same as the hopper path: 20 soil × 1 + 12 stone × 2.5 + landing bonus 10.
            var hopper = new EarthFreight(TestFreight.Act1());
            hopper.Unload(Pack((MaterialId.Soil, 20), (MaterialId.Stone, 12)));
            TestFreight.Settle(hopper);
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
                Assert.AreEqual(total, Total(pack, freight), $"loader {round}");
                Assert.IsTrue(pack.TryAdd(MaterialId.Stone, 3 * Unit));
                total += 3 * Unit;
            }
            Assert.AreEqual(Unit, pack.AmountOf(MaterialId.Gold), "never moved, never lost");
        }

        [Test]
        public void ContractBonusPaidOnceWithMixedDelivery()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.AreEqual(10 * Unit, freight.Unload(Pack((MaterialId.Soil, 10))).Stored);
            var pack = Pack((MaterialId.Soil, 10), (MaterialId.Stone, 12));
            var scratch = PackUplink.CreateScratch();
            for (int tick = 0; tick < 100 && pack.Amount > 0; tick++) PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(2), scratch);
            TestFreight.Settle(freight);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(1, freight.Contracts.Rewarded);
            Assert.AreEqual(20 + 30 + 10, freight.Credits, "volume credits plus the landing bonus once");
            // Later deliveries over the uplink pay volume credits, never the bonus again.
            var more = Pack((MaterialId.Soil, 1));
            PackUplink.Step(more, freight, PackUplink.BudgetPerTick(5), scratch);
            Assert.AreEqual(61, freight.Credits, "sold at once, the second stage needs no soil");
            TestFreight.Settle(freight);
            Assert.AreEqual(61, freight.Credits);
            Assert.AreEqual(1, freight.Contracts.Rewarded);
        }

        [Test]
        public void ALongRunFillsTheStageOnceAndSellsEverythingElse()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Stone, 200));
            var scratch = PackUplink.CreateScratch();
            long budget = PackUplink.BudgetPerTick(5);
            for (int tick = 1; tick <= 80; tick++)
            {
                var result = PackUplink.Step(pack, freight, budget, scratch);
                Assert.AreEqual(tick <= 20 ? budget : 0, result.Moved, $"tick {tick}");
                Assert.LessOrEqual(freight.StageProgress(MaterialId.Stone), 12 * Unit);
                Assert.AreEqual(200 * Unit, Total(pack, freight), $"tick {tick}");
                freight.Advance(PackUplink.TickSeconds);
            }
            Assert.AreEqual(12 * Unit, freight.Chambered(MaterialId.Stone), "one container, whatever the logistics tier");
            Assert.AreEqual(188 * Unit, freight.TotalDelivered);
            Assert.AreEqual(470, freight.Credits, "188 m³ stone at 2.5");
        }

        [Test]
        public void APartlyFilledContainerIsNeverSentUp()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            var scratch = PackUplink.CreateScratch();
            var pack = Pack((MaterialId.Soil, 19));
            for (int tick = 0; tick < 10; tick++) PackUplink.Step(pack, freight, PackUplink.BudgetPerTick(5), scratch);
            Assert.AreEqual(0, pack.Amount);
            freight.Advance(200);
            Assert.AreEqual(19 * Unit, freight.StageLoad(MaterialId.Soil), "the uplink sends no remainder");
            Assert.AreEqual(MaterialId.None, freight.Flying);
            Assert.AreEqual(FireCheck.Loading, freight.CheckFire());
            Assert.AreEqual(0, freight.TotalDelivered);
            PackUplink.Step(Pack((MaterialId.Soil, 3)), freight, PackUplink.BudgetPerTick(5), scratch);
            Assert.AreEqual(MaterialId.Soil, freight.Flying, "the last cubic metre makes it full");
            Assert.AreEqual(2 * Unit, freight.SoldVolume);
            TestFreight.Settle(freight);
            Assert.AreEqual(1, freight.CompletedContracts);
        }

        [Test]
        public void DriverFeedsTheStageButNeverFires()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 22), (MaterialId.Stone, 12));
            var driver = new PackUplinkDriver();
            for (int frame = 0; frame < 400; frame++)
            {
                var status = driver.Tick(PackUplink.TickSeconds, true, 3, pack, freight);
                Assert.AreEqual(pack.Amount > 0 ? UplinkStatus.Conveying : UplinkStatus.NothingDeliverable, status);
                Assert.AreEqual(MaterialId.None, driver.LastBlocked);
                freight.Advance(PackUplink.TickSeconds);
            }
            Assert.AreEqual(34 * Unit, driver.TotalMoved);
            Assert.AreEqual(2, freight.Credits, "2 m³ of surplus soil");
            Assert.AreEqual(FireCheck.Ready, freight.CheckFire(), "loaded, the crew decides about the shot");
            Assert.AreEqual(0, freight.CompletedContracts);
            Assert.AreEqual(0, freight.Arrivals);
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
                clock.Ticks(.25f);
            }
            var probe = AllocationProbe.Begin();
            long moved = 0;
            for (int i = 0; i < 100; i++)
            {
                moved += PackUplink.Step(pack, freight, budget, scratch).Moved;
                PackUplink.Status(pack, freight, 1);
                clock.Ticks(.25f);
            }
            int allocated = AllocationProbe.End(probe);
            Assert.AreEqual(100 * budget, moved, "the measured ticks moved material");
            Assert.AreEqual(0, allocated, "allocations of 100 uplink ticks");
        }
    }
}
