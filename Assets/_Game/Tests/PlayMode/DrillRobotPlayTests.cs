using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    public class DrillRobotPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>
        /// Fulfils the first <paramref name="contracts"/> contracts through the real mining ledger (real terrain, so the
        /// save balance holds), in pack-sized portions. The drill robot is sold from the third contract on.
        /// </summary>
        internal static void FulfilContracts(EarthMining miner, int contracts)
        {
            var freight = miner.Elevator.Freight;
            var program = freight.Program;
            for (int c = 0; c < contracts && c < program.Contracts.Count; c++)
                foreach (var need in program.Contracts[c].Requirements)
                    for (int guard = 0; guard < 64; guard++)
                    {
                        long missing = need.Volume - freight.Contracts.Progress(need.Material);
                        if (missing <= 0 || freight.CompletedContracts > c) break;
                        long portion = Math.Min((missing + Unit - 1) / Unit, miner.Inventory.Free / Unit);
                        Assert.Greater(portion, 0, "The pack has room for the contract material.");
                        EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, need.Material, portion);
                        while (miner.Inventory.AmountOf(need.Material) > 0)
                        {
                            freight.Load(miner.Inventory, need.Material);
                            freight.Ship(need.Material);
                            freight.Advance(EarthFreight.LegSeconds * 2);
                        }
                    }
            Assert.GreaterOrEqual(freight.CompletedContracts, contracts);
        }

        [UnityTest]
        public IEnumerator RobotDigsOnlyItsAreaRespectsTheBaseAndSurvivesSaveLoad()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var freight = miner.Elevator.Freight;
            var unit = miner.Robot;
            var moon = miner.Planet;
            // The robot is sold from the third contract on (Plan 3.4).
            FulfilContracts(miner, unit.Settings.UnlockAfterContracts);
            Assert.IsTrue(unit.Unlocked);
            Assert.IsFalse(unit.TryPlace(miner.Elevator.transform.position + miner.Elevator.transform.forward * 3, out var reason));
            CollectionAssert.Contains(new[] { UI.Localization.Text("place.protected"), UI.Localization.Text("place.robotBase"),
                UI.Localization.Text("place.blocked") }, reason, "Base zone refuses the robot");

            Vector3 down = moon.transform.TransformDirection(-moon.Earth.SpawnDirection);
            // Streamed world: load the far side before probing it with physics (the game streams round the player).
            moon.EnsureLoadedAround(moon.transform.position + down * moon.Earth.Radius, 24);
            Assert.IsTrue(Physics.Raycast(moon.transform.position + down * (moon.Earth.Extent + 10), -down, out var ground, moon.Earth.Extent));
            long credits = freight.Credits;
            Assert.IsTrue(unit.TryPlace(ground.point, out reason), reason);
            Assert.AreEqual(credits - unit.Settings.Price, freight.Credits);
            Assert.AreEqual(RobotState.Stopped, unit.Robot.State);
            var before = moon.Data.Removed.ToHashSet();
            Assert.AreEqual(UI.Localization.Text("robot.started"), unit.Use(miner.Inventory));
            yield return new WaitForSeconds(unit.Settings.StrokeSeconds * 6.5f);
            Assert.Greater(unit.Robot.Strokes, 0, "The robot cut terrain.");
            var dug = moon.Data.Removed.Where(c => !before.Contains(c)).ToArray();
            Assert.IsNotEmpty(dug);
            foreach (var cell in dug) Assert.IsTrue(unit.Robot.Area.Contains(cell), $"{cell} outside the work area");
            Assert.AreEqual(dug.Length * Unit, unit.Robot.Hopper.Amount, "Every robot cell is booked in its hopper.");

            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                int cursor = unit.Robot.Cursor;
                long load = unit.Robot.Hopper.Amount;
                var savedState = unit.Robot.State;
                yield return new WaitForSeconds(unit.Settings.StrokeSeconds * 3);
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(cursor, unit.Robot.Cursor);
                Assert.AreEqual(load, unit.Robot.Hopper.Amount);
                Assert.AreEqual(savedState, unit.Robot.State);

                StringAssert.Contains(UI.Localization.Format("robot.taken", "").Trim(), unit.Use(miner.Inventory));
                Assert.AreEqual(load, miner.Inventory.Amount);
                unit.Use(miner.Inventory);
                Assert.AreEqual(RobotState.Stopped, unit.Robot.State);
                Assert.IsTrue(unit.TryRemove());
                Assert.IsFalse(unit.Robot.Placed);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }
    }
}
