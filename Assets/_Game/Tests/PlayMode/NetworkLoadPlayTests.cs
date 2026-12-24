using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Large beam networks (LOGISTIKNETZ_PLAN.md chapter 13): 64 chains with 16 Mk III masts each around the elevator, all of
    /// them full of cargo. Writes frame time, network time and allocations to the log for the report.
    /// </summary>
    public class NetworkLoadPlayTests
    {
        public const int Chains = 64, MastsPerChain = 16;

        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        /// <summary>A target that takes everything, so that the chains keep moving.</summary>
        private sealed class Drain : IBeamEndpoint, IBeamSink
        {
            private readonly HarvestInventory taken = new HarvestInventory(long.MaxValue / 4);
            public long Taken(MaterialId material) => taken.AmountOf(material);
            public int EndpointId { get; }
            public Vector3 InletPosition { get; }
            public IBeamSink Sink => this;
            public bool Available => true;
            public bool Sorts => false;
            public int MaxInputs => 1;

            public Drain(int id, Vector3 inlet)
            {
                EndpointId = id;
                InletPosition = inlet;
            }

            public bool Takes(MaterialId material) => material != MaterialId.Water;
            public long Room(MaterialId material) => long.MaxValue;

            public long Accept(HarvestInventory lane, MaterialId material, long offer) => lane.TransferTo(taken, material, offer);
        }

        /// <summary>The network as a save would bring it: chains running away from the elevator like spokes.</summary>
        internal static BeamNetworkSnapshot Spokes(EarthMining miner, int chains, int masts, int firstEndpoint, List<Vector3> ends)
        {
            var settings = miner.Beams.Settings;
            var dock = miner.Elevator.transform;
            var lines = new BeamLineSnapshot[chains];
            for (int c = 0; c < chains; c++)
            {
                float angle = c * Mathf.PI * 2 / chains;
                var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var nodes = new Vector3[masts + 1];
                var beam = new BeamChain(settings.HopperCubicMetres, settings.SlotsPerSegment, settings.StepSeconds);
                beam.TrySetTier(0, BeamTiers.MkIII);
                for (int i = 0; i <= masts; i++)
                {
                    Vector3 n = miner.Placement.ToLocal(dock.position + dock.TransformDirection(direction * (45 + i * 13))).normalized;
                    nodes[i] = n * miner.Planet.Earth.SurfaceRadius(n);
                    if (i > 0) beam.AddSegment(BeamTiers.MkIII);
                }
                ends.Add(miner.Placement.ToWorld(nodes[masts]));
                lines[c] = new BeamLineSnapshot
                {
                    id = c + 1, nodes = nodes, yaws = new float[masts + 1], foundations = new float[masts + 1], linked = true,
                    endpoint = firstEndpoint + c, chain = beam.Capture()
                };
            }
            return new BeamNetworkSnapshot { lines = lines, active = -1, license = BeamTiers.MkIII, nextLine = chains + 1, nextJunction = 1 };
        }

        /// <summary>Tops every hopper up with four materials; adds what it put in to <paramref name="fed"/>.</summary>
        private static void Fill(BeamNetwork beams, long[] fed = null)
        {
            var lines = beams.Lines;
            for (int l = 0; l < lines.Count; l++)
            {
                var hopper = lines[l].Chain.Hopper;
                long share = hopper.Capacity / 4;
                for (int m = 1; m <= 4; m++)
                {
                    long missing = Math.Min(share - hopper.AmountOf((MaterialId)m), hopper.Free);
                    if (missing > 0 && hopper.TryAdd((MaterialId)m, missing) && fed != null) fed[m] += missing;
                }
            }
        }

        [UnityTest, Category("Profiling"), Timeout(300000)]
        public IEnumerator NetAThousandMastsStayWithinTheBudget()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(3);
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var beams = miner.Beams;
            var eye = miner.GetComponentInChildren<Camera>().transform;
            yield return Measure(beams, "leer");

            const int firstEndpoint = 900000;
            var ends = new List<Vector3>();
            var state = Spokes(miner, Chains, MastsPerChain, firstEndpoint, ends);
            for (int c = 0; c < ends.Count; c++) beams.RegisterEndpoint(new Drain(firstEndpoint + c, ends[c] + (ends[c] - miner.Planet.transform.position).normalized * 5));
            beams.Restore(state);
            Assert.AreEqual(Chains * MastsPerChain, beams.TotalMasts);
            for (float t = 0; t < 12; t += Time.deltaTime) { Fill(beams); yield return null; }
            Assert.IsTrue(beams.Lines.All(l => beams.IsConnected(l) && l.Chain.LumpCount > MastsPerChain), "every chain carries cargo");
            float sunk = 0;
            for (int l = 0; l < beams.Lines.Count; l++)
                for (int i = 0; i < beams.Lines[l].NodeCount; i++)
                    sunk = Mathf.Max(sunk, state.lines[l].nodes[i].magnitude - beams.Lines[l].NodeLocal(i).magnitude);
            Debug.Log($"QA-020 tiefster Mast {sunk:F2} m unter seinem Platz");
            yield return Measure(beams, "1024 Masten, Blick vom Boden");

            miner.GetComponent<Player.RadialPlayer>().enabled = false;
            Vector3 up = (eye.position - miner.Planet.transform.position).normalized;
            Vector3 above = miner.Elevator.transform.position + up * 60 + miner.Elevator.transform.forward * 130;
            eye.SetPositionAndRotation(above, Quaternion.LookRotation(miner.Elevator.transform.position - above, up));
            yield return GameDriver.Evidence("grossnetz_oben", 1f);
            yield return Measure(beams, "1024 Masten, Blick von oben");
        }

        /// <summary>
        /// A guest at a network of a thousand masts: size of the layout, running content per second, and the same amounts on
        /// both sides (scenarios 23 and 25).
        /// </summary>
        [UnityTest, Category("Profiling"), Timeout(300000)]
        public IEnumerator NetAGuestFollowsAThousandMasts()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(3);
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var beams = miner.Beams;
            const int firstEndpoint = 900000;
            var ends = new List<Vector3>();
            var state = Spokes(miner, Chains, MastsPerChain, firstEndpoint, ends);
            for (int c = 0; c < ends.Count; c++) beams.RegisterEndpoint(new Drain(firstEndpoint + c, ends[c] + (ends[c] - miner.Planet.transform.position).normalized * 5));
            beams.Restore(state);
            for (float t = 0; t < 12; t += Time.deltaTime) { Fill(beams); yield return null; }
            string layout = JsonUtility.ToJson(beams.Capture());
            miner.Crew.Host(24797);
            using (var guest = new TestWorld.GuestProbe(miner.Planet, "grossnetz", beams.Settings))
            {
                guest.Join(24797);
                for (float end = Time.realtimeSinceStartup + 20; !guest.Ready && Time.realtimeSinceStartup < end;) { Fill(beams); guest.Tick(); yield return null; }
                Assert.IsTrue(guest.Ready);
                for (float t = 0; t < 3; t += Time.deltaTime) { Fill(beams); guest.Tick(); yield return null; }
                long before = guest.BeamBytes, all = guest.BytesReceived;
                int layouts = guest.Layouts, exact = 0;
                float started = Time.time;
                while (Time.time - started < 10)
                {
                    Fill(beams);
                    guest.Tick();
                    yield return null;
                }
                float seconds = Time.time - started, content = (guest.BeamBytes - before) / seconds / 1024;
                Debug.Log($"QA-020 Gast bei 1024 Masten: Strahlinhalt {content:F1} KB/s, alles {(guest.BytesReceived - all) / seconds / 1024:F0} KB/s, " +
                    $"Layout {layout.Length / 1024} KB, {guest.Layouts - layouts} Layouts in {seconds:F0} s");
                Assert.AreEqual(Chains, guest.Chains);
                Assert.LessOrEqual(content, 40, "running content per guest");
                Assert.LessOrEqual(layout.Length / 1024, 400, "network in the join packet");
                // Without new cargo the beams run on; the guest shows the host's amounts whenever a packet has just arrived.
                for (float end = Time.time + 5; Time.time < end && exact == 0;)
                {
                    guest.Tick();
                    var now = beams.Capture();
                    if (Enumerable.Range(1, 4).All(m => guest.InBeams((MaterialId)m) == BeamNetwork.Holding(now, (MaterialId)m))) exact++;
                    yield return null;
                }
                Assert.Greater(exact, 0, "the guest has exactly the host's amounts");
            }
            miner.Crew.StopSession();
        }

        /// <summary>
        /// Scenario 24: a thousand masts in full flow at four times the speed while masts are taken out and chains split
        /// at new junctions at random. Nothing appears or vanishes.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator NetRandomRebuildingOfAThousandMastsLosesNothing()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(3);
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var beams = miner.Beams;
            const int firstEndpoint = 900000;
            var ends = new List<Vector3>();
            var state = Spokes(miner, Chains, MastsPerChain, firstEndpoint, ends);
            var drains = new List<Drain>();
            for (int c = 0; c < ends.Count; c++)
            {
                drains.Add(new Drain(firstEndpoint + c, ends[c] + (ends[c] - miner.Planet.transform.position).normalized * 5));
                beams.RegisterEndpoint(drains[c]);
            }
            beams.Restore(state);
            var freight = miner.Elevator.Freight;
            var purse = freight.Capture();
            purse.credits = 10000000;
            // Junctions come with the robot works stage: exactly the deliveries of the stages up to it.
            for (int stage = 0; stage < BeamNetwork.JunctionContracts; stage++)
                foreach (var need in freight.Program.Contracts[stage].Requirements) purse.deliveredByMaterial[(int)need.Material] += need.Volume;
            purse.stage = purse.rewardedContracts = Progression.ContractLedger.CountCompleted(freight.Program, purse.deliveredByMaterial);
            freight.Restore(purse);
            Assert.GreaterOrEqual(freight.CompletedContracts, BeamNetwork.JunctionContracts, "precondition");
            var random = new System.Random(4711);
            var fed = new long[HarvestInventory.MaterialSlots];
            var bin = new HarvestInventory(long.MaxValue / 4);
            int removed = 0, branched = 0;
            void Check(string when)
            {
                var now = beams.Capture();
                for (int m = 1; m <= 4; m++)
                {
                    long there = BeamNetwork.Holding(now, (MaterialId)m) + bin.AmountOf((MaterialId)m);
                    foreach (var drain in drains) there += drain.Taken((MaterialId)m);
                    Assert.AreEqual(fed[m], there, $"{(MaterialId)m} {when}");
                }
            }
            Time.timeScale = 4;
            try
            {
                for (int round = 0; round < 240; round++)
                {
                    Fill(beams, fed);
                    var line = beams.Lines[random.Next(beams.Lines.Count)];
                    if (line.MastCount > 2)
                    {
                        int node = random.Next(1, line.MastCount);
                        if (random.Next(2) == 0) { if (beams.TryRemoveNode(line, node, freight, bin, out _)) removed++; }
                        else if (beams.TryBranch(line, node, freight, out _)) branched++;
                    }
                    yield return null;
                    if (round % 20 == 0) Check("after round " + round);
                }
            }
            finally { Time.timeScale = 1; }
            Check("at the end");
            Debug.Log($"QA-020 Umbau: {removed} Masten entfernt, {branched} Abzweige, {beams.Lines.Count} Ketten, {beams.TotalMasts} Masten");
            Assert.Greater(removed, 10);
            Assert.Greater(branched, 10);
        }

        /// <summary>Four seconds: frame time, the network's own time and its allocations.</summary>
        private static IEnumerator Measure(BeamNetwork beams, string name)
        {
            var frames = new List<double>(2000);
            double sum = 0, max = 0;
            long allocated = 0;
            FrameMeter.CountAllocations = true;
            yield return null;
            for (float t = 0; t < 4; t += Time.unscaledDeltaTime)
            {
                Fill(beams);
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000);
                sum += beams.LastFrameMs;
                max = Math.Max(max, beams.LastFrameMs);
                allocated += beams.LastFrameAllocations;
            }
            FrameMeter.CountAllocations = false;
            double mean = frames.Average();
            frames.Sort();
            Debug.Log($"QA-020 {name}: Bild {mean:F2} ms, P95 {frames[(int)(frames.Count * .95)]:F2}, Netz {sum / frames.Count:F3} ms, " +
                $"Spitze {max:F2} ms, Allokationen {allocated} in {frames.Count} Bildern, Frachtstücke {beams.CargoShown}, Strahlen {beams.BeamsShown}, ferne Knoten {beams.FarNodes}");
        }
    }
}
