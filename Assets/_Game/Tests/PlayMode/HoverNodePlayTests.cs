using System.Collections;
using System.Text;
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
    /// <summary>Beam tier Mk IV, the hover node (ENTSCHEIDUNGEN.md #197), in the Earth scene.</summary>
    public class HoverNodePlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        /// <summary>Loads Earth, unlocks the campaign up to the Mk IV licence through the developer cheats, buys it.</summary>
        private static IEnumerator Prepare(System.Action<EarthMining> ready)
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var developer = miner.GetComponent<Core.DeveloperMode>();
            Assert.IsTrue(developer.UnlockBuildings(), "Developer unlock");
            Assert.GreaterOrEqual(miner.Elevator.Freight.CompletedContracts, BeamTiers.LicenseContracts(BeamTiers.MkIV));
            Assert.IsTrue(developer.SetCredits(500000));
            var beams = miner.Beams;
            while (beams.License < BeamTiers.MkIV)
                Assert.IsTrue(beams.TryBuyLicense(miner.Elevator.Freight, out var reason), reason);
            Assert.AreEqual(BeamTiers.MkIII, beams.BuildTier, "Buying Mk IV keeps the standing tier for hopper and mast");
            beams.BuildTier = BeamTiers.MkIV;
            Assert.AreEqual(BeamTiers.MkIV, beams.BuildTier);
            yield return null;
            ready(miner);
        }

        /// <summary>Ground point near an elevator-local offset (radial ray down onto the terrain).</summary>
        private static Vector3 Ground(EarthMining miner, Vector3 offset)
        {
            var dock = miner.Elevator.transform;
            Vector3 probe = dock.position + dock.TransformDirection(offset);
            Vector3 up = (probe - miner.Planet.transform.position).normalized;
            Assert.IsTrue(Physics.Raycast(probe + up * 60, -up, out var hit, 140, Planets.Placement.GroundLayer.GroundMask,
                QueryTriggerInteraction.Ignore), $"Ground at {offset}");
            return hit.point;
        }

        /// <summary>
        /// First anchor <paramref name="height"/> m above the ground near an elevator-local offset (rings up to
        /// <paramref name="search"/> m around it) that the network accepts for the next Mk IV node.
        /// </summary>
        private static Vector3 HoverSite(EarthMining miner, Vector3 offset, float height, float search = 6, int aimedPort = 0)
        {
            string last = null;
            for (float ring = 0; ring <= search; ring += 1)
            for (int i = 0; i < (ring == 0 ? 1 : 12); i++)
            {
                float angle = i * Mathf.PI / 6;
                Vector3 ground = Ground(miner, offset + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ring);
                Vector3 anchor = ground + Up(miner, ground) * height;
                var plan = miner.Beams.Plan(anchor);
                if (plan.Valid && (aimedPort == 0 || miner.Beams.PortProblem(miner.Beams.Active, aimedPort) == null)) return anchor;
                last = plan.Reason;
            }
            Assert.Fail($"No hover site near {offset} ({last})");
            return default;
        }

        private static Vector3 Up(EarthMining miner, Vector3 world) => (world - miner.Planet.transform.position).normalized;

        private static Vector3 Node(EarthMining miner, BeamLine line, int node) =>
            miner.Planet.transform.TransformPoint(line.NodeLocal(node));

        private static Transform NodeRoot(EarthMining miner, int lineIndex, int node)
        {
            var chain = miner.Beams.transform.Find($"Kette {lineIndex + 1}");
            Assert.IsNotNull(chain, "chain visuals");
            var root = chain.Find(node == 0 ? "Sammeltrichter" : $"Traktormast {node}");
            Assert.IsNotNull(root, $"node {node} visuals");
            return root;
        }

        private static void MineBelow(EarthMining miner, Vector3 ground, int halfWidth, int depth)
        {
            Vector3 up = Up(miner, ground);
            var pack = new HarvestInventory(100000 * Unit);
            using (miner.Planet.Batch())
            {
                for (int d = 0; d <= depth; d++)
                {
                    var centre = Vector3Int.FloorToInt(miner.Placement.ToLocal(ground - up * (d + .5f)));
                    for (int x = -halfWidth; x <= halfWidth; x++)
                    for (int y = -halfWidth; y <= halfWidth; y++)
                    for (int z = -halfWidth; z <= halfWidth; z++)
                    {
                        var cell = centre + new Vector3Int(x, y, z);
                        if (!miner.IsFoundation(cell)) miner.Planet.TryMine(pack, cell, out _);
                    }
                }
            }
        }

        /// <summary>
        /// A hover node is built 8 m above the ground, refused 14 m up, shows the hover model, keeps its place when the
        /// ground below it is mined away, and comes back from a save with its anchor and tier.
        /// </summary>
        [UnityTest]
        public IEnumerator AHoverNodeIsBuiltInTheAirStaysWhenItsGroundIsMinedAndSurvivesSaveLoad()
        {
            EarthMining miner = null;
            yield return Prepare(m => miner = m);
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var hopperGround = Ground(miner, new Vector3(26, 0, -8));
            Assert.IsTrue(beams.TryBuild(hopperGround, freight, out var reason), reason);
            var line = beams.Active;
            Assert.AreEqual(BeamTiers.MkIV, line.Tier(0), "The hover hopper is Mk IV");

            var ground = Ground(miner, new Vector3(36, 0, -8));
            Vector3 up = Up(miner, ground);
            var tooHigh = beams.Plan(ground + up * 14);
            Assert.IsFalse(tooHigh.Valid);
            Assert.AreEqual("place.hoverTooHigh", tooHigh.Reason);
            Vector3 anchor = ground + up * 8;
            Assert.IsTrue(beams.TryBuild(anchor, freight, out reason), reason);
            Assert.AreEqual(2, line.NodeCount);
            Assert.AreEqual(BeamTiers.MkIV, line.Tier(1));
            Assert.Less(Vector3.Distance(anchor, Node(miner, line, 1)), .02f, "Anchored where it was aimed");
            Assert.AreEqual(8f, beams.HoverHeight(anchor), .3f);
            Assert.AreEqual(2, beams.HoveringNodes);
            yield return null;
            Assert.IsNotNull(Art.ModelLibrary.Find(NodeRoot(miner, 0, 1), "Schale_LOD0"), "The mast shows the hover node model");
            Assert.IsNotNull(Art.ModelLibrary.Find(NodeRoot(miner, 0, 0), "Schale_LOD0"), "The hopper shows the hover hopper model");
            Assert.IsNotNull(NodeRoot(miner, 0, 1).GetComponentInChildren<LODGroup>(), "with its LOD group");
            if (GameDriver.EvidenceOn)
            {
                // Evidence picture: the view looks at the hover node from 9 m beside it (the player stays put).
                var view = miner.GetComponentInChildren<Camera>().transform;
                var pose = new Pose(view.position, view.rotation);
                Vector3 side = Vector3.Cross(up, (anchor - hopperGround).normalized).normalized;
                Vector3 focus = anchor + up * 2.4f;
                view.SetPositionAndRotation(focus + side * 9 + up * 2, Quaternion.LookRotation(focus - (focus + side * 9 + up * 2), up));
                miner.GetComponent<Player.RadialPlayer>().enabled = false;
                yield return GameDriver.Evidence("Schwebeknoten_MkIV", 1f);
                miner.GetComponent<Player.RadialPlayer>().enabled = true;
                view.SetPositionAndRotation(pose.position, pose.rotation);
            }

            // Mine the ground below the hopper and the mast: neither moves.
            MineBelow(miner, hopperGround, 2, 4);
            MineBelow(miner, ground, 2, 4);
            yield return new WaitForSeconds(2f);
            Assert.Less(Vector3.Distance(hopperGround, Node(miner, line, 0)), .02f, "The hover hopper did not sink");
            Assert.Less(Vector3.Distance(anchor, Node(miner, line, 1)), .02f, "The hover node did not sink");

            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json.gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                Assert.IsTrue(beams.TryRemoveLast(freight), "Change the state before loading");
                Assert.AreEqual(1, line.NodeCount);
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                yield return null;
                Assert.AreEqual(1, beams.Lines.Count);
                var loaded = beams.Lines[0];
                Assert.AreEqual(2, loaded.NodeCount);
                Assert.AreEqual(BeamTiers.MkIV, loaded.Tier(0));
                Assert.AreEqual(BeamTiers.MkIV, loaded.Tier(1));
                Assert.AreEqual(BeamTiers.MkIV, beams.License);
                Assert.Less(Vector3.Distance(anchor, Node(miner, loaded, 1)), .02f, "Anchor restored");
                yield return new WaitForSeconds(1f);
                Assert.Less(Vector3.Distance(anchor, Node(miner, loaded, 1)), .02f, "Still hovering after the load");
            }
            finally
            {
                System.IO.File.Delete(path);
                System.IO.File.Delete(path + ".bak");
            }
        }

        /// <summary>A hover hopper beside the elevator keeps its place while the platform sinks into the dug pit.</summary>
        [UnityTest]
        public IEnumerator AHoverNodeBesideTheElevatorStaysWhileThePlatformSinks()
        {
            EarthMining miner = null;
            yield return Prepare(m => miner = m);
            var beams = miner.Beams;
            var elevator = miner.Elevator;
            // Nearest spot outside the protected base zone, as close to the platform as the rules allow.
            Vector3 anchor = default;
            string reason = null;
            for (float outside = elevator.PlatformRadius + 1f; outside < elevator.PlatformRadius + 40 && anchor == default; outside += 1)
            for (int i = 0; i < 8 && anchor == default; i++)
            {
                float angle = i * Mathf.PI / 4;
                Vector3 ground = Ground(miner, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * outside);
                Vector3 site = ground + Up(miner, ground) * 2;
                var plan = beams.Plan(site);
                if (plan.Valid) anchor = site;
                else reason = plan.Reason;
            }
            Assert.AreNotEqual(Vector3.zero, anchor, reason);
            var ground0 = anchor - Up(miner, anchor) * 2;
            Assert.IsTrue(beams.TryBuild(anchor, elevator.Freight, out reason), reason);
            var line = beams.Active;
            yield return new WaitForSeconds(.3f);
            Assert.Greater(PlatformLoweringPlayTests.DigUnder(miner, 4), 1000);
            MineBelow(miner, ground0, 1, 3);
            yield return PlatformLoweringPlayTests.Lower(elevator);
            // The loader finishes its trip first (up to 13 s).
            float deadline = Time.time + 45;
            bool sank = false;
            while (Time.time < deadline)
            {
                if (elevator.Platform != EarthElevator.PlatformState.Standing) sank = true;
                Assert.Less(Vector3.Distance(anchor, Node(miner, line, 0)), .02f, $"Moved at drop {elevator.PlatformDrop:F2}");
                if (sank && elevator.Platform == EarthElevator.PlatformState.Standing) break;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(sank, "The platform sank");
            yield return new WaitForSeconds(1f);
            Assert.Less(Vector3.Distance(anchor, Node(miner, line, 0)), .02f, "The hover hopper stayed after the platform settled");
        }

        /// <summary>A Mk IV chain into the stone port carries about 4 800 m³/min when its hopper is kept full.</summary>
        [UnityTest]
        public IEnumerator AMkFourChainCarriesFourThousandEightHundredCubicMetresPerMinute()
        {
            EarthMining miner = null;
            yield return Prepare(m => miner = m);
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            int port = 0;
            for (int p = 1; p <= beams.PortCount; p++)
                if (beams.PortMaterial(p) == MaterialId.Stone) { port = p; break; }
            Assert.Greater(port, 0, "stone port");
            var dock = miner.Elevator.transform;
            Vector3 local = dock.InverseTransformPoint(beams.PortPoint(port));
            Vector3 flat = new Vector3(local.x, 0, local.z).normalized;
            float radial = new Vector2(local.x, local.z).magnitude;
            Assert.IsTrue(beams.TryBuild(HoverSite(miner, flat * (radial + 32), 0), freight, out var reason), reason);
            var line = beams.Active;
            Assert.IsTrue(beams.TryBuild(HoverSite(miner, flat * (radial + 17), 2), freight, out reason), reason);
            // The last node hovers in port range (20 m for Mk IV) and links to the aimed port.
            Vector3 last = default;
            for (float d = 4; d <= 14 && last == default; d += 1)
            for (int i = 0; i < 8 && last == default; i++)
            {
                Vector3 side = Vector3.Cross(flat, Vector3.up) * ((i - 4) * .75f);
                Vector3 ground = Ground(miner, flat * (radial + d) + side);
                Vector3 site = ground + Up(miner, ground) * 3;
                if (beams.Plan(site).Valid && Vector3.Distance(beams.Orb(line, line.NodeCount - 1), site) < beams.RangeOf(BeamTiers.MkIV) &&
                    Vector3.Distance(site, beams.PortPoint(port)) < beams.PortRangeOf(BeamTiers.MkIV) - 3)
                    last = site;
            }
            Assert.AreNotEqual(Vector3.zero, last, "A hover site in port range");
            Assert.IsTrue(beams.TryBuild(last, freight, out reason, aimedPort: port), reason);
            Assert.AreEqual(port, line.Port, "Linked to the stone port");
            Assert.IsTrue(beams.IsConnected(line));
            float started = 0;
            for (float t = 0; t < 40; t += Time.deltaTime)
            {
                long free = line.Chain.Hopper.Free;
                if (free > 0) line.Chain.Hopper.TryAdd(MaterialId.Stone, free);
                if (started == 0 && t > 20) started = t;
                yield return null;
            }
            float rate = line.Chain.CubicMetresPerMinute;
            var bottleneck = line.Chain.FindBottleneck(out int node);
            Debug.Log($"HoverNodePlayTests: Mk IV chain {rate:F0} m³/min, bottleneck {bottleneck} at node {node}");
            Assert.AreEqual(4800f, rate, 4800f * .05f, $"Bottleneck {bottleneck} at node {node}");
        }

        /// <summary>
        /// QA-012: 64 hover nodes (8 chains × 8 nodes, Mk IV) in the scene: the beam network's own frame time and its
        /// allocations, measured over 240 frames after a warm-up. Writes the numbers to the log for the report.
        /// </summary>
        [UnityTest, Category("Profiling")]
        public IEnumerator SixtyFourHoverNodesStayWithinOneMillisecondWithoutAllocations()
        {
            EarthMining miner = null;
            yield return Prepare(m => miner = m);
            var beams = miner.Beams;
            var settings = beams.Settings;
            // Eight chains of eight Mk IV nodes (hopper + 7 hover masts) at 2–8 m above the ground, restored as a network
            // (a chain only closes at a port, so the layout comes in as a save would bring it).
            int nodes = 0;
            var lines = new BeamLineSnapshot[8];
            for (int chain = 0; chain < lines.Length; chain++)
            {
                float angle = chain * 45f * Mathf.Deg2Rad;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var anchors = new Vector3[8];
                var beam = new BeamChain(settings.HopperCubicMetres, settings.SlotsPerSegment, settings.StepSeconds);
                Assert.IsTrue(beam.TrySetTier(0, BeamTiers.MkIV));
                for (int i = 0; i < anchors.Length; i++)
                {
                    // Far terrain has no collider yet: the anchor comes from the generator's surface (planet-local).
                    var dock = miner.Elevator.transform;
                    Vector3 n = miner.Placement.ToLocal(dock.position + dock.TransformDirection(direction * (40 + i * 12))).normalized;
                    anchors[i] = n * (miner.Planet.Earth.SurfaceRadius(n) + 2 + i % 4 * 2);
                    if (i > 0) beam.AddSegment(BeamTiers.MkIV);
                    nodes++;
                }
                lines[chain] = new BeamLineSnapshot
                {
                    nodes = anchors, yaws = new float[anchors.Length], foundations = new float[anchors.Length], port = 0,
                    chain = beam.Capture()
                };
            }
            var state = new BeamNetworkSnapshot { lines = lines, active = -1, license = BeamTiers.MkIV };
            BeamNetwork.Validate(state, settings, miner.Planet.Data.Radius * miner.Planet.CellSize, beams.PortCount);
            beams.Restore(state);
            yield return null;
            Assert.AreEqual(64, nodes);
            Assert.AreEqual(64, beams.HoveringNodes);
            // Feed every hopper so the chains carry packets during the measurement.
            for (int f = 0; f < 60; f++)
            {
                foreach (var line in beams.Lines) line.Chain.Hopper.TryAdd(MaterialId.Stone, line.Chain.Hopper.Free);
                yield return null;
            }
            double sum = 0, max = 0;
            long allocated = 0;
            const int frames = 240;
            for (int f = 0; f < frames; f++)
            {
                yield return null;
                sum += beams.LastFrameMs;
                max = System.Math.Max(max, beams.LastFrameMs);
                allocated += beams.LastFrameAllocations;
            }
            var report = new StringBuilder();
            report.Append($"QA-012 hover nodes: {nodes} nodes, mean {sum / frames:F3} ms, max {max:F3} ms, allocations {allocated} over {frames} frames");
            Debug.Log(report.ToString());
            Assert.Less(sum / frames, 1.0, "Mean beam network time with 64 hover nodes");
            Assert.AreEqual(0, allocated, "No allocations per frame");
        }
    }
}
