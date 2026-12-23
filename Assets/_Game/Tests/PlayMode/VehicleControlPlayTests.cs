using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Steering and dig patterns of the heavy vehicles in the game (#254), driven with real keys: the drill only bores in
    /// bore mode and then advances on W, the crawler's resonance pulse charges standing and dissolves a crater on release,
    /// the leviathan's layer eater holds its depth whatever Space / C say. Every removed cell stays booked exactly once.
    /// </summary>
    public class VehicleControlPlayTests
    {
        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        private static IEnumerator Board(GameDriver game, VehicleKind kind)
        {
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().UnlockVehicle(kind));
            yield return null;
            var body = game.Miner.Vehicles.Body(kind);
            Assert.NotNull(body);
            game.Miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(kind, game.Miner.Riding, "boarded with E");
        }

        private static List<Vector3Int> NewCells(GameDriver game, HashSet<Vector3Int> before) =>
            game.Miner.Planet.Data.Removed.Where(c => !before.Contains(c)).ToList();

        [UnityTest]
        public IEnumerator Ctl01_TheDrillBoresOnlyInBoreModeAndAdvancesOnW()
        {
            using var game = new GameDriver();
            yield return game.Load();
            const VehicleKind kind = VehicleKind.GiantDrill;
            yield return Board(game, kind);
            var miner = game.Miner;
            var body = miner.Vehicles.Body(kind);
            var cargo = miner.Vehicles.Cargo(kind);
            // The rider kneels in the cab, the camera keeps its place over the roof.
            var seat = Art.ModelLibrary.Find(body, "Sitzpunkt");
            Assert.NotNull(seat, "seat in the cab");
            Assert.Less(Vector3.Distance(miner.transform.position, seat.position + body.up * .9f), .3f, "sits in the cab");
            Assert.Greater(Vector3.Dot(miner.GetComponentInChildren<Camera>().transform.position - body.position, body.up), VehicleBay.Spec(kind).Size.y, "camera over the roof");
            var before = new HashSet<Vector3Int>(miner.Planet.Data.Removed);
            yield return game.HoldFor(1.5f, Key.F);
            miner.Excavations.CompleteAll();
            Assert.AreEqual(0, NewCells(game, before).Count, "drive mode: F does not bore");

            yield return game.Press(Key.R);
            Assert.AreEqual(HeavyMode.Arming, miner.Vehicles.Mode(kind), "R starts the change-over");
            Vector3 start = body.position;
            yield return game.HoldFor(.5f, Key.W);
            Assert.Less(Vector3.Distance(start, body.position), .2f, "no driving during the change-over");
            yield return new WaitForSeconds(HeavyControl.DrillArmSeconds);
            Assert.AreEqual(HeavyMode.Work, miner.Vehicles.Mode(kind), "bore mode");

            start = body.position;
            yield return game.HoldFor(5, Key.W);
            miner.Excavations.CompleteAll();
            yield return null;
            var cut = NewCells(game, before);
            Debug.Log($"[QA] drill: {cut.Count} m³ in 5 s of W, moved {Vector3.Distance(start, body.position):0.0} m");
            Assert.Greater(cut.Count, 150, "W bores in bore mode (no F needed)");
            Assert.Greater(Vector3.Distance(start, body.position), 1.5f, "and advances");
            Assert.AreEqual(cut.Count * GameDriver.Unit, cargo.Amount, "every cell booked once into the hold");

            yield return game.Press(Key.T);
            Assert.AreEqual(DigPattern.Tube, miner.Vehicles.Pattern(kind), "the ramp needs stage 1");
        }

        [UnityTest]
        public IEnumerator Ctl02_TheCrawlerChargesAPulseStandingAndDissolvesACraterOnRelease()
        {
            using var game = new GameDriver();
            yield return game.Load();
            const VehicleKind kind = VehicleKind.CrystalCrawler;
            yield return Board(game, kind);
            var miner = game.Miner;
            var body = miner.Vehicles.Body(kind);
            var cargo = miner.Vehicles.Cargo(kind);
            var driver = miner.Vehicles.Driver(kind);
            // The rider kneels on the neck in front of the bud.
            var seat = Art.ModelLibrary.Find(body, "Sitzpunkt");
            Assert.NotNull(seat, "saddle");
            Assert.Greater(Vector3.Dot(seat.position - body.position, body.forward), 1.2f, "the saddle is on the neck");
            Assert.Less(Vector3.Distance(miner.transform.position, seat.position + body.up * .9f), .4f, "kneels in the saddle");
            // A swath first: its floor stays set, and charging must not cut another swath with it.
            yield return game.HoldFor(1, Key.F);
            miner.Excavations.CompleteAll();
            yield return null;
            long swath = cargo.Amount;
            yield return game.Press(Key.T);
            Assert.AreEqual(DigPattern.Pulse, miner.Vehicles.Pattern(kind), "T: resonance pulse");

            var before = new HashSet<Vector3Int>(miner.Planet.Data.Removed);
            Vector3 start = body.position;
            game.Hold(Key.F, Key.W);
            for (float end = Time.time + HeavyControl.PulseChargeSeconds + .3f; Time.time < end;) yield return null;
            Assert.IsTrue(driver.Charging, "F charges");
            Assert.Greater(driver.ChargeShare, .95f, "fully charged");
            Assert.Less(Vector3.Distance(start, body.position), .3f, "the legs stand while it charges");
            miner.Excavations.CompleteAll();
            Assert.AreEqual(0, NewCells(game, before).Count, "nothing dissolves before the release");
            Assert.IsFalse(driver.TooHard, "charging starts no refused cut either");
            Assert.AreEqual(0, driver.ShownCooldown, "no pause before the pulse");
            game.Release();
            yield return new WaitForSeconds(.5f);
            Assert.Greater(driver.ShownCooldown, 0, "the core refills after the pulse");
            Assert.Less(driver.ShownCooldown, 1);
            miner.Excavations.CompleteAll();
            yield return null;
            var cut = NewCells(game, before);
            float radius = HeavyControl.PulseRadius(HeavyControl.PulseChargeSeconds, driver.Stage);
            Vector3 ahead = Vector3.ProjectOnPlane(body.forward, body.up).normalized;
            float Along(Vector3Int c) => Vector3.Dot(miner.Planet.transform.TransformPoint(((Vector3)c + Vector3.one * .5f) * miner.Planet.CellSize) - body.position, ahead);
            float far = cut.Max(Along), near = cut.Min(Along);
            Debug.Log($"[QA] crawler pulse: {cut.Count} m³, crater r {radius:0.0} m, reaches {far:0.0} m ahead");
            Assert.Greater(cut.Count, 250, "the release dissolves a crater");
            Assert.Greater(far, radius, "the crater lies in front of the crawler");
            Assert.Greater(near, VehicleBay.Spec(kind).Footprint.y * .5f - 1.5f, "and not under it (it ends at the front)");
            Assert.AreEqual(swath + cut.Count * GameDriver.Unit, cargo.Amount, "every cell booked once into the hold");
            Assert.IsFalse(driver.Charging);
        }

        [UnityTest]
        public IEnumerator Ctl03_TheLayerEaterHoldsItsDepth()
        {
            using var game = new GameDriver();
            yield return game.Load();
            const VehicleKind kind = VehicleKind.Leviathan;
            yield return Board(game, kind);
            var miner = game.Miner;
            var body = miner.Vehicles.Body(kind);
            var planet = miner.Planet;
            float Radius() => Vector3.Distance(body.position, planet.transform.position);
            yield return game.HoldFor(2, Key.C);
            yield return game.Press(Key.T);
            Assert.AreEqual(DigPattern.Layer, miner.Vehicles.Pattern(kind), "T: layer eater");
            float held = Radius();
            Vector3 start = body.position;
            yield return game.HoldFor(3, Key.W, Key.C);
            Assert.AreEqual(held, Radius(), .3f, "C does not sink the layer eater");
            Assert.Greater(Vector3.Distance(start, body.position), 5, "it swims on (momentum builds up)");
            yield return game.Press(Key.T);
            Assert.AreEqual(DigPattern.Maw, miner.Vehicles.Pattern(kind));
            float free = Radius();
            yield return game.HoldFor(1.5f, Key.C);
            Assert.Less(Radius(), free - 3, "the free maw sinks again on C");
        }
    }
}
