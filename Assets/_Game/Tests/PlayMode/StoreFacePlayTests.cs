using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The faces of stores, funnel and drone receiver in the device window: they open for their devices and follow the content.</summary>
    public class StoreFacePlayTests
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

        private static IEnumerator Open(GameDriver game, DeviceTarget target)
        {
            Assert.IsTrue(game.Miner.OpenDevice(target), "the window opens");
            yield return null;
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AStoreOpensOnItsStockAndTheLayersFollowTheContent()
        {
            using var game = new GameDriver();
            yield return Prepare(game);
            yield return PumpDriver.PlaceNear(game, BuildingKind.Buffer, game.Player.transform.position, 8, 30);
            int id = PumpDriver.Built;
            Assert.Greater(id, 0, PumpDriver.Refused);
            var window = game.Miner.GetComponent<EarthHud>().Building;
            var content = game.Miner.Buildings.Ledger.Find(id).Content;

            yield return Open(game, DeviceTarget.Building(id));
            var face = window.Face as StoragePart;
            Assert.IsNotNull(face, "the store has its own face");
            Assert.AreEqual(StoragePart.StockPage, face.ShownPage, "it opens on the stock");
            GameDriver.Require(StoragePart.VesselName);
            Assert.AreEqual(0, face.Layers, "an empty store");

            Assert.IsTrue(content.TryAdd(MaterialId.Stone, 60 * GameDriver.Unit));
            window.Redraw();
            Assert.AreEqual(1, face.Layers);
            GameDriver.Click(StoragePart.ChooseButton);
            yield return null;
            Assert.AreEqual(StoragePart.MaterialPage, face.ShownPage);
            var focus = EventSystem.current.currentSelectedGameObject;
            Assert.IsTrue(focus && focus.name.StartsWith(StoragePart.MaterialPrefix));
            Assert.AreEqual(MaterialId.Stone.Name(), GameDriver.TextOf(focus, "Name"), "the painted store leads to the stored resource");
            GameDriver.Click(StoragePart.PagePrefix + StoragePart.StockPage);
            yield return null;
            Assert.IsTrue(content.TryAdd(MaterialId.IronOre, 30 * GameDriver.Unit));
            Assert.IsTrue(content.TryAdd(MaterialId.CopperOre, 15 * GameDriver.Unit));
            window.Redraw();
            Assert.AreEqual(3, face.Layers, "a layer per material");
            yield return GameDriver.Evidence("gesicht_Lager", .6f);

            GameDriver.Click(StoragePart.PagePrefix + StoragePart.MaterialPage);
            yield return null;
            Assert.AreEqual(StoragePart.MaterialPage, face.ShownPage);
            window.ShowHelp();
            window.ShowHelp(false);
            Assert.AreEqual(StoragePart.MaterialPage, face.ShownPage, "the guide only covers the page");
            game.Miner.CloseMenu();
            yield return null;
            yield return null;
            yield return Open(game, DeviceTarget.Building(id));
            Assert.AreEqual(StoragePart.StockPage, face.ShownPage, "opened again, it shows the stock");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheFunnelShowsItsContentAndAClosedOutletWithoutATarget()
        {
            using var game = new GameDriver();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            Vector3 home = game.Player.transform.position, up = (home - miner.Planet.transform.position).normalized;
            Vector3 ahead = Vector3.ProjectOnPlane(miner.Planet.transform.forward, up).normalized;
            string refused = null;
            for (int i = 0; i < 24 && beams.Lines.Count == 0; i++)
            {
                Vector3 at = home + Quaternion.AngleAxis(i * 45, up) * ahead * (4 + i / 8 * 3);
                if (!miner.Placement.Surface(miner.Planet.transform.InverseTransformPoint(at).normalized, out var ground, out var normal)) continue;
                beams.TryBuild(ground, miner.Elevator.Freight, out refused, 0, normal, part: BeamPart.Funnel);
                yield return null;
            }
            var line = beams.Lines.FirstOrDefault();
            Assert.IsNotNull(line, $"a funnel beside the player: {refused}");

            var window = miner.GetComponent<EarthHud>().Building;
            yield return Open(game, DeviceTarget.Of(line, 0));
            var face = window.Face as FunnelFace;
            Assert.IsNotNull(face, "the funnel has its own face");
            Assert.AreEqual(0, face.Layers, "an empty funnel");
            Assert.IsFalse(face.Fills, "nothing is thrown in");
            Assert.IsTrue(face.Closed, "without a target nothing can leave");

            Assert.IsTrue(line.Chain.Hopper.TryAdd(MaterialId.Stone, 3 * GameDriver.Unit));
            window.Redraw();
            Assert.AreEqual(1, face.Layers);
            Assert.IsTrue(face.Fills, "the arrow runs while the content grows");
            yield return GameDriver.Evidence("gesicht_Trichter", .4f);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheReceiverListsItsSendersAndAClickOpensOne()
        {
            using var game = new GameDriver();
            yield return Prepare(game);
            Vector3 home = game.Player.transform.position;
            yield return PumpDriver.PlaceNear(game, BuildingKind.DroneReceiver, home, 8, 35);
            int receiver = PumpDriver.Built;
            Assert.Greater(receiver, 0, PumpDriver.Refused);
            yield return PumpDriver.PlaceNear(game, BuildingKind.DroneSender, home, 14, 45);
            int sender = PumpDriver.Built;
            Assert.Greater(sender, 0, PumpDriver.Refused);

            var window = game.Miner.GetComponent<EarthHud>().Building;
            yield return Open(game, DeviceTarget.Building(receiver));
            var face = window.Face as ReceiverFace;
            Assert.IsNotNull(face, "the receiver has its own face");
            Assert.AreEqual(0, face.Senders, "no route ends here yet");

            Assert.IsTrue(game.Miner.Buildings.Ledger.SetConfig(sender, CourierRules.With(null, CourierRules.TargetField, receiver)));
            window.Redraw();
            Assert.AreEqual(1, face.Senders);
            yield return GameDriver.Evidence("gesicht_Empfaenger", .6f);
            GameDriver.Click(ReceiverFace.SenderPrefix + 0);
            yield return null;
            Assert.AreEqual(sender, game.Miner.Device.Id, "the row opens its sender");
        }
    }
}
