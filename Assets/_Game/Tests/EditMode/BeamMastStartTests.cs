using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Chains that start at a mast (save version 30): what a click sets, one mast is enough, nothing links by itself, funnels are
    /// loaded by hand only, and the number of chains counts only those with a target.
    /// </summary>
    public class BeamMastStartTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const float Radius = 340, Step = .5f;

        // ------------------------------------------------------------------ pure rules
        [Test]
        public void OnlyTheFirstNodeOfAnOrdinaryChainIsAFunnel()
        {
            Assert.IsTrue(BeamBuild.IsFunnel(0, false, false));
            Assert.IsFalse(BeamBuild.IsFunnel(1, false, false), "a mast behind it");
            Assert.IsFalse(BeamBuild.IsFunnel(0, true, false), "starts at a junction mast");
            Assert.IsFalse(BeamBuild.IsFunnel(0, false, true), "starts at a mast of its own");
        }

        [Test]
        public void TheCallerSaysWhatAClickSets()
        {
            Assert.AreEqual(BeamPart.Funnel, BeamBuild.Resolve(BeamPart.Funnel, true, true));
            Assert.AreEqual(BeamPart.Mast, BeamBuild.Resolve(BeamPart.Mast, false, false));
            Assert.AreEqual(BeamPart.Funnel, BeamBuild.Resolve(BeamPart.Auto, false, false), "older callers");
            Assert.AreEqual(BeamPart.Mast, BeamBuild.Resolve(BeamPart.Auto, true, false));
            Assert.IsTrue(BeamBuild.StartsChain(BeamPart.Mast, false, false), "a free mast");
            Assert.IsFalse(BeamBuild.StartsChain(BeamPart.Mast, true, false), "extends the open chain");
            Assert.IsTrue(BeamBuild.StartsChain(BeamPart.Mast, true, true), "a source starts a chain of its own");
            Assert.IsTrue(BeamBuild.StartsChain(BeamPart.Funnel, true, false));
        }

        [Test]
        public void ChainsWithoutATargetDoNotFillTheNetwork()
        {
            int limit = BeamBuild.ChainLimit(17, 3, 0);
            Assert.AreEqual(20, limit);
            Assert.IsFalse(BeamBuild.ChainsFull(limit - 1, 500, limit, 1024), "free masts do not count");
            Assert.IsTrue(BeamBuild.ChainsFull(limit, 0, limit, 1024));
            Assert.IsTrue(BeamBuild.ChainsFull(0, 1024, limit, 1024), "but they are not endless");
        }

        [Test]
        public void TheFirstSourceOrTargetDecidesTheMedium()
        {
            Assert.IsTrue(BeamBuild.MediumOpen(false, 0, false, 0));
            Assert.IsFalse(BeamBuild.MediumOpen(false, 1, false, 0));
            Assert.IsFalse(BeamBuild.MediumOpen(false, 0, true, 0));
            Assert.IsFalse(BeamBuild.MediumOpen(false, 0, false, 1));
            Assert.IsFalse(BeamBuild.MediumOpen(true, 0, false, 0), "a branch has the medium of its junction");
        }

        // ------------------------------------------------------------------ one mast
        private sealed class CountingSink : IBeamSink
        {
            public readonly HarvestInventory Store = new HarvestInventory(1000 * Unit);
            public bool Open = true;
            public long Accept(HarvestInventory source, MaterialId material, long volume) =>
                Open ? source.TransferTo(Store, material, volume) : 0;
        }

        [Test]
        public void OneMastHandsOverAtItsOwnRateAndNothingIsLost()
        {
            var chain = new BeamChain(6, 4, Step) { Direct = true };
            var sink = new CountingSink();
            long supplied = 3 * Unit + Unit * 4 / 10;
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, supplied));
            for (int step = 1; step <= 6; step++)
            {
                chain.Advance(Step, sink);
                Assert.AreEqual(Math.Min(supplied, step * chain.StepVolumeOf(0)), sink.Store.Amount, "step " + step);
                Assert.AreEqual(supplied, chain.Hopper.Amount + chain.Lane.Amount + sink.Store.Amount, "step " + step);
            }
            Assert.AreEqual(supplied, chain.Delivered);
            Assert.IsFalse(chain.Blocked);
        }

        [Test]
        public void OneMastWaitsForAClosedTargetAndABrokenLink()
        {
            var chain = new BeamChain(6, 4, Step) { Direct = true };
            var sink = new CountingSink { Open = false };
            chain.Hopper.TryAdd(MaterialId.Soil, 2 * Unit);
            chain.Advance(5, sink);
            Assert.IsTrue(chain.Blocked);
            Assert.AreEqual(2 * Unit, chain.Hopper.Amount);
            sink.Open = true;
            chain.SetLinkOpen(0, false);
            chain.Advance(5, sink);
            Assert.AreEqual(0, sink.Store.Amount, "out of reach");
            Assert.AreEqual(0, chain.FirstClosedLink);
            chain.SetLinkOpen(0, true);
            chain.Advance(5, sink);
            Assert.AreEqual(2 * Unit, sink.Store.Amount);
            Assert.AreEqual(0, chain.Hopper.Amount);
        }

        [Test]
        public void AFunnelAloneDeliversNothing()
        {
            var chain = new BeamChain(6, 4, Step);
            var sink = new CountingSink();
            chain.Hopper.TryAdd(MaterialId.Stone, 2 * Unit);
            chain.Advance(5, sink);
            Assert.AreEqual(0, sink.Store.Amount);
            Assert.AreEqual(2 * Unit, chain.Hopper.Amount);
        }

        [Test]
        public void AGuestSeesTheBufferOfOneMast()
        {
            var host = new[] { new BeamChain(6, 4, Step) { Direct = true } };
            var guest = new[] { new BeamChain(6, 4, Step) { Direct = true } };
            var none = Array.Empty<HarvestInventory>();
            var writer = new BeamContentWriter();
            writer.Reset(host, none);
            var sink = new CountingSink();
            for (int step = 0; step < 20; step++)
            {
                if (step % 5 == 0) host[0].Hopper.TryAdd(MaterialId.Stone, 2 * Unit);
                sink.Open = step < 8 || step > 12;
                host[0].Advance(Step, sink);
                guest[0].Coast(Step);
                string text = writer.Write(host, none);
                if (text != null) BeamContentWriter.Read(text, guest, none);
                Assert.AreEqual(host[0].Hopper.AmountOf(MaterialId.Stone), guest[0].Hopper.AmountOf(MaterialId.Stone), "step " + step);
                Assert.AreEqual(host[0].Blocked, guest[0].Blocked, "step " + step);
            }
        }

        // ------------------------------------------------------------------ save
        private static BeamLineSnapshot Line(int id, bool mastStart, params float[] x)
        {
            var chain = new BeamChain(6, 4, Step);
            for (int i = 1; i < x.Length; i++) chain.AddSegment();
            return new BeamLineSnapshot
            {
                id = id, mastStart = mastStart, linked = true, chain = chain.Capture(), nodes = Array.ConvertAll(x, at => new Vector3(at, Radius, 0)),
                yaws = new float[x.Length], foundations = new float[x.Length]
            };
        }

        private static BeamNetworkSnapshot State(params BeamLineSnapshot[] lines) =>
            new BeamNetworkSnapshot { active = -1, lines = lines, nextLine = lines.Length + 1, nextJunction = 1 };

        [Test]
        public void VersionTwentyNineKeepsItsFunnelsAndSources()
        {
            var line = Line(1, false, 0, 6);
            line.port = 2;
            line.feeders = new[] { new BeamLinkRef(BeamDevice.Building, 7), new BeamLinkRef(BeamDevice.RobotBox, 3) };
            line.chain.hopper[(int)MaterialId.Stone] = 2 * Unit;
            // A save of that version does not know the field at all.
            string json = JsonUtility.ToJson(new ExpeditionSnapshot { version = 29, host = new MinerSnapshot(), logistics = State(line),
                freight = new EarthFreight(TestFreight.Act1()).Capture() });
            StringAssert.Contains("\"mastStart\":false", json);
            var state = JsonUtility.FromJson<ExpeditionSnapshot>(json.Replace(",\"mastStart\":false", string.Empty));
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            var back = state.logistics.lines[0];
            Assert.IsFalse(back.mastStart, "its first node stays a funnel");
            Assert.AreEqual((1, 2, 2), (back.id, back.port, back.nodes.Length));
            CollectionAssert.AreEqual(line.feeders, back.feeders);
            Assert.AreEqual(2 * Unit, BeamNetwork.Holding(state.logistics, MaterialId.Stone));
        }

        [Test]
        public void MastStartSurvivesTheSave()
        {
            var state = new ExpeditionSnapshot { version = ExpeditionSnapshot.CurrentVersion, host = new MinerSnapshot(), logistics = State(Line(1, true, 0), Line(2, false, 30, 36)) };
            var back = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            back.Upgrade(TestFreight.Act1());
            Assert.IsTrue(back.logistics.lines[0].mastStart);
            Assert.AreEqual(1, back.logistics.lines[0].nodes.Length);
            Assert.IsFalse(back.logistics.lines[1].mastStart);
        }

        [Test]
        public void ASaveMayHoldSingleMastsAndManyFreeOnes()
        {
            var settings = ScriptableObject.CreateInstance<BeamSettings>();
            try
            {
                BeamNetworkSnapshot Many(int count, bool mastStart, bool target)
                {
                    var lines = new BeamLineSnapshot[count];
                    for (int i = 0; i < count; i++)
                    {
                        lines[i] = Line(i + 1, mastStart, i * .5f);
                        if (target) lines[i].endpoint = i + 1;
                    }
                    return State(lines);
                }
                void Check(BeamNetworkSnapshot state) => BeamNetwork.Validate(state, settings, Radius, 17);

                var one = State(Line(1, true, 0));
                one.lines[0].endpoint = 7;
                one.lines[0].chain.hopper[(int)MaterialId.Stone] = 3 * Unit;
                Assert.DoesNotThrow(() => Check(one));
                Assert.AreEqual(3 * Unit, BeamNetwork.Holding(one, MaterialId.Stone), "the buffer is part of the balance");
                int bound = 17 + BeamNetwork.MaxEndpointChains;
                Assert.DoesNotThrow(() => Check(Many(bound + 50, true, false)), "chains without a target do not count");
                Assert.DoesNotThrow(() => Check(Many(bound, true, true)));
                Assert.Throws<InvalidDataException>(() => Check(Many(bound + 1, true, true)));
                Assert.DoesNotThrow(() => Check(Many(settings.MaximumMasts, true, false)));
                Assert.Throws<InvalidDataException>(() => Check(Many(settings.MaximumMasts + 1, true, false)), "a first mast is a mast");
                Assert.DoesNotThrow(() => Check(Many(settings.MaximumMasts + 1, false, false)), "a funnel is none");
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void AChainCannotStartAtAJunctionAndAtItsOwnMast()
        {
            var settings = ScriptableObject.CreateInstance<BeamSettings>();
            try
            {
                var state = State(Line(1, false, 0, 6));
                state.nextJunction = 2;
                state.junctions = new[] { new BeamJunctionSnapshot { id = 1, node = new Vector3(0, Radius, 0), loop = new long[HarvestInventory.MaterialSlots], outlets = new int[0] } };
                state.lines[0].from = 1;
                Assert.DoesNotThrow(() => BeamNetwork.Validate(state, settings, Radius));
                state.lines[0].mastStart = true;
                Assert.Throws<InvalidDataException>(() => BeamNetwork.Validate(state, settings, Radius));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        // ------------------------------------------------------------------ network without a scene
        private sealed class Source : IBeamSource
        {
            public readonly HarvestInventory Store = new HarvestInventory(100 * Unit);
            public int SourceId { get; set; }
            public BeamDevice Device => BeamDevice.Building;
            public int Outlet => 0;
            public Vector3 OutletPosition { get; set; }
            public float SupplyRange => 12;
            public bool Available => true;
            public bool Water { get; set; }
            public bool Holds(MaterialId material) => Store.AmountOf(material) > 0;
            public long Supply(HarvestInventory hopper, MaterialId material, long limit) => Store.TransferTo(hopper, material, limit);
        }

        private sealed class Target : IBeamEndpoint
        {
            private readonly CountingSink sink = new CountingSink();
            public HarvestInventory Store => sink.Store;
            public int EndpointId { get; set; }
            public Vector3 InletPosition { get; set; }
            public IBeamSink Sink => sink;
            public bool Available => true;
            public bool Takes(MaterialId material) => material == MaterialId.Stone;
            public long Room(MaterialId material) => Store.FreeFor(material);
            public bool Sorts => false;
            public int MaxInputs => 1;
        }

        private GameObject root;
        private BeamSettings beam;

        [TearDown]
        public void Clear()
        {
            if (root) Object.DestroyImmediate(root);
            if (beam) Object.DestroyImmediate(beam);
        }

        /// <summary>A network with its planet and lift but without terrain, models and frames (Awake does not run in EditMode).</summary>
        private BeamNetwork Network(BeamNetworkSnapshot state)
        {
            root = new GameObject("Strahlnetz-Test");
            beam = ScriptableObject.CreateInstance<BeamSettings>();
            var elevator = root.AddComponent<EarthElevator>();
            typeof(EarthElevator).GetProperty(nameof(EarthElevator.Freight)).SetValue(elevator, new EarthFreight(TestFreight.Act1()));
            var network = root.AddComponent<BeamNetwork>();
            typeof(BeamNetwork).GetProperty(nameof(BeamNetwork.Settings)).SetValue(network, beam);
            Field("elevator").SetValue(network, elevator);
            Field("planet").SetValue(network, root.AddComponent<VoxelPlanet>());
            network.Restore(state);
            return network;
        }

        private static FieldInfo Field(string name)
        {
            var field = typeof(BeamNetwork).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, name);
            return field;
        }

        private static Source SourceAt(int id, float x, bool water = false) => new Source { SourceId = id, OutletPosition = new Vector3(x, Radius + 2, 0), Water = water };
        private static Target TargetAt(int id, float x) => new Target { EndpointId = id, InletPosition = new Vector3(x, Radius + 3, 6) };

        [Test]
        public void NothingLinksByProximity()
        {
            var network = Network(State(Line(1, true, 0), Line(2, false, 60, 66)));
            network.RegisterSource(SourceAt(7, 2));
            network.RegisterSource(SourceAt(8, 62));
            network.RegisterEndpoint(TargetAt(20, 0));
            network.RegisterEndpoint(TargetAt(21, 66));
            Assert.AreEqual(0, network.AdoptLegacyFeeders(), "only chains from before version 24 adopt their sources");
            foreach (var line in network.Lines)
            {
                Assert.AreEqual(0, line.FeederList.Count, "source of chain " + line.Id);
                Assert.IsFalse(line.HasTarget, "target of chain " + line.Id);
            }
            Assert.IsNull(network.Active, "no chain is open after loading unless it was saved open");
        }

        [Test]
        public void AnOldSaveStillAdoptsItsSourcesOnce()
        {
            var old = Line(1, false, 0, 6);
            old.linked = false;
            var network = Network(State(old));
            network.RegisterSource(SourceAt(7, 2));
            Assert.IsTrue(network.HasLegacyFeeders);
            Assert.AreEqual(1, network.AdoptLegacyFeeders());
            Assert.IsTrue(network.Lines[0].Feeds(new BeamLinkRef(BeamDevice.Building, 7)));
            Assert.AreEqual(0, network.AdoptLegacyFeeders());
        }

        [Test]
        public void AFunnelRefusesANewSourceAndKeepsItsOldOne()
        {
            var funnel = Line(1, false, 0, 6);
            var kept = new BeamLinkRef(BeamDevice.Building, 7);
            var fresh = new BeamLinkRef(BeamDevice.Building, 8);
            funnel.feeders = new[] { kept };
            var network = Network(State(funnel, Line(2, true, 0)));
            network.RegisterSource(SourceAt(7, 2));
            network.RegisterSource(SourceAt(8, -2));
            var line = network.Lines[0];
            Assert.IsTrue(line.IsFunnel(0));
            Assert.IsFalse(network.TryLinkFeeder(line, fresh, out string reason));
            Assert.AreEqual(BeamLinks.FunnelProblem, reason);
            CollectionAssert.AreEqual(new[] { kept }, line.FeederList);
            Assert.IsTrue(network.FeedActive(line, kept), "the old source keeps feeding it");
            var mast = network.Lines[1];
            Assert.IsFalse(mast.IsFunnel(0));
            Assert.IsTrue(network.TryLinkFeeder(mast, fresh, out reason), reason);
            CollectionAssert.AreEqual(new[] { fresh }, mast.FeederList);
        }

        [Test]
        public void TheFirstSourceMakesAFreeMastAWaterLine()
        {
            var network = Network(State(Line(1, true, 0)));
            network.RegisterSource(SourceAt(7, 2, true));
            network.RegisterSource(SourceAt(8, -2));
            var line = network.Lines[0];
            Assert.IsTrue(network.TryLinkFeeder(line, new BeamLinkRef(BeamDevice.Building, 7), out string reason), reason);
            Assert.IsTrue(line.Water);
            Assert.IsFalse(network.TryLinkFeeder(line, new BeamLinkRef(BeamDevice.Building, 8), out reason));
            Assert.AreEqual("link.medium", reason);
        }

        [Test]
        public void OneMastBetweenASourceAndATargetDelivers()
        {
            var network = Network(State(Line(1, true, 0), Line(2, false, 0)));
            var source = SourceAt(7, 2);
            var target = TargetAt(20, 0);
            long supplied = 9 * Unit + 1234;
            Assert.IsTrue(source.Store.TryAdd(MaterialId.Stone, supplied));
            network.RegisterSource(source);
            network.RegisterEndpoint(target);
            Assert.AreEqual("link.needsMast", network.TargetProblem(network.Lines[1], 0, 20, out _), "a funnel alone reaches nothing");
            var line = network.Lines[0];
            Assert.AreEqual((1, 0), (line.Masts, line.MastCount));
            Assert.IsTrue(network.TryLinkFeeder(line, new BeamLinkRef(BeamDevice.Building, 7), out string reason), reason);
            Assert.IsTrue(network.TrySetTarget(line, 0, 20, out reason, out _), reason);
            Assert.IsTrue(network.IsConnected(line));
            // The two halves of a frame that need no scene: sources into the buffer, buffer into the target.
            var supply = typeof(BeamNetwork).GetMethod("SupplyFromSources", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(supply);
            for (int step = 0; step < 20; step++)
            {
                supply.Invoke(network, null);
                line.Chain.Advance(Step, target.Sink);
                Assert.AreEqual(supplied, source.Store.Amount + line.Chain.Hopper.Amount + line.Chain.Lane.Amount + target.Store.Amount, "step " + step);
            }
            Assert.AreEqual(supplied, target.Store.AmountOf(MaterialId.Stone));
            Assert.AreEqual(supplied, line.Chain.Delivered);
        }

        [Test]
        public void MastsAndTargetsAreCountedPerChain()
        {
            var aimed = Line(3, false, 60, 66);
            aimed.endpoint = 20;
            var network = Network(State(Line(1, true, 0), Line(2, false, 30), aimed));
            Assert.AreEqual(1, network.TargetedLines);
            Assert.AreEqual(2, network.TotalMasts, "the first mast and the one behind the funnel");
        }

        [Test]
        public void TheLayoutStampAndTheSaveKnowTheFirstMast()
        {
            var network = Network(State(Line(1, false, 0)));
            int stamp = network.StampLayout();
            Assert.AreEqual(stamp, network.StampLayout(), "nothing changed");
            Assert.IsFalse(network.Capture().lines[0].mastStart);
            network.Restore(State(Line(1, true, 0)));
            Assert.AreNotEqual(stamp, network.StampLayout(), "guests need the new layout");
            Assert.IsTrue(network.Lines[0].MastStart);
            Assert.IsTrue(network.Capture().lines[0].mastStart);
        }
    }
}
