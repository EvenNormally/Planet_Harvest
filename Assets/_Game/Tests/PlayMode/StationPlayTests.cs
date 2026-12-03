using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Raumstation-Hub: orbit, teleport both ways, deck gravity, upgrade bank and saving aboard.</summary>
    public class StationPlayTests
    {
        private static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.3f);
        }

        [UnityTest]
        public IEnumerator StationOrbitsAndTheTeleporterCarriesThePlayerAboardAndBack()
        {
            yield return Load();
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var hub = mining.Hub;
            Assert.NotNull(hub);
            Assert.AreEqual(CrewLocation.Planet, mining.Location);
            float distance = Vector3.Distance(hub.transform.position, mining.Planet.transform.position);
            Assert.AreEqual(hub.OrbitRadius, distance, .5f, "Station orbits 150 m above the mean surface");
            Vector3 before = hub.transform.position;
            float phase = hub.Phase;
            yield return new WaitForSeconds(1);
            Assert.Greater(Vector3.Distance(before, hub.transform.position), 1.5f, "The station flies (≈3.9 m/s)");
            Assert.Greater(Mathf.Repeat(hub.Phase - phase, 1), 0);
            Vector3 toPlanet = (mining.Planet.transform.position - hub.transform.position).normalized;
            Assert.Greater(Vector3.Dot(-hub.transform.forward, toPlanet), .99f, "Panorama side (-Z) faces the planet");

            // Standing on the base pad and pressing E is Travel(); the host teleports at once.
            var body = mining.GetComponent<Rigidbody>();
            mining.Place(CrewLocation.Planet, mining.BasePad.Arrival(mining.BasePad.transform.forward).position,
                mining.BasePad.Arrival(mining.BasePad.transform.forward).rotation);
            Assert.IsTrue(mining.BasePad.Contains(mining.transform.position));
            mining.Travel();
            Assert.AreEqual(CrewLocation.Station, mining.Location);
            Assert.IsTrue(hub.Pad.Contains(mining.transform.position), "Arrival on the station pad");
            // Two seconds aboard a moving station: still on the deck, upright, not falling.
            yield return new WaitForSeconds(2);
            Vector3 local = hub.ToLocal(body.position);
            Assert.Less(new Vector2(local.x, local.z).magnitude, SpaceStationHub.DeckRadius, "Still inside the station");
            Assert.AreEqual(1.1f, local.y, .25f, "Standing on the deck (capsule centre 1.1 m)");
            Assert.Greater(Vector3.Dot(mining.transform.up, hub.transform.up), .99f, "Station gravity: deck is down");
            Assert.IsTrue(mining.GetComponent<RadialPlayer>().IsGrounded);
            Vector3 relative = body.linearVelocity - hub.Gravity.FrameVelocity(body.position);
            Assert.Less(relative.magnitude, .5f, "No drift relative to the deck");

            mining.Place(CrewLocation.Station, hub.Pad.Arrival(-hub.transform.forward).position, hub.Pad.Arrival(-hub.transform.forward).rotation);
            mining.Travel();
            Assert.AreEqual(CrewLocation.Planet, mining.Location);
            Assert.IsTrue(mining.BasePad.Contains(mining.transform.position));
            yield return new WaitForSeconds(1);
            Assert.IsTrue(mining.GetComponent<RadialPlayer>().IsGrounded, "Back on the planet pad");
            Assert.Greater(Vector3.Dot(mining.transform.up, (mining.transform.position - mining.Planet.transform.position).normalized), .99f);
        }

        [UnityTest]
        public IEnumerator UpgradesAreBoughtOnlyAtTheStationBankAndTheLocationIsSaved()
        {
            yield return Load();
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var freight = mining.Elevator.Freight;
            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".gz");
            try
            {
                foreach (var type in new[] { MaterialId.Soil, MaterialId.Stone })
                {
                    EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, type, freight.Container(type).Capacity / HarvestInventory.CubicMetre);
                    freight.Load(mining.Inventory, type);
                    freight.Advance(EarthFreight.LegSeconds * 2);
                }
                Assert.AreEqual(1, freight.CompletedContracts);
                // On the planet nothing opens a shop: there is no workbench any more.
                mining.OpenMenu(FieldMenu.Inventory);
                // Plan 3.3: the shared tempo boni are gone; the bank sells per-tool stages (hand drill stage 1 first).
                Assert.IsFalse(mining.ChooseToolLevel(MiningTool.Pick), "No purchases outside the bank");
                mining.CloseMenu();
                yield return EarthEquipmentTests.TeleportToBank(mining);
                Assert.IsTrue(mining.AtWorkshop, "Looking at the upgrade bank");
                mining.OpenMenu(FieldMenu.Workshop);
                long credits = freight.Credits;
                Assert.IsTrue(mining.ChooseToolLevel(MiningTool.Pick));
                Assert.AreEqual(1, mining.Equipment.Tools.Level(MiningTool.Pick));
                Assert.Less(freight.Credits, credits);
                mining.CloseMenu();

                mining.Crew.Save(path);
                Assert.AreEqual("Expedition gespeichert", mining.Crew.Status);
                Vector3 savedLocal = mining.Hub.ToLocal(mining.transform.position);
                mining.ArriveAt(CrewLocation.Planet);
                yield return new WaitForSeconds(.5f);
                mining.Crew.Load(path);
                Assert.AreEqual("Expedition geladen", mining.Crew.Status);
                Assert.AreEqual(CrewLocation.Station, mining.Location, "Loading puts the player back aboard");
                Assert.Less(Vector3.Distance(savedLocal, mining.Hub.ToLocal(mining.transform.position)), .3f);
                yield return new WaitForSeconds(1);
                Vector3 local = mining.Hub.ToLocal(mining.transform.position);
                Assert.AreEqual(1.1f, local.y, .25f, "Still standing on the deck after loading");
                Assert.AreEqual(1, mining.Equipment.Tools.Level(MiningTool.Pick));
            }
            finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
        }
    }
}
