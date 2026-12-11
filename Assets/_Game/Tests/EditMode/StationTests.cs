using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Planets;
using PlanetHarvest.Station;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace PlanetHarvest.Tests
{
    public class StationTests
    {
        [Test]
        public void VersionFiveSavesLoadWithEveryoneOnThePlanet()
        {
            var state = new ExpeditionSnapshot
            {
                version = 5, host = new MinerSnapshot { location = 1 }, guest = new MinerSnapshot { location = 1 }, stationPhase = .7f
            };
            state.Upgrade(null);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual((int)CrewLocation.Planet, state.host.location);
            Assert.AreEqual((int)CrewLocation.Planet, state.GuestAt(1).location, "the guest became seat 1 (version 23)");
            Assert.AreEqual(0, state.stationPhase);
        }

        [Test]
        public void VersionSixMastChainsLoadWithoutPosesAndPoseArraysAreChecked()
        {
            var state = new ExpeditionSnapshot
            {
                version = 6, logistics = new Logistics.BeamNetworkSnapshot { nodes = new[] { Vector3.up * 48 }, yaws = new[] { 30f } }
            };
            state.Upgrade(null);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.IsNull(state.logistics.yaws, "Version 6 carries aimed points only; poses are settled on load");
            Assert.IsNull(state.logistics.foundations);
            var settings = UnityEngine.ScriptableObject.CreateInstance<Logistics.BeamSettings>();
            var broken = new Logistics.BeamNetworkSnapshot
            {
                nodes = new[] { Vector3.up * 48 }, yaws = new[] { 0f, 15f }, foundations = new[] { .5f },
                chain = new Logistics.BeamChainSnapshot()
            };
            Assert.Throws<System.IO.InvalidDataException>(() => Logistics.BeamNetwork.Validate(broken, settings, 54));
            UnityEngine.Object.DestroyImmediate(settings);
        }

        [Test]
        public void CrewLocationValuesAreStable()
        {
            Assert.AreEqual(0, (int)CrewLocation.Planet);
            Assert.AreEqual(1, (int)CrewLocation.Station);
        }

        [Test]
        public void BankAndPadChecksUseStationLocalCoordinates()
        {
            Assert.IsTrue(SpaceStationHub.NearBank(SpaceStationHub.BankLocal + new Vector3(0, 1.1f, -2.6f)));
            Assert.IsFalse(SpaceStationHub.NearBank(SpaceStationHub.PadLocal + Vector3.up));
            Assert.IsTrue(SpaceStationHub.OnPad(SpaceStationHub.PadLocal + Vector3.up * 1.2f));
            Assert.IsFalse(SpaceStationHub.OnPad(Vector3.up * 1.2f), "The deck centre is not the pad");
        }

        [Test]
        public void StationGravityPullsTowardsTheDeckAndCarriesRidersWithTheFrame()
        {
            var frame = new GameObject("Station").transform;
            try
            {
                frame.SetPositionAndRotation(new Vector3(0, 150, 0), Quaternion.Euler(90, 0, 0));
                var gravity = new StationGravity(frame);
                gravity.Record(frame.position, frame.rotation, .02f);
                Assert.That(gravity.Up(Vector3.zero), Is.EqualTo(frame.up).Using(Vector3EqualityComparer.Instance));
                Assert.That(gravity.Acceleration(Vector3.zero, 9.81f), Is.EqualTo(-frame.up * 9.81f).Using(Vector3EqualityComparer.Instance));
                // The frame moves 0.1 m along +X in one 0.02 s step: a rider gets 5 m/s.
                gravity.Record(frame.position + Vector3.right * .1f, frame.rotation, .02f);
                Assert.That(gravity.FrameVelocity(frame.position + frame.up), Is.EqualTo(Vector3.right * 5).Using(new Vector3EqualityComparer(1e-3f)));
                var planet = new PlanetGravity(frame);
                Assert.AreEqual(Vector3.zero, planet.FrameVelocity(Vector3.one));
                Assert.AreEqual(Quaternion.identity, planet.FrameTurn);
            }
            finally { Object.DestroyImmediate(frame.gameObject); }
        }
    }
}
