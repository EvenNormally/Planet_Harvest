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
            Assert.AreEqual(BeamTiers.MkIII, beams.BuildTier, "Funnel and mast stay on the ground (#565)");
            beams.ChooseHover(true);
            Assert.AreEqual(BeamTiers.MkIV, beams.BuildTier, "The hover node card builds Mk IV");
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
        /// The Mk IV licence raises no funnel and no mast (#565): what stood on the ground stays Mk III, and only the hover node
        /// card builds Mk IV; the mast card and the route go back to Mk III.
        /// </summary>
        [UnityTest]
        public IEnumerator TheMkFourLicenceRaisesNothingAndOnlyItsCardHovers()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var developer = miner.GetComponent<Core.DeveloperMode>();
            Assert.IsTrue(developer.UnlockBuildings(), "Developer unlock");
            Assert.IsTrue(developer.SetCredits(500000));
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            string reason;
            while (beams.License < BeamTiers.MkII) Assert.IsTrue(beams.TryBuyLicense(freight, out reason), reason);
            Assert.IsTrue(beams.TryBuild(Ground(miner, new Vector3(26, 0, -8)), freight, out reason), reason);
            var line = beams.Active;
            Assert.AreEqual(BeamTiers.MkII, line.Tier(0));
            Assert.IsTrue(beams.TryBuyLicense(freight, out reason), reason);
            Assert.AreEqual(1, beams.LastRaised, "Mk III raises what stands");
            Assert.AreEqual(BeamTiers.MkIII, line.Tier(0));

            Assert.IsTrue(beams.TryBuyLicense(freight, out reason), reason);
            Assert.AreEqual(BeamTiers.MkIV, beams.License);
            Assert.AreEqual(0, beams.LastRaised, "Mk IV raises nothing");
            Assert.AreEqual(BeamTiers.MkIII, line.Tier(0));
            Assert.AreEqual(0, beams.HoveringNodes);

            var planner = miner.Planner;
            void Choose(string id)
            {
                Assert.IsTrue(Buildings.BuildingCatalog.TryGet(id, out var entry));
                Assert.IsTrue(miner.ChooseBuilding(entry), miner.BuildMessage);
            }
            Choose("hovernode");
            Assert.AreEqual(BeamTiers.MkIV, beams.BuildTier);
            Assert.IsTrue(planner.HoverPreview);
            Choose("route");
            Assert.AreEqual(BeamTiers.MkIII, planner.RouteTier, "a route stands on the ground");
            Choose("hovernode");
            Choose("mast");
            Assert.AreEqual(BeamTiers.MkIII, beams.BuildTier, "the mast card steps back to the ground");
            Assert.IsFalse(planner.HoverPreview);
            planner.Cancel();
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
            long credits = freight.Credits;
            Assert.IsTrue(beams.TryBuild(anchor, freight, out reason), reason);
            Assert.AreEqual(credits - BeamTiers.HoverMastPrice, freight.Credits, "the hover node has its own price (#566)");
            Assert.AreEqual(BeamTiers.HoverMastPrice, beams.RefundOf(line, 1), "and gives it back");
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
                Assert.AreEqual(credits, freight.Credits, "taken down at full price");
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

        // ------------------------------------------------------------------ heads

        /// <summary>
        /// Beam devices whose beams leave them in clearly different directions and heights, brought in like a save so that the
        /// tiers can be mixed (also used by the review pictures). Places are metres in the device frame of the centre (x right,
        /// z = the front of a device with yaw 0).
        /// <list type="bullet">
        /// <item>Trunk: hopper, high hover node, mast on the ground, target <see cref="High"/> (or <see cref="Low"/>).</item>
        /// <item>Free: hover hopper, high hover node without a target.</item>
        /// <item>Feeder: hopper into the junction mast; first outlet to a high hover node, second one to a mast, both without a target.</item>
        /// </list>
        /// </summary>
        internal sealed class HeadScene
        {
            public const int Trunk = 0, Free = 1, Feeder = 2, FirstOutlet = 3, SecondOutlet = 4;
            private const int Endpoint = 910000;

            /// <summary>A target that takes everything.</summary>
            private sealed class Inlet : IBeamEndpoint, IBeamSink
            {
                private readonly HarvestInventory taken = new HarvestInventory(long.MaxValue / 4);
                public int EndpointId { get; }
                public Vector3 InletPosition { get; }
                public IBeamSink Sink => this;
                public bool Available => true;
                public bool Sorts => false;
                public int MaxInputs => 1;

                public Inlet(int id, Vector3 at)
                {
                    EndpointId = id;
                    InletPosition = at;
                }

                public bool Takes(MaterialId material) => material != MaterialId.Water;
                public long Room(MaterialId material) => long.MaxValue;
                public long Accept(HarvestInventory lane, MaterialId material, long offer) => lane.TransferTo(taken, material, offer);
            }

            public readonly EarthMining Miner;
            public readonly BeamNetwork Beams;
            private readonly Vector3 centre;
            private readonly Quaternion frame;
            private readonly Inlet high, low;

            /// <summary>Inlets of the two targets of the trunk: above and below its last head, on different sides of it.</summary>
            public Vector3 High => high.InletPosition;
            public Vector3 Low => low.InletPosition;
            public int HighId => high.EndpointId;
            public int LowId => low.EndpointId;

            /// <summary>World point at a place, <paramref name="up"/> metres above the ground of the centre.</summary>
            public Vector3 At(float x, float up, float z) => centre + frame * new Vector3(x, up, z);

            public HeadScene(EarthMining miner, Vector3 around)
            {
                Miner = miner;
                Beams = miner.Beams;
                miner.Planet.EnsureLoadedAround(around, 40);
                frame = Quaternion.identity;
                centre = around;
                centre = Down(around);
                frame = Planets.Placement.PlacementService.Frame(centre, miner.Planet.transform.position, miner.Planet.transform.forward, 0);

                Vector3 hopper = Down(At(0, 0, 0)), mast = Down(At(3, 0, -11));
                Vector3 node = Above(9, -3, 2.5f, Mathf.Max(Level(hopper), Level(mast)) + 5);
                Vector3 hoverHopper = Down(At(-5, 0, 4)) + Up(miner, centre) * .5f;
                Vector3 loose = Above(-12, -2, 2.5f, Level(hoverHopper) + 5.5f);
                Vector3 feeder = Down(At(4, 0, 9)), junction = Down(At(12, 0, 6));
                Vector3 first = Above(19, -1, 2.5f, Level(junction) + 5), second = Down(At(20, 0, 12));

                high = new Inlet(Endpoint, mast + frame * new Vector3(-9, 7, -3));
                low = new Inlet(Endpoint + 1, mast + frame * new Vector3(8, -1, -6));
                Beams.RegisterEndpoint(high);
                Beams.RegisterEndpoint(low);
                const int joint = 1;
                var lines = new[]
                {
                    // Some devices are turned themselves: the head has to look along the beam in the world, not in its own frame.
                    Line(1, new[] { hopper, node, mast }, new[] { 0f, 70, -35 }, new[] { BeamTiers.MkIII, BeamTiers.MkIV, BeamTiers.MkIII }, Endpoint),
                    Line(2, new[] { hoverHopper, loose }, new float[2], new[] { BeamTiers.MkIV, BeamTiers.MkIV }, 0),
                    Line(3, new[] { feeder, junction }, new float[2], new[] { BeamTiers.MkIII, BeamTiers.MkIII }, BeamJunction.EndpointBase + joint),
                    Line(4, new[] { junction, first }, new float[2], new[] { BeamTiers.MkIII, BeamTiers.MkIV }, 0, joint),
                    Line(5, new[] { junction, second }, new float[2], new[] { BeamTiers.MkIII, BeamTiers.MkIII }, 0, joint)
                };
                var state = new BeamNetworkSnapshot
                {
                    lines = lines, active = -1, license = BeamTiers.MkIV, nextLine = lines.Length + 1, nextJunction = joint + 1,
                    junctions = new[]
                    {
                        new BeamJunctionSnapshot
                        {
                            id = joint, node = miner.Placement.ToLocal(junction), tier = BeamTiers.MkIII,
                            loop = new long[HarvestInventory.MaterialSlots], outlets = new[] { 4, 5 }
                        }
                    }
                };
                BeamNetwork.Validate(state, Beams.Settings, miner.Planet.Data.Radius * miner.Planet.CellSize, Beams.PortCount);
                Beams.Restore(state);
            }

            private BeamLineSnapshot Line(int id, Vector3[] feet, float[] yaws, int[] tiers, int endpoint, int from = 0)
            {
                var settings = Beams.Settings;
                var chain = new BeamChain(settings.HopperCubicMetres, settings.SlotsPerSegment, settings.StepSeconds);
                Assert.IsTrue(chain.TrySetTier(0, tiers[0]));
                var nodes = new Vector3[feet.Length];
                for (int i = 0; i < feet.Length; i++)
                {
                    nodes[i] = Miner.Placement.ToLocal(feet[i]);
                    if (i > 0) chain.AddSegment(tiers[i]);
                }
                return new BeamLineSnapshot
                {
                    id = id, nodes = nodes, yaws = yaws, foundations = new float[feet.Length], linked = true, endpoint = endpoint, from = from,
                    chain = chain.Capture()
                };
            }

            private float Level(Vector3 world) => Vector3.Dot(world - centre, Up(Miner, centre));

            /// <summary>Ground below a point, without a hit the generated surface.</summary>
            public Vector3 Down(Vector3 world)
            {
                Vector3 up = Up(Miner, world);
                if (Miner.Placement.Ground.Cast(world + up * 40, -up, 80, out float distance, out _)) return world + up * (40 - distance);
                Vector3 n = Miner.Placement.ToLocal(world).normalized;
                return Miner.Placement.ToWorld(n * Miner.Planet.Earth.SurfaceRadius(n));
            }

            /// <summary>Anchor of a hover node: this far above its own ground and at least at this level.</summary>
            private Vector3 Above(float x, float z, float ground, float level)
            {
                Vector3 foot = Down(At(x, 0, z));
                return foot + Up(Miner, foot) * Mathf.Max(ground, level - Level(foot));
            }

            /// <summary>Object of a node, by the names the network gives its objects.</summary>
            public Transform Device(int line, int node)
            {
                var chain = Beams.transform.Find($"Kette {line + 1}");
                Assert.IsNotNull(chain, $"chain {line + 1}");
                var root = chain.Find(node == 0 ? "Sammeltrichter" : $"Traktormast {node}");
                Assert.IsNotNull(root, $"node {node} of chain {line + 1}");
                return root;
            }

            public Transform Junction
            {
                get
                {
                    var root = Beams.transform.Find($"Knotenmast {Beams.Junctions[0].Id}");
                    Assert.IsNotNull(root, "junction mast");
                    return root;
                }
            }

            /// <summary>Waits until the masts have settled on the ground and every head has arrived.</summary>
            public IEnumerator Settle(float atLeast)
            {
                yield return new WaitForSeconds(atLeast);
                for (float end = Time.time + 8; Beams.TurningHeads > 0 && Time.time < end;) yield return null;
                Assert.AreEqual(0, Beams.TurningHeads, "every head arrives");
            }
        }

        /// <summary>
        /// Checks on the spawned model that a head looks from its beam core at <paramref name="target"/>: the front focus ring
        /// has to lie in that direction. Its pivot is on the optical axis; the middle of its visible geometry sits 2.8–4.2 cm
        /// above it, because the ring has a lug on top (7.6° from the axis at the forks, 9.6° at the hoppers), hence the
        /// wider limit there. Any mixed-up axis or sign is off by far more: the target has to stand away from the default direction.
        /// </summary>
        private static void AssertLooksAt(Transform device, string joint, string ring, Vector3 core, Vector3 target, string what)
        {
            Vector3 along = target - core, up = device.up;
            float climb = 90 - Vector3.Angle(up, along);
            Assert.Greater(Vector3.Angle(Vector3.ProjectOnPlane(along, up), device.forward), 40, what + ": the target is not in front of the resting head");
            Assert.That(Mathf.Abs(climb), Is.InRange(10f, 58f), what + ": the target is higher or lower, within the tilt of the model");
            Assert.IsNotNull(Art.ModelLibrary.Find(device, joint), what + ": " + joint);
            var head = Art.ModelLibrary.Find(device, BeamHeadAim.Emitter);
            var front = Art.ModelLibrary.Find(device, ring);
            Assert.IsNotNull(head, what + ": head");
            Assert.IsNotNull(front, what + ": " + ring);
            Assert.Less(Vector3.Distance(head.position, core), .03f, what + ": the head turns around the point where the beam starts");
            Assert.Greater(Vector3.Distance(head.position, front.position), .1f, what + ": the ring sits in front of the core");
            Assert.Less(Vector3.Angle(along, front.position - head.position), 5, what + ": the ring lies on the beam");
            Vector3 middle = front.GetComponent<Renderer>().bounds.center;
            Assert.Less(Vector3.Angle(along, middle - head.position), 12, what + ": the visible ring lies on the beam");
            Assert.Greater(Vector3.Dot(middle - front.position, up), 0, what + ": the lug of the ring stays on top, the head is not upside down");
        }

        private static void AssertRests(Transform device, string joint, string ring, string what)
        {
            var table = Art.ModelLibrary.Find(device, joint);
            var head = Art.ModelLibrary.Find(device, BeamHeadAim.Emitter);
            var front = Art.ModelLibrary.Find(device, ring);
            Assert.IsNotNull(table, what);
            Assert.IsNotNull(head, what);
            Assert.IsNotNull(front, what);
            Assert.Less(Quaternion.Angle(Quaternion.identity, table.localRotation), .5f, what + ": yaw at rest");
            Assert.Less(Quaternion.Angle(Quaternion.identity, head.localRotation), .5f, what + ": tilt at rest");
            Assert.Less(Vector3.Angle(device.forward, front.position - head.position), 1, what + ": looks along the front of the device");
        }

        /// <summary>
        /// In the running game the heads of all four beam devices look along the beam that leaves them, a junction mast along
        /// its first outlet; without a target a head rests, and a new target turns it there.
        /// </summary>
        [UnityTest]
        public IEnumerator TheHeadsOfAllBeamDevicesLookAlongTheirBeams()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.5f);
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var dock = miner.Elevator.transform;
            var scene = new HeadScene(miner, dock.position + dock.TransformDirection(new Vector3(52, 0, -20)));
            var beams = scene.Beams;
            // The player stands among the devices: near enough for their models and for heads that turn instead of jumping.
            Vector3 stand = scene.Down(scene.At(-4, 0, -7));
            stand += Up(miner, stand) * 1.2f;
            miner.Place(Station.CrewLocation.Planet, stand, Quaternion.LookRotation(Vector3.ProjectOnPlane(dock.forward, Up(miner, stand)), Up(miner, stand)));
            yield return scene.Settle(2);

            const string mastRing = "Fokusring2", hopperRing = "Fokusring0";
            var trunk = beams.Lines[HeadScene.Trunk];
            var free = beams.Lines[HeadScene.Free];
            Assert.IsTrue(beams.IsConnected(trunk), "the trunk reaches its target");
            var hopper = scene.Device(HeadScene.Trunk, 0);
            var node = scene.Device(HeadScene.Trunk, 1);
            var mast = scene.Device(HeadScene.Trunk, 2);
            var hoverHopper = scene.Device(HeadScene.Free, 0);
            Assert.IsNotNull(Art.ModelLibrary.Find(hopper, "Trichter"), "BeamHopper");
            Assert.IsNotNull(Art.ModelLibrary.Find(node, "Schale_LOD0"), "HoverNode");
            Assert.IsNotNull(Art.ModelLibrary.Find(mast, "Signalfluegel"), "TractorMast");
            Assert.IsNotNull(Art.ModelLibrary.Find(hoverHopper, "Schale_LOD0"), "HoverHopper");

            AssertLooksAt(hopper, BeamHeadAim.Hoop, hopperRing, beams.Orb(trunk, 0), beams.Orb(trunk, 1), "BeamHopper");
            AssertLooksAt(node, BeamHeadAim.Fork, mastRing, beams.Orb(trunk, 1), beams.Orb(trunk, 2), "HoverNode");
            AssertLooksAt(mast, BeamHeadAim.Fork, mastRing, beams.Orb(trunk, 2), scene.High, "TractorMast");
            AssertLooksAt(hoverHopper, BeamHeadAim.Hoop, hopperRing, beams.Orb(free, 0), beams.Orb(free, 1), "HoverHopper");
            AssertLooksAt(scene.Junction, BeamHeadAim.Fork, mastRing, beams.Orb(beams.Lines[HeadScene.FirstOutlet], 0),
                beams.Orb(beams.Lines[HeadScene.FirstOutlet], 1), "junction mast");

            AssertRests(scene.Device(HeadScene.Free, 1), BeamHeadAim.Fork, mastRing, "HoverNode without a target");
            AssertRests(scene.Device(HeadScene.SecondOutlet, 1), BeamHeadAim.Fork, mastRing, "TractorMast without a target");

            // Another target: the head turns there over some frames.
            var ring = Art.ModelLibrary.Find(mast, mastRing);
            Vector3 before = ring.position;
            Assert.IsTrue(beams.TrySetTarget(trunk, 0, scene.LowId, out var reason, out _), reason);
            for (int f = 0; f < 5 && beams.TurningHeads == 0; f++) yield return null;
            Assert.AreEqual(1, beams.TurningHeads, "only the head with the new target turns");
            Assert.AreSame(mast, scene.Device(HeadScene.Trunk, 2), "the mast keeps its object");
            yield return scene.Settle(0);
            Assert.Greater(Vector3.Distance(before, ring.position), .2f, "the head moved");
            AssertLooksAt(mast, BeamHeadAim.Fork, mastRing, beams.Orb(trunk, 2), scene.Low, "TractorMast with a new target");
            AssertLooksAt(node, BeamHeadAim.Fork, mastRing, beams.Orb(trunk, 1), beams.Orb(trunk, 2), "HoverNode before it");

            Assert.IsTrue(beams.TryClearTarget(trunk));
            for (int f = 0; f < 5 && beams.TurningHeads == 0; f++) yield return null;
            yield return scene.Settle(0);
            AssertRests(mast, BeamHeadAim.Fork, mastRing, "TractorMast that lost its target");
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
