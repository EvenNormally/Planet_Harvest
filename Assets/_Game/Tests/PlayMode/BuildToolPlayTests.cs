using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>Acceptance cases BLD-01..BLD-10 (Docs/QA/Gameplay-Abnahme.md): the build tool and the build mode.</summary>
    public class BuildToolPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const string BuildTool = "BuildTool";

        private static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
        }

        private static int BuildToolSlot(EarthMining miner)
        {
            var entries = miner.Equipment.Entries;
            for (int i = 0; i < entries.Count; i++) if (entries[i].Kind.ToString() == BuildTool) return i;
            return -1;
        }

        /// <summary>
        /// Fulfils the contracts up to the robot's unlock (the third contract since Plan 3.4; the hopper unlocks with
        /// the first) through the real mining ledger.
        /// </summary>
        private static void FinishLandingContract(EarthMining miner) =>
            DrillRobotPlayTests.FulfilContracts(miner, Math.Max(1, miner.Robot.Settings.UnlockAfterContracts));

        [UnityTest]
        public IEnumerator Bld01_NewCampaignOwnsTheBuildToolBeforeTheFirstBuildingIsNeeded()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            Assert.AreEqual(0, miner.Elevator.Freight.CompletedContracts, "fresh campaign");
            Assert.GreaterOrEqual(BuildToolSlot(miner), 0, "Bauwerkzeug fehlt in der Hotbar einer neuen Kampagne");
            Assert.AreEqual(Hotbar.BuildPlanSlot, BuildToolSlot(miner), "Der Bauplan liegt fest auf Taste 7");
        }

        [Test]
        public void Bld03_EveryPlayerBuildingHasABuildChoice()
        {
            // Containers belong to the elevator module (fixed deck slots), landmarks are scenery: not player buildings.
            var missing = new[] { "Beam", "Robot", "Pump", "TeleportPad", "Vehicle", "ElevatorBase" }
                .Where(name => !Enum.GetNames(typeof(BuildChoice)).Contains(name)).ToArray();
            Assert.IsEmpty(missing, "BuildChoice ohne Bauweg: " + string.Join(", ", missing));
        }

        [UnityTest]
        public IEnumerator Bld04_BuildPlanTileOpensThePanelAndTheDrillStaysInHand()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            FinishLandingContract(miner);
            yield return null;
            yield return null;
            int slot = BuildToolSlot(miner);
            Assert.AreEqual(Hotbar.BuildPlanSlot, slot, "Bauplan fehlt auf Taste 7");
            long credits = miner.Elevator.Freight.Credits;
            int held = miner.Equipment.Slot;
            miner.UseHotbar(slot);
            yield return null;
            // ENTSCHEIDUNGEN.md #174: the build plan opens the build panel instead of starting a preview.
            Assert.AreEqual(FieldMenu.Build, miner.Menu, "Bauplan öffnet das Baupanel");
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "keine Vorschau ohne Auswahl");
            Assert.AreEqual(held, miner.Equipment.Slot, "der Bauplan wird nie zum gehaltenen Werkzeug");
            miner.CloseBuildPanel(true);
            yield return null;
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
            Assert.IsTrue(miner.Equipment.HoldsTool, "nach dem Schließen bleibt der Bohrer in der Hand");
            miner.UseHotbar(0);
            yield return null;
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "Bohrer beendet den Baumodus");
            Assert.IsTrue(miner.Equipment.HoldsTool);
            Assert.AreEqual(credits, miner.Elevator.Freight.Credits, "Abbruch kostet nichts");
            Assert.AreEqual(0, miner.Beams.MastCount);
            Assert.IsFalse(miner.Beams.HasHopper);
            Assert.IsFalse(miner.Robot.Robot.Placed);
        }

        [UnityTest]
        public IEnumerator Bld09_TheBuiltRobotKeepsTheConfirmedRotationThroughSaveAndLoad()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            FinishLandingContract(miner);
            var unit = miner.Robot;
            var moon = miner.Planet;
            Vector3 down = moon.transform.TransformDirection(-moon.Earth.SpawnDirection);
            // Streamed world: load the far side before probing it with physics (the game streams round the player).
            moon.EnsureLoadedAround(moon.transform.position + down * moon.Earth.Radius, 24);
            Assert.IsTrue(Physics.Raycast(moon.transform.position + down * (moon.Earth.Extent + 10), -down, out var ground, moon.Earth.Extent));
            Assert.IsTrue(miner.Elevator.Freight.Credits >= unit.Settings.Price, "contract bonus pays for the robot");
            const float yaw = 45;
            var plan = unit.Plan(ground.point, yaw);
            Assert.IsTrue(plan.Valid, plan.Reason);
            Assert.IsTrue(unit.TryPlace(ground.point, out var reason, yaw), reason);
            yield return null;
            var body = Object.FindFirstObjectByType<Machines.DrillRobotMarker>().transform;
            Vector3 up = (body.position - moon.transform.position).normalized;
            float Angle() => Vector3.Angle(Vector3.ProjectOnPlane(body.forward, up),
                Vector3.ProjectOnPlane(plan.Pose.rotation * Vector3.forward, up));
            Assert.Less(Angle(), 2f, "Roboter steht so, wie die Vorschau gedreht war");
            string path = System.IO.Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                miner.Crew.Load(path);
                yield return null;
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.Less(Angle(), 2f, "Drehung nach dem Laden");
            }
            finally
            {
                System.IO.File.Delete(path);
                System.IO.File.Delete(path + ".bak");
            }
        }

        [UnityTest]
        public IEnumerator Bld10_AReplicaNeverBuildsOrCharges()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            FinishLandingContract(miner);
            var unit = miner.Robot;
            var moon = miner.Planet;
            Vector3 down = moon.transform.TransformDirection(-moon.Earth.SpawnDirection);
            // Streamed world: load the far side before probing it with physics (the game streams round the player).
            moon.EnsureLoadedAround(moon.transform.position + down * moon.Earth.Radius, 24);
            Assert.IsTrue(Physics.Raycast(moon.transform.position + down * (moon.Earth.Extent + 10), -down, out var ground, moon.Earth.Extent));
            long credits = miner.Elevator.Freight.Credits;
            unit.Replica = true;
            try
            {
                Assert.IsFalse(unit.TryPlace(ground.point, out _), "Replikat baut nicht");
                Assert.AreEqual(credits, miner.Elevator.Freight.Credits, "Replikat bucht nicht");
            }
            finally { unit.Replica = false; }
        }
    }
}
