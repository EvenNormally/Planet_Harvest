using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Save version 26 → 27: every beam chain gets a stable id, no amount and no connection changes.</summary>
    public class SnapshotV27Tests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static BeamLineSnapshot Line(int port, long hopper, long packet)
        {
            var chain = new BeamChain(6, 4, .5f);
            chain.AddSegment();
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, packet));
            chain.Advance(.5f, null);
            if (hopper > 0) Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, hopper));
            return new BeamLineSnapshot
            {
                nodes = new[] { Vector3.up * 340, Vector3.up * 340 + Vector3.right * 6 }, yaws = new float[2], foundations = new float[2],
                chain = chain.Capture(), port = port, linked = true
            };
        }

        private static ExpeditionSnapshot Version26() => new ExpeditionSnapshot
        {
            version = 26, host = new MinerSnapshot(),
            logistics = new BeamNetworkSnapshot { lines = new[] { Line(2, 3 * Unit, Unit), Line(0, 0, Unit), Line(3, 2 * Unit, Unit) }, active = 1, license = 2 }
        };

        [Test]
        public void ChainsAreNumberedInOrderAndNothingElseChanges()
        {
            var state = Version26();
            long before = state.Booked(MaterialId.Stone);
            Assert.AreEqual(8 * Unit, before, "precondition");
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            var logistics = state.logistics;
            Assert.AreEqual((1, 2, 3, 4), (logistics.lines[0].id, logistics.lines[1].id, logistics.lines[2].id, logistics.nextLine));
            Assert.AreEqual((2, 0, 3), (logistics.lines[0].port, logistics.lines[1].port, logistics.lines[2].port));
            Assert.AreEqual((1, 2), (logistics.active, logistics.license));
            Assert.AreEqual(before, state.Booked(MaterialId.Stone));
        }

        [Test]
        public void IdsOfACurrentStateStayAndSurviveJson()
        {
            var state = Version26();
            state.Upgrade(TestFreight.Act1());
            state.logistics.lines[0].id = 9;
            state.logistics.nextLine = 12;
            var back = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            back.Upgrade(TestFreight.Act1());
            back.logistics.AssignIds();
            Assert.AreEqual((9, 2, 3, 12), (back.logistics.lines[0].id, back.logistics.lines[1].id, back.logistics.lines[2].id, back.logistics.nextLine));
        }

        [Test]
        public void DoubleMissingAndUnissuedIdsAreRefused()
        {
            var settings = BeamSettings();
            var state = Version26().logistics;
            void Check() => BeamNetwork.Validate(state, settings, 1000);
            Assert.DoesNotThrow(Check, "an older state has no ids at all");
            state.AssignIds();
            Assert.DoesNotThrow(Check);
            state.lines[1].id = 1;
            Assert.Throws<InvalidDataException>(Check, "double");
            state.lines[1].id = 0;
            Assert.Throws<InvalidDataException>(Check, "missing");
            state.lines[1].id = state.nextLine;
            Assert.Throws<InvalidDataException>(Check, "not issued yet");
        }

        private static BeamSettings BeamSettings() =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<BeamSettings>("Assets/_Game/ScriptableObjects/TractorBeam.asset");
    }
}
