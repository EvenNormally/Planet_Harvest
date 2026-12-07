using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Pure helpers of the building registry (plan §4, §8): support watch over voxel chunks, the robot taker collection,
    /// the buffer store as a chain source, replica content updates of the ledger and the status lamp rule.
    /// </summary>
    public class BuildingRegistryTests
    {
        private const long Unit = BuildingFixture.Unit;

        private static BuildingSnapshot Entry(int id, BuildingKind kind, int x, int y)
        {
            var entry = new BuildingSnapshot { id = id, kind = (int)kind, address = new GridAddress(0, new Vector2Int(x, y), 0), foot = -.25f };
            if (kind == BuildingKind.Buffer) entry.content = new long[HarvestInventory.MaterialSlots];
            return entry;
        }

        /// <summary>A buffer (id 1) with 30 m³ stone and 5 m³ iron ore, and a sorter (id 2).</summary>
        private static BuildingsSnapshot Layout()
        {
            var buffer = Entry(1, BuildingKind.Buffer, 4, 4);
            buffer.content[(int)MaterialId.Stone] = 30 * Unit;
            buffer.content[(int)MaterialId.IronOre] = 5 * Unit;
            return new BuildingsSnapshot { nextId = 3, buildings = new[] { buffer, Entry(2, BuildingKind.Sorter, -6, 4) } };
        }

        private static BuildingLedger Ledger(BuildingsSnapshot state)
        {
            var ledger = new BuildingLedger();
            ledger.Restore(state, BuildingFixture.Sites().Capture(), BuildingFixture.Program());
            return ledger;
        }

        // ------------------------------------------------------------------ support watch

        [Test]
        public void SupportWatchMarksOnlyBuildingsOverTheMinedChunkOnce()
        {
            var watch = new SupportWatch();
            watch.Track(1, new Vector3Int(0, 0, 0), new Vector3Int(1, 1, 0));
            watch.Track(2, new Vector3Int(1, 1, 0), new Vector3Int(2, 2, 0));
            Assert.AreEqual(2, watch.Count);
            Assert.AreEqual(7, watch.ChunkCount, "4 + 4 chunks, one shared");
            Assert.IsTrue(watch.Watches(new Vector3Int(2, 2, 0)));
            Assert.IsFalse(watch.Watches(new Vector3Int(5, 5, 5)));

            Assert.IsFalse(watch.Touch(new Vector3Int(5, 5, 5)), "a chunk under no building");
            Assert.IsFalse(watch.TryNext(out _));

            Assert.IsTrue(watch.Touch(new Vector3Int(0, 1, 0)));
            Assert.IsTrue(watch.Touch(new Vector3Int(0, 0, 0)), "same building again");
            Assert.AreEqual(1, watch.PendingCount, "marked once until checked");
            Assert.IsTrue(watch.TryNext(out int id));
            Assert.AreEqual(1, id);
            Assert.IsFalse(watch.TryNext(out _));

            Assert.IsTrue(watch.Touch(new Vector3Int(1, 1, 0)), "the shared chunk marks both");
            Assert.IsTrue(watch.TryNext(out id));
            Assert.AreEqual(1, id);
            Assert.IsTrue(watch.TryNext(out id));
            Assert.AreEqual(2, id);

            watch.MarkAll();
            watch.MarkAll();
            Assert.AreEqual(2, watch.PendingCount, "every building once");

            watch.Clear();
            Assert.AreEqual(0, watch.Count);
            Assert.AreEqual(0, watch.ChunkCount);
            Assert.IsFalse(watch.TryNext(out _));
        }

        [Test]
        public void SupportWatchClampsHugeBoxesAndEncapsulatesKeys()
        {
            var watch = new SupportWatch();
            watch.Track(1, new Vector3Int(100, 100, 100), new Vector3Int(-100, -100, -100));
            int span = SupportWatch.MaxChunkSpan;
            Assert.AreEqual(span * span * span, watch.ChunkCount, "a broken pose cannot flood the chunk set");

            Vector3Int min = default, max = default;
            bool empty = true;
            SupportWatch.Encapsulate(ref min, ref max, ref empty, new Vector3Int(3, -2, 5));
            Assert.IsFalse(empty);
            Assert.AreEqual(new Vector3Int(3, -2, 5), min);
            Assert.AreEqual(new Vector3Int(3, -2, 5), max);
            SupportWatch.Encapsulate(ref min, ref max, ref empty, new Vector3Int(-1, 4, 5));
            Assert.AreEqual(new Vector3Int(-1, -2, 5), min);
            Assert.AreEqual(new Vector3Int(3, 4, 5), max);
        }

        // ------------------------------------------------------------------ robot takers

        private sealed class CountingTaker : IRobotTaker
        {
            public readonly MaterialId Accepts;
            public int Fed;
            public CountingTaker(MaterialId accepts) => Accepts = accepts;
            public bool Takes(MaterialId material, in RobotReach reach) => material == Accepts;

            public bool TryNearest(in RobotReach reach, out Vector3 world)
            {
                world = Vector3.one * (int)Accepts;
                return true;
            }

            public long Feed(HarvestInventory source, in RobotReach reach)
            {
                Fed++;
                var into = new HarvestInventory(1000 * Unit);
                return source.TransferTo(into, Accepts);
            }
        }

        [Test]
        public void RobotTakersAskEveryTakerInOrderUntilTheSourceIsEmpty()
        {
            var takers = new RobotTakers();
            var stone = new CountingTaker(MaterialId.Stone);
            var soil = new CountingTaker(MaterialId.Soil);
            takers.Add(stone);
            takers.Add(stone);
            takers.Add(null);
            takers.Add(takers);
            takers.Add(soil);
            Assert.AreEqual(2, takers.Count, "repeats, null and itself are ignored");

            var here = new RobotReach(Vector3.zero, 5);
            Assert.IsTrue(takers.Takes(MaterialId.Soil, in here));
            Assert.IsFalse(takers.Takes(MaterialId.IronOre, in here));
            Assert.IsTrue(takers.TryNearest(in here, out var nearest));
            Assert.AreEqual(Vector3.one * (int)MaterialId.Stone, nearest, "the first taker in reach");

            var hopper = new HarvestInventory(100 * Unit);
            Assert.IsTrue(hopper.TryAdd(MaterialId.Stone, 3 * Unit));
            Assert.IsTrue(hopper.TryAdd(MaterialId.Soil, 2 * Unit));
            Assert.AreEqual(5 * Unit, takers.Feed(hopper, in here));
            Assert.AreEqual(0, hopper.Amount);

            Assert.IsTrue(hopper.TryAdd(MaterialId.Stone, Unit));
            Assert.AreEqual(Unit, takers.Feed(hopper, in here));
            Assert.AreEqual(2, stone.Fed);
            Assert.AreEqual(1, soil.Fed, "an empty source is not offered to the next taker");
            Assert.AreEqual(0, takers.Feed(null, in here));

            Assert.IsTrue(takers.Remove(stone));
            Assert.IsFalse(takers.Takes(MaterialId.Stone, in here));
        }

        // ------------------------------------------------------------------ buffer store as a chain source

        [Test]
        public void BufferSourceFeedsHoppersOnlyWhileItWorks()
        {
            var ledger = Ledger(Layout());
            var source = new BufferSource(ledger, 1, BuildingFixture.Program()) { OutletPosition = new Vector3(1, 2, 3) };
            Assert.AreEqual(1, source.SourceId);
            Assert.AreEqual(BufferRules.IntakeRadius, source.SupplyRange);
            Assert.AreEqual(new Vector3(1, 2, 3), source.OutletPosition);
            Assert.IsTrue(source.Available);
            Assert.IsTrue(source.Holds(MaterialId.Stone));
            Assert.IsFalse(source.Holds(MaterialId.Soil), "nothing of it stored");

            var hopper = new HarvestInventory(10 * Unit);
            Assert.AreEqual(10 * Unit, source.Supply(hopper, MaterialId.Stone, long.MaxValue), "what fits");
            Assert.AreEqual(20 * Unit, ledger.Find(1).Content.AmountOf(MaterialId.Stone));
            Assert.AreEqual(10 * Unit, hopper.AmountOf(MaterialId.Stone), "moved, never copied");
            Assert.AreEqual(2 * Unit, source.Supply(new HarvestInventory(10 * Unit), MaterialId.Stone, 2 * Unit), "no more than the target has room for");

            Assert.IsTrue(ledger.SetSwitchedOff(1, true));
            Assert.IsFalse(source.Available, "paused stores feed nothing");
            Assert.AreEqual(0, source.Supply(new HarvestInventory(10 * Unit), MaterialId.Stone, long.MaxValue));
            Assert.IsTrue(ledger.SetSwitchedOff(1, false));
            Assert.IsTrue(source.Available);

            var sorter = new BufferSource(ledger, 2, BuildingFixture.Program());
            Assert.IsNull(sorter.Current, "only buffer stores are sources");
            Assert.IsFalse(sorter.Available);

            ledger.Restore(new BuildingsSnapshot { nextId = 3 }, BuildingFixture.Sites().Capture(), BuildingFixture.Program());
            Assert.IsNull(source.Current, "gone with its building");
            Assert.AreEqual(0, source.Supply(new HarvestInventory(10 * Unit), MaterialId.IronOre, long.MaxValue));
        }

        // ------------------------------------------------------------------ replica updates

        [Test]
        public void ContentUpdatesKeepTheLayoutAndItsRevision()
        {
            var ledger = Ledger(Layout());
            int revision = ledger.Revision;
            var update = Layout();
            update.buildings[0].content[(int)MaterialId.Stone] = 12 * Unit;
            update.buildings[0].content[(int)MaterialId.Soil] = 3 * Unit;
            Assert.IsTrue(ledger.SameLayout(update));
            Assert.IsTrue(ledger.RestoreContent(update));
            Assert.AreEqual(revision, ledger.Revision, "no layout change: the scene keeps its objects");
            var content = ledger.Find(1).Content;
            Assert.AreEqual(12 * Unit, content.AmountOf(MaterialId.Stone));
            Assert.AreEqual(3 * Unit, content.AmountOf(MaterialId.Soil));
            Assert.AreEqual(5 * Unit, content.AmountOf(MaterialId.IronOre));

            var moved = Layout();
            moved.buildings[1].address = new GridAddress(0, new Vector2Int(-8, 4), 0);
            Assert.IsFalse(ledger.SameLayout(moved));
            Assert.IsFalse(ledger.RestoreContent(moved), "a layout change needs the full restore");
            Assert.AreEqual(12 * Unit, ledger.Find(1).Content.AmountOf(MaterialId.Stone), "nothing changed");

            var upgraded = Layout();
            upgraded.buildings[0].level = 1;
            Assert.IsFalse(ledger.SameLayout(upgraded));
            var fewer = new BuildingsSnapshot { nextId = 3, buildings = new[] { Layout().buildings[0] } };
            Assert.IsFalse(ledger.SameLayout(fewer));
            Assert.IsFalse(ledger.SameLayout(null));
        }

        // ------------------------------------------------------------------ status lamp

        [Test]
        public void LampShowsWorkRiskAndStop()
        {
            var ledger = Ledger(Layout());
            var buffer = ledger.Find(1);
            var sorter = ledger.Find(2);
            Assert.AreEqual(BuildingLamp.Works, BuildingRegistry.LampOf(buffer));
            Assert.AreEqual(BuildingLamp.AtRisk, BuildingRegistry.LampOf(sorter), "a sorter without a coupled reserve port");
            Assert.IsTrue(ledger.SetLink(2, 13));
            Assert.AreEqual(BuildingLamp.Works, BuildingRegistry.LampOf(sorter));
            Assert.IsTrue(ledger.SetMoving(1, true));
            Assert.AreEqual(BuildingLamp.Stopped, BuildingRegistry.LampOf(buffer), "being moved = paused");
            Assert.IsTrue(ledger.SetMoving(1, false));
            Assert.IsTrue(ledger.SetSwitchedOff(1, true));
            Assert.AreEqual(BuildingLamp.Stopped, BuildingRegistry.LampOf(buffer));
            Assert.AreEqual(BuildingLamp.Stopped, BuildingRegistry.LampOf(null));
            Assert.AreEqual(new Color(.95f, .22f, .2f), BuildingModels.LampColor(BuildingLamp.Stopped));
            Assert.AreEqual("Gebäude:workshop", BuildingModels.ObjectName(BuildingCatalog.Get(BuildingKind.Workshop)), "test contract name");
        }
    }
}
