using System;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>Beam tier Mk IV, the hover node (ENTSCHEIDUNGEN.md #197): pure rules, throughput, save and finale.</summary>
    public class HoverNodeTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private sealed class Sink : IBeamSink
        {
            public readonly HarvestInventory Store = new HarvestInventory(1000000 * Unit);

            public long Accept(HarvestInventory source, MaterialId material, long volume) => source.TransferTo(Store, material, volume);
        }

        private static BeamChain Chain(params int[] tiers)
        {
            var chain = new BeamChain(6, 4, .5f);
            Assert.IsTrue(chain.TrySetTier(0, tiers[0]));
            for (int i = 1; i < tiers.Length; i++) chain.AddSegment(tiers[i]);
            return chain;
        }

        [Test]
        public void OnlyMkFourHoversAndTheHoverRuleAllowsTwelveMetres()
        {
            Assert.AreEqual(3, BeamTiers.MkIV, "Tier numbers are save data: Mk IV is appended as 3");
            for (int tier = BeamTiers.MkI; tier <= BeamTiers.MkIII; tier++) Assert.IsFalse(BeamTiers.Hovers(tier));
            Assert.IsTrue(BeamTiers.Hovers(BeamTiers.MkIV));
            Assert.AreEqual("IV", BeamTiers.Numeral(BeamTiers.MkIV));
            Assert.IsNull(BeamTiers.HoverProblem(0), "Standing on the ground is fine");
            Assert.IsNull(BeamTiers.HoverProblem(BeamTiers.HoverMaxHeight));
            Assert.AreEqual("place.hoverTooHigh", BeamTiers.HoverProblem(BeamTiers.HoverMaxHeight + .5f));
            Assert.AreEqual("place.hoverTooHigh", BeamTiers.HoverProblem(-1), "No ground below within reach");
            Assert.AreEqual(12f, BeamTiers.HoverMaxHeight);
        }

        [Test]
        public void AMkFourChainCarriesFourThousandEightHundredCubicMetresPerMinute()
        {
            var sink = new Sink();
            var chain = Chain(BeamTiers.MkIV, BeamTiers.MkIV, BeamTiers.MkIV);
            Assert.AreEqual(384 * Unit, chain.Hopper.Capacity, "Mk IV hopper holds 384 m³");
            for (int step = 0; step < 240; step++)
            {
                chain.Hopper.TryAdd(MaterialId.Stone, Math.Min(40 * Unit, chain.Hopper.Free));
                chain.Advance(.5f, sink);
            }
            Assert.AreEqual(4800f, chain.CubicMetresPerMinute, .01f);
            // One Mk III mast in the chain caps it at (at most) 1 920 m³/min: the slowest node limits, hovering or not.
            var mixed = Chain(BeamTiers.MkIV, BeamTiers.MkIII, BeamTiers.MkIV);
            for (int step = 0; step < 240; step++)
            {
                mixed.Hopper.TryAdd(MaterialId.Stone, Math.Min(40 * Unit, mixed.Hopper.Free));
                mixed.Advance(.5f, sink);
            }
            Assert.LessOrEqual(mixed.CubicMetresPerMinute, 1920f + .01f);
            Assert.Less(mixed.CubicMetresPerMinute, chain.CubicMetresPerMinute / 2);
            Assert.AreEqual(BeamBottleneck.Section, mixed.FindBottleneck(out int node));
            Assert.AreEqual(1, node, "The Mk III mast is the bottleneck");
        }

        [Test]
        public void ANetworkWithHoverNodesRoundTripsPoseTierAndLicence()
        {
            var settings = ScriptableObject.CreateInstance<BeamSettings>();
            try
            {
                var chain = Chain(BeamTiers.MkIV, BeamTiers.MkIII, BeamTiers.MkIV);
                chain.Hopper.TryAdd(MaterialId.IronOre, 200 * Unit);
                var nodes = new[] { new Vector3(1, 101, 2), new Vector3(9, 108.5f, 2), new Vector3(20, 112, 3) };
                var state = new BeamNetworkSnapshot
                {
                    lines = new[]
                    {
                        new BeamLineSnapshot
                        {
                            nodes = nodes, yaws = new[] { 0f, 45f, 90f }, foundations = new[] { 0f, .4f, 0f }, port = 1,
                            chain = chain.Capture()
                        }
                    },
                    active = -1, license = BeamTiers.MkIV
                };
                BeamNetwork.Validate(state, settings, 150, 17);
                var copy = JsonUtility.FromJson<BeamNetworkSnapshot>(JsonUtility.ToJson(state));
                BeamNetwork.Validate(copy, settings, 150, 17);
                Assert.AreEqual(BeamTiers.MkIV, copy.license);
                CollectionAssert.AreEqual(new[] { BeamTiers.MkIV, BeamTiers.MkIII, BeamTiers.MkIV }, copy.lines[0].chain.tiers);
                CollectionAssert.AreEqual(nodes, copy.lines[0].nodes, "The hover anchor is saved like any node");
                CollectionAssert.AreEqual(new[] { 0f, 45f, 90f }, copy.lines[0].yaws);
                var restored = new BeamChain(6, 4, .5f);
                restored.Restore(copy.lines[0].chain);
                Assert.AreEqual(200 * Unit, restored.Hopper.Amount);
                Assert.AreEqual(BeamTiers.MkIV, restored.NodeTier(2));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void VersionNineteenSavesStepToTwentyWithoutChanges()
        {
            var state = new ExpeditionSnapshot
            {
                version = 19,
                logistics = new BeamNetworkSnapshot { lines = Array.Empty<BeamLineSnapshot>(), active = -1, license = BeamTiers.MkIII }
            };
            state.Upgrade(TestFreight.Act1());
            Assert.GreaterOrEqual(ExpeditionSnapshot.CurrentVersion, 21);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(BeamTiers.MkIII, state.logistics.license, "The licence stays; Mk IV is bought, never granted");
        }

        [Test]
        public void TheFinaleDrainsAMkFourChainExactlyOnce()
        {
            var sink = new Sink();
            var chain = Chain(BeamTiers.MkIV, BeamTiers.MkIV, BeamTiers.MkIV);
            chain.Hopper.TryAdd(MaterialId.Stone, 384 * Unit);
            // Fill the lane without a target: packets wait in the slots.
            var closed = new ClosedSink();
            for (int step = 0; step < 10; step++) chain.Advance(.5f, closed);
            long inChain = chain.Hopper.Amount + chain.Lane.Amount;
            Assert.AreEqual(384 * Unit, inChain, "Nothing is lost while the target refuses");
            Assert.Greater(chain.Lane.Amount, 0, "Packets are under way");
            var catcher = new HarvestInventory(10000 * Unit);
            Assert.AreEqual(inChain, chain.DrainTo(catcher, null));
            Assert.AreEqual(384 * Unit, catcher.Amount);
            Assert.AreEqual(0, chain.Hopper.Amount + chain.Lane.Amount);
            Assert.AreEqual(0, chain.DrainTo(catcher, null), "A second drain finds nothing");
        }

        private sealed class ClosedSink : IBeamSink
        {
            public long Accept(HarvestInventory source, MaterialId material, long volume) => 0;
        }
    }
}
