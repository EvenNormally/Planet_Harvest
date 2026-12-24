using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The list of standing grid buildings: save round trip, validation and the material balance line.</summary>
    public class BuildingLedgerTests
    {
        private const long Unit = BuildingFixture.Unit;

        private static BuildingSnapshot Entry(int id, BuildingKind kind, int x, int y, int turns = 0, int site = 0)
        {
            var entry = new BuildingSnapshot
            {
                id = id, kind = (int)kind, address = new GridAddress(site, new Vector2Int(x, y), turns), foot = -.25f, level = 0
            };
            if (kind == BuildingKind.Buffer) entry.content = new long[HarvestInventory.MaterialSlots];
            return entry;
        }

        private static BuildSiteSnapshot[] Sites() => BuildingFixture.Sites().Capture();

        /// <summary>A valid state: a buffer with 300 m³, a sorter, a workshop and a survey station.</summary>
        private static BuildingsSnapshot Valid()
        {
            var buffer = Entry(1, BuildingKind.Buffer, 4, 4);
            buffer.content[(int)MaterialId.Stone] = 250 * Unit;
            buffer.content[(int)MaterialId.IronOre] = 50 * Unit;
            buffer.baseline = unchecked((long)0x8000_0000_0000_01FFUL);
            var sorter = Entry(2, BuildingKind.Sorter, -6, 4);
            sorter.link = 13;
            var workshop = Entry(5, BuildingKind.Workshop, 12, -4, 2);
            workshop.foundation = .6f;
            var survey = Entry(7, BuildingKind.Survey, -10, -10);
            survey.level = 1;
            survey.flags = (int)BuildingFlags.SwitchedOff;
            return new BuildingsSnapshot { nextId = 9, buildings = new[] { buffer, sorter, workshop, survey } };
        }

        private static BuildingsSnapshot Copy(BuildingsSnapshot state) => JsonUtility.FromJson<BuildingsSnapshot>(JsonUtility.ToJson(state));

        [Test]
        public void CaptureAndRestoreRoundTripThroughJson()
        {
            var program = BuildingFixture.Program();
            var sites = Sites();
            var state = Valid();
            Assert.IsTrue(BuildingLedger.Validate(state, sites, program, out string error), error);
            var ledger = new BuildingLedger();
            ledger.Restore(Copy(state), sites, program);
            Assert.AreEqual(4, ledger.Count);
            Assert.AreEqual(9, ledger.NextId);
            var buffer = ledger.Find(1);
            Assert.AreEqual(BuildingKind.Buffer, buffer.Kind);
            Assert.AreEqual(new GridAddress(0, new Vector2Int(4, 4), 0), buffer.Address);
            Assert.AreEqual(-.25f, buffer.Foot);
            Assert.AreEqual(0x8000_0000_0000_01FFUL, buffer.Baseline, "all 64 baseline bits survive");
            Assert.AreEqual(250 * Unit, buffer.Content.AmountOf(MaterialId.Stone));
            Assert.AreEqual(400 * Unit, buffer.Content.Capacity);
            Assert.AreEqual(13, ledger.Find(2).Link);
            Assert.AreEqual(.6f, ledger.Find(5).Foundation);
            Assert.IsNull(ledger.Find(5).Content, "no storage, no content");
            Assert.IsTrue(ledger.Find(7).SwitchedOff);
            Assert.IsTrue(ledger.Find(7).Paused);
            Assert.AreEqual(1, ledger.Find(7).Level);

            var again = Copy(ledger.Capture());
            Assert.AreEqual(state.nextId, again.nextId);
            Assert.AreEqual(state.buildings.Length, again.buildings.Length);
            for (int i = 0; i < again.buildings.Length; i++)
            {
                var a = state.buildings[i];
                var b = again.buildings[i];
                Assert.AreEqual(a.id, b.id);
                Assert.AreEqual(a.kind, b.kind);
                Assert.AreEqual(a.address, b.address);
                Assert.AreEqual(a.foot, b.foot);
                Assert.AreEqual(a.foundation, b.foundation);
                Assert.AreEqual(a.level, b.level);
                Assert.AreEqual(a.baseline, b.baseline);
                Assert.AreEqual(a.flags, b.flags);
                Assert.AreEqual(a.link, b.link);
                Assert.AreEqual(a.onDeck, b.onDeck);
                Assert.AreEqual(a.deckLevel, b.deckLevel);
                if (a.content == null) Assert.IsTrue(b.content == null || b.content.Length == 0 || Array.TrueForAll(b.content, v => v == 0));
                else CollectionAssert.AreEqual(a.content, b.content);
            }
            Assert.IsTrue(BuildingLedger.Validate(again, sites, program, out error), error);

            // Ids are never reused, also after a restore with a lagging counter.
            var lagging = Valid();
            lagging.nextId = 0;
            ledger.Restore(lagging, sites, program);
            Assert.AreEqual(8, ledger.NextId);
        }

        [Test]
        public void HoldingCountsTheStoredMaterialOnce()
        {
            var state = Valid();
            Assert.AreEqual(250 * Unit, BuildingLedger.Holding(state, MaterialId.Stone));
            Assert.AreEqual(50 * Unit, BuildingLedger.Holding(state, MaterialId.IronOre));
            Assert.AreEqual(0, BuildingLedger.Holding(state, MaterialId.Soil));
            Assert.AreEqual(0, BuildingLedger.Holding(state, MaterialId.None));
            Assert.AreEqual(0, BuildingLedger.Holding(null, MaterialId.Stone));
            var ledger = new BuildingLedger();
            ledger.Restore(state, Sites(), BuildingFixture.Program());
            Assert.AreEqual(250 * Unit, ledger.Holding(MaterialId.Stone));
            Assert.AreEqual(BuildingLedger.Holding(ledger.Capture(), MaterialId.IronOre), ledger.Holding(MaterialId.IronOre));
            int revision = ledger.ContentRevision;
            ledger.Find(1).Content.TryAdd(MaterialId.Soil, Unit);
            Assert.AreNotEqual(revision, ledger.ContentRevision, "content changes are visible for the network");
        }

        [Test]
        public void ValidateRejectsBrokenData()
        {
            var program = BuildingFixture.Program();
            var sites = Sites();
            Assert.IsTrue(BuildingLedger.Validate(null, sites, program, out _), "no buildings yet");
            Assert.IsTrue(BuildingLedger.Validate(new BuildingsSnapshot(), sites, program, out _));

            var broken = new Dictionary<string, Action<BuildingsSnapshot>>
            {
                ["null entry"] = s => s.buildings[1] = null,
                ["id 0"] = s => s.buildings[0].id = 0,
                ["duplicate id"] = s => s.buildings[1].id = 1,
                ["unknown kind"] = s => s.buildings[1].kind = 99,
                ["kind none"] = s => s.buildings[1].kind = 0,
                ["turns 5"] = s => s.buildings[1].address.Turns = 5,
                ["missing site"] = s => s.buildings[1].address.Site = 3,
                ["outside the site"] = s => s.buildings[1].address.Cell = new Vector2Int(31, 0),
                ["exit outside the site"] = s => s.buildings[2].address = new GridAddress(0, new Vector2Int(24, -4), 2),
                ["overlap"] = s => s.buildings[1].address = new GridAddress(0, new Vector2Int(5, 5), 0),
                ["in the workshop exit"] = s => s.buildings[1].address = new GridAddress(0, new Vector2Int(20, -2), 0),
                ["in the workshop exit, higher up"] = s =>
                {
                    s.buildings[1].address = new GridAddress(0, new Vector2Int(20, -2), 0);
                    s.buildings[1].foot = 30;
                },
                ["overlap in height"] = s =>
                {
                    s.buildings[1].address = new GridAddress(0, new Vector2Int(5, 5), 0);
                    s.buildings[1].foot = 3;
                },
                ["legacy flag on a buffer"] = s => s.buildings[0].flags = (int)BuildingFlags.LegacyWorkshop,
                ["deck level without a deck"] = s => s.buildings[0].deckLevel = 4,
                ["deck level out of range"] = s =>
                {
                    s.buildings[0].onDeck = true;
                    s.buildings[0].deckLevel = Construction.ConstructionCatalog.MaxLevel + 1;
                },
                ["NaN foot"] = s => s.buildings[0].foot = float.NaN,
                ["negative foundation"] = s => s.buildings[0].foundation = -1,
                ["level too high"] = s => s.buildings[0].level = 3,
                ["negative level"] = s => s.buildings[0].level = -1,
                ["unknown flags"] = s => s.buildings[0].flags = 4,
                ["link on a buffer"] = s => s.buildings[0].link = 13,
                ["negative link"] = s => s.buildings[1].link = -1,
                ["content above capacity"] = s => s.buildings[0].content[(int)MaterialId.Soil] = 101 * Unit,
                ["material outside the program"] = s => s.buildings[0].content[(int)MaterialId.Gold] = Unit,
                ["negative content"] = s => s.buildings[0].content[(int)MaterialId.Soil] = -1,
                ["content slot 0"] = s => s.buildings[0].content[0] = 1,
                ["short content array"] = s => s.buildings[0].content = new long[3],
                ["content without storage"] = s => s.buildings[3].content = new long[] { 0, Unit },
                ["negative counter"] = s => s.nextId = -1
            };
            foreach (var pair in broken)
            {
                var state = Valid();
                pair.Value(state);
                Assert.IsFalse(BuildingLedger.Validate(state, sites, program, out string reason), pair.Key);
                Assert.IsNotEmpty(reason, pair.Key);
                var ledger = new BuildingLedger();
                ledger.Restore(Valid(), sites, program);
                Assert.Throws<ArgumentException>(() => ledger.Restore(state, sites, program), pair.Key);
                Assert.AreEqual(4, ledger.Count, pair.Key + ": a refused restore changes nothing");
            }

            // Limits: at most two field teleporters can ever stand (after the Great Ebb stage), five sorters.
            var teleporters = new BuildingsSnapshot
            {
                nextId = 4,
                buildings = new[]
                {
                    Entry(1, BuildingKind.Teleporter, 0, 0), Entry(2, BuildingKind.Teleporter, 4, 0),
                    Entry(3, BuildingKind.Teleporter, 8, 0)
                }
            };
            Assert.IsFalse(BuildingLedger.Validate(teleporters, sites, program, out _), "three teleporters");
            teleporters.buildings = new[] { teleporters.buildings[0], teleporters.buildings[1] };
            Assert.IsTrue(BuildingLedger.Validate(teleporters, sites, program, out string error), error);
            Assert.IsFalse(BuildingLedger.Validate(Valid(), null, program, out _), "buildings without sites");
        }

        [Test]
        public void QueriesReportCountsLevelsAndCells()
        {
            var ledger = new BuildingLedger();
            ledger.Restore(Valid(), Sites(), BuildingFixture.Program());
            Assert.AreEqual(1, ledger.CountOf(BuildingKind.Buffer));
            Assert.AreEqual(0, ledger.CountOf(BuildingKind.Depot));
            Assert.AreEqual(1, ledger.HighestLevel(BuildingKind.Survey));
            Assert.AreEqual(-1, ledger.HighestLevel(BuildingKind.Hangar));
            Assert.AreEqual(4, ledger.CountInSite(0));
            Assert.AreEqual(0, ledger.CountInSite(1));
            Assert.AreEqual(5, ledger.Overlapping(0, new RectInt(20, -2, 1, 1), 0, true).Id, "the workshop exit counts as kept free");
            Assert.IsNull(ledger.Overlapping(0, new RectInt(20, -2, 1, 1), 0, false));
            Assert.IsNull(ledger.Overlapping(0, new RectInt(4, 4, 2, 2), 1, true), "the moving building is ignored");
            int revision = ledger.Revision;
            Assert.IsTrue(ledger.SetLink(2, 14));
            Assert.IsFalse(ledger.SetLink(1, 14), "only sorters couple");
            Assert.IsTrue(ledger.SetSwitchedOff(7, false));
            Assert.Greater(ledger.Revision, revision);
            Assert.IsFalse(ledger.Find(7).Paused);
            Assert.IsTrue(ledger.SetMoving(1, true));
            Assert.IsTrue(ledger.Find(1).Paused);
            Assert.IsFalse(ledger.SetMoving(99, true));
        }

        [Test]
        public void BuildingsOnTheSameCellsAreValidOnlyInDifferentStoreys()
        {
            var program = BuildingFixture.Program();
            var sites = Sites();
            // Buffer on the ground: [foot, foot + model height]; a sorter on a deck 5 m up stands clear above it.
            var ground = Entry(1, BuildingKind.Buffer, 4, 4);
            float bufferTop = ground.foot + BuildingModels.BodyHeight(BuildingKind.Buffer);
            Assert.Less(bufferTop, 5, "precondition: the buffer ends below the deck");
            var above = Entry(2, BuildingKind.Sorter, 4, 4);
            above.foot = 5;
            above.onDeck = true;
            above.deckLevel = 5;
            var state = new BuildingsSnapshot { nextId = 3, buildings = new[] { ground, above } };
            Assert.IsTrue(BuildingLedger.Validate(state, sites, program, out string error), error);
            above.foot = bufferTop;
            Assert.IsTrue(BuildingLedger.Validate(state, sites, program, out error), "touching volumes: " + error);
            above.foot = bufferTop - .25f;
            Assert.IsFalse(BuildingLedger.Validate(state, sites, program, out error), "the sorter cuts into the buffer");
            StringAssert.Contains("overlap", error);
            above.foot = 5;

            // Restore keeps the deck state; the volumetric query sees the storeys, the 2-D query only the cells.
            var ledger = new BuildingLedger();
            ledger.Restore(Copy(state), sites, program);
            var sorter = ledger.Find(2);
            Assert.IsTrue(sorter.OnDeck);
            Assert.AreEqual(5, sorter.DeckLevel);
            Assert.IsFalse(ledger.Find(1).OnDeck);
            var cells = new RectInt(4, 4, 2, 2);
            Assert.AreEqual(1, ledger.Overlapping(0, cells, 0, true).Id, "2-D: the first building on the cells");
            Assert.AreEqual(1, ledger.Overlapping(0, cells, 0, 3, 0, true).Id);
            Assert.AreEqual(2, ledger.Overlapping(0, cells, 6, 7, 0, true).Id);
            Assert.AreEqual(2, ledger.Overlapping(0, cells, 3, 6, 1, true).Id, "ignoring the buffer");
            float sorterTop = 5 + BuildingModels.BodyHeight(BuildingKind.Sorter);
            Assert.IsNull(ledger.Overlapping(0, cells, sorterTop, sorterTop + 4, 0, true), "a third storey is free");
            Assert.IsNull(ledger.Overlapping(0, cells, bufferTop, 5, 0, true), "the gap between both touches each");

            // SameLayout compares the deck state.
            var same = Copy(ledger.Capture());
            Assert.IsTrue(ledger.SameLayout(same));
            same.buildings[1].deckLevel = 6;
            Assert.IsFalse(ledger.SameLayout(same), "another deck level");
            same = Copy(ledger.Capture());
            same.buildings[1].onDeck = false;
            same.buildings[1].deckLevel = 0;
            Assert.IsFalse(ledger.SameLayout(same), "no longer on a deck");
        }

        [Test]
        public void ALegacyWorkshopValidatesWithItsOldCellsUntilTheFlagIsCleared()
        {
            var program = BuildingFixture.Program();
            var sites = Sites();
            // Old footprint x 12..15, y -4..0 with the exit x 16..19, y -3..-1; the new hall would reach y 1.
            var workshop = Entry(5, BuildingKind.Workshop, 12, -4, 2);
            workshop.flags = (int)BuildingFlags.LegacyWorkshop;
            var buffer = Entry(1, BuildingKind.Buffer, 12, 1);
            var state = new BuildingsSnapshot { nextId = 6, buildings = new[] { buffer, workshop } };
            Assert.IsTrue(BuildingLedger.Validate(state, sites, program, out string error), error);
            Assert.AreEqual(new RectInt(12, -4, 4, 5), BuildingLedger.OccupiedCells(workshop));
            Assert.AreEqual(new RectInt(16, -3, 4, 3), BuildingLedger.ReservedCells(workshop));
            workshop.flags = 0;
            Assert.IsFalse(BuildingLedger.Validate(state, sites, program, out _), "with the new hall the buffer stands inside it");
            workshop.flags = (int)(BuildingFlags.LegacyWorkshop | BuildingFlags.SwitchedOff);
            Assert.IsTrue(BuildingLedger.Validate(state, sites, program, out error), error);

            var ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot { nextId = 6, buildings = new[] { Entry(5, BuildingKind.Workshop, 12, -4, 2) } }, sites, program);
            Assert.IsFalse(ledger.ClearLegacy(ledger.Find(5)), "no flag to clear");
            var legacy = Entry(5, BuildingKind.Workshop, 12, -4, 2);
            legacy.flags = (int)BuildingFlags.LegacyWorkshop;
            ledger.Restore(new BuildingsSnapshot { nextId = 6, buildings = new[] { legacy } }, sites, program);
            var standing = ledger.Find(5);
            Assert.IsTrue(standing.Legacy);
            Assert.AreEqual(BuildingCatalog.LegacyWorkshopCells, standing.Cells);
            Assert.AreEqual(new RectInt(12, -4, 4, 5), standing.Occupied);
            Assert.AreEqual(new RectInt(16, -3, 4, 3), standing.Reserved);
            Assert.AreEqual(5, ledger.Overlapping(0, new RectInt(17, -2, 1, 1), 0, true).Id, "the old exit is kept free");
            int revision = ledger.Revision;
            Assert.IsTrue(ledger.ClearLegacy(standing));
            Assert.Greater(ledger.Revision, revision);
            Assert.IsFalse(standing.Legacy);
            Assert.AreEqual(new Vector2Int(7, 6), standing.Cells);
            Assert.AreEqual(new RectInt(12, -4, 7, 6), standing.Occupied);
            Assert.AreEqual(new RectInt(19, -4, 3, 6), standing.Reserved);
            Assert.IsFalse(ledger.ClearLegacy(standing), "cleared once");
            Assert.AreEqual(0, ledger.Capture().buildings[0].flags);
        }
    }
}
