using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Collection drone station (ENTSCHEIDUNGEN.md #306, plan LOGISTIKNETZ §10 and §11.5).</summary>
    public sealed class CollectorRulesTests
    {
        private const long Unit = BuildingFixture.Unit;
        private const int First = 1, Second = 2;
        private const float Radius = 1000;
        private static readonly Vector3 Home = Vector3.up * Radius;
        private FreightProgram program;

        [SetUp]
        public void SetUp() => program = BuildingFixture.Program();

        private static BuildingSnapshot Entry(int id, int x, int level = 0, int[] config = null) => new BuildingSnapshot
        {
            id = id, kind = (int)BuildingKind.CollectorStation, level = level, address = new GridAddress(0, new Vector2Int(x, 0), 0), foot = -.25f,
            content = new long[HarvestInventory.MaterialSlots], config = config
        };

        private BuildingLedger Ledger(BuildSites sites, params BuildingSnapshot[] stations)
        {
            var ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot { nextId = 3, buildings = stations }, sites.Capture(), program);
            return ledger;
        }

        /// <summary>Both stations' pads 30 m apart (the pure rules do not care about the grid address).</summary>
        private static Vector3? Pad(int id) => id == First ? Home : id == Second ? Home + Vector3.right * 30 : (Vector3?)null;

        /// <summary>A robot box <paramref name="metres"/> east of the first pad.</summary>
        private static Crate Box(int robot, float metres, MaterialId material, long cubicMetres, RobotClass kind = RobotClass.Precision, long capacity = 240)
        {
            var hopper = new HarvestInventory(capacity * Unit);
            if (cubicMetres > 0) Assert.IsTrue(hopper.TryAdd(material, cubicMetres * Unit));
            return new Crate { Key = RobotBox.LinkId(kind, robot), Class = kind, Local = Home + Vector3.right * metres, Hopper = hopper };
        }

        private static long Total(BuildingLedger ledger, List<Crate> crates, MaterialId material)
        {
            long total = ledger.Holding(material);
            foreach (var crate in crates) total += crate.Hopper.AmountOf(material);
            return total;
        }

        private void Fly(BuildingLedger ledger, List<Crate> crates, float seconds, MaterialId check = MaterialId.Stone, float step = .25f)
        {
            long sum = Total(ledger, crates, check);
            for (float t = 0; t < seconds; t += step)
            {
                CollectorRules.Step(ledger, program, crates, Pad, step);
                Assert.AreEqual(sum, Total(ledger, crates, check), "booked exactly once at " + t);
                Assert.LessOrEqual(CrateClaims.Crowding(ledger.Collectors, crates), 1, "never more drones at a box than places");
            }
        }

        [Test]
        public void TheTablesFollowThePlan()
        {
            var entry = BuildingCatalog.Get(BuildingKind.CollectorStation);
            Assert.AreEqual("collector", entry.Id);
            Assert.AreEqual(new Vector2Int(3, 3), entry.Cells);
            Assert.AreEqual(new long[] { 240, 1000, 4000 }, new[] { entry.StorageVolume(0) / Unit, entry.StorageVolume(1) / Unit, entry.StorageVolume(2) / Unit });
            Assert.AreEqual(new[] { 3, 4, 6 }, new[] { CollectorRules.DronesOf(0), CollectorRules.DronesOf(1), CollectorRules.DronesOf(2) });
            Assert.AreEqual(new[] { 20, 50, 110 }, new[] { CollectorRules.LoadOf(0), CollectorRules.LoadOf(1), CollectorRules.LoadOf(2) });
            Assert.AreEqual(new[] { 12f, 16f, 22f }, new[] { CollectorRules.SpeedOf(0), CollectorRules.SpeedOf(1), CollectorRules.SpeedOf(2) });
            Assert.AreEqual(new[] { 40, 70, 110 }, new[] { CollectorRules.RadiusOf(0), CollectorRules.RadiusOf(1), CollectorRules.RadiusOf(2) });
            Assert.AreEqual(new[] { 1, 2, 2 }, new[] { CollectorRules.Outlets(0), CollectorRules.Outlets(1), CollectorRules.Outlets(2) });
            Assert.AreEqual(3, BuildingCatalog.Limit(entry, StageGate.DrySea - 1, 1));
            Assert.AreEqual(4, BuildingCatalog.Limit(entry, StageGate.DrySea, 1), "a fourth station with the dry sea");
            Assert.AreEqual(new[] { 1, 1, 2 }, new[] { CrateClaims.Slots(RobotClass.Precision), CrateClaims.Slots(RobotClass.Sweeper), CrateClaims.Slots(RobotClass.Giant) });
        }

        [Test]
        public void SettingsAreCheckedAndTheListHasALimit()
        {
            Assert.IsTrue(CollectorRules.Valid(CollectorRules.Default()));
            Assert.IsFalse(CollectorRules.Valid(new[] { 200, 50, 0, 0 }), "radius beyond the largest level");
            Assert.IsFalse(CollectorRules.Valid(new[] { 0, 120, 0, 0 }), "threshold above 100 %");
            Assert.IsFalse(CollectorRules.Valid(new[] { 0, 50, 0, 0, 9, 9 }), "a box listed twice");
            Assert.AreEqual(40, CollectorRules.Radius(CollectorRules.With(null, CollectorRules.RadiusField, 90), 0), "never beyond the level");
            Assert.AreEqual(30, CollectorRules.Radius(CollectorRules.With(null, CollectorRules.RadiusField, 30), 2));
            var config = CollectorRules.Default();
            for (int i = 1; i <= CollectorRules.MaxListed; i++) config = CollectorRules.WithListed(config, i * 4, true);
            Assert.IsNull(CollectorRules.WithListed(config, 999, true), "sixteen at most");
            Assert.IsTrue(CollectorRules.Valid(config));
            Assert.IsFalse(CollectorRules.Selected(config, 4), "a listed box is left alone in mode 'all'");
            Assert.IsTrue(CollectorRules.Selected(CollectorRules.With(config, CollectorRules.ModeField, 1), 4), "and the only one in mode 'chosen'");
            Assert.IsFalse(CollectorRules.Listed(CollectorRules.WithListed(config, 4, false), 4));
        }

        [Test]
        public void DronesEmptyTheFullestBoxIntoTheStoreAndBookEachLoadOnce()
        {
            var ledger = Ledger(BuildingFixture.Sites(), Entry(First, 0, 0, CollectorRules.With(null, CollectorRules.ThresholdField, 0)));
            var crates = new List<Crate> { Box(1, 20, MaterialId.Stone, 200), Box(2, 30, MaterialId.Stone, 60) };
            Assert.IsTrue(CollectorRules.Step(ledger, program, crates, Pad, .25f));
            Assert.AreEqual(2, ledger.Collectors.Count, "one place at a precision box: one drone per box, the third waits");
            Assert.AreEqual(crates[0].Key, ledger.Collectors[0].Crate, "the fuller box first");
            Fly(ledger, crates, 150);
            var store = ledger.Find(First).Content;
            Assert.AreEqual(240 * Unit, store.AmountOf(MaterialId.Stone), "twelve loads filled the 240 m³ store");
            Assert.AreEqual(20 * Unit, crates[0].Hopper.Amount + crates[1].Hopper.Amount, "the rest waits in the boxes");
            Assert.AreEqual(0, ledger.Collectors.Count, "no start without room for a full load");
            Assert.AreEqual("collector.full", CollectorRules.Problem(ledger.Find(First), ledger.Collectors));
        }

        [Test]
        public void RadiusThresholdSelectionAndFilterDecideWhichBoxesCount()
        {
            var ledger = Ledger(BuildingFixture.Sites(), Entry(First, 0, 0, new[] { 0, 50, (int)MaterialId.IronOre, 0 }));
            var station = ledger.Find(First);
            var crates = new List<Crate>
            {
                Box(1, 60, MaterialId.IronOre, 200), // beyond the 40 m of level I
                Box(2, 10, MaterialId.IronOre, 100), // below 50 %
                Box(3, 15, MaterialId.Stone, 200),   // stone: the filter takes iron only
                Box(4, 20, MaterialId.IronOre, 150)
            };
            Assert.AreEqual(3, CollectorRules.Choose(station, Home, crates, ledger.Collectors, program));
            ledger.SetConfig(First, CollectorRules.WithListed(station.Config, crates[3].Key, true));
            Assert.AreEqual(-1, CollectorRules.Choose(station, Home, crates, ledger.Collectors, program), "excluded");
            ledger.SetConfig(First, CollectorRules.With(station.Config, CollectorRules.ModeField, 1));
            Assert.AreEqual(3, CollectorRules.Choose(station, Home, crates, ledger.Collectors, program), "the only chosen one");
            ledger.SetConfig(First, CollectorRules.With(station.Config, CollectorRules.ThresholdField, 0));
            Assert.AreEqual(3, CollectorRules.Choose(station, Home, crates, ledger.Collectors, program));
            Fly(ledger, crates, 20, MaterialId.IronOre);
            Assert.AreEqual(200 * Unit, crates[2].Hopper.AmountOf(MaterialId.Stone), "stone stays in its box");
        }

        /// <summary>Scenario 16: two stations, shared boxes; never two drones at one docking place, both stations get material.</summary>
        [Test]
        public void OverlappingStationsShareBoxesWithoutDoubleDocking()
        {
            var ledger = Ledger(BuildingFixture.Sites(), Entry(First, -6, 1), Entry(Second, 4, 1));
            var crates = new List<Crate>
            {
                Box(1, 15, MaterialId.Stone, 240), Box(2, 18, MaterialId.Stone, 240), Box(3, 16, MaterialId.Stone, 900, RobotClass.Giant, 900)
            };
            Fly(ledger, crates, 60);
            Assert.Greater(ledger.Find(First).Content.Amount, 0);
            Assert.Greater(ledger.Find(Second).Content.Amount, 0);
        }

        [Test]
        public void ABoxTakenAwayOrEmptiedMeanwhileSendsTheDroneBackWithWhatIsLeft()
        {
            var ledger = Ledger(BuildingFixture.Sites(), Entry(First, 0));
            var crates = new List<Crate> { Box(1, 30, MaterialId.Stone, 200) };
            CollectorRules.Step(ledger, program, crates, Pad, .25f);
            Fly(ledger, crates, 1);
            Assert.AreEqual(CollectorPhase.Out, ledger.Collectors[0].Phase);
            // The player empties the box while the drone is on its way: it lands, takes nothing and flies home.
            var pack = new HarvestInventory(1000 * Unit);
            crates[0].Hopper.TransferTo(pack, MaterialId.Stone, long.MaxValue);
            for (int i = 0; i < 400 && ledger.Collectors.Count > 0; i++) CollectorRules.Step(ledger, program, crates, Pad, .25f);
            Assert.AreEqual(0, ledger.Find(First).Content.Amount, "an empty flight");

            Assert.IsTrue(crates[0].Hopper.TryAdd(MaterialId.Stone, 200 * Unit));
            CollectorRules.Step(ledger, program, crates, Pad, .25f);
            Assert.AreEqual(1, ledger.Collectors.Count);
            crates.Clear(); // the robot was taken down
            CollectorRules.Step(ledger, program, crates, Pad, .25f);
            Assert.AreEqual(CollectorPhase.Back, ledger.Collectors[0].Phase);
            Assert.AreEqual(0, ledger.Collectors[0].Crate);
            for (int i = 0; i < 400 && ledger.Collectors.Count > 0; i++) CollectorRules.Step(ledger, program, crates, Pad, .25f);
            Assert.AreEqual(0, ledger.Collectors.Count, "home and landed");
        }

        [Test]
        public void ASwitchedOffStationStartsNothingButItsDronesStillDeliver()
        {
            var ledger = Ledger(BuildingFixture.Sites(), Entry(First, 0));
            var crates = new List<Crate> { Box(1, 20, MaterialId.Stone, 200) };
            CollectorRules.Step(ledger, program, crates, Pad, .25f);
            ledger.SetSwitchedOff(First, true);
            for (int i = 0; i < 400 && ledger.Collectors.Count > 0; i++) CollectorRules.Step(ledger, program, crates, Pad, .25f);
            Assert.AreEqual(20 * Unit, ledger.Find(First).Content.Amount, "the drone under way delivered");
            Assert.IsFalse(CollectorRules.Step(ledger, program, crates, Pad, .25f), "no new start");
        }

        [Test]
        public void DronesUnderWaySurviveASaveAndHandTheirLoadOverWhenTheStationIsRemoved()
        {
            var sites = BuildingFixture.Sites();
            var wallet = BuildingFixture.Wallet(0, 0, program);
            var ledger = Ledger(sites, Entry(First, 0, 0, CollectorRules.With(null, CollectorRules.ThresholdField, 0)));
            var crates = new List<Crate> { Box(1, 30, MaterialId.Stone, 20) };
            CollectorRules.Step(ledger, program, crates, Pad, .25f);
            for (int i = 0; i < 400 && ledger.Collectors[0].Phase != CollectorPhase.Back; i++) CollectorRules.Step(ledger, program, crates, Pad, .25f);
            Assert.AreEqual(20 * Unit, ledger.Collectors[0].Cargo.Amount, "a load in the air");
            Assert.AreEqual(20 * Unit, ledger.Holding(MaterialId.Stone), "the load counts for the buildings' balance line");
            var saved = ledger.Capture();
            Assert.IsTrue(BuildingLedger.Validate(saved, sites.Capture(), program, out string error), error);
            Assert.AreEqual(20 * Unit, BuildingLedger.Holding(saved, MaterialId.Stone));
            var loaded = new BuildingLedger();
            loaded.Restore(saved, sites.Capture(), program);
            Assert.AreEqual(1, loaded.Collectors.Count);
            Assert.AreEqual(CollectorPhase.Back, loaded.Collectors[0].Phase);
            CollectorRules.Measure(loaded, crates, Pad);
            for (int i = 0; i < 400 && loaded.Collectors.Count > 0; i++) CollectorRules.Step(loaded, program, crates, Pad, .25f);
            Assert.AreEqual(20 * Unit, loaded.Find(First).Content.AmountOf(MaterialId.Stone), "the restored drone lands its load");

            saved.collectors[0].drone = 7;
            Assert.IsFalse(BuildingLedger.Validate(saved, sites.Capture(), program, out _), "no such drone at level I");

            // E8: the station can be taken down with a drone in the air; its load comes along, all or nothing.
            var small = new HarvestInventory(10 * Unit);
            Assert.IsFalse(BuildRules.Remove(First, ledger, sites, wallet, small, out _, out string reason));
            Assert.AreEqual("building.catchFull", reason);
            Assert.AreEqual(0, small.Amount, "nothing moved");
            Assert.AreEqual(1, ledger.Collectors.Count);
            var pack = new HarvestInventory(1000 * Unit);
            Assert.IsTrue(BuildRules.Remove(First, ledger, sites, wallet, pack, out _, out _));
            Assert.AreEqual(20 * Unit, pack.AmountOf(MaterialId.Stone));
            Assert.AreEqual(0, ledger.Collectors.Count, "the drones are gone with their station");
        }

        [Test]
        public void ARemovedStationDropsWhatThePackCannotTakeIntoACapsule()
        {
            var sites = BuildingFixture.Sites();
            var wallet = BuildingFixture.Wallet(0, 0, program);
            var ledger = Ledger(sites, Entry(First, 0, 0, CollectorRules.With(null, CollectorRules.ThresholdField, 0)));
            var crates = new List<Crate> { Box(1, 30, MaterialId.Stone, 200) };
            for (int i = 0; i < 400 && (ledger.Collectors.Count < 2 || ledger.Collectors[0].Cargo.Amount == 0); i++)
                CollectorRules.Step(ledger, program, crates, Pad, .25f);
            long inAir = 0;
            foreach (var c in ledger.Collectors) inAir += c.Cargo.Amount;
            Assert.Greater(inAir, 0);
            var pack = new HarvestInventory(5 * Unit);
            var capsules = new SalvageCapsules();
            Assert.IsTrue(BuildRules.Remove(First, ledger, sites, wallet, pack, capsules, Home, out _, out _));
            long inCapsules = 0;
            for (int i = 0; i < capsules.Count; i++) inCapsules += capsules.AmountOf(i, MaterialId.Stone);
            Assert.AreEqual(inAir, pack.Amount + inCapsules, "every load is in the pack or the capsule");
            Assert.AreEqual(0, ledger.Collectors.Count);
        }
    }
}
