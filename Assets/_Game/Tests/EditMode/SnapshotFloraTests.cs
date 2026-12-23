using System;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Flora;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Save version 32: felled plants and the biomass they gave (the plants' side of the balance).</summary>
    public class SnapshotFloraTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void Migration_v31_DropsTheOldPlantsAndKeepsTheirBiomassInTheBalance()
        {
            var state = new ExpeditionSnapshot
            {
                version = 31, host = new MinerSnapshot(), freight = new EarthFreight(TestFreight.Act1()).Capture(),
                plants = new[] { new Vector3Int(1, 2, 3), new Vector3Int(4, 5, 6), new Vector3Int(7, 8, 9) }
            };
            state = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(3 * Unit, state.plantBiomass, "one cubic metre per old plant");
            Assert.IsTrue(state.plants == null || state.plants.Length == 0);
            Assert.IsTrue(FloraState.IsValid(state.flora));
            var flora = new FloraState();
            flora.Restore(state.flora);
            Assert.AreEqual(0, flora.RemovedCount, "the wild forest stands untouched");
            // A second pass changes nothing.
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(3 * Unit, state.plantBiomass);
        }

        [Test]
        public void FelledPlantsSurviveTheTextFormat()
        {
            var flora = new FloraState();
            var ids = new[] { new PlantId(900, 0), new PlantId(3, 17), new PlantId(3, FloraField.SlotsPerSector - 1) };
            foreach (var id in ids) Assert.IsTrue(flora.Remove(id));
            var state = new ExpeditionSnapshot { version = ExpeditionSnapshot.CurrentVersion, flora = flora.Capture(), plantBiomass = Unit / 3 };
            state = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            Assert.IsTrue(FloraState.IsValid(state.flora));
            Assert.AreEqual(Unit / 3, state.plantBiomass);
            var copy = new FloraState();
            copy.Restore(state.flora);
            Assert.AreEqual(ids.Length, copy.RemovedCount);
            foreach (var id in ids) Assert.IsTrue(copy.IsRemoved(id), id.ToString());
            Assert.IsFalse(copy.IsRemoved(new PlantId(3, 18)));
        }

        [Test]
        public void AnUpdateWithoutPlantsIsAValidEmptyList()
        {
            // JSON turns the missing list into an empty one; only a full state replaces what a guest knows.
            var state = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(new ExpeditionSnapshot { flora = null }));
            Assert.IsTrue(FloraState.IsValid(state.flora));
        }

        [Test]
        public void DamagedListsAreRefused()
        {
            Assert.IsFalse(FloraState.IsValid(new FloraSnapshot { sectors = new[] { 1 }, removed = new[] { "kein base64!" } }));
            Assert.IsFalse(FloraState.IsValid(new FloraSnapshot { sectors = new[] { 1 }, removed = new[] { Convert.ToBase64String(new byte[3]) } }));
            Assert.IsFalse(FloraState.IsValid(new FloraSnapshot { sectors = new[] { 1, 2 }, removed = new string[0] }));
        }
    }
}
