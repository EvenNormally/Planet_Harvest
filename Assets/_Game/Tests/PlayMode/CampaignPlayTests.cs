using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    public class CampaignPlayTests
    {
        [UnityTest]
        public IEnumerator ConfettiMushroomPopsAndPlantsCoverTheBiomassContracts()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var landscape = miner.Landscape;
            Assert.NotNull(landscape.Mushroom);
            Vector3 cap = landscape.Mushroom.position + landscape.Mushroom.up * .5f;
            Vector3 eye = cap + landscape.Mushroom.up * 2;
            Assert.IsTrue(landscape.TryPopMushroom(eye, -landscape.Mushroom.up, 5));
            Assert.AreEqual(1, landscape.ConfettiPops);
            Assert.IsFalse(landscape.TryPopMushroom(eye, -landscape.Mushroom.up, 5), "It needs a moment to recover.");
            Assert.IsFalse(landscape.TryPopMushroom(eye, landscape.Mushroom.up, 5), "Looking away does nothing.");
            yield return new WaitForSeconds(1.4f);
            Assert.IsTrue(landscape.TryPopMushroom(eye, -landscape.Mushroom.up, 5));
            Assert.AreEqual(2, landscape.ConfettiPops);

            long biomass = 0;
            foreach (var contract in miner.Elevator.Freight.Program.Contracts)
                foreach (var requirement in contract.Requirements)
                    if (requirement.Material == MaterialId.Biomass) biomass += requirement.CubicMetres;
            // The first sectors of the forest already hold more than every contract asks for.
            double grown = 0;
            var plants = new System.Collections.Generic.List<Planets.Flora.PlantInfo>();
            for (int sector = 0; sector < miner.Flora.Map.SectorCount && grown < biomass * 2; sector++)
            {
                Planets.Flora.FloraField.Plants(miner.Flora.Map, sector, plants);
                foreach (var plant in plants) grown += plant.Yield;
            }
            Assert.GreaterOrEqual(grown, biomass * 2, "enough biomass grows on the planet");
            Assert.AreEqual(12, miner.Elevator.Freight.Program.Materials.Count, "Twelve elevator containers incl. gold, titanium, alloy and core.");
        }
    }
}
