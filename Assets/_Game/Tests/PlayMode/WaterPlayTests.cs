using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Flora;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    public class WaterPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [UnityTest]
        public IEnumerator PumpDrainsTheLakePlantsGiveBiomassAndBothSurviveSaveLoad()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var freight = miner.Elevator.Freight;
            var works = miner.Water;
            var registry = miner.Buildings;
            var entry = BuildingCatalog.Get(BuildingKind.ShorePump);
            Assert.AreEqual("place.lockedAfter", registry.Problem(entry, out _), "the pump comes with the first contract");
            CannonDriver.Harvest(miner);
            CannonDriver.Sell(miner, MaterialId.Stone, 12);
            CannonDriver.Settle(freight);
            long credits = freight.Credits;
            yield return PumpDriver.Place(game, BuildingKind.ShorePump, 0);
            int id = PumpDriver.Built;
            Assert.Greater(id, 0, $"a shore pump at the mountain lake: {PumpDriver.Refused}");
            var pump = registry.Ledger.Find(id);
            Assert.AreEqual(credits - entry.Price(0), freight.Credits);
            yield return new WaitForSeconds(5.5f);
            long pumped = pump.Content.Amount;
            Assert.GreaterOrEqual(pumped, 3 * Unit);
            Assert.AreEqual(works.Capacity(0) - pumped, works.Remaining(0));
            Assert.Less(miner.Landscape.Water.Level(0), miner.Planet.Earth.LevelOf(0), "The lake's water line sinks.");
            yield return PumpDriver.Use(game, id);
            long water = miner.Inventory.AmountOf(MaterialId.Water);
            Assert.GreaterOrEqual(water, pumped, miner.BuildMessage);

            var grown = new List<PlantInfo>();
            for (int sector = 0; grown.Count == 0 && sector < miner.Flora.Map.SectorCount; sector++) FloraField.Plants(miner.Flora.Map, sector, grown);
            var plant = grown[0];
            Vector3 eye = miner.transform.position;
            long biomass = PlantCutting.Volume(plant.Yield);
            Assert.IsTrue(miner.HarvestPlant(miner.Inventory, plant, eye));
            Assert.AreEqual(biomass, miner.Inventory.AmountOf(MaterialId.Biomass));
            Assert.IsFalse(miner.HarvestPlant(miner.Inventory, plant, eye), "A plant can only be harvested once.");

            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                Assert.IsTrue(registry.TrySwitch(id, true), "switched off");
                long tank = pump.Content.Amount;
                long remaining = works.Remaining(0);
                miner.Crew.Save(path);
                Assert.AreEqual("Expedition gespeichert", miner.Crew.Status);
                long pack = miner.Inventory.Amount;
                long delivered = freight.Delivered(MaterialId.Water);
                freight.Load(miner.Inventory, MaterialId.Water);
                freight.Load(miner.Inventory, MaterialId.Biomass);
                Assert.AreEqual(0, freight.StageCapacity(MaterialId.Water), "The second stage has no container for water.");
                Assert.AreEqual(delivered + water, freight.Delivered(MaterialId.Water), "So water is sold on the spot.");
                Assert.AreEqual(biomass, freight.Delivered(MaterialId.Biomass), "And biomass too.");
                miner.Crew.Load(path);
                Assert.AreEqual("Expedition geladen", miner.Crew.Status);
                Assert.AreEqual(pack, miner.Inventory.Amount);
                Assert.AreEqual(remaining, works.Remaining(0));
                var loaded = registry.Ledger.Find(id);
                Assert.IsNotNull(loaded, "the pump is a saved building");
                Assert.AreEqual(tank, loaded.Content.Amount);
                Assert.IsTrue(loaded.SwitchedOff);
                yield return null;
                Assert.AreEqual(PumpStatus.Paused, registry.PumpStatusOf(id));
                Assert.IsTrue(miner.Flora.State.IsRemoved(plant.Id), "the plant stays felled");
                Assert.AreEqual(biomass, miner.PlantBiomass);
                Assert.IsFalse(miner.HarvestPlant(miner.Inventory, plant, eye));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }
    }
}
