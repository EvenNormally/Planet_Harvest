using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>Paket 4: the platform sinks onto the mined ground and everything keeps working.</summary>
    public class PlatformLoweringPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>
        /// Mines every unprotected cell under the platform (and a ring around it), under the teleporter balcony
        /// (ENTSCHEIDUNGEN.md #134: the balcony sinks with the slab) and under both ramps (#255: the stairs too) down to a
        /// depth below the origin, and up to <paramref name="above"/> m over the slab bottom (a platform set into solid
        /// rock by the test).
        /// </summary>
        internal static int DigUnder(EarthMining miner, float depth, float above = 0, System.Predicate<Vector3> keep = null)
        {
            var elevator = miner.Elevator;
            var planet = miner.Planet;
            var root = elevator.transform;
            float reach = elevator.PlatformRadius + 26;
            Vector3 low = planet.transform.InverseTransformPoint(root.position) - Vector3.one * (reach + depth + 2);
            Vector3 high = low + Vector3.one * 2 * (reach + depth + 2);
            var pack = new HarvestInventory(400000 * Unit);
            int mined = 0;
            using (planet.Batch())
            {
                for (int x = Mathf.FloorToInt(low.x); x <= high.x; x++)
                for (int y = Mathf.FloorToInt(low.y); y <= high.y; y++)
                for (int z = Mathf.FloorToInt(low.z); z <= high.z; z++)
                {
                    var cell = new Vector3Int(x, y, z);
                    Vector3 local = root.InverseTransformPoint(planet.transform.TransformPoint((Vector3)cell + Vector3.one * .5f));
                    if (local.y < -depth || !elevator.MustBeClear(local, 1.5f, above) || keep != null && keep(local)) continue;
                    if (miner.IsFoundation(cell) || !planet.Data.IsSolid(cell)) continue;
                    if (planet.TryMine(pack, cell, out _)) mined++;
                }
            }
            // The test digs with an infinite backpack: hand the dug material to the elevator so the save balance holds.
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (pack.AmountOf((MaterialId)m) > 0 && elevator.Freight.Program.Contains((MaterialId)m))
                    elevator.Freight.DeliverDirect((MaterialId)m, pack.AmountOf((MaterialId)m));
            return mined;
        }

        /// <summary>
        /// Presses the lowering button (#255) until the host accepts it: right after a dig the ground colliders may still
        /// be rebuilding, so the first answers can still name rock.
        /// </summary>
        internal static IEnumerator Lower(EarthElevator elevator, float timeout = 15)
        {
            string answer = null;
            for (float end = Time.time + timeout; Time.time < end;)
            {
                answer = elevator.RequestLower();
                if (answer == "platform.lowering" || answer == "platform.requested") yield break;
                yield return new WaitForSeconds(.25f);
            }
            Assert.Fail($"The button was refused: {answer}");
        }

        /// <summary>Presses the button again after every stop until the platform rests on the heart.</summary>
        private static IEnumerator SinkToHeart(EarthElevator elevator, float timeout)
        {
            for (float end = Time.time + timeout; !elevator.OnHeart && Time.time < end;)
            {
                if (elevator.Platform == EarthElevator.PlatformState.Standing && !elevator.LowerRequested) elevator.RequestLower();
                yield return new WaitForSeconds(.25f);
            }
            Assert.IsTrue(elevator.OnHeart, $"still {elevator.DropToHeart:F2} m to go");
        }

        private static IEnumerator WaitForSink(EarthMining miner, float minimumDrop, Rigidbody body, float deckHeight, float timeout = 45)
        {
            var elevator = miner.Elevator;
            yield return Lower(elevator);
            float deadline = Time.time + timeout;
            bool sank = false;
            while (Time.time < deadline)
            {
                if (elevator.Platform != EarthElevator.PlatformState.Standing) sank = true;
                // The player on the deck rides along: never below the walking surface.
                Vector3 local = elevator.transform.InverseTransformPoint(body.position);
                Assert.Greater(local.y, deckHeight - .3f, $"Player fell through the deck at drop {elevator.PlatformDrop:F2}");
                if (sank && elevator.Platform == EarthElevator.PlatformState.Standing) break;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(sank, "The platform started to sink");
            Assert.AreEqual(EarthElevator.PlatformState.Standing, elevator.Platform, "and stands again");
            Assert.GreaterOrEqual(elevator.PlatformDrop, minimumDrop);
        }

        /// <summary>Radial height of a world point above the rendered terrain, negative inside it (ray from 30 m above).</summary>
        private static float Gap(EarthMining miner, Vector3 world)
        {
            Vector3 up = (world - miner.Planet.transform.position).normalized;
            Assert.IsTrue(miner.Placement.Ground.Cast(world + up * 30, -up, 100, out float distance, out _), $"Ground below {world}");
            return distance - 30;
        }

        /// <summary>
        /// B-01 acceptance per stage, measured independently of the planner: a laid ramp runs nowhere through the terrain,
        /// its foot and supports touch the ground and the player walks up; a retracted ramp has an active grav lift that
        /// lands on the ground and carries the player to the deck and back.
        /// </summary>
        private static IEnumerator AssertAccess(EarthMining miner, Rigidbody body, string stage)
        {
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var root = elevator.transform;
            Vector3 centre = miner.Planet.transform.position;
            yield return null;
            Physics.SyncTransforms();
            Assert.AreEqual(rig.Ramps.Count, elevator.Lifts.Count, "one lift per ramp");
            for (int i = 0; i < rig.Ramps.Count; i++)
            {
                var ramp = rig.Ramps[i];
                var lift = elevator.Lifts[i];
                string context = $"{stage}, {ramp.Prefix} ({ramp.Fit}, drop {elevator.PlatformDrop:F2})";
                TestContext.Out.WriteLine($"{context}: pitch {ramp.DownPitch:F1}°, lift {(lift.Active ? "aktiv" : "aus")}");
                if (ramp.Laid)
                {
                    Assert.IsTrue(ramp.Straight.gameObject.activeSelf && ramp.Ramp.gameObject.activeSelf, context);
                    Assert.IsFalse(lift.Active, $"{context}: no lift beside a laid ramp");
                    Vector3 a = ramp.Straight.position, b = ramp.Ramp.position, foot = ramp.Foot;
                    for (float t = 0; t <= 1.0001f; t += .1f)
                        Assert.Greater(Gap(miner, Vector3.Lerp(a, b, t)), -(BridgePlanner.StraightBuried + .3f), $"{context}: straight in the ground at {t:F1}");
                    for (float t = 0; t <= .75f; t += .05f)
                        Assert.Greater(Gap(miner, Vector3.Lerp(b, foot, t)), -(BridgePlanner.RampBuried + .3f), $"{context}: ramp in the ground at {t:F2}");
                    Assert.That(Gap(miner, foot), Is.InRange(-.9f, .3f), $"{context}: foot on the ground");
                    foreach (var support in new[] { ramp.Support, ramp.ExtraSupport })
                    {
                        if (!support || !support.gameObject.activeSelf) continue;
                        var info = ramp.Support.GetComponent<Art.ModelPart>();
                        Assert.That(Gap(miner, support.TransformPoint(Vector3.up * info.Bounds.min.y)), Is.InRange(-.7f, .3f), $"{context}: {support.name} stands on the ground");
                    }
                    Assert.That(Mathf.Abs(ramp.DownPitch), Is.LessThan(32), $"{context}: walkable");
                    continue;
                }
                Assert.IsFalse(ramp.Straight.gameObject.activeSelf || ramp.Ramp.gameObject.activeSelf, $"{context}: retracted");
                Assert.IsFalse(ramp.Support && ramp.Support.gameObject.activeSelf, $"{context}: support retracted with it");
                Assert.IsTrue(lift.Active, $"{context}: a grav lift replaces the ramp");
                Assert.That(Gap(miner, lift.GroundEnd), Is.InRange(GravLift.BodyHeight - .5f, GravLift.BodyHeight + .5f), $"{context}: lift lands on the ground");
                Assert.Greater(Vector3.Distance(lift.GroundEnd, centre), Vector3.Distance(root.TransformPoint(Vector3.up * rig.DeckHeight), centre) - EarthElevator.LiftRimBelowDeck - .5f,
                    $"{context}: on the rim, not on the pit floor");
                // Ride up from the rim, then back down.
                body.position = lift.GroundEnd;
                body.linearVelocity = Vector3.zero;
                yield return new WaitForFixedUpdate();
                miner.StartLift(lift, false);
                Assert.IsTrue(miner.OnLift, context);
                float deadline = Time.time + 20;
                while (miner.OnLift && Time.time < deadline) yield return null;
                Assert.IsFalse(miner.OnLift, $"{context}: ride up ends");
                yield return new WaitForSeconds(.6f);
                Vector3 local = root.InverseTransformPoint(body.position);
                Assert.Greater(local.y, rig.DeckHeight - .3f, $"{context}: arrived on the deck ({local})");
                Assert.Less(new Vector2(local.x, local.z).magnitude, elevator.PlatformRadius, $"{context}: on the platform");
                miner.StartLift(lift, true);
                deadline = Time.time + 20;
                while (miner.OnLift && Time.time < deadline) yield return null;
                Assert.IsFalse(miner.OnLift, $"{context}: ride down ends");
                yield return new WaitForSeconds(.6f);
                Assert.Less(Vector3.Distance(body.position, lift.GroundEnd), 1.5f, $"{context}: arrived at the rim");
                Assert.That(Gap(miner, body.position), Is.InRange(GravLift.BodyHeight - .6f, GravLift.BodyHeight + .6f), $"{context}: standing on the rim");
            }
            if (rig.Ramps[0].Laid)
            {
                // The capsule walks from the foot of the main ramp onto the deck.
                Vector3 foot = rig.Ramps[0].Foot;
                Vector3 target = root.TransformPoint(Vector3.up * rig.DeckHeight + Vector3.forward * (elevator.PlatformRadius - 2));
                Vector3 footUp = (foot - centre).normalized;
                Vector3 heading = Vector3.ProjectOnPlane(target - foot, footUp).normalized;
                body.position = foot + footUp * 1.3f - heading * 1.5f;
                body.linearVelocity = Vector3.zero;
                yield return new WaitForFixedUpdate();
                float deadline = Time.time + 12;
                while (Time.time < deadline)
                {
                    Vector3 toTarget = Vector3.ProjectOnPlane(target - body.position, (body.position - centre).normalized);
                    if (toTarget.magnitude < 1.5f) break;
                    Vector3 up = (body.position - centre).normalized;
                    body.linearVelocity = toTarget.normalized * 4 + up * Vector3.Dot(body.linearVelocity, up);
                    yield return new WaitForFixedUpdate();
                }
                Assert.Greater(root.InverseTransformPoint(body.position).y, rig.DeckHeight, $"{stage}: walked up the main ramp");
            }
        }

        private static IEnumerator BackOnDeck(EarthMining miner, Rigidbody body)
        {
            var rig = miner.Elevator.Rig;
            body.position = miner.Elevator.transform.TransformPoint(Vector3.forward * (rig.TowerFoot + 2.5f) + Vector3.up * (rig.DeckHeight + 1.15f));
            body.linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(.5f);
        }

        /// <summary>
        /// ENTSCHEIDUNGEN.md #200: the platform ends on the planet heart. The test starts 10 m above it (a restored depth,
        /// the shaft above is not part of the question), clears the core shell under the slab and waits for the sink.
        /// </summary>
        [UnityTest]
        public IEnumerator ThePlatformEndsOnTheHeartAndStaysReachable()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var body = miner.GetComponent<Rigidbody>();
            Vector3 centre = miner.Planet.transform.position;
            float heart = miner.Planet.Earth.PlanetHeartRadius;
            Assert.IsFalse(elevator.OnHeart);
            elevator.RestorePlatform(elevator.PlatformDrop + elevator.DropToHeart - 10, true);
            Assert.AreEqual(10, elevator.DropToHeart, .05f);
            Assert.IsFalse(elevator.OnHeart);
            Assert.IsNotNull(elevator.RockUnderPlatform(), "the scanner finds what stops the platform");
            Assert.AreEqual("platform.status.rock", elevator.RequestLower(), "surrounded by rock the button refuses");
            yield return new WaitForSeconds(3);
            Assert.AreEqual(10, elevator.DropToHeart, .05f, "surrounded by rock it never sinks");
            Assert.Greater(DigUnder(miner, 34, 12), 3000, "core shell under the slab and the balcony");
            yield return BackOnDeck(miner, body);
            yield return WaitForSink(miner, 1, body, rig.DeckHeight, 60);
            // The sink may come in two steps when the first measurement runs while chunks still rebuild.
            yield return SinkToHeart(elevator, 40);
            Assert.AreEqual("platform.status.onHeart", elevator.RequestLower());
            Assert.IsNull(elevator.RockUnderPlatform());
            float slab = Vector3.Distance(elevator.transform.TransformPoint(Vector3.up * rig.SlabBottom), centre);
            Assert.That(slab, Is.InRange(heart, heart + .7f), "the slab rests on the heart");
            Assert.AreEqual(0, miner.Planet.Data.IsSolid(Vector3Int.zero) ? 0 : 1, "the heart is untouched");
            // Every ramp is either laid or replaced by a lift that stands on solid ground.
            yield return new WaitForSeconds(EarthElevator.BridgeCheckSeconds + .5f);
            for (int i = 0; i < rig.Ramps.Count; i++)
            {
                var lift = elevator.Lifts[i];
                TestContext.Out.WriteLine($"{rig.Ramps[i].Prefix}: {rig.Ramps[i].Fit}, lift {lift.Active}, " +
                    $"landing {(lift.Active ? Vector3.Distance(lift.GroundEnd, centre) : 0):F2} m from the centre");
                Assert.IsTrue(rig.Ramps[i].Laid || lift.Active, $"{rig.Ramps[i].Prefix}: the deck stays reachable");
                if (!lift.Active) continue;
                Assert.That(Gap(miner, lift.GroundEnd), Is.InRange(GravLift.BodyHeight - .6f, GravLift.BodyHeight + .6f), "lift lands on the ground");
                body.position = lift.GroundEnd;
                body.linearVelocity = Vector3.zero;
                yield return new WaitForFixedUpdate();
                miner.StartLift(lift, false);
                float rideEnd = Time.time + 30;
                while (miner.OnLift && Time.time < rideEnd) yield return null;
                Assert.IsFalse(miner.OnLift, "ride up ends");
                yield return new WaitForSeconds(.5f);
                Assert.Greater(elevator.transform.InverseTransformPoint(body.position).y, rig.DeckHeight - .3f, "arrived on the deck");
            }
        }

        /// <summary>
        /// The slab first comes to rest on a stump while every leg already hangs above the indestructible heart. Taking the
        /// stump away later (also after loading) must bring it down, otherwise the finale could never start.
        /// </summary>
        [UnityTest]
        public IEnumerator AStumpUnderThePlatformHoldsItOnlyUntilItIsGone()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var body = miner.GetComponent<Rigidbody>();
            elevator.RestorePlatform(elevator.PlatformDrop + elevator.DropToHeart - 14, true);
            float inner = rig.KeepoutRadius + 2, top = rig.SlabBottom - 4;
            bool Stump(Vector3 local) => local.x > inner && local.x < inner + 4 && Mathf.Abs(local.z) < 2 && local.y < top;
            Assert.Greater(DigUnder(miner, 34, 12, Stump), 3000);
            yield return BackOnDeck(miner, body);
            yield return WaitForSink(miner, 1, body, rig.DeckHeight, 60);
            yield return new WaitForSeconds(2);
            Assert.AreEqual(EarthElevator.PlatformState.Standing, elevator.Platform);
            Assert.That(elevator.DropToHeart, Is.InRange(7f, 12f), "the stump carries the platform");
            Assert.AreEqual("platform.status.rock", elevator.RequestLower(), "the stump refuses the button");
            Assert.IsNotNull(elevator.RockUnderPlatform());
            elevator.RestorePlatform(elevator.PlatformSavedDrop, true);
            Assert.Greater(DigUnder(miner, 34), 20, "the rest of the stump");
            yield return BackOnDeck(miner, body);
            yield return SinkToHeart(elevator, 60);
        }

        [UnityTest]
        public IEnumerator PlatformSinksInStagesCarriesThePlayerAndKeepsWorking()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var freight = elevator.Freight;
            var body = miner.GetComponent<Rigidbody>();
            Vector3 startPose = elevator.transform.position;
            Vector3 up = elevator.transform.up;
            // Player stands on the inner walkway.
            Vector3 deck = elevator.transform.TransformPoint(Vector3.forward * (rig.TowerFoot + 2.5f) + Vector3.up * (rig.DeckHeight + 1.15f));
            body.position = deck;
            body.linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(EarthElevator.PlatformState.Standing, elevator.Platform);
            Assert.AreEqual(0, elevator.PlatformDrop);
            int planetBefore = miner.Planet.Data.SolidCount;
            yield return AssertAccess(miner, body, "landing");
            yield return BackOnDeck(miner, body);

            // Stage 1: ground 4 m below the origin. The ground round the shaft is left standing here (since #531 it
            // may be mined like any other): the slab takes it along.
            bool Pillar(Vector3 local) => new Vector2(local.x, local.z).magnitude < rig.KeepoutRadius;
            Assert.Greater(DigUnder(miner, 4, keep: Pillar), 1000);
            yield return WaitForSink(miner, 3, body, rig.DeckHeight);
            float first = elevator.PlatformDrop;
            Assert.AreEqual(first, Vector3.Dot(startPose - elevator.transform.position, up), .05f, "Moved along its own up axis");
            Assert.Greater(elevator.AnchorDelivered, 0, "The pillar top went into orbit");
            yield return AssertAccess(miner, body, "stage 1");

            // Stage 2: deeper. The player waits in the pit under the slab (B-09), and a save during the warning keeps the
            // current depth (B-10).
            Assert.Greater(DigUnder(miner, first + 5), 1000);
            body.position = elevator.transform.TransformPoint(new Vector3(rig.TowerFoot + 4, rig.SlabBottom - 1.4f, 0));
            body.linearVelocity = Vector3.zero;
            yield return Lower(elevator);
            bool sank = false, savedInWarning = false;
            float stageEnd = Time.time + 45;
            while (Time.time < stageEnd)
            {
                if (elevator.Platform == EarthElevator.PlatformState.Warning && !savedInWarning)
                {
                    string warningPath = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
                    try
                    {
                        miner.Crew.Save(warningPath);
                        var saved = Core.ExpeditionSnapshot.Read(warningPath);
                        Assert.AreEqual(elevator.PlatformDrop, saved.platformDrop, .01f, "warning save keeps the current depth");
                        Assert.Less(saved.platformDrop, elevator.PlatformTarget - 1, "not the target");
                    }
                    finally
                    {
                        File.Delete(warningPath);
                        File.Delete(warningPath + ".bak");
                    }
                    savedInWarning = true;
                }
                if (elevator.Platform != EarthElevator.PlatformState.Standing) sank = true;
                if (sank && elevator.Platform == EarthElevator.PlatformState.Standing) break;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(sank && savedInWarning, "stage 2 warned and sank");
            Assert.AreEqual(EarthElevator.PlatformState.Standing, elevator.Platform);
            Assert.GreaterOrEqual(elevator.PlatformDrop, first + 3);
            yield return new WaitForSeconds(.5f);
            Assert.Greater(elevator.transform.InverseTransformPoint(body.position).y, rig.DeckHeight - .3f, "lifted out from under the slab onto the deck");
            yield return AssertAccess(miner, body, "stage 2");
            yield return BackOnDeck(miner, body);

            // Everything still works: material arrives, the loader fills the barrel, the cannon fires, ports moved with the deck.
            Assert.IsFalse(freight.Hold, "released after the sinking");
            long arrived = CannonDriver.Arrived(freight, MaterialId.Stone);
            CannonDriver.Sell(miner, MaterialId.Stone, 3);
            Assert.AreEqual(arrived + 3 * Unit, CannonDriver.Arrived(freight, MaterialId.Stone));
            int completed = freight.CompletedContracts;
            CannonDriver.Harvest(miner);
            for (float end = Time.time + 2 * (EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds) + 3; Time.time < end && freight.CheckFire() != FireCheck.Ready;)
                yield return null;
            Assert.IsTrue(miner.RequestFire(), $"The cannon fires in the deep position ({freight.CheckFire()})");
            for (float end = Time.time + EarthFreight.ShotSeconds + 1; Time.time < end && freight.ShotFlying;) yield return null;
            Assert.AreEqual(completed + 1, freight.CompletedContracts);
            var port = rig.PortOf(1);
            Assert.AreEqual(rig.DeckHeight + 2.2f, elevator.transform.InverseTransformPoint(port.Root.position).y, .05f);
            Assert.Less(miner.Planet.Data.SolidCount, planetBefore);

            // Save in the deep position, change nothing, load: same depth, full material balance.
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                float depth = elevator.PlatformDrop;
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                var saved = Core.ExpeditionSnapshot.Read(path);
                Assert.AreEqual(depth, saved.platformDrop, .01f);
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(depth, elevator.PlatformDrop, .01f);
                Assert.AreEqual(depth, Vector3.Dot(startPose - elevator.transform.position, up), .05f);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
            // The loaded game lays the same access again.
            yield return AssertAccess(miner, body, "after loading");
        }

        /// <summary>
        /// B-09 rest: a vehicle parked in the pit under the slab is lifted onto the deck while the platform sinks, never
        /// pressed into or under it.
        /// </summary>
        /// <summary>
        /// #532: the cannon has no legs. It stands on a shaft that is fixed to the planet from its hub down into the heart
        /// and rides down on it: brake jaws open before the descent and close after it, the pinions roll with the depth,
        /// and the platform cuts the shaft off inside its hub.
        /// </summary>
        [UnityTest]
        public IEnumerator TheCannonRidesDownItsShaftToTheHeart()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var planet = miner.Planet;
            var body = miner.GetComponent<Rigidbody>();
            var shaft = elevator.Shaft;
            Assert.NotNull(shaft, "the model has a shaft");
            Assert.AreEqual(6, rig.DrivePinions);
            Assert.AreEqual(6, rig.DriveClamps);
            Transform Find(string name)
            {
                foreach (var t in rig.Model.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
                Assert.Fail(name + " missing");
                return null;
            }
            foreach (var t in rig.Model.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(t.name.StartsWith("SE_Leg_"), "the legs are gone");

            // Fixed to the planet, from the hub down into the heart.
            Vector3 centre = planet.transform.position, up = elevator.transform.up;
            float heart = planet.Earth.PlanetHeartRadius;
            Assert.AreEqual(planet.transform, shaft.Root.parent);
            Assert.AreEqual(shaft.Count, shaft.Showing);
            float slab = Vector3.Distance(elevator.transform.TransformPoint(new Vector3(0, rig.SlabBottom, 0)), centre);
            float deck = Vector3.Distance(elevator.transform.TransformPoint(new Vector3(0, rig.DeckHeight, 0)), centre);
            Assert.That(heart + shaft.Standing, Is.InRange(slab + 1, deck - .3f), "the shaft ends inside the hub");
            Assert.GreaterOrEqual(shaft.Count * shaft.Segment, shaft.Standing + ShaftPlan.HeartBite - .01f);
            Assert.Less((shaft.Count - 1) * shaft.Segment, shaft.Standing + ShaftPlan.HeartBite);
            Assert.NotNull(shaft.Foot);
            Assert.AreEqual(heart, Vector3.Distance(shaft.Foot.position, centre), .05f, "the anchor sits on the heart");
            Assert.IsTrue(shaft.Foot.gameObject.activeInHierarchy);

            // Highest and lowest point of everything of the shaft that is drawn (finest level).
            (float low, float high) Reach()
            {
                float low = float.MaxValue, high = float.MinValue;
                for (int i = 0; i < shaft.Root.childCount; i++)
                {
                    var piece = shaft.Root.GetChild(i);
                    if (!piece.gameObject.activeSelf || !piece.name.StartsWith("SE_Shaft_Segment")) continue;
                    var filter = piece.GetComponent<MeshFilter>();
                    foreach (var v in filter.sharedMesh.vertices)
                    {
                        float r = Vector3.Dot(piece.TransformPoint(v) - centre, up);
                        low = Mathf.Min(low, r);
                        high = Mathf.Max(high, r);
                    }
                }
                return (low, high);
            }
            var whole = Reach();
            Assert.AreEqual(heart + shaft.Standing, whole.high, .02f, "the top piece is whole at the landing");
            Assert.AreEqual(heart - ShaftPlan.HeartBite, whole.low, .02f, "the lowest piece is cut inside the heart");

            var clamp = Find("SE_Shaft_Clamp_01");
            var pinion = Find("SE_Shaft_Pinion_01");
            float way = clamp.GetComponent<Art.ModelPart>().TravelMax, pitch = pinion.GetComponent<Art.ModelPart>().Length;
            Vector3 clampRest = clamp.localPosition, rootAt = shaft.Root.position;
            Quaternion pinionRest = pinion.localRotation;

            // A descent: jaws open during the warning, stay open while it moves, close after the landing.
            Assert.Greater(DigUnder(miner, 5), 1000);
            yield return BackOnDeck(miner, body);
            yield return Lower(elevator);
            bool sank = false, openedBefore = false;
            for (float end = Time.time + 45; Time.time < end;)
            {
                float open = (clamp.localPosition - clampRest).magnitude;
                if (elevator.Platform == EarthElevator.PlatformState.Warning && Mathf.Approximately(elevator.PlatformDrop, 0) &&
                    open > way * .98f) openedBefore = true;
                if (elevator.Platform == EarthElevator.PlatformState.Sinking)
                {
                    sank = true;
                    if (elevator.PlatformDrop > .05f)
                    {
                        Assert.AreEqual(way, open, .005f, "the jaws are off the rails while the platform moves");
                        Assert.AreEqual(heart + shaft.Standing, Reach().high, .02f, "the shaft ends at the platform's cut");
                    }
                }
                if (sank && elevator.Platform == EarthElevator.PlatformState.Standing) break;
                yield return null;
            }
            Assert.IsTrue(sank, "the platform sank");
            Assert.IsTrue(openedBefore, "the jaws were open before the platform moved");
            yield return new WaitForSeconds(ShaftPlan.ReleaseSeconds + .3f);
            float drop = elevator.PlatformDrop;
            Assert.Greater(drop, 2);
            Assert.AreEqual(0, (clamp.localPosition - clampRest).magnitude, 1e-3f, "the jaws grip again");
            float turned = ShaftPlan.PinionAngle(drop, pitch);
            Assert.AreEqual(Mathf.Min(turned, 360 - turned), Quaternion.Angle(pinionRest, pinion.localRotation), .5f, "the pinion rolled the way down");
            Assert.Less(Vector3.Distance(rootAt, shaft.Root.position), 1e-3f, "the shaft stood still");
            Assert.AreEqual(whole.high - drop, Reach().high, .02f, "the platform took its way off the top of the shaft");
            Assert.AreEqual(whole.low, Reach().low, .02f);
            Assert.AreEqual(heart, Vector3.Distance(shaft.Foot.position, centre), .05f, "the anchor stayed on the heart");
            // The body ends with the shaft: solid beside the shaft below the slab, nothing above the deck.
            Physics.SyncTransforms();
            Vector3 below = elevator.transform.TransformPoint(new Vector3(rig.KeepoutRadius + 4, rig.SlabBottom - 2, 0));
            Vector3 axis = elevator.transform.TransformPoint(new Vector3(0, rig.SlabBottom - 2, 0));
            Assert.IsTrue(shaft.Body.Raycast(new Ray(below, (axis - below).normalized), out _, 20), "a body runs into the shaft");
            var capsule = (CapsuleCollider)shaft.Body;
            Vector3 bodyTop = capsule.transform.TransformPoint(capsule.center + Vector3.up * capsule.height * .5f);
            Assert.AreEqual(heart + shaft.Standing, Vector3.Dot(bodyTop - centre, up), .05f, "the body ends at the cut, inside the hub");

            // Whole pieces go into the hub one after the other; on the heart only a stub in the drive well is left.
            elevator.RestorePlatform(drop + shaft.Segment * 2, true);
            Assert.AreEqual(shaft.Count - ShaftPlan.Head(elevator.PlatformDrop, shaft.Segment, shaft.Count), shaft.Showing);
            Assert.Less(shaft.Showing, shaft.Count - 1);
            Assert.AreEqual(heart + shaft.Standing, Reach().high, .02f);
            elevator.RestorePlatform(elevator.PlatformDrop + elevator.DropToHeart, true);
            Assert.IsTrue(elevator.OnHeart);
            Assert.That(shaft.Standing, Is.InRange(.5f, rig.DeckHeight - rig.SlabBottom), "a stub inside the hub");
            Assert.AreEqual(heart + shaft.Standing, Reach().high, .02f);
            Assert.AreEqual(whole.low, Reach().low, .02f);
            // Back at the landing (another save): the whole shaft stands again.
            elevator.RestorePlatform(0, true);
            Assert.AreEqual(shaft.Count, shaft.Showing);
            Assert.AreEqual(whole.high, Reach().high, .02f);
        }

        [UnityTest]
        public IEnumerator AVehicleUnderTheSinkingSlabEndsOnTheDeck()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var root = elevator.transform;
            yield return new WaitForSeconds(.3f);
            Assert.Greater(DigUnder(miner, 4), 1000);
            Physics.SyncTransforms();
            // Park the hauler on the pit floor under the slab, between tower foot and rim.
            Vector3 above = root.TransformPoint(new Vector3(rig.TowerFoot + 4.5f, rig.SlabBottom - .4f, 0));
            Vector3 down = -(above - miner.Planet.transform.position).normalized;
            // The pit floor from the voxels (the collider mesh follows the dig a few frames later).
            var planet = miner.Planet;
            float distance = 0;
            while (distance < 30 && !planet.Data.IsSolid(Vector3Int.FloorToInt(
                       planet.transform.InverseTransformPoint(above + down * (distance + .1f)) / planet.CellSize)))
                distance += .1f;
            Assert.Less(distance, 30, "pit floor under the slab");
            Assert.Greater(distance, 2.5f, "Test setup: a pit under the slab");
            Vector3 floor = above + down * distance;
            var kind = Vehicles.VehicleKind.HoverHauler;
            var saved = miner.Vehicles.Capture(false);
            saved[(int)kind].owned = true;
            saved[(int)kind].rider = -1;
            saved[(int)kind].position = floor;
            saved[(int)kind].rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(root.forward, -down), -down);
            miner.Vehicles.Restore(saved, true);
            yield return null;
            Assert.IsTrue(miner.Vehicles.Owned(kind));
            Assert.IsTrue(Logistics.PlatformLowering.UnderSlab(root.InverseTransformPoint(floor), 1.9f, 3.15f, rig.SlabBottom,
                elevator.PlatformRadius) || root.InverseTransformPoint(floor).y < rig.SlabBottom, "Test setup: parked under the slab");

            yield return Lower(elevator);
            // The loader finishes its trip first (up to 13 s).
            float deadline = Time.time + 45;
            bool sank = false;
            while (Time.time < deadline)
            {
                if (elevator.Platform != EarthElevator.PlatformState.Standing) sank = true;
                Vector3 local = root.InverseTransformPoint(miner.Vehicles.Body(kind).position);
                bool inFootprint = new Vector2(local.x, local.z).magnitude < elevator.PlatformRadius - .5f;
                // Never inside the slab: either below its underside with headroom, or on the deck.
                if (inFootprint)
                    Assert.IsTrue(local.y + 1.9f <= rig.SlabBottom + .35f || local.y >= rig.DeckHeight - .3f,
                        $"Hauler pressed into the slab at drop {elevator.PlatformDrop:F2} (y {local.y:F2}, floor {root.InverseTransformPoint(floor)}, slab {rig.SlabBottom:F2}, deck {rig.DeckHeight:F2})");
                if (sank && elevator.Platform == EarthElevator.PlatformState.Standing) break;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(sank, "The platform sank");
            Assert.AreEqual(EarthElevator.PlatformState.Standing, elevator.Platform);
            Vector3 end = root.InverseTransformPoint(miner.Vehicles.Body(kind).position);
            Assert.GreaterOrEqual(end.y, rig.DeckHeight - .3f, "The hauler ended on the deck");
            Assert.IsTrue(elevator.OnDeck(miner.Vehicles.Body(kind).position), "and counts as parked on the deck");
            // It stays there: the parked-vehicle settling treats the deck as a carrying floor.
            yield return new WaitForSeconds(2.5f);
            Assert.IsTrue(elevator.OnDeck(miner.Vehicles.Body(kind).position), "still on the deck after settling");
        }

        /// <summary>
        /// #255: the platform never sinks by itself. With the deck free but rock under the ramps the button refuses
        /// ("stairs"); once the stairs are mined as well, the button lowers it.
        /// </summary>
        [UnityTest]
        public IEnumerator ThePlatformWaitsForTheButtonAndForTheStairs()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var body = miner.GetComponent<Rigidbody>();
            float rim = elevator.PlatformRadius + 1.6f;
            bool Stairs(Vector3 local) => new Vector2(local.x, local.z).magnitude > rim && !rig.OnBalcony(local, 1.6f);
            Assert.Greater(DigUnder(miner, 4, 0, Stairs), 1000, "deck and balcony dug, the stairs not");
            yield return BackOnDeck(miner, body);
            yield return new WaitForSeconds(3);
            Assert.AreEqual(EarthElevator.PlatformState.Standing, elevator.Platform, "nothing happens without the button");
            Assert.AreEqual(0, elevator.PlatformDrop);
            string answer = null;
            for (float end = Time.time + 5; Time.time < end && answer != "platform.status.stairsRock";)
            {
                answer = elevator.RequestLower();
                if (answer != "platform.status.stairsRock") yield return new WaitForSeconds(.25f);
            }
            Assert.AreEqual("platform.status.stairsRock", answer, "rock under the stairs refuses the button");
            Assert.AreEqual(Logistics.LowerCheck.StairsRock, elevator.LowerStatus(out _));
            yield return new WaitForSeconds(2);
            Assert.AreEqual(0, elevator.PlatformDrop, "and the platform stays");

            Assert.Greater(DigUnder(miner, 4), 200, "now the stairs");
            yield return new WaitForSeconds(3);
            Assert.AreEqual(0, elevator.PlatformDrop, "still nothing without the button");
            yield return WaitForSink(miner, 2, body, rig.DeckHeight);
        }

        [UnityTest]
        public IEnumerator AReplicaLaysTheSameBridgeAsTheHost()
        {
            // Guest path: the replica only receives the depth and lays bridge and lifts itself from its own terrain.
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var body = miner.GetComponent<Rigidbody>();
            Assert.Greater(DigUnder(miner, 4), 1000);
            elevator.Replica = true;
            try
            {
                elevator.RestorePlatform(3.5f, false);
                float deadline = Time.time + 10;
                while (Time.time < deadline && !Mathf.Approximately(elevator.PlatformDrop, 3.5f)) yield return null;
                Assert.AreEqual(3.5f, elevator.PlatformDrop, .01f, "the replica glides to the host depth");
                var replica = new BridgeFit[rig.Ramps.Count];
                var feet = new Vector3[rig.Ramps.Count];
                for (int i = 0; i < replica.Length; i++) { replica[i] = rig.Ramps[i].Fit; feet[i] = rig.Ramps[i].Foot; }
                yield return AssertAccess(miner, body, "replica");
                // The host at the same depth and terrain lays exactly the same.
                elevator.Replica = false;
                elevator.RestorePlatform(3.5f, true);
                for (int i = 0; i < replica.Length; i++)
                {
                    Assert.AreEqual(replica[i], rig.Ramps[i].Fit, rig.Ramps[i].Prefix);
                    Assert.Less(Vector3.Distance(feet[i], rig.Ramps[i].Foot), .05f, rig.Ramps[i].Prefix);
                }
            }
            finally
            {
                elevator.Replica = false;
            }
        }
    }
}
