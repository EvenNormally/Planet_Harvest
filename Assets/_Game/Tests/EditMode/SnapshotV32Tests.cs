using System;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Save version 31 → 32, excavation sites: older saves start without finished sites, the list survives the JSON round
    /// trip, ids outside the world and doubles are refused.
    /// </summary>
    public class SnapshotV32Tests
    {
        private static ExpeditionSnapshot Version31() => new ExpeditionSnapshot
        {
            version = 31, host = new MinerSnapshot(), guests = Array.Empty<MinerSnapshot>(),
            freight = new EarthFreight(TestFreight.Act1()).Capture()
        };

        private static BakedWorld.Structure[] Structures(int count)
        {
            var all = new BakedWorld.Structure[count];
            for (int i = 0; i < count; i++) all[i] = new BakedWorld.Structure { Model = "Harbor_House_A", Rotation = Quaternion.identity, Scale = 1, Group = "Hafenstadt" };
            return all;
        }

        [Test]
        public void Version31LoadsWithoutFinishedSites()
        {
            var state = Version31();
            state.excavated = new[] { 3 }; // stray data of a newer branch
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.IsEmpty(state.excavated);
            Assert.IsTrue(state.excavatedSent, "a full state always carries the list");
        }

        [Test]
        public void TheFinishedSitesSurviveTheRoundTrip()
        {
            var state = Version31();
            state.Upgrade(TestFreight.Act1());
            state.excavated = new[] { 1, 4, 7 };
            var copy = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            CollectionAssert.AreEqual(new[] { 1, 4, 7 }, copy.excavated);
            Assert.IsTrue(copy.excavatedSent);
            copy.Upgrade(TestFreight.Act1());
            CollectionAssert.AreEqual(new[] { 1, 4, 7 }, copy.excavated, "the step is bound to version 31");

            var sites = new ExcavationSites(Structures(8), _ => true, _ => false);
            sites.Restore(copy.excavated);
            CollectionAssert.AreEqual(copy.excavated, sites.Capture());
        }

        [Test]
        public void AnUpdateWithoutTheListIsToldApartFromAnEmptyOne()
        {
            var update = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(new ExpeditionSnapshot { excavated = null }));
            Assert.IsFalse(update.excavatedSent);
        }

        [Test]
        public void IdsOutsideTheWorldAndDoublesAreRefused()
        {
            var structures = Structures(5);
            Assert.IsNull(ExcavationSites.Check(null, structures));
            Assert.IsNull(ExcavationSites.Check(new[] { 0, 4 }, structures));
            Assert.IsNotNull(ExcavationSites.Check(new[] { 5 }, structures));
            Assert.IsNotNull(ExcavationSites.Check(new[] { -1 }, structures));
            Assert.IsNotNull(ExcavationSites.Check(new[] { 2, 2 }, structures));
            Assert.IsNotNull(ExcavationSites.Check(new[] { 0 }, null), "a world without ruins has no finished sites");
        }
    }
}
