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
    /// Steering and dig patterns of the heavy vehicles in the game (#254), driven with real keys: the drill bores on F at any
    /// time (no bore mode, #464) and drives down, back and up along its nose, the crawler's resonance pulse charges standing and dissolves a crater on release,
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
        public IEnumerator Ctl01_TheDrillBoresAtAnyTimeWithoutABoreMode()
        {
            using var game = new GameDriver();
            yield return game.Load();
            const VehicleKind kind = VehicleKind.GiantDrill;
            yield return Board(game, kind);
            var miner = game.Miner;
            var body = miner.Vehicles.Body(kind);
            var cargo = miner.Vehicles.Cargo(kind);
            var driver = miner.Vehicles.Driver(kind);
            // The rider kneels in the cab, the camera keeps its place over the roof.
            var seat = Art.ModelLibrary.Find(body, "Sitzpunkt");
            Assert.NotNull(seat, "seat in the cab");
            Assert.Less(Vector3.Distance(miner.transform.position, seat.position + body.up * .9f), .3f, "sits in the cab");
            Assert.Greater(Vector3.Dot(miner.GetComponentInChildren<Camera>().transform.position - body.position, body.up), VehicleBay.Spec(kind).Size.y, "camera over the roof");
            Assert.IsNull(Art.ModelLibrary.Find(body, "Stuetze_VL"), "no outriggers (#465)");

            // R has no mode to switch: it asks for the other pattern, which stage 0 does not have.
            yield return game.Press(Key.R);
            Assert.AreEqual(HeavyMode.Drive, miner.Vehicles.Mode(kind), "the drill has no bore mode");
            Assert.AreEqual(DigPattern.Tube, miner.Vehicles.Pattern(kind), "the ramp needs stage 1");
            Assert.Less(Mathf.Abs(driver.Pitch), 12, "it lies on the ground as it was parked");

            var before = new HashSet<Vector3Int>(miner.Planet.Data.Removed);
            Vector3 start = body.position;
            // The head runs on F at once; C tips the nose down, W drives along it.
            yield return game.HoldFor(6, Key.F, Key.W, Key.C);
            miner.Excavations.CompleteAll();
            yield return null;
            var cut = NewCells(game, before);
            Debug.Log($"[QA] drill: {cut.Count} m³ in 6 s of F + W + C, moved {Vector3.Distance(start, body.position):0.0} m, pitch {driver.Pitch:0}°");
            Assert.Greater(cut.Count, 150, "F bores without a mode");
            Assert.Greater(Vector3.Distance(start, body.position), 1.5f, "and W advances");
            Assert.Less(driver.Pitch, -25, "C tips the nose down");
            Assert.AreEqual(cut.Count * GameDriver.Unit, cargo.Amount, "every cell booked once into the hold");

            yield return game.Press(Key.T);
            Assert.AreEqual(DigPattern.Tube, miner.Vehicles.Pattern(kind), "the ramp needs stage 1");
        }

        /// <summary>Down into the ground, back out of its own tunnel in reverse, down again without the head and up through fresh rock.</summary>
        [UnityTest]
        public IEnumerator Ctl04_TheDrillDrivesDownBackAndUp()
        {
            using var game = new GameDriver();
            yield return game.Load();
            const VehicleKind kind = VehicleKind.GiantDrill;
            yield return Board(game, kind);
            var miner = game.Miner;
            var body = miner.Vehicles.Body(kind);
            var driver = miner.Vehicles.Driver(kind);
            Vector3 centre = miner.Planet.transform.position;
            float Height() => Vector3.Distance(body.position, centre);
            float top = Height();
            // The steering is under test, not hold and hardness: the way is about 35 m of tube, more than the hold of stage 0
            // takes (a full hold stops the head), and it stays above 8 m, where the rock gets too hard for stage 0.
            var cargo = miner.Vehicles.Cargo(kind);
            cargo.Expand(cargo.Capacity * 4);

            yield return game.HoldFor(5.5f, Key.F, Key.W, Key.C);
            float deep = Height();
            Debug.Log($"[QA] drill down: {top - deep:0.0} m deeper, pitch {driver.Pitch:0}°, refused {driver.LastRefused}");
            Assert.Less(deep, top - 5, "it bores down");

            // Without the head: backwards up its own tunnel.
            yield return game.HoldFor(.3f);
            yield return game.HoldFor(1, Key.S);
            float backed = Height();
            Debug.Log($"[QA] drill back: {backed - deep:0.0} m higher, pitch {driver.Pitch:0}°");
            Assert.Greater(backed, deep + 2, "S backs it up the slope of its own tunnel");
            Assert.Less(backed, top - 1, "still in the tunnel");
            Assert.Less(driver.Pitch, -10, "the nose still points down the tunnel");

            // And forwards down again, still without the head. It first has to stop and pull away again (#471): 0.3 s each,
            // in which it gains and loses the same height; the rest of the second it drives down.
            yield return game.HoldFor(1, Key.W);
            Assert.Less(Height(), backed - 1, "W drives it down its tunnel again");

            // Up through fresh rock. Straight ahead lies its own tunnel, which it would just roll down: so it turns across
            // it, lifts the nose with the head running and bores out through the side. The floor the head has cut at the
            // old pitch (about 6 m) comes first, then it climbs along its nose.
            yield return game.HoldFor(2, Key.D);
            // Held through without a gap, and measured once the nose has arrived (QA-035 B-01). While the nose pivots, the
            // cut plane turns under the tracks and can take the cell under the middle, which lets the machine down by some
            // centimetres. The second on the spot used to start after 3 s flat with the keys let go for a frame in between:
            // the nose fell back to the tracks, came up again inside the measured second, and the test failed now and then.
            game.Hold(Key.F, Key.Space);
            for (float end = Time.time + 3; Time.time < end;) yield return new WaitForFixedUpdate();
            for (float end = Time.time + 1.5f; Time.time < end && driver.Pitch < HeavyVehicleDriver.MaxPitch - .5f;) yield return new WaitForFixedUpdate();
            float arrived = driver.Pitch;
            float still = Height();
            for (float end = Time.time + 1; Time.time < end;) yield return new WaitForFixedUpdate();
            float crept = Height() - still;
            game.Release();
            yield return null;
            Debug.Log($"[QA] drill on the spot: pitch {arrived:0}° when the second starts, {crept:+0.00;-0.00} m in it");
            Assert.AreEqual(0, crept, .05f, "boring on the spot it neither sinks nor creeps");
            float low = Height();
            yield return game.HoldFor(7, Key.F, Key.W, Key.Space);
            miner.Excavations.CompleteAll();
            yield return null;
            Debug.Log($"[QA] drill up: {Height() - low:0.0} m higher, pitch {driver.Pitch:0}°, refused {driver.LastRefused}, {top - Height():0.0} m below the start");
            Assert.Greater(driver.Pitch, 20, "Space lifts the nose");
            Assert.Greater(Height(), low + 3, "it bores upwards");
            Assert.IsFalse(driver.Full, "the hold still has room");

            // Backwards with the head running: along the nose, not along the level.
            float high = Height();
            yield return game.HoldFor(2, Key.F, Key.S);
            Assert.Less(Height(), high - 1, "F + S backs down the rising tunnel");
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
            yield return game.HoldFor(2, Key.C, Key.F);
            yield return game.Press(Key.T);
            Assert.AreEqual(DigPattern.Layer, miner.Vehicles.Pattern(kind), "T: layer eater");
            float held = Radius();
            Vector3 start = body.position;
            yield return game.HoldFor(3, Key.W, Key.C, Key.F);
            Assert.AreEqual(held, Radius(), .3f, "C does not sink the layer eater");
            Assert.Greater(Vector3.Distance(start, body.position), 5, "it swims on (momentum builds up)");
            yield return game.Press(Key.T);
            Assert.AreEqual(DigPattern.Maw, miner.Vehicles.Pattern(kind));
            float free = Radius();
            yield return game.HoldFor(2, Key.C, Key.F);
            Assert.Less(Radius(), free - 3, "the free maw sinks again on C");
        }
    }
}
