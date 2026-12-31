using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Net;
using PlanetHarvest.Progression;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    public class ExpeditionTests
    {
        /// <summary>Own crew port for the build-host tests: the game's port may be held by a running editor session.</summary>
        private const int JoinPort = 24797;

        /// <summary>Solid core shell above the planet heart, crossing chunk borders at x = 0 and z = 0.</summary>
        private static readonly Vector3Int CoreShell = new Vector3Int(0, 34, 0);

        [UnityTest]
        public IEnumerator SavesDuringLoadingAndDuringTheShotRestoreCraterPacksAndExactlyOnePayment()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var moon = miner.Planet;
            var changes = new List<Vector3Int>();
            // The centre is the indestructible planet heart (ENTSCHEIDUNGEN.md #108): drill in the minable core shell.
            DrillStroke.Cut(moon, miner.Inventory, CoreShell, Vector3.forward, DrillProfile.Bore, 1, _ => false, changes);
            Assert.Greater(changes.Count, 1);
            var cargo = miner.Elevator.Freight;
            var landing = cargo.Contracts.Current;
            // The core shell is core material, which the landing stage does not need: it stays in the backpack.
            long pack = miner.Inventory.Amount;
            Assert.Greater(pack, 0);
            // The whole stage from real terrain; the loader is on its way up with the first container.
            CannonDriver.Harvest(miner);
            cargo.Advance(EarthFreight.LiftSeconds * .4f);
            Assert.AreEqual(landing.Requirements[0].Material, cargo.Flying);
            Assert.IsFalse(cargo.Returning);
            var loading = cargo.Capture();
            var saved = moon.Data.Removed.ToArray();
            long paid = landing.BonusCredits;
            foreach (var need in landing.Requirements) paid += cargo.Program.Material(need.Material).CreditsFor(need.Volume);
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.IsTrue(File.Exists(path), miner.Crew.Status);
                DrillStroke.Cut(moon, miner.Inventory, CoreShell + Vector3Int.left * 7, Vector3.up, DrillProfile.Disc, 1, _ => false, changes);
                Assert.IsNotEmpty(changes);
                cargo.Advance(60);
                Assert.AreEqual(FireCheck.Ready, cargo.CheckFire());
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                CollectionAssert.AreEquivalent(saved, moon.Data.Removed);
                Assert.AreEqual(pack, miner.Inventory.Amount);
                AssertSameFreight(loading, cargo.Capture(), "while loading");
                Assert.AreEqual(FireCheck.Loading, cargo.CheckFire());

                // On from there: both containers into the barrel, fire, and save while the shot is on its way.
                cargo.Advance(60);
                Assert.IsTrue(cargo.Fire());
                cargo.Advance(EarthFreight.ShotSeconds * .4f);
                Assert.IsTrue(cargo.ShotFlying);
                Assert.AreEqual(0, cargo.Credits, "nothing is paid before the arrival");
                var flying = cargo.Capture();
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                cargo.Advance(60);
                Assert.AreEqual(paid, cargo.Credits);
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                AssertSameFreight(flying, cargo.Capture(), "during the shot");
                Assert.IsFalse(cargo.Fire(), "the loaded shot is the only one");
                cargo.Advance(60);
                Assert.AreEqual(paid, cargo.Credits);
                Assert.AreEqual(1, cargo.CompletedContracts);
                cargo.Advance(60);
                Assert.AreEqual(paid, cargo.Credits);
                Assert.AreEqual(1, cargo.Arrivals);
                var invalid = ExpeditionSnapshot.Read(path);
                invalid.version = 999;
                ExpeditionSnapshot.Write(path, invalid);
                miner.Crew.Load(path);
                StringAssert.StartsWith(UI.Localization.Text("crew.loadFailed").Split('{')[0], miner.Crew.Status);
                // B-19: the reason is localized (a newer version), the German exception text stays in the log.
                Assert.AreEqual("save.newer", miner.Crew.FailureReason);
                StringAssert.EndsWith(UI.Localization.Text("save.newer"), miner.Crew.Status);
                Assert.AreEqual(paid, cargo.Credits);
                CollectionAssert.AreEquivalent(saved, moon.Data.Removed);
            }
            finally { File.Delete(path); File.Delete(path + ".bak"); }
        }

        /// <summary>Loader, barrel, containers, queue and shot of two freight states are the same.</summary>
        private static void AssertSameFreight(FreightSnapshot expected, FreightSnapshot actual, string when)
        {
            Assert.AreEqual(expected.flying, actual.flying, when);
            Assert.AreEqual(expected.returning, actual.returning, when);
            Assert.AreEqual(expected.progress, actual.progress, when);
            Assert.AreEqual(expected.cabinLoad, actual.cabinLoad, when);
            CollectionAssert.AreEqual(expected.queue, actual.queue, when);
            CollectionAssert.AreEqual(expected.loadsByMaterial, actual.loadsByMaterial, when);
            CollectionAssert.AreEqual(expected.chamberByMaterial, actual.chamberByMaterial, when);
            CollectionAssert.AreEqual(expected.deliveredByMaterial, actual.deliveredByMaterial, when);
            Assert.AreEqual(expected.shot, actual.shot, when);
            Assert.AreEqual(expected.shotProgress, actual.shotProgress, when);
            Assert.AreEqual(expected.stage, actual.stage, when);
            Assert.AreEqual(expected.arrivals, actual.arrivals, when);
            Assert.AreEqual(expected.credits, actual.credits, when);
        }

        /// <summary>The part of a host packet a guest's cannon is drawn from.</summary>
        [Serializable]
        private sealed class HostState
        {
            public string kind;
            public ExpeditionSnapshot state;
        }

        private static IEnumerator Until(GuestProbe guest, Func<bool> condition, string what, float seconds = 15)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !condition() && Time.realtimeSinceStartup < end;)
            {
                guest.Tick();
                yield return null;
            }
            Assert.IsTrue(condition(), what + " (" + guest.Notice + ")");
        }

        /// <summary>
        /// A guest next to the hover hauler stows its backpack into the hold and takes a material out again (#475): the host
        /// checks reach and room with the same rule as for itself, and nothing is lost or doubled.
        /// </summary>
        [UnityTest]
        public IEnumerator AGuestStowsIntoTheHaulersHoldAndTakesOutAgain()
        {
            const long unit = HarvestInventory.CubicMetre;
            const Vehicles.VehicleKind hauler = Vehicles.VehicleKind.HoverHauler;
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(hauler));
            yield return null;
            miner.Crew.Host(JoinPort);
            Assert.IsTrue(miner.Crew.Hosting);
            try
            {
                using var guest = new GuestProbe(miner.Planet, "laderaum-probe", miner.Beams.Settings);
                const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
                guest.Join(JoinPort);
                yield return Until(guest, () => guest.Ready, "the guest has the world");
                var member = ((CrewMember[])typeof(ExpeditionCrew).GetField("members", hidden).GetValue(miner.Crew))[guest.Seat];
                var hold = miner.Vehicles.Cargo(hauler);
                Vector3 at = miner.Vehicles.LivePosition(hauler);
                Vector3 up = (at - miner.Planet.transform.position).normalized;
                Vector3 aside = Vector3.Cross(up, Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward).normalized;
                EarthEquipmentTests.Harvest(miner.Planet, member.Pack, MaterialId.Stone, 12);
                EarthEquipmentTests.Harvest(miner.Planet, member.Pack, MaterialId.IronOre, 6);
                long total = member.Pack.Amount + hold.Amount;
                Assert.AreEqual(18 * unit, member.Pack.Amount);

                // choice = vehicle, contact.x = material (0 = everything), as ExpeditionCrew.Request packs it.
                guest.SendBeamNode("vehicle_stow", (int)hauler, 0, 0, 0, at + aside * 40, up);
                yield return Until(guest, () => guest.Notice == "hold.far", "from far away the host refuses");
                Assert.AreEqual(18 * unit, member.Pack.Amount);

                guest.SendBeamNode("vehicle_stow", (int)hauler, (int)MaterialId.IronOre, 0, 0, at + aside * 2, up);
                yield return Until(guest, () => member.Pack.AmountOf(MaterialId.IronOre) == 0, "one material goes into the hold");
                Assert.AreEqual(12 * unit, member.Pack.AmountOf(MaterialId.Stone), "the rest stays in the backpack");
                guest.SendBeamNode("vehicle_stow", (int)hauler, 0, 0, 0, at + aside * 2, up);
                yield return Until(guest, () => member.Pack.Amount == 0, "then everything");
                Assert.AreEqual(total, hold.Amount);

                guest.SendBeamNode("vehicle_take", (int)hauler, (int)MaterialId.Stone, 0, 0, at + aside * 2, up);
                yield return Until(guest, () => member.Pack.AmountOf(MaterialId.Stone) == 12 * unit, "a material comes back out");
                yield return Until(guest, () => guest.Notice == "hold.taken", "and the guest is told");
                Assert.AreEqual(total, member.Pack.Amount + hold.Amount, "nothing lost, nothing doubled");
            }
            finally { miner.Crew.StopSession(); }
        }

        /// <summary>
        /// The editor hosts, a raw guest joins over TCP. The guest unloads at the hopper and presses the firing button; the
        /// host decides (place, stage loaded, one shot), and the state it sends shows the same stage on both sides.
        /// </summary>
        [UnityTest]
        public IEnumerator AGuestUnloadsAndFiresAndTheStageArrivesOnBothSides()
        {
            const long unit = HarvestInventory.CubicMetre;
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var elevator = miner.Elevator;
            var freight = elevator.Freight;
            miner.Crew.Host(JoinPort);
            Assert.IsTrue(miner.Crew.Hosting);
            try
            {
                using var guest = new GuestProbe(miner.Planet, "kanone-probe", miner.Beams.Settings);
                // What this guest's own cannon would show: the same rules, restored from every state the host sends.
                var replica = new EarthFreight(freight.Program);
                const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
                var link = (ICrewTransport)typeof(GuestProbe).GetField("link", hidden).GetValue(guest);
                link.Received += (_, json) =>
                {
                    var packet = JsonUtility.FromJson<HostState>(json);
                    if (packet.kind != "world" && packet.kind != "update" || !(packet.state?.freight?.deliveredByMaterial?.Length > 0)) return;
                    replica.Restore(packet.state.freight);
                };
                guest.Join(JoinPort);
                yield return Until(guest, () => guest.Ready, "the guest has the world");
                var member = ((CrewMember[])typeof(ExpeditionCrew).GetField("members", hidden).GetValue(miner.Crew))[guest.Seat];

                // Unload in front of the hopper: soil for the stage, iron is sold.
                var deck = elevator.transform;
                Vector3 up = deck.up;
                Vector3 hopper = deck.TransformPoint(elevator.Rig.IntakeSlot.Value.Rotation * Vector3.forward * (elevator.Rig.TowerFoot + 4f)
                    + Vector3.up * elevator.Rig.DeckHeight);
                long soil = freight.StageCapacity(MaterialId.Soil);
                EarthEquipmentTests.Harvest(miner.Planet, member.Pack, MaterialId.Soil, soil / unit);
                EarthEquipmentTests.Harvest(miner.Planet, member.Pack, MaterialId.IronOre, 2);
                guest.SendText("unload", 0, null, hopper, up);
                yield return Until(guest, () => member.Pack.Amount == 0, "the host empties the guest's backpack");
                Assert.AreEqual(soil, CannonDriver.Arrived(freight, MaterialId.Soil));
                Assert.AreEqual(0, freight.Delivered(MaterialId.Soil), "soil waits for the shot");
                Assert.AreEqual(2 * unit, freight.Delivered(MaterialId.IronOre), "iron is sold");
                long sold = freight.Credits;
                Assert.Greater(sold, 0);
                yield return Until(guest, () => replica.Credits == sold && replica.Flying == MaterialId.Soil, "the guest sees the sale and the loader");

                // Half a stage does not fire.
                Vector3 rim = deck.TransformPoint(Vector3.forward * (elevator.PlatformRadius - 2) + Vector3.up * elevator.Rig.DeckHeight);
                guest.SendText("fire", 0, null, rim, up);
                yield return Until(guest, () => guest.Notice == EarthMining.FireKey(FireCheck.Loading), "refused while stone is missing");
                Assert.IsFalse(freight.ShotFlying);

                CannonDriver.Harvest(miner);
                freight.Advance(60);
                Assert.AreEqual(FireCheck.Ready, freight.CheckFire());
                // From far away the loaded cannon does not fire either.
                guest.SendText("fire", 0, null, rim + deck.forward * 40, up);
                for (float end = Time.realtimeSinceStartup + 1; Time.realtimeSinceStartup < end;)
                {
                    guest.Tick();
                    yield return null;
                }
                Assert.IsFalse(freight.ShotFlying, "the guest has to be at the cannon");

                guest.SendText("fire", 0, null, rim, up);
                yield return Until(guest, () => freight.ShotFlying, "the guest fires");
                yield return Until(guest, () => replica.ShotFlying, "and sees the shot", EarthFreight.FlightSeconds);
                guest.SendText("fire", 0, null, rim, up);
                yield return Until(guest, () => guest.Notice == EarthMining.FireKey(FireCheck.InFlight), "one shot per stage", EarthFreight.FlightSeconds);
                yield return Until(guest, () => freight.CompletedContracts == 1 && replica.CompletedContracts == 1, "the stage arrives on both sides",
                    EarthFreight.ShotSeconds + 10);
                Assert.AreEqual(1, freight.Arrivals);
                Assert.AreEqual(1, replica.Arrivals);
                Assert.AreEqual(freight.Credits, replica.Credits);
                Assert.AreEqual(sold + freight.LastArrival.credits, freight.Credits);
                Assert.AreEqual(freight.StageCapacity(MaterialId.IronOre), replica.StageCapacity(MaterialId.IronOre), "the next stage is open");
            }
            finally { miner.Crew.StopSession(); }
        }

        [UnityTest]
        public IEnumerator TwoOverlappingDrillsConserveMaterialAcrossChunkBorders()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var moon = miner.Planet;
            var a = new HarvestInventory(4000 * HarvestInventory.CubicMetre);
            var b = new HarvestInventory(a.Capacity);
            var changes = new List<Vector3Int>();
            var watch = Stopwatch.StartNew();
            int strokes = 0;
            for (int x = -16; x < 16; x += 3)
            for (int z = -12; z < 12; z += 3)
            {
                var contact = CoreShell + new Vector3Int(x, 0, z);
                DrillStroke.Cut(moon, a, contact, Vector3.up, DrillProfile.Bowl, 1, _ => false, changes);
                DrillStroke.Cut(moon, b, contact, Vector3.right, DrillProfile.Bore, 1, _ => false, changes);
                Assert.IsEmpty(changes, "A second command on the removed sample minted material.");
                DrillStroke.Cut(moon, b, contact + Vector3Int.up * 2, Vector3.right, DrillProfile.Disc, 1, _ => false, changes);
                strokes += 3;
                if (strokes % 12 == 0) yield return null;
            }
            for (int i = 0; i < 12; i++) yield return null;
            int removed = moon.Data.InitialCount - moon.Data.SolidCount;
            Assert.Greater(removed, 1000);
            Assert.AreEqual(removed * HarvestInventory.CubicMetre, a.Amount + b.Amount);
            // Only the terrain: the shaft of the cannon stands under the planet too and has its own body (#532).
            int chunks = 0;
            foreach (var filter in moon.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.name != "Chunk" || filter.sharedMesh.vertexCount == 0) continue;
                Assert.AreSame(filter.sharedMesh, filter.GetComponent<MeshCollider>().sharedMesh);
                chunks++;
            }
            Assert.Greater(chunks, 0, "the terrain has chunks with a mesh");
            TestContext.Out.WriteLine($"{strokes} strokes, {removed} cells, {watch.ElapsedMilliseconds} ms including frame yields.");
        }

#if UNITY_EDITOR_WIN
        [UnityTest]
        public IEnumerator WindowsHostAcceptsGuestDrillAndRestoresItOnRejoin()
        {
            string exe = Path.GetFullPath("Builds/Prototyp/PlanetHarvest.exe");
            if (!File.Exists(exe)) Assert.Ignore("Erfordert den Windows-Build unter Builds/Prototyp.");
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            Assert.NotNull(miner.Crew);
            string log = Path.GetFullPath("Logs/coop-player.log");
            using var host = Process.Start(new ProcessStartInfo(exe,
                $"-batchmode -nographics -harvestHost -harvestPort {JoinPort} -logFile \"{log}\"") { UseShellExecute = false, CreateNoWindow = true });
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                float limit = Time.realtimeSinceStartup + 60;
                while (!miner.Crew.Paired && Time.realtimeSinceStartup < limit)
                {
                    Assert.IsFalse(host.HasExited, "Windows player exited. See " + log);
                    if (!miner.Crew.IsGuest) miner.Crew.Join("127.0.0.1", JoinPort);
                    yield return new WaitForSecondsRealtime(.4f);
                }
                Assert.IsTrue(miner.Crew.Paired, miner.Crew.Status);
                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.down });
                yield return new WaitForSecondsRealtime(.9f);
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                yield return new WaitForSecondsRealtime(1.4f);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return new WaitForSecondsRealtime(.4f);
                var removed = miner.Planet.Data.Removed.ToArray();
                long carried = miner.Inventory.Amount;
                Assert.IsNotEmpty(removed, "No host-confirmed terrain edit. " + miner.Crew.Status);
                Assert.AreEqual(removed.Length * HarvestInventory.CubicMetre, carried);
                miner.Crew.StopSession();
                Assert.AreEqual(0, miner.Inventory.Amount);
                Assert.IsEmpty(miner.Planet.Data.Removed);
                yield return new WaitForSecondsRealtime(.5f);
                miner.Crew.Join("127.0.0.1", JoinPort);
                limit = Time.realtimeSinceStartup + 10;
                while (!miner.Crew.Paired && Time.realtimeSinceStartup < limit) yield return null;
                Assert.IsTrue(miner.Crew.Paired, miner.Crew.Status);
                Assert.AreEqual(carried, miner.Inventory.Amount);
                CollectionAssert.AreEquivalent(removed, miner.Planet.Data.Removed);
            }
            finally
            {
                try
                {
                    if (miner && miner.Crew) miner.Crew.StopSession();
                    InputSystem.RemoveDevice(pad);
                }
                finally { if (!host.HasExited) { host.Kill(); host.WaitForExit(5000); } }
            }
        }

        /// <summary>
        /// Two real processes: the Windows build hosts, the editor joins as guest. The guest mines, unloads at the
        /// intake hopper (hold E), and its replica shows what the host decided: stage containers, sales and unlock state.
        /// The few cubic metres do not complete the stage, so the firing button refuses.
        /// </summary>
        [UnityTest]
        public IEnumerator WindowsHostAcceptsGuestUnloadAndRefusesAnUnfinishedStage()
        {
            string exe = Path.GetFullPath("Builds/Prototyp/PlanetHarvest.exe");
            if (!File.Exists(exe)) Assert.Ignore("Erfordert den Windows-Build unter Builds/Prototyp.");
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            string log = Path.GetFullPath("Logs/coop-versand.log");
            using var host = Process.Start(new ProcessStartInfo(exe,
                $"-batchmode -nographics -harvestHost -harvestPort {JoinPort} -logFile \"{log}\"") { UseShellExecute = false, CreateNoWindow = true });
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                float limit = Time.realtimeSinceStartup + 60;
                while (!miner.Crew.Paired && Time.realtimeSinceStartup < limit)
                {
                    Assert.IsFalse(host.HasExited, "Windows player exited. See " + log);
                    if (!miner.Crew.IsGuest) miner.Crew.Join("127.0.0.1", JoinPort);
                    yield return new WaitForSecondsRealtime(.4f);
                }
                Assert.IsTrue(miner.Crew.Paired, miner.Crew.Status);
                var freight = miner.Elevator.Freight;
                Assert.IsTrue(miner.Elevator.Replica);
                Assert.AreEqual(freight.Unlocks.Mask, (1 << (int)MaterialId.Soil) | (1 << (int)MaterialId.Stone), "Unlocks come from the host");
                // Mine a little (host-confirmed).
                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.down });
                yield return new WaitForSecondsRealtime(.9f);
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                yield return new WaitForSecondsRealtime(1.4f);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return new WaitForSecondsRealtime(.5f);
                long carried = miner.Inventory.Amount;
                Assert.Greater(carried, 0, "Guest carries host-confirmed material");
                // Onto the deck in front of the intake, hold E.
                var root = miner.Elevator.transform;
                var intake = miner.Elevator.Rig.IntakeSlot.Value;
                Vector3 feet = root.TransformPoint(intake.Rotation * Vector3.forward * (miner.Elevator.Rig.TowerFoot + 4f)
                    + Vector3.up * miner.Elevator.Rig.DeckHeight);
                // Place = teleport: level view (the drilling tilted it down), no carried velocity.
                miner.Place(Station.CrewLocation.Planet, feet + root.up * 1.15f,
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(miner.Elevator.IntakePoint - feet, root.up), root.up));
                yield return new WaitForSecondsRealtime(.5f);
                Assert.IsTrue(miner.AtIntake, "Guest aims at the intake");
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                yield return new WaitForSecondsRealtime(2.2f);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                limit = Time.realtimeSinceStartup + 5;
                while (miner.Inventory.Amount > 0 && Time.realtimeSinceStartup < limit) yield return null;
                Assert.AreEqual(0, miner.Inventory.Amount, "Host emptied the guest backpack");
                Assert.AreEqual(carried, freight.AtDock + freight.InFlight + freight.TotalDelivered, "Replica shows the sorted load");
                // The stage still misses material: no shot.
                Assert.AreEqual(FireCheck.Loading, freight.CheckFire());
                Assert.IsFalse(miner.RequestFire(), "An unfinished stage does not fire");
                Assert.IsFalse(freight.ShotFlying);
                Assert.AreEqual(0, freight.Arrivals);
            }
            finally
            {
                try
                {
                    if (miner && miner.Crew) miner.Crew.StopSession();
                    InputSystem.RemoveDevice(pad);
                }
                finally { if (!host.HasExited) { host.Kill(); host.WaitForExit(5000); } }
            }
        }
#endif
    }
}
