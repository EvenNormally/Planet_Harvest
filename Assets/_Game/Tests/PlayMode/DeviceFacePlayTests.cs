using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Drones;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Faces of the device window that show a device's own work: the hangar one tile per drone, the survey station its
    /// radar, a mast its start and target, which it lets go with one click.
    /// </summary>
    public class DeviceFacePlayTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator TheCollectorWheelOffersOnlyMaterialsTheStationCanCarry()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            Assert.IsTrue(developer.SetCredits(1000000));
            yield return null;
            yield return PumpDriver.PlaceNear(game, BuildingKind.CollectorStation, game.Player.transform.position, 10, 35);
            int id = PumpDriver.Built;
            Assert.Greater(id, 0, PumpDriver.Refused);
            Assert.IsTrue(miner.OpenDevice(DeviceTarget.Building(id)));
            yield return null;

            var station = miner.Buildings.Ledger.Find(id);
            int row = 1;
            foreach (var spec in miner.Elevator.Freight.Program.Materials)
            {
                var config = CollectorRules.With(station.Config, CollectorRules.MaterialField, (int)spec.Id);
                if (!CollectorRules.Valid(config)) continue;
                GameDriver.Click(CollectorPart.MaterialButton);
                GameDriver.Click(CasingPick.RowName + row++);
                Assert.AreEqual(spec.Id, CollectorRules.Material(station.Config), "picking the material applies it");
                yield return null;
            }
            Assert.Greater(row, 1);
            GameDriver.Click(CollectorPart.MaterialButton);
            Assert.IsNull(GameDriver.Find(CasingPick.RowName + row), "no extra choice the host rejects");
            GameDriver.Click(CasingPick.RowName + 0);
            Assert.AreEqual(MaterialId.None, CollectorRules.Material(station.Config));
            miner.CloseMenu();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator HangarSurveyAndMastShowTheirOwnFace()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var hud = miner.GetComponent<EarthHud>();
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            Assert.IsTrue(developer.SetCredits(1000000));
            yield return null;
            Vector3 home = game.Player.transform.position;

            yield return PumpDriver.PlaceNear(game, BuildingKind.Hangar, home, 10, 35);
            int hangar = PumpDriver.Built;
            Assert.Greater(hangar, 0, PumpDriver.Refused);
            Assert.IsTrue(miner.OpenDevice(DeviceTarget.Building(hangar)));
            yield return null;
            yield return null;
            Assert.IsInstanceOf<HangarFace>(hud.Building.Face);
            var face = GameDriver.Require(HangarFace.PartName);
            int drones = HangarTiers.Tier(miner.Buildings.Ledger.Find(hangar).Level).Drones;
            for (int i = 0; i < DroneSettings.MaxDronesPerHangar; i++)
                Assert.AreEqual(i < drones, GameDriver.Child(face, HangarFace.TilePrefix + i).activeSelf, $"tile of drone {i} of {drones}");
            var power = GameDriver.Require(BuildingScreen.SwitchButton);
            Assert.IsTrue(power.transform.IsChildOf(face.transform), "the landing pad switches the hangar");
            Assert.AreSame(power, hud.Building.Face.First);
            Assert.IsFalse(GameDriver.Child(face, "Schneidstrahl").activeSelf, "no cutting beam while idle");
            GameDriver.Click(BuildingScreen.SwitchButton);
            Assert.IsTrue(miner.Buildings.Ledger.Find(hangar).SwitchedOff);
            GameDriver.Click(BuildingScreen.SwitchButton);
            Assert.IsFalse(miner.Buildings.Ledger.Find(hangar).SwitchedOff);
            miner.CloseMenu();
            yield return null;

            yield return PumpDriver.PlaceNear(game, BuildingKind.Survey, home, 10, 35);
            int survey = PumpDriver.Built;
            Assert.Greater(survey, 0, PumpDriver.Refused);
            Assert.IsTrue(miner.OpenDevice(DeviceTarget.Building(survey)));
            yield return null;
            Assert.IsInstanceOf<SurveyFace>(hud.Building.Face);
            for (float end = Time.realtimeSinceStartup + 30; hud.Building.Face.First == null && Time.realtimeSinceStartup < end;) yield return null;
            var dot = hud.Building.Face.First;
            Assert.IsNotNull(dot, "the radar shows a find");
            GameDriver.Click(dot.name);
            yield return null;
            Assert.IsTrue(miner.SurveyMarks.Current.Valid, "a click on a dot marks the find in the world");
            miner.CloseMenu();
            yield return null;

            yield return PumpDriver.PlaceNear(game, BuildingKind.Buffer, home, 10, 35);
            int store = PumpDriver.Built;
            Assert.Greater(store, 0, PumpDriver.Refused);
            var beams = miner.Beams;
            var inlet = beams.Endpoints.FirstOrDefault(x => x.EndpointId == store);
            Assert.IsNotNull(inlet, "the store is a target");
            Vector3 up = (inlet.InletPosition - miner.Planet.transform.position).normalized;
            Vector3 ahead = Vector3.ProjectOnPlane(miner.Planet.transform.forward, up).normalized;
            BeamLine line = null;
            string refused = null;
            for (int i = 0; i < 16 && line == null; i++)
            {
                Vector3 at = inlet.InletPosition + Quaternion.AngleAxis(i * 45, up) * ahead * (5 + i / 8 * 3);
                if (!miner.Placement.Surface(miner.Planet.transform.InverseTransformPoint(at).normalized, out var ground, out var normal)) continue;
                if (beams.TryBuild(ground, miner.Elevator.Freight, out refused, 0, normal, part: BeamPart.Mast)) line = beams.Lines[beams.Lines.Count - 1];
                yield return null;
            }
            Assert.IsNotNull(line, $"a mast beside the store: {refused}");
            Assert.IsFalse(line.HasTarget, "a free mast just stands");
            Assert.IsTrue(miner.SetLineTarget(line, 0, store), miner.BuildMessage);
            Assert.IsTrue(miner.OpenDevice(DeviceTarget.Of(line, 0)));
            yield return null;
            yield return null;
            Assert.IsInstanceOf<RoutePart>(hud.Building.Face);
            GameDriver.Require(RoutePart.LinkStartButton);
            GameDriver.Click(RoutePart.CutTargetButton);
            yield return null;
            yield return null;
            Assert.IsFalse(line.HasTarget, "the tile lets the target go");
            GameDriver.Require(RoutePart.LinkTargetButton);
            miner.CloseMenu();
        }
    }
}
