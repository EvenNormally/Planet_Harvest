using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The faces of the water buildings in the device window: they open for their kinds and follow the water.</summary>
    public class WaterFacePlayTests
    {
        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        private static IEnumerator Prepare(GameDriver game)
        {
            yield return game.Load();
            var developer = game.Miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            Assert.IsTrue(developer.SetCredits(1000000));
            yield return null;
        }

        private static IEnumerator Open(GameDriver game, int id)
        {
            Assert.IsTrue(game.Miner.OpenDevice(DeviceTarget.Building(id)), "the window opens");
            yield return null;
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheTankShowsItsContentAsWaterLevel()
        {
            using var game = new GameDriver();
            yield return Prepare(game);
            yield return PumpDriver.PlaceNear(game, BuildingKind.BallTank, game.Player.transform.position, 8, 30);
            int id = PumpDriver.Built;
            Assert.Greater(id, 0, PumpDriver.Refused);
            var window = game.Miner.GetComponent<EarthHud>().Building;
            var content = game.Miner.Buildings.Ledger.Find(id).Content;

            yield return Open(game, id);
            var face = window.Face as TankFace;
            Assert.IsNotNull(face, "the tank has its own face");
            Assert.AreEqual(0, face.Level, .001f, "an empty tank");
            Assert.IsFalse(face.Arrives || face.Leaves, "nothing flows");

            Assert.IsTrue(content.TryAdd(MaterialId.Water, content.Capacity / 2));
            window.Redraw();
            Assert.AreEqual(.5f, face.Level, .01f, "half the volume stands half high in a ball");
            Assert.IsTrue(face.Arrives, "the inflow runs while the content grows");
            Assert.IsFalse(face.Leaves);
            yield return GameDriver.Evidence("gesicht_Kugeltank_halb", .6f);

            Assert.IsTrue(content.TryAdd(MaterialId.Water, content.Capacity - content.Amount));
            window.Redraw();
            Assert.AreEqual(1, face.Level, .001f, "full to the top");
            yield return GameDriver.Evidence("gesicht_Kugeltank_voll", .6f);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ThePumpShowsItsWaterAndTheHubASpokeToIt()
        {
            using var game = new GameDriver();
            yield return Prepare(game);
            yield return PumpDriver.PlaceNear(game, BuildingKind.PumpHub, game.Player.transform.position, 8, 30);
            int hub = PumpDriver.Built;
            Assert.Greater(hub, 0, PumpDriver.Refused);
            var window = game.Miner.GetComponent<EarthHud>().Building;
            yield return Open(game, hub);
            var hubFace = window.Face as HubFace;
            Assert.IsNotNull(hubFace, "the hub has its own face");
            Assert.AreEqual(0, hubFace.Spokes, "no pump, no spoke");
            game.Miner.CloseMenu();
            yield return null;

            yield return PumpDriver.Place(game, BuildingKind.ShorePump, 0);
            int pump = PumpDriver.Built;
            Assert.Greater(pump, 0, PumpDriver.Refused);
            yield return Open(game, pump);
            var face = window.Face as PumpFace;
            Assert.IsNotNull(face, "the pump has its own face");
            Assert.Greater(face.BodyLevel, .5f, "the lake is nearly untouched");
            Assert.IsFalse(face.Dry, "the intake reaches the water");
            yield return GameDriver.Evidence("gesicht_Uferpumpe", .6f);

            Assert.IsTrue(game.Miner.OpenDevice(DeviceTarget.Building(hub)), "the window turns to the hub");
            yield return null;
            Assert.AreEqual(1, hubFace.Spokes, "a spoke to the one pump");
            yield return GameDriver.Evidence("gesicht_Pumpenzentrale", .6f);

            // An empty tank keeps the pump from standing still as "full" before the lake runs dry.
            yield return Open(game, pump);
            var tank = game.Miner.Buildings.Ledger.Find(pump).Content;
            tank.TransferTo(new HarvestInventory(tank.Capacity), MaterialId.Water);
            game.Miner.Water.DeveloperSetFill(0, 0);
            yield return null;
            yield return null;
            window.Redraw();
            Assert.AreEqual(0, face.BodyLevel, .001f, "the lake is gone");
            Assert.IsTrue(face.Dry, "and the intake hangs in the air");
            yield return GameDriver.Evidence("gesicht_Uferpumpe_leer", .6f);
        }
    }
}
