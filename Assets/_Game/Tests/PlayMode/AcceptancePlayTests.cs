using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Acceptance tests of the build-mode and logistics plan (§10, T01-T12) as end-to-end flows in the Earth scene.
    /// No developer preset: contracts are fulfilled with real terrain (<see cref="DrillRobotPlayTests.FulfilContracts"/>),
    /// credits come from the freight's refund (credits are not part of the material balance), so every save runs the
    /// full material balance check (<c>crew.saved</c> = the balance holds).
    /// </summary>
    public class AcceptancePlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        // ------------------------------------------------------------------ helpers

        /// <summary>Test shortcut for credits (same as TractorBeamTests): the balance check ignores credits.</summary>
        private static void Pay(EarthFreight freight, int credits) =>
            typeof(EarthFreight).GetMethod("Refund", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(freight, new object[] { credits });

        private static string TempSave() => Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");

        private static void DeleteSave(string path)
        {
            File.Delete(path);
            File.Delete(path + ".bak");
            File.Delete(path + ".tmp");
        }

        private static void SaveChecked(EarthMining miner, string path, string stage)
        {
            miner.Crew.Save(path);
            Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status, $"{stage}: the save (with its full material balance) succeeds");
        }

        private static void LoadChecked(EarthMining miner, string path, string stage)
        {
            miner.Crew.Load(path);
            Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status, $"{stage}: the save loads");
        }

        /// <summary>Material of the program that reached the cannon (stage container, arm, barrel, delivered or sold).</summary>
        private static long AtElevator(EarthFreight freight, MaterialId material) => CannonDriver.Arrived(freight, material);

        private sealed class Built
        {
            public int Id;
            public BuildQuery Query;
            public BuildCheck Preview;
        }

        /// <summary>
        /// Stands the player on spots around the landing site (pattern of BuildPanelPlayTests.AimAndBuild) and aims 4 m
        /// ahead until the registry's preview of <paramref name="kind"/> is valid. With <paramref name="place"/> the
        /// building is built through the normal host path (BuildingRegistry.TryPlace with the previewed address).
        /// </summary>
        private static IEnumerator FindSpot(GameDriver game, BuildingKind kind, Built result, bool place, int start = 0)
        {
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            Vector3 home = planet.InverseTransformPoint(game.Player.transform.position).normalized;
            string last = "none";
            for (int i = start; i < start + 40; i++)
            {
                Vector3 side = Quaternion.AngleAxis(i * 77, home) * Vector3.Cross(home, Vector3.right).normalized;
                Vector3 n = (home * 150 + side * (4 + i)).normalized;
                float ground = miner.Planet.Earth.SurfaceRadius(n);
                Vector3 up = planet.TransformDirection(n);
                Vector3 forward = Vector3.ProjectOnPlane(planet.forward, up).normalized;
                miner.Place(PlanetHarvest.Station.CrewLocation.Planet, planet.TransformPoint(n * (ground + 1.2f)), Quaternion.LookRotation(forward, up));
                yield return new WaitForSeconds(.2f);
                Vector3 localForward = planet.InverseTransformDirection(forward);
                Vector3 aimDirection = (n * ground + localForward * 4).normalized;
                var query = new BuildQuery
                {
                    Kind = kind, Aim = aimDirection * miner.Planet.Earth.SurfaceRadius(aimDirection), View = localForward, Turns = 0
                };
                var preview = miner.Buildings.Preview(query);
                if (!preview.Valid)
                {
                    last = preview.Reason;
                    continue;
                }
                result.Query = query;
                result.Preview = preview;
                if (!place) yield break;
                var sent = query;
                sent.HasExpected = true;
                sent.Expected = preview.Address;
                Assert.IsTrue(miner.Buildings.TryPlace(sent, out _), $"{kind}: the host refused its own valid preview ({miner.Buildings.LastReason})");
                result.Id = miner.Buildings.Ledger.NextId - 1;
                var building = miner.Buildings.Ledger.Find(result.Id);
                Assert.IsNotNull(building, $"{kind}: built");
                Assert.AreEqual(kind, building.Kind);
                yield break;
            }
            Assert.Fail($"No valid site for {kind} near the landing site (last reason {last})");
        }

        private static Transform[] Views(string catalogId) => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Where(t => t.name == "Gebäude:" + catalogId && t.gameObject.activeInHierarchy).ToArray();

        /// <summary>Nearest view root to a world point (two buildings of the same kind share the object name).</summary>
        private static Vector3 ViewNear(string catalogId, Vector3 world)
        {
            var views = Views(catalogId);
            Assert.IsNotEmpty(views, $"no view of {catalogId}");
            return views.Select(t => t.position).OrderBy(p => (p - world).sqrMagnitude).First();
        }

        // Chain helpers (same rules as TractorBeamTests, which keeps them private).

        private static Vector3 Ground(EarthMining miner, Vector3 offset, PlaceableKind kind = PlaceableKind.TractorMast)
        {
            var dock = miner.Elevator.transform;
            var placement = miner.Placement;
            for (float ring = 0; ring <= 3; ring += .75f)
            for (int i = 0; i < (ring == 0 ? 1 : 8); i++)
            {
                float angle = i * Mathf.PI / 4;
                Vector3 probe = dock.position + dock.TransformDirection(offset + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ring);
                Vector3 up = (probe - miner.Planet.transform.position).normalized;
                if (!Physics.Raycast(probe + up * 12, -up, out var hit, 30, GroundLayer.GroundMask, QueryTriggerInteraction.Ignore))
                    continue;
                if (placement.Evaluate(placement.Request(kind, hit.point, 0, hit.normal)).Valid) return hit.point;
            }
            Assert.Fail($"No valid {kind} site near {offset}");
            return default;
        }

        private static void AimBuildPreview(EarthMining miner, BeamLine line, Vector3 eye, Vector3 direction, out Vector3 target, out Vector3 normal, out int port)
        {
            var view = miner.GetComponentInChildren<Camera>().transform;
            var previous = new Pose(view.position, view.rotation);
            try
            {
                view.SetPositionAndRotation(eye, Quaternion.LookRotation(direction, miner.Elevator.transform.forward));
                // Planner: the tool continues a chosen chain: its next mast stands in front of an aimed port.
                miner.Planner.Toggle(BuildChoice.Beam);
                Assert.IsTrue(miner.Planner.ContinueChain(line), miner.BuildMessage);
                miner.Planner.Refresh();
                Assert.IsTrue(miner.Planner.HasTarget, "the port preview has a target");
                Assert.IsTrue(miner.Planner.Preview.Valid, miner.Planner.Status);
                target = miner.Planner.Target;
                normal = miner.Planner.TargetNormal;
                port = miner.Planner.AimedPort;
            }
            finally
            {
                miner.Planner.Cancel();
                view.SetPositionAndRotation(previous.position, previous.rotation);
            }
        }

        private static void UnlockBeams(EarthMining miner)
        {
            var freight = miner.Elevator.Freight;
            CannonDriver.Harvest(miner);
            // Stone beyond the stage is sold on the spot and pays for the first masts.
            CannonDriver.Sell(miner, MaterialId.Stone, 12);
            CannonDriver.Settle(freight);
            Assert.GreaterOrEqual(freight.CompletedContracts, 1);
        }

        private static Vector3 BeyondPort(EarthMining miner, int port, float distance)
        {
            var dock = miner.Elevator.transform;
            Vector3 local = dock.InverseTransformPoint(miner.Beams.PortPoint(port));
            Vector3 flat = new Vector3(local.x, 0, local.z);
            return flat + flat.normalized * distance;
        }

        /// <summary>
        /// Builds a mast about <paramref name="distance"/> m beyond the port. Ground() may shift a site by up to 3 m
        /// (buildings, pits), so the mast walks towards the previous node, then away from it, until the link is legal.
        /// </summary>
        private static bool TryMast(EarthMining miner, int port, float distance, out string reason)
        {
            reason = null;
            foreach (float shift in new[] { 0f, .75f, 1.5f, 2.25f, 3f, -.75f, -1.5f })
                if (miner.Beams.TryBuild(Ground(miner, BeyondPort(miner, port, distance + shift)), miner.Elevator.Freight, out reason)) return true;
            return false;
        }

        /// <summary>Hopper 30 m beyond the port, masts at 23 / 16.5 / 10 m, last mast through the port preview (nodes 0-4).</summary>
        private static BeamLine BuildChainToPort(EarthMining miner, int port)
        {
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            Assert.IsNull(beams.Active, "A new chain starts with a hopper");
            Assert.IsTrue(beams.TryBuild(Ground(miner, BeyondPort(miner, port, 30), PlaceableKind.BeamHopper), freight, out var reason), reason);
            var line = beams.Active;
            foreach (float distance in new[] { 23f, 16.5f, 10f })
                Assert.IsTrue(TryMast(miner, port, distance, out reason), $"Mast at {distance} m: {reason}");
            Vector3 foot = beams.LastFoot;
            Vector3 up = (foot - miner.Planet.transform.position).normalized;
            Vector3 eye = foot + up * 1.8f;
            AimBuildPreview(miner, line, eye, beams.PortPoint(port) - eye, out var site, out var normal, out int aimed);
            Assert.AreEqual(port, aimed, "The preview names the aimed port");
            // The preview was put away, which ends the chain: it is chosen again for its last mast.
            Assert.AreEqual(0, line.Port, "Nothing links by itself");
            Assert.IsTrue(beams.TrySelect(line), "The unfinished chain can be chosen again");
            Assert.IsTrue(beams.TryBuild(site, freight, out reason, normal: normal, viewer: eye, reach: EarthMining.BuildReach, aimedPort: port,
                part: BeamPart.Mast), reason);
            Assert.AreEqual(port, line.Port, "Linked to the aimed port");
            Assert.IsTrue(beams.IsConnected(line));
            return line;
        }

        /// <summary>Mines a vertical cylinder (planet-radial axis) under a world point into <paramref name="into"/>.</summary>
        private static int DigPit(EarthMining miner, Vector3 worldFoot, float radius, float depth, HarvestInventory into)
        {
            var planet = miner.Planet;
            Vector3 local = miner.Placement.ToLocal(worldFoot);
            Vector3 up = local.normalized;
            int reach = Mathf.CeilToInt(depth + radius + 2);
            var centre = Vector3Int.FloorToInt(local);
            int mined = 0;
            using (planet.Batch())
            {
                for (int x = -reach; x <= reach; x++)
                for (int y = -reach; y <= reach; y++)
                for (int z = -reach; z <= reach; z++)
                {
                    var cell = centre + new Vector3Int(x, y, z);
                    Vector3 offset = (Vector3)cell + Vector3.one * .5f - local;
                    float along = Vector3.Dot(offset, up);
                    if (along > 1.5f || along < -depth) continue;
                    if ((offset - up * along).magnitude > radius) continue;
                    if (miner.IsFoundation(cell) || !planet.Data.IsSolid(cell)) continue;
                    if (planet.TryMine(into, cell, out _)) mined++;
                }
            }
            return mined;
        }

        /// <summary>Hands dug program material to the elevator so the save balance holds (pattern of PlatformLoweringPlayTests).</summary>
        private static void DeliverDug(EarthMining miner, HarvestInventory pack)
        {
            var freight = miner.Elevator.Freight;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (pack.AmountOf((MaterialId)m) > 0 && freight.Program.Contains((MaterialId)m))
                    freight.DeliverDirect((MaterialId)m, pack.AmountOf((MaterialId)m));
        }

        /// <summary>Copy of PlatformLoweringPlayTests.DigUnder: mines under the platform, balcony and ramps down to a depth.</summary>
        private static int DigUnderPlatform(EarthMining miner, float depth)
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
                    if (local.y < -depth || !elevator.MustBeClear(local, 1.5f)) continue;
                    if (miner.IsFoundation(cell) || !planet.Data.IsSolid(cell)) continue;
                    if (planet.TryMine(pack, cell, out _)) mined++;
                }
            }
            DeliverDug(miner, pack);
            return mined;
        }

        // ------------------------------------------------------------------ T01

        [UnityTest]
        public IEnumerator T01_NeighbouringBuildingsKeepTheirSpacingAfterClosingTurningAndSaveLoad()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var registry = miner.Buildings;
            var planet = miner.Planet.transform;
            DrillRobotPlayTests.FulfilContracts(miner, StageGate.RobotWorks);
            Pay(miner.Elevator.Freight, 2000);
            // The build plan (V) opens the panel; choosing the hopper starts the build mode (ENTSCHEIDUNGEN.md #174: no
            // build tool in hand any more, the preview is the build mode).
            yield return game.Press(UnityEngine.InputSystem.Key.V);
            Assert.AreEqual(FieldMenu.Build, miner.Menu, "V opens the build plan");
            // Category "Logistik" → card (selects only) → "Platzieren" starts the build mode (plan §2).
            GameDriver.Click("BuildCategory:logistics");
            GameDriver.Click("BuildEntry:hopper");
            yield return null;
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "a card click only selects");
            GameDriver.Click("Platzieren");
            yield return null;
            // Planner: the funnel card starts the beam tool as BuildChoice.Beam.
            Assert.AreEqual(BuildChoice.Beam, miner.Planner.Active, "build mode is open");

            var first = new Built();
            yield return FindSpot(game, BuildingKind.Buffer, first, true);
            var a = registry.Ledger.Find(first.Id);
            Assert.IsTrue(miner.Sites.TryGet(a.Address.Site, out var site));
            Assert.IsTrue(BuildRules.TryPose(a, miner.Sites, planet.localToWorldMatrix, out var firstWorld));

            // The neighbour two cells further (2 × 2 buffers): aimed at the front-edge middle of the wanted address.
            int secondId = 0;
            foreach (var step in new[] { new Vector2Int(2, 0), new Vector2Int(-2, 0), new Vector2Int(0, 2), new Vector2Int(0, -2) })
            {
                var address = new GridAddress(a.Address.Site, a.Address.Cell + step, a.Address.Turns);
                Vector3 aimLocal = SurfaceGrid.FrontCentre(site, address, a.Cells, a.Foot);
                Vector3 aimWorld = planet.TransformPoint(aimLocal);
                Vector3 up = (aimWorld - planet.position).normalized;
                Vector3 away = Vector3.ProjectOnPlane(aimWorld - firstWorld.position, up).normalized;
                miner.Place(PlanetHarvest.Station.CrewLocation.Planet, aimWorld + away * 3 + up * 1.2f, Quaternion.LookRotation(-away, up));
                yield return new WaitForSeconds(.2f);
                var query = new BuildQuery
                {
                    Kind = BuildingKind.Buffer, Aim = aimLocal, View = planet.InverseTransformDirection(-away), Turns = a.Address.Turns
                };
                var preview = registry.Preview(query);
                if (!preview.Valid || !preview.Address.Equals(address)) continue;
                query.HasExpected = true;
                query.Expected = address;
                Assert.IsTrue(registry.TryPlace(query, out _), registry.LastReason);
                secondId = registry.Ledger.NextId - 1;
                break;
            }
            Assert.Greater(secondId, 0, "no free neighbour cell next to the first buffer");
            var b = registry.Ledger.Find(secondId);
            float nominal = (SurfaceGrid.CentrePlane(b.Address, b.Cells) - SurfaceGrid.CentrePlane(a.Address, a.Cells)).magnitude;
            Assert.AreEqual(4f, nominal, 1e-4f, "nominal spacing: two cells of 2 m");

            // Measures the plane spacing of the two poses (planet-local, bit for bit from the address) and of their views.
            float PoseSpacing(out Vector3 localA, out Vector3 localB)
            {
                var left = registry.Ledger.Find(first.Id);
                var right = registry.Ledger.Find(secondId);
                Assert.IsNotNull(left, "first buffer exists");
                Assert.IsNotNull(right, "second buffer exists");
                Assert.IsTrue(miner.Sites.TryGet(left.Address.Site, out var current));
                Assert.IsTrue(BuildRules.TryPose(left, miner.Sites, Matrix4x4.identity, out var pa));
                Assert.IsTrue(BuildRules.TryPose(right, miner.Sites, Matrix4x4.identity, out var pb));
                localA = pa.position;
                localB = pb.position;
                return (SurfaceGrid.PlanePoint(current, pb.position) - SurfaceGrid.PlanePoint(current, pa.position)).magnitude;
            }

            float built = PoseSpacing(out var poseA, out var poseB);
            Assert.AreEqual(nominal, built, .01f, "spacing right after building");
            Vector3 viewA = ViewNear("buffer", planet.TransformPoint(poseA)), viewB = ViewNear("buffer", planet.TransformPoint(poseB));
            Assert.AreEqual(Vector3.Distance(planet.TransformPoint(poseA), planet.TransformPoint(poseB)), Vector3.Distance(viewA, viewB), .01f,
                "the views stand as far apart as their poses");

            // Close build mode, turn the camera by 180°.
            miner.UseHotbar(miner.Equipment.IndexOf(HotbarEntry.ForTool(miner.Equipment.Tools.Active)));
            yield return null;
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "build mode is closed");
            Assert.IsTrue(miner.Equipment.HoldsTool, "the drill is in hand again");
            var body = game.Player.transform;
            Vector3 bodyUp = (body.position - planet.position).normalized;
            miner.Place(PlanetHarvest.Station.CrewLocation.Planet, body.position, Quaternion.AngleAxis(180, bodyUp) * body.rotation);
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(nominal, PoseSpacing(out var turnedA, out var turnedB), .01f, "spacing after closing and turning");
            Assert.AreEqual(poseA, turnedA, "pose A unchanged");
            Assert.AreEqual(poseB, turnedB, "pose B unchanged");
            Assert.Less(Vector3.Distance(viewA, ViewNear("buffer", viewA)), .01f, "view A did not move");
            Assert.Less(Vector3.Distance(viewB, ViewNear("buffer", viewB)), .01f, "view B did not move");

            string path = TempSave();
            try
            {
                SaveChecked(miner, path, "T01");
                LoadChecked(miner, path, "T01");
                yield return new WaitForSeconds(.5f);
                Assert.AreEqual(a.Address, registry.Ledger.Find(first.Id).Address, "first address survives save/load");
                Assert.AreEqual(b.Address, registry.Ledger.Find(secondId).Address, "second address survives save/load");
                Assert.AreEqual(nominal, PoseSpacing(out var loadedA, out var loadedB), .01f, "spacing after save/load");
                Assert.Less(Vector3.Distance(poseA, loadedA), .01f, "pose A after loading");
                Assert.Less(Vector3.Distance(poseB, loadedB), .01f, "pose B after loading");
                Assert.AreEqual(2, Views("buffer").Length, "both views exist again");
                Vector3 loadedViewA = ViewNear("buffer", viewA), loadedViewB = ViewNear("buffer", viewB);
                Assert.Less(Vector3.Distance(viewA, loadedViewA), .01f, "view A after loading");
                Assert.Less(Vector3.Distance(viewB, loadedViewB), .01f, "view B after loading");
                Assert.AreEqual(Vector3.Distance(viewA, viewB), Vector3.Distance(loadedViewA, loadedViewB), .01f, "view spacing after loading");
            }
            finally
            {
                DeleteSave(path);
            }
        }

        // ------------------------------------------------------------------ T02

        /// <summary>
        /// Host path of a guest intent: the request carries the guest's previewed address (HasExpected); the host decides
        /// with the same rules (BuildingRegistry.TryPlace → PlaceFor → BuildRules.Place). A real second process is not used.
        /// </summary>
        [UnityTest]
        public IEnumerator T02_TheHostBuildsExactlyThePreviewedCellAndRefusesAChangedGridWithoutBooking()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var registry = miner.Buildings;
            var freight = miner.Elevator.Freight;
            var planet = miner.Planet.transform;
            DrillRobotPlayTests.FulfilContracts(miner, StageGate.RobotWorks);
            Pay(freight, 2000);
            yield return null;

            var spot = new Built();
            yield return FindSpot(game, BuildingKind.Buffer, spot, false);
            var preview = spot.Preview;
            long credits = freight.Credits;
            var sent = spot.Query;
            sent.HasExpected = true;
            sent.Expected = preview.Address;
            Assert.IsTrue(registry.TryPlace(sent, out var placed), registry.LastReason);
            int id = registry.Ledger.NextId - 1;
            var building = registry.Ledger.Find(id);
            Assert.AreEqual(preview.Address, placed.Address, "the result is the previewed cell");
            Assert.AreEqual(preview.Address, building.Address);
            Assert.IsTrue(BuildRules.TryPose(building, miner.Sites, planet.localToWorldMatrix, out var pose));
            float deviation = Vector3.Distance(preview.Pose.position, pose.position);
            Assert.Less(deviation, .001f, $"pose deviates {deviation * 1000:F3} mm from the green ghost");
            Assert.Less(Quaternion.Angle(preview.Pose.rotation, pose.rotation), .05f, "same orientation as the ghost");
            Assert.AreEqual(credits - preview.Price, freight.Credits, "booked exactly once");
            yield return null;
            Vector3 view = ViewNear("buffer", pose.position);
            Assert.Less(Vector3.Distance(pose.position, view), Mathf.Max(BuildingCatalog.Get(BuildingKind.Buffer).Cells.x,
                BuildingCatalog.Get(BuildingKind.Buffer).Cells.y) * 2f, "the view stands at the built pose");

            // A changed grid: the expected address no longer matches what the aim snaps to now.
            var other = new Built();
            yield return FindSpot(game, BuildingKind.Buffer, other, false, 20);
            var stale = other.Query;
            stale.HasExpected = true;
            stale.Expected = new GridAddress(other.Preview.Address.Site, other.Preview.Address.Cell + Vector2Int.one, other.Preview.Address.Turns);
            long before = freight.Credits;
            int count = registry.Ledger.Count, sites = miner.Sites.Count;
            Assert.IsFalse(registry.TryPlace(stale, out _), "a changed grid is refused");
            Assert.AreEqual("place.gridChanged", registry.LastReason);
            Assert.AreEqual(before, freight.Credits, "nothing is booked");
            Assert.AreEqual(count, registry.Ledger.Count, "nothing is built");
            Assert.AreEqual(sites, miner.Sites.Count, "no site is founded");
        }

        // ------------------------------------------------------------------ T03

        [UnityTest]
        public IEnumerator T03_RemovingABufferWithLoadSplitsBackpackAndCapsule()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var registry = miner.Buildings;
            var freight = miner.Elevator.Freight;
            DrillRobotPlayTests.FulfilContracts(miner, StageGate.RobotWorks);
            Pay(freight, 1000);
            yield return null;
            long credits = freight.Credits;

            var spot = new Built();
            yield return FindSpot(game, BuildingKind.Buffer, spot, true);
            var buffer = registry.Ledger.Find(spot.Id);
            Assert.Less(freight.Credits, credits, "the buffer was paid");
            EarthEquipmentTests.Harvest(miner.Planet, buffer.Content, MaterialId.Stone, 300);
            Assert.AreEqual(300 * Unit, buffer.Content.AmountOf(MaterialId.Stone));
            Assert.AreEqual(0, miner.Inventory.Amount, "precondition: empty backpack");
            Assert.AreEqual(EarthMining.PackCapacity, miner.Inventory.Capacity, "precondition: 24 m³ backpack");
            long capsules = miner.Capsules.Holding(MaterialId.Stone);

            string path = TempSave();
            try
            {
                SaveChecked(miner, path, "T03 before removal");
                Assert.IsTrue(registry.TryRemove(spot.Id), $"removal refused: {registry.LastReason}");
                Assert.IsNull(registry.Ledger.Find(spot.Id), "the buffer is gone");
                Assert.AreEqual(24 * Unit, miner.Inventory.AmountOf(MaterialId.Stone), "24 m³ in the backpack");
                Assert.AreEqual(276 * Unit, miner.Capsules.Holding(MaterialId.Stone) - capsules, "276 m³ in the salvage capsule");
                Assert.AreEqual(credits, freight.Credits, "100 % refund");
                yield return null;
                SaveChecked(miner, path, "T03 after removal");
                LoadChecked(miner, path, "T03");
                yield return null;
                Assert.AreEqual(24 * Unit, miner.Inventory.AmountOf(MaterialId.Stone), "backpack after loading");
                Assert.AreEqual(276 * Unit, miner.Capsules.Holding(MaterialId.Stone) - capsules, "capsule after loading");
            }
            finally
            {
                DeleteSave(path);
            }
        }

        // ------------------------------------------------------------------ T08

        [UnityTest]
        public IEnumerator T08_AMastLosingItsGroundSinksFreezesItsPacketsReportsTheBreakAndANewMastRestoresTheFlow()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var planet = miner.Planet.transform;
            UnlockBeams(miner);
            Pay(freight, 2000);
            yield return null;
            int port = freight.Program.IndexOf(MaterialId.Stone) + 1;
            var line = BuildChainToPort(miner, port);
            Assert.AreEqual(4, line.MastCount, "hopper and four masts");

            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 6);
            long portBefore = AtElevator(freight, MaterialId.Stone);
            Assert.AreEqual(6 * Unit, beams.LoadHopper(miner.Inventory, line));
            yield return new WaitForSeconds(beams.Settings.StepSeconds * 2.2f);
            Assert.AreEqual(-1, beams.Status(line).BreakNode, "precondition: the chain runs");

            // The middle mast loses its ground: a pit of 7.5 m under it.
            const int sunk = 2;
            Vector3 foot = miner.Placement.ToWorld(line.NodeLocal(sunk));
            Vector3 up = (foot - planet.position).normalized;
            var dug = new HarvestInventory(1000 * Unit);
            Assert.Greater(DigPit(miner, foot, 2.2f, 7.5f, dug), 40, "the pit under the mast was dug");
            float drop = 0, previous = -1;
            int still = 0;
            for (float end = Time.time + 8; Time.time < end && still < 10;)
            {
                yield return new WaitForFixedUpdate();
                drop = Vector3.Dot(foot - miner.Placement.ToWorld(line.NodeLocal(sunk)), up);
                still = drop > 1 && Mathf.Abs(drop - previous) < .001f ? still + 1 : 0;
                previous = drop;
            }
            yield return null;
            Assert.Greater(drop, 4.7f, "the mast sank into the pit (far enough to leave the 8 m range)");
            var status = beams.Status(line);
            Assert.That(status.BreakNode, Is.EqualTo(sunk - 1).Or.EqualTo(sunk), "the chain reports the break at the sunk mast");
            Assert.Greater(status.BreakDistance, status.BreakRange, "the break names a distance beyond the range");
            Assert.AreEqual(beams.Settings.Range, status.BreakRange, .01f, "Mk I range");
            Assert.IsFalse(float.IsInfinity(status.BreakDistance), "a real distance");

            // Packets before the break freeze and stay complete.
            yield return new WaitForSeconds(beams.Settings.StepSeconds * 10);
            long held = line.Chain.Hopper.Amount + line.Chain.Lane.Amount;
            Assert.Greater(held, 0, "packets wait before the break");
            Assert.AreEqual(6 * Unit, held + AtElevator(freight, MaterialId.Stone) - portBefore, "no packet lost");
            var frozen = line.Chain.Capture();
            yield return new WaitForSeconds(beams.Settings.StepSeconds * 4);
            CollectionAssert.AreEqual(frozen.slots, line.Chain.Capture().slots, "the packets do not move");
            Assert.AreEqual(held, line.Chain.Hopper.Amount + line.Chain.Lane.Amount, "frozen volume unchanged");

            // Repair: the sunk mast goes, a new mast beside the pit bridges its two neighbours (7.7 m each).
            var spill = new HarvestInventory(100 * Unit);
            Assert.IsTrue(beams.TryRemoveNode(line, sunk, freight, spill, out string reason), reason);
            yield return null;
            Vector3 before = miner.Placement.ToWorld(line.NodeLocal(sunk - 1));
            Vector3 after = miner.Placement.ToWorld(line.NodeLocal(sunk));
            Vector3 middle = (before + after) * .5f;
            Vector3 middleUp = (middle - planet.position).normalized;
            Vector3 along = Vector3.ProjectOnPlane(after - before, middleUp);
            Vector3 lateral = Vector3.Cross(middleUp, along).normalized;
            float half = along.magnitude * .5f;
            bool inserted = false;
            string last = "no candidate";
            foreach (float span in new[] { 7.7f, 7.85f, 7.55f })
            foreach (float sign in new[] { 1f, -1f })
            {
                if (inserted || span <= half) continue;
                Vector3 probe = middle + lateral * sign * Mathf.Sqrt(span * span - half * half);
                if (!Physics.Raycast(probe + middleUp * 12, -middleUp, out var hit, 30, GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)) continue;
                var plan = beams.PlanInsert(line, sunk, hit.point, 0, hit.normal);
                if (!plan.Valid)
                {
                    last = plan.Reason;
                    continue;
                }
                inserted = beams.TryInsertNode(line, sunk, hit.point, freight, out reason, normal: hit.normal);
                Assert.IsTrue(inserted, reason);
            }
            Assert.IsTrue(inserted, $"no site for the bridging mast beside the pit (gap {half * 2:F1} m, last reason {last})");
            yield return null;
            yield return null;
            Assert.AreEqual(-1, beams.Status(line).BreakNode, "the new mast closes the gap");
            for (float end = Time.time + 20; Time.time < end && line.Chain.Hopper.Amount + line.Chain.Lane.Amount > 0;) yield return null;
            Assert.AreEqual(0, line.Chain.Hopper.Amount + line.Chain.Lane.Amount, "the flow runs again and empties the chain");
            Assert.AreEqual(6 * Unit, AtElevator(freight, MaterialId.Stone) - portBefore + spill.AmountOf(MaterialId.Stone),
                "every cubic metre arrives exactly once (or went into the spill of the removed mast)");
        }

        // ------------------------------------------------------------------ T09

        [UnityTest]
        public IEnumerator T09_LoadingAnInterruptedOperationRestoresIdenticalStatesAndTheBalance()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var registry = miner.Buildings;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var planet = miner.Planet.transform;
            DrillRobotPlayTests.FulfilContracts(miner, StageGate.RobotWorks);
            Pay(freight, 8000);
            yield return null;

            // The chain is built first: the workshop and the pit would stand in the way of its sites.
            int port = freight.Program.IndexOf(MaterialId.Stone) + 1;
            var line = BuildChainToPort(miner, port);

            // 1. The workshop; its order follows in step 4 (version 19: small vehicles are built in the bay inside the hall
            // and are released only while nobody stands in the bay, so the player is the blocker and must stay there).
            var workshop = new Built();
            yield return FindSpot(game, BuildingKind.Workshop, workshop, true);
            yield return null;
            var vehicles = miner.Vehicles;

            // 2. A buffer with content that lost its ground: paused, not lowered.
            var spot = new Built();
            yield return FindSpot(game, BuildingKind.Buffer, spot, true, 20);
            var buffer = registry.Ledger.Find(spot.Id);
            EarthEquipmentTests.Harvest(miner.Planet, buffer.Content, MaterialId.Stone, 20);
            Assert.IsTrue(miner.Sites.TryGet(buffer.Address.Site, out var site));
            Vector3 centre = planet.TransformPoint(SurfaceGrid.Centre(site, buffer.Address, buffer.Cells, buffer.Foot));
            var dug = new HarvestInventory(2000 * Unit);
            Assert.Greater(DigPit(miner, centre, 3.6f, 5f, dug), 50, "the ground under the buffer was dug");
            DeliverDug(miner, dug);
            for (float end = Time.time + 4; Time.time < end && buffer.Support != SupportState.Lost;) yield return null;
            Assert.AreEqual(SupportState.Lost, buffer.Support, "the buffer lost its ground");
            Assert.IsTrue(buffer.Paused, "and pauses");

            // 3. An interrupted chain with frozen packets: its middle mast is removed, the neighbours are 13 m apart.
            var spill = new HarvestInventory(100 * Unit);
            Assert.IsTrue(beams.TryRemoveNode(line, 2, freight, spill, out string reason), reason);
            Assert.AreEqual(0, spill.Amount, "the empty chain spilled nothing");
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 6);
            Assert.AreEqual(6 * Unit, beams.LoadHopper(miner.Inventory, line));
            yield return new WaitForSeconds(beams.Settings.StepSeconds * 12);
            var status = beams.Status(line);
            Assert.GreaterOrEqual(status.BreakNode, 0, "the chain is interrupted");
            long chainLoad = line.Chain.Hopper.Amount + line.Chain.Lane.Amount;
            Assert.AreEqual(6 * Unit, chainLoad, "all packets wait before the break");

            // 4. A workshop order whose finished vehicle waits in the blocked bay (the player stands in it).
            VehicleKind ordered = VehicleKind.HoverBike;
            string checks = "";
            bool found = false;
            foreach (var kind in new[] { VehicleKind.HoverBike, VehicleKind.HoverHauler })
            {
                var check = vehicles.OrderCheck(kind, freight, true);
                checks += $"{kind}: {check}; ";
                if (found || check != OrderBlock.Ok) continue;
                ordered = kind;
                found = true;
            }
            Assert.IsTrue(found, $"no vehicle can be ordered at the workshop with three contracts ({checks})");
            Assert.IsTrue(vehicles.TryOrderAt(ordered, freight, true, workshop.Id), "order placed");
            for (float end = Time.time + 4; Time.time < end && !vehicles.OrderPlace(ordered, out _, out _);) yield return null;
            Assert.IsTrue(vehicles.OrderPlace(ordered, out Vector3 bayPlace, out Quaternion bayFacing),
                $"the order got its place in the bay: {vehicles.OrderStatusKey(ordered)}");
            Vector3 bayUp = (bayPlace - planet.position).normalized;
            miner.Place(PlanetHarvest.Station.CrewLocation.Planet, bayPlace + bayUp * 1.25f, bayFacing);
            for (float end = Time.time + VehicleOrders.AssemblyDuration(ordered) + 3; Time.time < end && !vehicles.OrderWaiting(ordered);)
                yield return null;
            Assert.IsTrue(vehicles.OrderWaiting(ordered), $"the built vehicle waits in the blocked bay: {vehicles.OrderStatusKey(ordered)}");
            Assert.IsFalse(vehicles.Owned(ordered));
            // 5. Flying drone: not part of this flow (the hangar needs contract 10, see the report).

            string layout = JsonUtility.ToJson(registry.Ledger.Capture());
            int lumps = line.Chain.LumpCount, nodes = line.NodeCount, breakNode = status.BreakNode;
            long credits = freight.Credits;
            string path = TempSave(), again = TempSave();
            try
            {
                SaveChecked(miner, path, "T09");
                LoadChecked(miner, path, "T09");
                // The player keeps standing in the bay (the blocker), whatever pose the load restores.
                miner.Place(PlanetHarvest.Station.CrewLocation.Planet, bayPlace + bayUp * 1.25f, bayFacing);
                yield return null;
                yield return null;

                var loadedBuffer = registry.Ledger.Find(spot.Id);
                Assert.IsNotNull(loadedBuffer);
                Assert.AreEqual(20 * Unit, loadedBuffer.Content.AmountOf(MaterialId.Stone));
                for (float end = Time.time + 3; Time.time < end && loadedBuffer.Support != SupportState.Lost;) yield return null;
                Assert.AreEqual(SupportState.Lost, loadedBuffer.Support, "still without ground");
                Assert.IsTrue(loadedBuffer.Paused, "still paused");
                Assert.AreEqual(layout, JsonUtility.ToJson(registry.Ledger.Capture()), "buildings, content and flags identical");

                Assert.AreEqual(1, beams.Lines.Count);
                var loadedLine = beams.Lines[0];
                Assert.AreEqual(port, loadedLine.Port);
                Assert.AreEqual(nodes, loadedLine.NodeCount);
                Assert.AreEqual(chainLoad, loadedLine.Chain.Hopper.Amount + loadedLine.Chain.Lane.Amount, "chain content identical");
                Assert.AreEqual(lumps, loadedLine.Chain.LumpCount);
                Assert.AreEqual(breakNode, beams.Status(loadedLine).BreakNode, "still interrupted at the same link");

                Assert.IsTrue(vehicles.OrderOpen(ordered), "the order survives");
                Assert.IsFalse(vehicles.Owned(ordered), "and is not delivered into the blocker");
                for (float end = Time.time + 3; Time.time < end && !vehicles.OrderWaiting(ordered);) yield return null;
                Assert.IsTrue(vehicles.OrderWaiting(ordered), "it waits again");
                Assert.AreEqual(credits, freight.Credits, "credits identical (the order is not paid twice)");

                SaveChecked(miner, again, "T09 after loading");
                // The player leaves the bay for the console inside the hall (same spot as BuildPanelPlayTests.AtConsole).
                var hall = GameDriver.Require("Gebäude:workshop").transform.Find("Modell");
                Assert.IsNotNull(hall, "Gebäude:workshop/Modell");
                var console = GameDriver.Require("Gebäude:workshop." + BuildingModels.ConsoleName).transform;
                miner.Place(PlanetHarvest.Station.CrewLocation.Planet, console.position + hall.forward * 1.7f + hall.up * 1.25f,
                    Quaternion.LookRotation(-hall.forward, hall.up));
                for (float end = Time.time + 8; Time.time < end && !vehicles.Owned(ordered);) yield return null;
                Assert.IsTrue(vehicles.Owned(ordered), $"delivered once the bay is clear: {vehicles.OrderStatusKey(ordered)}");
                Assert.AreEqual(credits, freight.Credits, "delivered without a second payment");
            }
            finally
            {
                DeleteSave(path);
                DeleteSave(again);
            }
        }

        // ------------------------------------------------------------------ T10

        [UnityTest]
        public IEnumerator T10_TheFinaleStopsTheActiveFleetAndSettlesEveryBufferOnce()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var registry = miner.Buildings;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var moon = miner.Planet;
            var program = freight.Program;
            DrillRobotPlayTests.FulfilContracts(miner, StageGate.RobotWorks);
            Pay(freight, 6000);
            yield return null;

            // Chain with packets.
            var line = BuildChainToPort(miner, program.IndexOf(MaterialId.Stone) + 1);
            EarthEquipmentTests.Harvest(moon, miner.Inventory, MaterialId.Stone, 6);
            Assert.AreEqual(6 * Unit, beams.LoadHopper(miner.Inventory, line));
            // Buffer with content.
            var spot = new Built();
            yield return FindSpot(game, BuildingKind.Buffer, spot, true);
            var buffer = registry.Ledger.Find(spot.Id);
            EarthEquipmentTests.Harvest(moon, buffer.Content, MaterialId.Stone, 40);
            // Salvage capsule.
            var leftover = new HarvestInventory(30 * Unit);
            EarthEquipmentTests.Harvest(moon, leftover, MaterialId.Soil, 15);
            Assert.GreaterOrEqual(miner.Capsules.Drop(moon.transform.InverseTransformPoint(game.Player.transform.position), leftover), 1, "capsule dropped");
            Assert.AreEqual(0, leftover.Amount);
            // A precision robot digs on the far side.
            var robots = miner.Precision;
            Assert.IsTrue(robots.Unlocked, "the robot is sold from the third contract on");
            var ground = DrillRobotPlayTests.FarGround(moon);
            Assert.IsTrue(robots.TryPlace(DrillRobotPlayTests.OrderAt(robots, moon, ground.point), ground.point, out var reason, 0, ground.normal), reason);
            var robot = robots.Robot(0);
            for (float end = Time.time + 15; Time.time < end && robot.Strokes == 0;) yield return null;
            Assert.That(robot.State, Is.EqualTo(RobotState.Working).Or.EqualTo(RobotState.Full), "precondition: the fleet is active");
            Assert.Greater(robot.Strokes, 0, "precondition: the robot cut terrain");

            // Everything that waits in a buffer, measured in the frame of the finale.
            long buffered = 0, atElevator = 0;
            foreach (var spec in program.Materials)
            {
                var m = spec.Id;
                buffered += line.Chain.Hopper.AmountOf(m) + line.Chain.Lane.AmountOf(m) + robot.Hopper.AmountOf(m)
                    + buffer.Content.AmountOf(m) + miner.Capsules.Holding(m);
                atElevator += AtElevator(freight, m);
            }
            Assert.Greater(buffered, 60 * Unit, "precondition: chain, buffer, capsule and robot hold material");
            miner.StartFinale();
            Assert.IsTrue(miner.FinaleDone);

            Assert.AreNotEqual(RobotState.Working, robot.State, "the robot stopped");
            Assert.AreEqual(0, robot.Hopper.Amount, "robot hopper settled");
            Assert.AreEqual(0, line.Chain.Hopper.Amount + line.Chain.Lane.Amount, "chain settled");
            Assert.AreEqual(0, registry.Ledger.Find(spot.Id).Content.Amount, "buffer store settled");
            foreach (var spec in program.Materials) Assert.AreEqual(0, miner.Capsules.Holding(spec.Id), $"capsules settled ({spec.Id})");
            long settled = 0;
            foreach (var spec in program.Materials) settled += AtElevator(freight, spec.Id);
            // The running job of the robot is cancelled at the finale: nothing is cut or booked after the measurement.
            Assert.AreEqual(0, settled - atElevator - buffered,
                $"end statistics = sum of all buffers (difference {(settled - atElevator - buffered) / (float)Unit:F1} m³)");

            yield return new WaitForSeconds(1);
            long later = 0;
            foreach (var spec in program.Materials) later += AtElevator(freight, spec.Id);
            Assert.AreEqual(settled, later, "nothing is settled a second time");
            Assert.AreNotEqual(RobotState.Working, robot.State, "the robot stays stopped");

            string path = TempSave();
            try
            {
                SaveChecked(miner, path, "T10 after the finale");
            }
            finally
            {
                DeleteSave(path);
            }
        }

        // ------------------------------------------------------------------ T11

        [UnityTest]
        public IEnumerator T11_LoweringThePlatformWarnsCutsTheChainAndAnUpgradedLastMastReconnects()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var elevator = miner.Elevator;
            DrillRobotPlayTests.FulfilContracts(miner, BeamTiers.LicenseContracts(BeamTiers.MkII));
            Pay(freight, 6000);
            yield return null;

            // Chain whose last Mk I mast stands about 9 m beyond the port: in port range (10 m), close to its edge.
            int port = freight.Program.IndexOf(MaterialId.Stone) + 1;
            Assert.IsTrue(beams.TryBuild(Ground(miner, BeyondPort(miner, port, 30), PlaceableKind.BeamHopper), freight, out var reason), reason);
            var line = beams.Active;
            foreach (float distance in new[] { 23f, 16.25f })
                Assert.IsTrue(beams.TryBuild(Ground(miner, BeyondPort(miner, port, distance)), freight, out reason), $"Mast at {distance} m: {reason}");
            foreach (float distance in new[] { 9.5f, 9f, 8.5f })
            {
                Assert.IsTrue(beams.TryBuild(Ground(miner, BeyondPort(miner, port, distance)), freight, out reason), $"Mast at {distance} m: {reason}");
                Assert.AreEqual(0, line.Port, "a mast in reach of the port does not link to it by itself");
                Assert.AreSame(line, beams.Active, "the chain stays open");
                if (beams.TrySetTarget(line, port, 0, out string refused, out _)) break;
                Assert.AreEqual("build.portDistance", refused, "only the distance speaks against it");
                Assert.IsTrue(beams.TryRemoveLast(freight), "try the last mast a bit closer");
            }
            Assert.AreEqual(port, line.Port, "the last mast is linked to the port it was given");
            Assert.IsTrue(beams.IsConnected(line));
            Assert.AreEqual(BeamTiers.MkI, line.Tier(line.MastCount), "precondition: a Mk I chain");

            // The port sits above the mast emitter, so a small drop brings it closer first. Dig deep enough that the
            // port ends below the emitter and out of the Mk I port range (10 m), but inside the Mk II range (13 m).
            Vector3 deckUp = elevator.transform.up;
            Vector3 toPort = beams.PortPoint(port) - beams.MastEmitter(miner.Planet.transform.TransformPoint(line.NodeLocal(line.NodeCount - 1)));
            float rise = Vector3.Dot(toPort, deckUp);
            float flat = (toPort - deckUp * rise).magnitude;
            float reachI = beams.PortRangeOf(BeamTiers.MkI), reachII = beams.PortRangeOf(BeamTiers.MkII);
            float neededDrop = rise + Mathf.Sqrt(Mathf.Max(0, reachI * reachI - flat * flat)) + 1f;
            Assert.Less(Mathf.Sqrt(flat * flat + (neededDrop + 1.5f - rise) * (neededDrop + 1.5f - rise)), reachII,
                $"precondition: Mk II still reaches after the drop (rise {rise:F1} m, flat {flat:F1} m)");

            // Lower the platform: the warning predicts and names the chain at risk.
            Assert.Greater(DigUnderPlatform(miner, neededDrop + 1.2f), 1000, "the ground under the platform was dug");
            yield return PlatformLoweringPlayTests.Lower(elevator);
            string warning = null;
            var atRisk = new List<BeamLine>();
            int predicted = -1;
            // The loader finishes its trip first (up to 13 s).
            for (float end = Time.time + 30; Time.time < end && warning == null;)
            {
                yield return null;
                if (elevator.Platform != EarthElevator.PlatformState.Warning) continue;
                warning = miner.BuildMessage;
                predicted = beams.LinesOutOfRangeAfter(elevator.PlannedShift, atRisk);
            }
            Assert.IsNotNull(warning, "the platform warned before sinking");
            Assert.AreEqual(1, predicted,
                $"precondition: the planned drop takes the chain out of port range (shift {elevator.PlannedShift.magnitude:F1} m, needed {neededDrop:F1} m, rise {rise:F1} m, flat {flat:F1} m)");
            CollectionAssert.Contains(atRisk, line, "the prediction names this chain");
            StringAssert.Contains(UI.Localization.Format("platform.chainsAtRisk", 1), warning, "the warning counts the chains at risk");
            StringAssert.Contains(MaterialId.Stone.Name(), warning, "and names the chain by its port material");

            for (float end = Time.time + 30; Time.time < end && elevator.Platform != EarthElevator.PlatformState.Standing;) yield return null;
            Assert.AreEqual(EarthElevator.PlatformState.Standing, elevator.Platform, "the platform settled");
            yield return null;
            yield return null;
            Assert.IsFalse(beams.IsConnected(line), "the chain lost its port");
            var status = beams.Status(line);
            Assert.AreEqual(line.MastCount, status.BreakNode, "the break is the hand-over at the port");
            Assert.Greater(status.BreakDistance, status.BreakRange, "out of range");
            Assert.AreEqual(beams.Settings.PortRange, status.BreakRange, .01f, "Mk I port range");

            // The Mk II licence raises every node for free (port range 13 m, #560): the chain reconnects by itself.
            long credits = freight.Credits;
            int nodes = beams.Lines.Sum(l => l.NodeCount);
            Assert.IsTrue(beams.TryBuyLicense(freight, out reason), reason);
            Assert.AreEqual(BeamTiers.MkII, beams.License);
            Assert.AreEqual(credits - BeamTiers.LicensePrice(BeamTiers.MkII), freight.Credits, "only the licence is paid");
            Assert.AreEqual(nodes, beams.LastRaised);
            foreach (var any in beams.Lines)
                for (int node = 0; node < any.NodeCount; node++) Assert.AreEqual(BeamTiers.MkII, any.Tier(node));
            Assert.AreEqual(beams.Settings.MastPrice, beams.RefundOf(line, line.MastCount), "taking a raised mast down pays what it cost");
            yield return null;
            yield return null;
            Assert.IsTrue(beams.IsConnected(line), "the upgraded last mast reaches the port again");
            Assert.AreEqual(-1, beams.Status(line).BreakNode, "no break left");
        }
    }
}
