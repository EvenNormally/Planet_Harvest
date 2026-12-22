using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Junction mast (plan chapters 9.2 and 9.3): fair arrival, the three rules, the demand signal, the holding loop, and
    /// that no rule ever creates or loses material.
    /// </summary>
    public class BeamJunctionTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const float Step = .5f;

        /// <summary>A store of limited size, or an endless one.</summary>
        private sealed class Store : IBeamSink
        {
            public readonly HarvestInventory Content;
            public Func<MaterialId, bool> Wants = _ => true;
            public bool Open = true;
            public Store(long capacity = long.MaxValue / 8) => Content = new HarvestInventory(capacity);
            public long Accept(HarvestInventory source, MaterialId material, long volume) =>
                Open && Wants(material) ? source.TransferTo(Content, material, volume) : 0;
        }

        /// <summary>Junction with arriving and leaving chains, stepped like the scene does it.</summary>
        private sealed class Net
        {
            public readonly BeamJunction Junction;
            public readonly List<(BeamChain chain, int id)> In = new List<(BeamChain, int)>();
            public readonly List<(BeamChain chain, Store store)> Out = new List<(BeamChain, Store)>();
            private readonly List<JunctionOutlet> outlets = new List<JunctionOutlet>();
            private float time;

            public Net(int tier, JunctionRule rule = JunctionRule.Even) => Junction = new BeamJunction(1, tier, false) { Rule = rule };

            private static BeamChain Chain(int first, int rest)
            {
                var chain = new BeamChain(6, 4, Step);
                chain.TrySetTier(0, first);
                chain.AddSegment(rest);
                chain.AddSegment(rest);
                return chain;
            }

            public BeamChain Arriving(int tier)
            {
                var chain = Chain(tier, tier);
                In.Add((chain, 10 + In.Count));
                return chain;
            }

            public Store Leaving(int tier, Store store = null)
            {
                store ??= new Store();
                var chain = Chain(Junction.Tier, tier);
                Out.Add((chain, store));
                outlets.Add(new JunctionOutlet
                {
                    Line = 100 + Out.Count, Hopper = chain.Hopper, Takes = m => store.Wants(m),
                    Room = m => store.Content.Capacity > long.MaxValue / 16 ? long.MaxValue
                        : Math.Max(0, store.Content.Free - chain.Hopper.AmountOf(m) - chain.Lane.AmountOf(m))
                });
                Junction.SetOutlets(outlets);
                return store;
            }

            public void Run(float seconds, Action<Net> each = null)
            {
                for (float end = time + seconds; time < end; time += Step)
                {
                    Junction.Begin(time);
                    each?.Invoke(this);
                    foreach (var (chain, id) in In) chain.Advance(Step, Junction.InletOf(id));
                    Junction.Distribute();
                    foreach (var (chain, store) in Out) chain.Advance(Step, store);
                }
            }

            public long Total(MaterialId material)
            {
                long total = Junction.Loop.AmountOf(material);
                foreach (var (chain, _) in In) total += chain.Hopper.AmountOf(material) + chain.Lane.AmountOf(material);
                foreach (var (chain, store) in Out)
                    total += chain.Hopper.AmountOf(material) + chain.Lane.AmountOf(material) + store.Content.AmountOf(material);
                return total;
            }
        }

        private static void Fill(BeamChain chain, params MaterialId[] materials)
        {
            foreach (var material in materials)
            {
                long volume = Math.Min(chain.Hopper.Free, chain.Hopper.Capacity / materials.Length - chain.Hopper.AmountOf(material));
                if (volume > 0) chain.Hopper.TryAdd(material, volume);
            }
        }

        private static float Rate(Net net, Store store, float seconds, Action<Net> feed)
        {
            long before = store.Content.Amount;
            net.Run(seconds, feed);
            return (store.Content.Amount - before) / (float)Unit / seconds * 60;
        }

        [Test]
        public void EvenSplitsTwoHundredCubicMetresInHalves()
        {
            var net = new Net(BeamTiers.MkII);
            var source = net.Arriving(BeamTiers.MkII);
            Store a = net.Leaving(BeamTiers.MkII), b = net.Leaving(BeamTiers.MkII);
            long left = 200 * Unit;
            net.Run(80, _ =>
            {
                long volume = Math.Min(left, source.Hopper.Free);
                if (volume > 0 && source.Hopper.TryAdd(MaterialId.Stone, volume)) left -= volume;
            });
            Assert.AreEqual(200 * Unit, a.Content.Amount + b.Content.Amount);
            Assert.AreEqual(100f, a.Content.Amount / (float)Unit, 4, "at most one step apart");
        }

        [Test]
        public void PriorityFillsTheFirstChainAndGivesTheRestToTheSecond()
        {
            var net = new Net(BeamTiers.MkIII, JunctionRule.Priority);
            var source = net.Arriving(BeamTiers.MkIII);
            Store slow = net.Leaving(BeamTiers.MkI), fast = net.Leaving(BeamTiers.MkII);
            // 600 m³/min = 5 m³ per step.
            void Feed(Net _) => source.Hopper.TryAdd(MaterialId.Stone, Math.Min(5 * Unit, source.Hopper.Free));
            net.Run(120, Feed);
            long before = fast.Content.Amount;
            float first = Rate(net, slow, 60, Feed);
            Assert.AreEqual(120, first, 120 * .06f);
            Assert.AreEqual(480, (fast.Content.Amount - before) / (float)Unit, 480 * .06f);
        }

        [Test]
        public void OverflowOnlyServesWhenNobodyElseTakes()
        {
            var net = new Net(BeamTiers.MkII, JunctionRule.Overflow);
            var source = net.Arriving(BeamTiers.MkII);
            Store main = net.Leaving(BeamTiers.MkII, new Store(40 * Unit)), overflow = net.Leaving(BeamTiers.MkII);
            long left = 70 * Unit;
            net.Run(60, _ =>
            {
                long volume = Math.Min(left, source.Hopper.Free);
                if (volume > 0 && source.Hopper.TryAdd(MaterialId.Stone, volume)) left -= volume;
            });
            Assert.AreEqual(40 * Unit, main.Content.Amount, "filled first");
            Assert.AreEqual(30 * Unit, overflow.Content.Amount, "only the rest");
        }

        [Test]
        public void ABlockedMaterialCirclesInTheLoopWhileTheOtherPasses()
        {
            var net = new Net(BeamTiers.MkII);
            var source = net.Arriving(BeamTiers.MkII);
            Store iron = net.Leaving(BeamTiers.MkII), copper = net.Leaving(BeamTiers.MkII);
            iron.Wants = m => m == MaterialId.IronOre;
            copper.Wants = m => m == MaterialId.CopperOre;
            net.Run(10, _ => Fill(source, MaterialId.IronOre, MaterialId.CopperOre));
            net.Junction.Begin(0);
            Assert.IsTrue(net.Junction.Takes(MaterialId.IronOre));
            // The iron store closes; the source goes on only with what is still wanted (demand signal).
            iron.Open = false;
            bool ironWanted = true;
            iron.Wants = m => m == MaterialId.IronOre && ironWanted;
            ironWanted = false;
            Assert.IsTrue(net.Junction.Takes(MaterialId.IronOre), "asked once per supply step");
            net.Junction.Begin(0);
            Assert.IsFalse(net.Junction.Takes(MaterialId.IronOre));
            Assert.AreEqual(0, net.Junction.Room(MaterialId.IronOre));
            long before = copper.Content.Amount;
            net.Run(30, _ =>
            {
                Assert.LessOrEqual(net.Junction.Loop.AmountOf(MaterialId.IronOre), net.Junction.Loop.Capacity / 2, "never more than half the loop");
                if (net.Junction.Room(MaterialId.CopperOre) > 0) Fill(source, MaterialId.CopperOre);
            });
            Assert.Greater(copper.Content.Amount, before, "copper runs on");
        }

        [Test]
        public void UnequalSourcesShareTheTrunkAndNoneStarves()
        {
            // Mk I (120) and two Mk III (1 920 each) into one Mk III trunk: the small one keeps its rate, the big ones share.
            var net = new Net(BeamTiers.MkIII);
            var small = net.Arriving(BeamTiers.MkI);
            BeamChain big = net.Arriving(BeamTiers.MkIII), other = net.Arriving(BeamTiers.MkIII);
            var store = net.Leaving(BeamTiers.MkIII);
            void Feed(Net _)
            {
                Fill(small, MaterialId.Stone);
                Fill(big, MaterialId.IronOre);
                Fill(other, MaterialId.CopperOre);
            }
            net.Run(60, Feed);
            long s = small.Delivered, b = big.Delivered, o = other.Delivered;
            Assert.AreEqual(1920, Rate(net, store, 60, Feed), 1920 * .06f, "the trunk is full");
            Assert.AreEqual(120, (small.Delivered - s) / (float)Unit, 120 * .2f);
            Assert.AreEqual(900, (big.Delivered - b) / (float)Unit, 900 * .2f);
            Assert.AreEqual(900, (other.Delivered - o) / (float)Unit, 900 * .2f);
        }

        [Test]
        public void RandomUseNeverCreatesOrLosesMaterial([Values(JunctionRule.Even, JunctionRule.Priority, JunctionRule.Overflow)] JunctionRule rule)
        {
            var random = new System.Random(4711);
            var materials = new[] { MaterialId.Stone, MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Soil };
            var added = new Dictionary<MaterialId, long>();
            foreach (var material in materials) added[material] = 0;
            var net = new Net(BeamTiers.MkII, rule);
            net.Arriving(BeamTiers.MkI);
            net.Arriving(BeamTiers.MkII);
            var stores = new[] { net.Leaving(BeamTiers.MkI, new Store(500 * Unit)), net.Leaving(BeamTiers.MkII) };
            int steps = 0;
            net.Run(5000, _ =>
            {
                foreach (var (chain, id) in net.In)
                {
                    var material = materials[random.Next(materials.Length)];
                    long volume = Math.Min(chain.Hopper.Free, random.Next(1, 3_000_001));
                    if (volume > 0 && chain.Hopper.TryAdd(material, volume)) added[material] += volume;
                    if (random.Next(20) == 0) chain.SetLinkOpen(random.Next(3), random.Next(2) == 0);
                }
                foreach (var store in stores) if (random.Next(15) == 0) store.Open = !store.Open;
                if (random.Next(40) == 0) net.Junction.Rule = (JunctionRule)random.Next(3);
                if (steps++ % 50 == 0) foreach (var material in materials) Assert.AreEqual(added[material], net.Total(material), material + " at step " + steps);
            });
            foreach (var material in materials) Assert.AreEqual(added[material], net.Total(material), material.ToString());
        }

        [Test]
        public void ASmallerTierIsRefusedWhileTheLoopHoldsTooMuch()
        {
            var junction = new BeamJunction(3, BeamTiers.MkII, false);
            Assert.AreEqual(BeamJunction.EndpointBase + 3, junction.EndpointId);
            Assert.IsTrue(BeamJunction.IsJunction(junction.EndpointId));
            Assert.IsFalse(BeamJunction.IsJunction(BeamJunction.EndpointBase));
            Assert.IsTrue(junction.Loop.TryAdd(MaterialId.Stone, 10 * Unit));
            Assert.IsFalse(junction.SetTier(BeamTiers.MkI));
            Assert.IsTrue(junction.SetTier(BeamTiers.MkIII));
            Assert.AreEqual(64 * Unit, junction.Loop.Capacity);
        }

        [Test]
        public void ASmallRestDoesNotWaitForeverBehindFullPackets()
        {
            var chain = new BeamChain(96, 4, Step);
            chain.TrySetTier(0, BeamTiers.MkIII);
            chain.AddSegment(BeamTiers.MkIII);
            var store = new Store();
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Soil, Unit));
            for (int i = 0; i < 40; i++)
            {
                chain.Hopper.TryAdd(MaterialId.IronOre, Math.Min(16 * Unit, chain.Hopper.Free));
                chain.Advance(Step, store);
            }
            Assert.AreEqual(Unit, store.Content.AmountOf(MaterialId.Soil));
        }

        [Test]
        public void MaterialsInAHopperTakeTurns()
        {
            var chain = new BeamChain(6, 4, Step);
            chain.AddSegment();
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Soil, 3 * Unit));
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.CopperOre, 3 * Unit));
            chain.Advance(2, null);
            Assert.AreEqual((MaterialId.CopperOre, MaterialId.Soil, MaterialId.CopperOre, MaterialId.Soil),
                (chain.Slot(0), chain.Slot(1), chain.Slot(2), chain.Slot(3)));
        }

        private static BeamChain Loaded()
        {
            var chain = new BeamChain(6, 4, Step);
            for (int i = 0; i < 3; i++) chain.AddSegment();
            chain.TrySetTier(2, BeamTiers.MkII);
            for (int i = 0; i < 12; i++)
            {
                chain.Hopper.TryAdd(i % 3 == 0 ? MaterialId.Soil : MaterialId.IronOre, Unit);
                chain.Advance(Step, null);
            }
            return chain;
        }

        [Test]
        public void SplittingAndJoiningAChainMovesEveryPacketAndGivesTheSameChainBack()
        {
            for (int node = 1; node <= 3; node++)
            {
                var chain = Loaded();
                string before = UnityEngine.JsonUtility.ToJson(chain.Capture());
                long volume = chain.Volume;
                Assert.Greater(volume, 5 * Unit, "precondition");
                var tail = new BeamChain(6, 4, Step);
                chain.SplitInto(node, tail);
                Assert.AreEqual((node, 3 - node), (chain.Segments, tail.Segments));
                Assert.AreEqual(volume, chain.Volume + tail.Volume, "nothing spilled at " + node);
                Assert.AreEqual(chain.NodeTier(node), tail.NodeTier(0), "the shared mast has one tier");
                chain.Append(tail);
                Assert.AreEqual(0, tail.Volume);
                Assert.AreEqual(before, UnityEngine.JsonUtility.ToJson(chain.Capture()), "split at " + node);
            }
        }

        private static BeamLineSnapshot Line(int id, int from, int into, params float[] x)
        {
            var chain = new BeamChain(6, 4, Step);
            for (int i = 1; i < x.Length; i++) chain.AddSegment();
            return new BeamLineSnapshot
            {
                id = id, from = from, endpoint = into > 0 ? BeamJunction.EndpointBase + into : 0, linked = true, chain = chain.Capture(),
                nodes = Array.ConvertAll(x, at => new UnityEngine.Vector3(at, 340, 0)), yaws = new float[x.Length], foundations = new float[x.Length]
            };
        }

        private static BeamJunctionSnapshot Mast(int id, float x) => new BeamJunctionSnapshot
            { id = id, node = new UnityEngine.Vector3(x, 340, 0), loop = new long[HarvestInventory.MaterialSlots], outlets = new int[0] };

        /// <summary>Hopper to junction 1, on to junction 2 over two ways, and an open end behind it.</summary>
        private static BeamNetworkSnapshot Diamond() => new BeamNetworkSnapshot
        {
            active = -1, nextLine = 5, nextJunction = 3, junctions = new[] { Mast(1, 6), Mast(2, 18) },
            lines = new[] { Line(1, 0, 1, 0, 6), Line(2, 1, 2, 6, 12, 18), Line(3, 1, 2, 6, 13, 18), Line(4, 2, 0, 18, 24) }
        };

        [Test]
        public void ASaveWithBrokenJunctionsIsRefused()
        {
            var settings = UnityEngine.ScriptableObject.CreateInstance<BeamSettings>();
            void Refused(string what, Action<BeamNetworkSnapshot> spoil)
            {
                var state = Diamond();
                spoil(state);
                Assert.Throws<System.IO.InvalidDataException>(() => BeamNetwork.Validate(state, settings, 340), what);
            }

            try
            {
                Assert.DoesNotThrow(() => BeamNetwork.Validate(Diamond(), settings, 340));
                var loaded = Diamond();
                loaded.junctions[0].loop[(int)MaterialId.Stone] = 2 * Unit;
                Assert.DoesNotThrow(() => BeamNetwork.Validate(loaded, settings, 340));
                Assert.AreEqual(2 * Unit, BeamNetwork.Holding(loaded, MaterialId.Stone), "the loop is part of the balance");
                Refused("the loop holds too much", s => s.junctions[0].loop[(int)MaterialId.Stone] = 100 * Unit);
                Refused("negative content", s => s.junctions[0].loop[(int)MaterialId.Stone] = -1);
                Refused("two masts with one id", s => s.junctions[1].id = 1);
                Refused("unknown rule", s => s.junctions[0].rule = 9);
                Refused("start is gone", s => s.lines[3].from = 7);
                Refused("target is gone", s => s.lines[0].endpoint = BeamJunction.EndpointBase + 7);
                Refused("shared node elsewhere", s => s.lines[1].nodes[0].x = 9);
                Refused("tiers differ", s => s.junctions[0].tier = BeamTiers.MkII);
                Refused("medium differs", s => s.junctions[0].water = true);
                Refused("a branch with sources of its own", s => s.lines[1].feeders = new[] { new BeamLinkRef(BeamDevice.Building, 3) });
                Refused("a circle", s =>
                {
                    s.lines[3] = Line(4, 2, 1, 18, 6);
                });
                Refused("too many ways out", s =>
                {
                    s.nextLine = 7;
                    s.lines = new[] { Line(1, 1, 0, 6), Line(2, 1, 0, 6), Line(3, 1, 0, 6), Line(4, 1, 0, 6) };
                    s.junctions = new[] { Mast(1, 6) };
                });
            }
            finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
    }
}
