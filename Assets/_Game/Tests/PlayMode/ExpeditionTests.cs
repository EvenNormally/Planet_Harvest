using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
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
        public IEnumerator MidFlightSaveRestoresCraterPacksAndExactlyOnePayment()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var moon = miner.Planet;
            var changes = new List<Vector3Int>();
            // The centre is the indestructible planet heart (ENTSCHEIDUNGEN.md #108): drill in the minable core shell.
            DrillStroke.Cut(moon, miner.Inventory, CoreShell, Vector3.forward, DrillProfile.Bore, 1, _ => false, changes);
            Assert.Greater(changes.Count, 1);
            var saved = changes.ToArray();
            var cargo = miner.Elevator.Freight;
            // The core shell is core material: ship whatever the bore yielded most of.
            var shipped = MaterialId.Stone;
            foreach (var spec in cargo.Program.Materials)
                if (miner.Inventory.AmountOf(spec.Id) > miner.Inventory.AmountOf(shipped)) shipped = spec.Id;
            cargo.Load(miner.Inventory, shipped);
            if (cargo.Flying == MaterialId.None) Assert.IsTrue(cargo.Ship(shipped));
            cargo.Advance(.75f);
            var checkpoint = cargo.Capture();
            long pack = miner.Inventory.Amount;
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.IsTrue(File.Exists(path), miner.Crew.Status);
                DrillStroke.Cut(moon, miner.Inventory, CoreShell + Vector3Int.left * 7, Vector3.up, DrillProfile.Disc, 1, _ => false, changes);
                Assert.IsNotEmpty(changes);
                cargo.Advance(10);
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                CollectionAssert.AreEquivalent(saved, moon.Data.Removed);
                Assert.AreEqual(pack, miner.Inventory.Amount);
                Assert.AreEqual(checkpoint.progress, cargo.LegProgress);
                Assert.AreEqual(0, cargo.Credits);
                cargo.Advance(10);
                long paid = cargo.Program.Material(shipped).CreditsFor(checkpoint.cabinLoad);
                Assert.AreEqual(paid, cargo.Credits);
                cargo.Advance(10);
                Assert.AreEqual(paid, cargo.Credits);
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
            foreach (var filter in moon.GetComponentsInChildren<MeshFilter>())
                if (filter.sharedMesh.vertexCount > 0) Assert.AreSame(filter.sharedMesh, filter.GetComponent<MeshCollider>().sharedMesh);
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
        /// intake hopper (hold E), sends the contract at the terminal, and its replica shows what the host decided:
        /// sorted containers, the cabin trip, the delivery and the unlock state.
        /// </summary>
        [UnityTest]
        public IEnumerator WindowsHostAcceptsGuestUnloadAndShipment()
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
                // Terminal: send the contract (host decides), the replica follows the cabin and the delivery.
                miner.RequestShipContract();
                limit = Time.realtimeSinceStartup + 20;
                while (freight.TotalDelivered < carried && Time.realtimeSinceStartup < limit) yield return null;
                Assert.AreEqual(carried, freight.TotalDelivered, "Delivered on the host, visible on the guest");
                Assert.Greater(freight.Arrivals, 0);
                Assert.Greater(freight.Credits, 0);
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
