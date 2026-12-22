using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Tests
{
    /// <summary>Running material balance: names the pool in which a loss or a doubled booking happened.</summary>
    public class LiveLedgerTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private readonly long[,] pools = new long[HarvestInventory.MaterialSlots, LiveLedger.Pools];
        private readonly long[] mined = new long[HarvestInventory.MaterialSlots];
        private readonly List<LiveLedger.Drift> drifts = new List<LiveLedger.Drift>();

        [SetUp]
        public void Clear()
        {
            System.Array.Clear(pools, 0, pools.Length);
            System.Array.Clear(mined, 0, mined.Length);
            drifts.Clear();
        }

        private int Check(LiveLedger ledger) => ledger.Check((m, p) => pools[(int)m, (int)p], m => mined[(int)m], drifts);

        [Test]
        public void MovingMaterialBetweenPoolsIsNoDrift()
        {
            var ledger = new LiveLedger();
            pools[(int)MaterialId.Stone, (int)BalancePool.Robots] = 10 * Unit;
            mined[(int)MaterialId.Stone] = 10 * Unit;
            Assert.AreEqual(0, Check(ledger));
            pools[(int)MaterialId.Stone, (int)BalancePool.Robots] = 4 * Unit;
            pools[(int)MaterialId.Stone, (int)BalancePool.Beams] = 6 * Unit;
            Assert.AreEqual(0, Check(ledger));
            mined[(int)MaterialId.Stone] += Unit;
            pools[(int)MaterialId.Stone, (int)BalancePool.Backpacks] = Unit;
            Assert.AreEqual(0, Check(ledger), "mined and booked once");
        }

        [Test]
        public void ALossNamesTheChangedPoolsOnce()
        {
            var ledger = new LiveLedger();
            pools[(int)MaterialId.IronOre, (int)BalancePool.Beams] = 5 * Unit;
            mined[(int)MaterialId.IronOre] = 5 * Unit;
            Check(ledger);
            pools[(int)MaterialId.IronOre, (int)BalancePool.Beams] = 2 * Unit;
            pools[(int)MaterialId.IronOre, (int)BalancePool.Buildings] = Unit;
            Assert.AreEqual(1, Check(ledger));
            Assert.AreEqual(MaterialId.IronOre, drifts[0].Material);
            Assert.AreEqual(-2 * Unit, drifts[0].Volume);
            Assert.AreEqual("Beams -3, Buildings +1", drifts[0].Changes);
            Assert.AreEqual(0, Check(ledger), "reported once, then the new baseline");
        }

        [Test]
        public void AStandingDifferenceAtTheStartIsTheBaseline()
        {
            var ledger = new LiveLedger();
            pools[(int)MaterialId.Soil, (int)BalancePool.Backpacks] = 7 * Unit;
            Assert.AreEqual(0, Check(ledger));
            pools[(int)MaterialId.Soil, (int)BalancePool.Backpacks] = 9 * Unit;
            Assert.AreEqual(1, Check(ledger));
            ledger.Restart();
            pools[(int)MaterialId.Soil, (int)BalancePool.Backpacks] = 20 * Unit;
            Assert.AreEqual(0, Check(ledger));
        }

        [Test]
        public void GroundThatVanishedWithoutABookingIsNamed()
        {
            var ledger = new LiveLedger();
            Check(ledger);
            mined[(int)MaterialId.Stone] = Unit;
            Assert.AreEqual(1, Check(ledger));
            Assert.AreEqual(-Unit, drifts[0].Volume);
            Assert.AreEqual("ground", drifts[0].Changes);
        }
    }
}
