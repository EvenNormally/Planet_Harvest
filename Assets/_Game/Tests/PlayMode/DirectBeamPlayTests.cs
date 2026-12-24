using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Masts connect straight to buildings, but only when the player says so: nothing links by proximity, a single mast with
    /// a chosen source and target delivers, a funnel is loaded by hand only, and chains of older saves keep their sources.
    /// The material is real terrain and credits come from the freight's refund (not part of the balance), so every save runs
    /// the full material balance check; only the guest test uses a developer preset.
    /// </summary>
    public class DirectBeamPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const int CrewPort = 24797;
        private const MaterialId Cargo = MaterialId.Stone;

        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        // ------------------------------------------------------------------ helpers

        /// <summary>A store and a place for one mast that reaches both its outlet and the port.</summary>
        private sealed class Site
        {
            public int Port, Store;
            public BeamLinkRef Link;
            public Vector3 Ground, Normal;
        }

        private static void Pay(EarthFreight freight, int credits) =>
            typeof(EarthFreight).GetMethod("Refund", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(freight, new object[] { credits });

        /// <summary>Real contracts up to the robot works (stores are sold from there on) and credits for the buildings.</summary>
        private static IEnumerator Prepare(GameDriver game)
        {
            DrillRobotPlayTests.FulfilContracts(game.Miner, Progression.StageGate.RobotWorks);
            Pay(game.Miner.Elevator.Freight, 6000);
            yield return null;
        }

        private static int CargoPort(EarthMining miner)
        {
            int port = miner.Elevator.Freight.Program.IndexOf(Cargo) + 1;
            Assert.IsNull(miner.Beams.PortProblem(null, port), "precondition: the port is free");
            return port;
        }

        private static long AtElevator(EarthMining miner) => CannonDriver.Arrived(miner.Elevator.Freight, Cargo);

        private static long InChain(BeamLine line) => line.Chain.Hopper.AmountOf(Cargo) + line.Chain.Lane.AmountOf(Cargo);

        private static Vector3 Outward(EarthMining miner, int port)
        {
            var dock = miner.Elevator.transform;
            Vector3 local = dock.InverseTransformPoint(miner.Beams.PortPoint(port));
            return dock.TransformDirection(new Vector3(local.x, 0, local.z).normalized);
        }

        /// <summary>World point some metres beyond a port, straight away from the tower.</summary>
        private static Vector3 BeyondPort(EarthMining miner, int port, float distance) =>
            miner.Beams.PortPoint(port) + Outward(miner, port) * distance;

        /// <summary>A mast here reaches the port (with a small margin) and stands beside the platform, not under it.</summary>
        private static bool ServesPort(EarthMining miner, int port, Vector3 foot)
        {
            var beams = miner.Beams;
            Vector3 ring = beams.PortPoint(port);
            return Vector3.Dot(foot - ring, Outward(miner, port)) > 1 &&
                Vector3.Distance(beams.MastEmitter(foot), ring) < beams.PortRangeOf(beams.BuildTier) - .2f;
        }

        /// <summary>Nearest place to a point where the network's own rules allow the part and <paramref name="fits"/> agrees.</summary>
        private static bool FindSite(EarthMining miner, BeamPart part, BeamLinkRef source, Vector3 around, float to, Func<Vector3, bool> fits,
            out Vector3 ground, out Vector3 normal)
        {
            Vector3 up = (around - miner.Planet.transform.position).normalized;
            Vector3 side = Vector3.ProjectOnPlane(miner.Elevator.transform.right, up).normalized;
            for (float distance = 0; distance <= to; distance += .75f)
            for (int bearing = 0; bearing < (distance > 0 ? 24 : 1); bearing++)
            {
                Vector3 probe = around + Quaternion.AngleAxis(bearing * 15, up) * side * distance;
                if (!miner.Placement.Surface(miner.Placement.ToLocal(probe), out ground, out normal)) continue;
                var plan = miner.Beams.Plan(ground, 0, normal, part: part, source: source);
                if (plan.Valid && fits(plan.Pose.position)) return true;
            }
            ground = normal = default;
            return false;
        }

        /// <summary>A buffer store so close to the port that one mast between them is enough, and the place for this mast.</summary>
        private static IEnumerator StoreBesidePort(GameDriver game, Site site)
        {
            var miner = game.Miner;
            site.Port = CargoPort(miner);
            string refused = null;
            foreach (float beyond in new[] { 15f, 13f, 17f, 19f })
            {
                yield return PumpDriver.PlaceNear(game, BuildingKind.Buffer, BeyondPort(miner, site.Port, beyond), 0, 6);
                refused = PumpDriver.Refused;
                if (PumpDriver.Built == 0) continue;
                site.Store = PumpDriver.Built;
                site.Link = new BeamLinkRef(BeamDevice.Building, site.Store);
                yield return new WaitForSeconds(.3f);
                Assert.IsNotNull(miner.Beams.FindSource(site.Link), "the store hands out to masts");
                if (FindSite(miner, BeamPart.Mast, site.Link, BeyondPort(miner, site.Port, 6), 9, foot => ServesPort(miner, site.Port, foot),
                        out site.Ground, out site.Normal)) yield break;
                refused = "no place for one mast between store and port";
                Assert.IsTrue(miner.Buildings.TryRemove(site.Store), miner.BuildMessage);
                yield return null;
            }
            Assert.Fail($"no store beside port {site.Port}: {refused}");
        }

        /// <summary>Puts the player three metres beside a place, in build reach of it.</summary>
        private static IEnumerator StandBeside(EarthMining miner, Vector3 ground, int port)
        {
            Vector3 up = (ground - miner.Planet.transform.position).normalized;
            Vector3 side = Vector3.Cross(up, Outward(miner, port)).normalized;
            Assert.IsTrue(miner.Placement.Surface(miner.Placement.ToLocal(ground + side * 3), out var stand, out _));
            miner.Place(Station.CrewLocation.Planet, stand + up * 1.2f, Quaternion.LookRotation(-side, up));
            yield return new WaitForSeconds(.4f);
        }

        /// <summary>A funnel and one mast to the port: each part and the target are given explicitly.</summary>
        private static BeamLine FunnelToPort(EarthMining miner, int port)
        {
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            Assert.IsTrue(FindSite(miner, BeamPart.Mast, default, BeyondPort(miner, port, 6), 5, foot => ServesPort(miner, port, foot),
                out var mast, out var mastNormal), "a place for the mast");
            Assert.IsTrue(FindSite(miner, BeamPart.Funnel, default, mast + Outward(miner, port) * 6, 4,
                foot => Vector3.Distance(foot, mast) > 3.5f && Vector3.Distance(foot, mast) < beams.RangeOf(beams.BuildTier) - .4f,
                out var funnel, out var funnelNormal), "a place for the funnel");
            Assert.IsTrue(beams.TryBuild(funnel, freight, out string reason, 0, funnelNormal, part: BeamPart.Funnel), reason);
            var line = beams.LastBuilt;
            Assert.IsTrue(line.IsFunnel(0));
            Assert.IsNull(beams.Active, "a funnel stands for itself");
            Assert.IsTrue(beams.TrySelect(line), "it is chosen for its mast");
            Assert.IsTrue(beams.TryBuild(mast, freight, out reason, 0, mastNormal, part: BeamPart.Mast), reason);
            Assert.AreSame(line, beams.LastBuilt, "the mast belongs to the funnel's chain");
            Assert.AreEqual(0, line.Port, "the mast in reach of the port does not link to it by itself");
            Assert.IsTrue(beams.TrySetTarget(line, port, 0, out reason, out _), reason);
            Assert.IsTrue(beams.IsConnected(line));
            return line;
        }

        /// <summary>A buffer store whose outlet reaches the first node of a chain.</summary>
        private static IEnumerator StoreBesideChain(GameDriver game, BeamLine line, Site site)
        {
            var miner = game.Miner;
            var beams = miner.Beams;
            Vector3 foot = miner.Planet.transform.TransformPoint(line.NodeLocal(0));
            string refused = null;
            foreach (float distance in new[] { 5f, 6.5f, 8f })
            {
                yield return PumpDriver.PlaceNear(game, BuildingKind.Buffer, foot, distance, distance);
                refused = PumpDriver.Refused;
                if (PumpDriver.Built == 0) continue;
                site.Store = PumpDriver.Built;
                site.Link = new BeamLinkRef(BeamDevice.Building, site.Store);
                yield return new WaitForSeconds(.3f);
                var source = beams.FindSource(site.Link);
                Assert.IsNotNull(source, "the store hands out");
                if (beams.FeedDistance(line, source) <= source.SupplyRange - .2f) yield break;
                refused = "its outlet is too far away";
                Assert.IsTrue(miner.Buildings.TryRemove(site.Store), miner.BuildMessage);
                yield return null;
            }
            Assert.Fail($"no store beside the chain: {refused}");
        }

        private static string TempSave() => Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");

        private static void DeleteSave(string path)
        {
            File.Delete(path);
            File.Delete(path + ".bak");
            File.Delete(path + ".tmp");
        }

        /// <summary>Saves like the game does: a balance that does not hold is refused.</summary>
        private static void SaveChecked(EarthMining miner, string path, string stage)
        {
            miner.Crew.Save(path);
            Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status, $"{stage}: the save (with its full material balance) succeeds");
        }

        private static void CheckBalance(EarthMining miner, string stage)
        {
            string path = TempSave();
            try { SaveChecked(miner, path, stage); }
            finally { DeleteSave(path); }
        }

        // ------------------------------------------------------------------ (a)

        [UnityTest, Timeout(300000)]
        public IEnumerator AFreeMastBesideAStoreAndAPortLinksToNeither()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var site = new Site();
            yield return StoreBesidePort(game, site);
            var store = miner.Buildings.Ledger.Find(site.Store).Content;
            EarthEquipmentTests.Harvest(miner.Planet, store, Cargo, 5);
            long arrived = AtElevator(miner);

            yield return StandBeside(miner, site.Ground, site.Port);
            Assert.IsTrue(miner.BuildBeam(site.Ground, 0, site.Normal, false, BeamPart.Mast), miner.BuildMessage);
            var line = beams.LastBuilt;
            Assert.IsTrue(line.MastStart, "a chain may start with a mast");
            Assert.AreEqual(1, line.Masts);
            Assert.AreSame(line, beams.Active, "the chain waits for its next mast");
            Assert.IsNull(beams.FeedProblem(line, site.Link), "precondition: the store could feed it");
            Assert.IsNull(beams.TargetProblem(line, site.Port, 0, out _), "precondition: the port could be its target");
            miner.EndBeamLine();
            Assert.IsNull(beams.Active, "leaving the tool closes the chain");
            // Masts block nothing physically: a second chain cannot start in the mast that stands there.
            int chains = beams.Lines.Count;
            Assert.IsFalse(miner.BuildBeam(site.Ground, 0, site.Normal, false, BeamPart.Mast), "a chain does not start inside a standing mast");
            Assert.AreEqual(chains, beams.Lines.Count);
            Assert.IsNull(beams.Active);

            // Longer than chains of older saves wait for their sources.
            yield return new WaitForSeconds(4);
            Assert.AreEqual(0, line.FeederList.Count, "no source by itself");
            Assert.IsFalse(line.HasTarget, "no target by itself");
            Assert.AreEqual(0, beams.LastProposal);
            Assert.AreEqual(5 * Unit, store.AmountOf(Cargo), "the store keeps its content");
            Assert.AreEqual(0, InChain(line));
            Assert.AreEqual(arrived, AtElevator(miner));
            CheckBalance(miner, "free mast");
        }

        // ------------------------------------------------------------------ (b)

        [UnityTest, Timeout(300000)]
        public IEnumerator OneMastBetweenAStoreAndAPortDeliversAndTheBalanceHolds()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var site = new Site();
            yield return StoreBesidePort(game, site);
            var store = miner.Buildings.Ledger.Find(site.Store).Content;
            EarthEquipmentTests.Harvest(miner.Planet, store, Cargo, 5);
            long arrived = AtElevator(miner);

            yield return StandBeside(miner, site.Ground, site.Port);
            Assert.IsTrue(miner.BuildBeam(site.Ground, 0, site.Normal, false, BeamPart.Mast, site.Link, site.Port), miner.BuildMessage);
            var line = beams.LastBuilt;
            Assert.AreEqual(1, line.Masts, "one mast is the whole chain");
            CollectionAssert.AreEqual(new[] { site.Link }, line.FeederList.ToArray(), "the given source and no other");
            Assert.AreEqual(site.Port, line.Port, "the given target");
            Assert.IsTrue(beams.IsConnected(line));
            Assert.IsNull(beams.Active, "a chain with its target is complete");

            for (float end = Time.time + 90; Time.time < end && AtElevator(miner) - arrived < 5 * Unit;)
            {
                Assert.AreEqual(5 * Unit, store.AmountOf(Cargo) + InChain(line) + AtElevator(miner) - arrived, "store + mast + elevator stays 5 m³");
                yield return null;
            }
            Assert.AreEqual(5 * Unit, AtElevator(miner) - arrived, "everything reached the port");
            Assert.AreEqual(0, store.AmountOf(Cargo));
            Assert.AreEqual(0, InChain(line));
            CheckBalance(miner, "one mast");
        }

        // ------------------------------------------------------------------ (c)

        [UnityTest, Timeout(300000)]
        public IEnumerator AFunnelTakesTheBackpackAndRefusesABuildingAsItsSource()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var line = FunnelToPort(miner, CargoPort(miner));
            var site = new Site();
            yield return StoreBesideChain(game, line, site);
            var store = miner.Buildings.Ledger.Find(site.Store).Content;
            EarthEquipmentTests.Harvest(miner.Planet, store, Cargo, 4);

            Assert.AreEqual(BeamLinks.FunnelProblem, beams.FeedProblem(line, site.Link), "the store is in reach, but a funnel is loaded by hand");
            Assert.IsFalse(miner.LinkSource(line, site.Link, false));
            Assert.AreEqual(UI.Localization.Text(BeamLinks.FunnelProblem), miner.BuildMessage, "the player is told why");
            Assert.AreEqual(0, line.FeederList.Count);
            yield return new WaitForSeconds(3);
            Assert.AreEqual(4 * Unit, store.AmountOf(Cargo), "nothing leaves the store");
            Assert.AreEqual(0, InChain(line));

            long arrived = AtElevator(miner);
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, Cargo, 3);
            long pack = miner.Inventory.AmountOf(Cargo);
            Assert.AreEqual(pack, beams.LoadHopper(miner.Inventory, line), "by hand it takes the backpack");
            Assert.AreEqual(0, miner.Inventory.AmountOf(Cargo));
            for (float end = Time.time + 90; Time.time < end && AtElevator(miner) - arrived < pack;) yield return null;
            Assert.AreEqual(pack, AtElevator(miner) - arrived, "and delivers it");
            Assert.AreEqual(4 * Unit, store.AmountOf(Cargo), "the store still holds its content");
            CheckBalance(miner, "funnel");
        }

        // ------------------------------------------------------------------ (d)

        [UnityTest, Timeout(300000)]
        public IEnumerator AVersion29SaveKeepsTheSourcesOfItsFunnelChainAndRunsOn()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            int port = CargoPort(miner);
            var line = FunnelToPort(miner, port);
            var site = new Site();
            yield return StoreBesideChain(game, line, site);
            EarthEquipmentTests.Harvest(miner.Planet, miner.Buildings.Ledger.Find(site.Store).Content, Cargo, 4);
            int id = line.Id, nodes = line.NodeCount;
            long arrived = AtElevator(miner);

            string path = TempSave(), again = TempSave();
            try
            {
                // The state as version 29 wrote it: a funnel chain with a linked store and no word about its beginning.
                SaveChecked(miner, path, "before");
                var state = ExpeditionSnapshot.Read(path);
                Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
                state.version = 29;
                // Version 29 kept one entry per harvested plant (1 m³ each); the robot works stage of the preparation took
                // biomass, and without these entries the step to version 32 would book none and the balance would not hold.
                state.plants = Enumerable.Range(0, (int)(state.plantBiomass / ExpeditionSnapshot.LegacyPlantVolume))
                    .Select(i => new Vector3Int(i, 0, 0)).ToArray();
                var saved = state.logistics.lines.Single(l => l.id == id);
                Assert.IsFalse(saved.mastStart, "a funnel chain");
                saved.linked = true;
                saved.feeders = new[] { site.Link };
                ExpeditionSnapshot.Write(path, state);

                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status, "the older save loads");
                yield return null;
                var loaded = beams.FindLine(id);
                Assert.IsNotNull(loaded);
                Assert.IsTrue(loaded.IsFunnel(0), "its funnel stays a funnel");
                Assert.AreEqual(nodes, loaded.NodeCount);
                Assert.AreEqual(port, loaded.Port);
                Assert.IsTrue(loaded.Feeds(site.Link), "it keeps its source");

                // It keeps running: the store empties through the funnel into the port.
                for (float end = Time.time + 90; Time.time < end && AtElevator(miner) - arrived < 4 * Unit;) yield return null;
                Assert.AreEqual(4 * Unit, AtElevator(miner) - arrived, "the store's content arrives");
                Assert.AreEqual(0, miner.Buildings.Ledger.Find(site.Store).Content.AmountOf(Cargo));
                Assert.AreEqual(0, InChain(loaded));

                SaveChecked(miner, again, "after");
                var now = ExpeditionSnapshot.Read(again);
                Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, now.version);
                CollectionAssert.AreEqual(new[] { site.Link }, now.logistics.lines.Single(l => l.id == id).feeders, "the link is saved again");

                // Once taken off, the source cannot come back: from now on the funnel is loaded by hand.
                Assert.IsTrue(miner.LinkSource(loaded, site.Link, true));
                Assert.IsFalse(miner.LinkSource(loaded, site.Link, false));
            }
            finally
            {
                DeleteSave(path);
                DeleteSave(again);
            }
        }

        // ------------------------------------------------------------------ (e)

        private static IEnumerator Until(GuestProbe guest, Func<bool> condition, string what)
        {
            for (float end = Time.realtimeSinceStartup + 20; !condition() && Time.realtimeSinceStartup < end;)
            {
                guest.Tick();
                yield return null;
            }
            Assert.IsTrue(condition(), what + " (" + guest.Notice + ")");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AGuestsMastWithASourceIsLinkedOnTheHost()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var beams = miner.Beams;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            Assert.IsTrue(developer.SetCredits(100000));
            yield return PumpDriver.PlaceNear(game, BuildingKind.Buffer, game.Player.transform.position, 8, 23);
            int store = PumpDriver.Built;
            Assert.Greater(store, 0, PumpDriver.Refused);
            yield return new WaitForSeconds(.3f);
            var link = new BeamLinkRef(BeamDevice.Building, store);
            var source = beams.FindSource(link);
            Assert.IsNotNull(source, "the store hands out to masts");
            Vector3 centre = miner.Planet.transform.position, outlet = source.OutletPosition;
            Assert.IsTrue(FindSite(miner, BeamPart.Mast, link, outlet, 9, foot => Vector3.Distance(foot, outlet) > 3, out var ground, out var normal),
                "a place for a mast beside the store");
            // The second place is allowed for a free mast, but the store does not reach it.
            Assert.IsTrue(FindSite(miner, BeamPart.Mast, default, outlet + Vector3.ProjectOnPlane(ground - outlet, normal).normalized * 20, 5,
                foot => Vector3.Distance(beams.MastEmitter(foot), outlet) > source.SupplyRange + 1, out var far, out var farNormal), "a place out of the store's reach");

            int lines = beams.Lines.Count;
            miner.Crew.Host(CrewPort);
            Assert.IsTrue(miner.Crew.Hosting);
            using (var guest = new GuestProbe(miner.Planet, "direkt-probe", beams.Settings))
            {
                guest.Join(CrewPort);
                yield return Until(guest, () => guest.Ready, "the guest has the world");
                void Build(Vector3 target, Vector3 targetNormal)
                {
                    Vector3 up = (target - centre).normalized;
                    Vector3 feet = target + Vector3.ProjectOnPlane(miner.Planet.transform.forward, up).normalized * 2.5f;
                    guest.SendBuild(miner.Planet, target, targetNormal, BeamPart.Mast, link, beams.BuildTier, 0, 0, feet, up);
                }

                Build(ground, normal);
                yield return Until(guest, () => beams.Lines.Count == lines + 1, "the guest's mast stands on the host");
                var line = beams.LastBuilt;
                Assert.IsTrue(line.MastStart, "a mast, not a funnel");
                Assert.AreEqual(1, line.Masts);
                CollectionAssert.AreEqual(new[] { link }, line.FeederList.ToArray(), "linked to the source the guest named");
                Assert.IsFalse(line.HasTarget, "and to nothing else");

                // The host checks the source itself: out of reach the mast is refused, not built without its source.
                Build(far, farNormal);
                yield return Until(guest, () => guest.Notice == "beam.sourceTooFar", "a source out of reach is refused");
                Assert.AreEqual(lines + 1, beams.Lines.Count, "nothing was built");
            }
            miner.Crew.StopSession();
        }
    }
}
