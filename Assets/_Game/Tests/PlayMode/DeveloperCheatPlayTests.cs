using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Station;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Acceptance cases DEV-02..DEV-08 (Docs/QA/Gameplay-Abnahme.md). The cheats are the public contract of the F12
    /// panel; they are called by name so this file compiles before they exist and fails with a clear message.
    /// </summary>
    public class DeveloperCheatPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static bool Cheat(DeveloperMode developer, string name, params object[] args)
        {
            var types = Array.ConvertAll(args, a => a.GetType());
            var method = typeof(DeveloperMode).GetMethod(name, BindingFlags.Public | BindingFlags.Instance, null, types, null);
            Assert.IsNotNull(method, $"DeveloperMode.{name}({string.Join(", ", Array.ConvertAll(types, t => t.Name))}) fehlt");
            return (bool)method.Invoke(developer, args);
        }

        private static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
        }

        private static (EarthMining, DeveloperMode) Find()
        {
            var miner = Object.FindFirstObjectByType<EarthMining>();
            return (miner, miner.GetComponent<DeveloperMode>());
        }

        [UnityTest]
        public IEnumerator Dev02_EveryResourceCanBeGivenByVolumeWithLimits()
        {
            yield return Load();
            var (miner, developer) = Find();
            Assert.GreaterOrEqual(miner.Elevator.Freight.Program.Materials.Count, 12, "catalog of the campaign");
            foreach (var spec in miner.Elevator.Freight.Program.Materials)
            {
                var material = spec.Id;
                long before = miner.Inventory.AmountOf(material);
                Assert.IsTrue(Cheat(developer, "GiveMaterial", material, 5 * Unit), material.ToString());
                Assert.AreEqual(before + 5 * Unit, miner.Inventory.AmountOf(material), material.ToString());
            }
            Assert.IsFalse(Cheat(developer, "GiveMaterial", MaterialId.Regolith, Unit), "legacy material, never saved");
            long total = miner.Inventory.Amount;
            Assert.IsFalse(Cheat(developer, "GiveMaterial", MaterialId.Stone, 0L), "zero");
            Assert.IsFalse(Cheat(developer, "GiveMaterial", MaterialId.Stone, -Unit), "negative");
            Assert.IsFalse(Cheat(developer, "GiveMaterial", MaterialId.None, Unit), "not a resource");
            Assert.IsFalse(Cheat(developer, "GiveMaterial", MaterialId.Stone, long.MaxValue), "absurd amount");
            Assert.AreEqual(total, miner.Inventory.Amount);
            Assert.IsTrue(DeveloperMode.Tainted);
        }

        [UnityTest]
        public IEnumerator Dev03_ToolsAndUpgradeLevelsAreSetIndividually()
        {
            yield return Load();
            var (miner, developer) = Find();
            var equipment = miner.Equipment;
            for (int i = 1; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                Assert.IsTrue(Cheat(developer, "SetToolOwned", tool, true), tool.ToString());
                Assert.IsTrue(equipment.Tools.Owns(tool), tool.ToString());
                Assert.IsTrue(Cheat(developer, "SetToolOwned", tool, false), tool.ToString());
                Assert.IsFalse(equipment.Tools.Owns(tool), tool.ToString());
            }
            Assert.IsFalse(Cheat(developer, "SetToolOwned", MiningTool.Pick, false), "the starter drill stays");
            foreach (UpgradeAxis axis in Enum.GetValues(typeof(UpgradeAxis)))
            {
                int max = equipment.UpgradeCatalog.MaxLevel(axis);
                for (int level = max; level >= 0; level--)
                {
                    Assert.IsTrue(Cheat(developer, "SetUpgradeLevel", axis, level), $"{axis} {level}");
                    Assert.AreEqual(level, equipment.Upgrades.Level(axis));
                }
                Assert.IsFalse(Cheat(developer, "SetUpgradeLevel", axis, max + 1));
                Assert.IsFalse(Cheat(developer, "SetUpgradeLevel", axis, -1));
            }
            Assert.AreEqual(equipment.Upgrades.Capacity, miner.Inventory.Capacity, "Visible effect on the backpack");
        }

        [UnityTest]
        public IEnumerator Dev04_CreditsAndCampaignStageAreSet()
        {
            yield return Load();
            var (miner, developer) = Find();
            var freight = miner.Elevator.Freight;
            Assert.IsTrue(Cheat(developer, "SetCredits", 1234L));
            Assert.AreEqual(1234, freight.Credits);
            Assert.IsTrue(Cheat(developer, "SetCredits", 0L));
            Assert.AreEqual(0, freight.Credits);
            Assert.IsFalse(Cheat(developer, "SetCredits", -1L));
            Assert.IsTrue(Cheat(developer, "SetCampaignStage", 3));
            Assert.AreEqual(3, freight.CompletedContracts);
            Assert.IsFalse(Cheat(developer, "SetCampaignStage", freight.Program.Contracts.Count + 1));
            Assert.IsFalse(Cheat(developer, "SetCampaignStage", 1), "stages only advance: deliveries cannot be taken back");
            Assert.AreEqual(3, freight.CompletedContracts);
        }

        [UnityTest]
        public IEnumerator Dev05_VehiclesAndBuildingsUnlock()
        {
            yield return Load();
            var (miner, developer) = Find();
            foreach (VehicleKind kind in Enum.GetValues(typeof(VehicleKind)))
            {
                Assert.IsTrue(Cheat(developer, "UnlockVehicle", kind), kind.ToString());
                Assert.IsTrue(miner.Vehicles.Owned(kind), kind.ToString());
                Assert.IsNotNull(miner.Vehicles.Body(kind), "visible in the world");
            }
            Assert.IsTrue(Cheat(developer, "UnlockBuildings"));
            yield return null;
            yield return null;
            // Fixed hotbar (ENTSCHEIDUNGEN.md #174): unlocked buildings get no hotbar tile by themselves any more; they are
            // unlocked in the build plan (the panel's catalogue entries are no longer locked).
            Assert.IsTrue(miner.Beams.Unlocked, "hopper and mast unlocked");
            Assert.IsTrue(miner.Precision.Unlocked, "precision robot unlocked");
            foreach (var id in new[] { "hopper", "mast", "robot" })
            {
                Assert.IsTrue(PlanetHarvest.Buildings.BuildingCatalog.TryGet(id, out var entry), id);
                Assert.AreNotEqual("place.lockedAfter", miner.Buildings.Problem(entry, out _), id + " is unlocked in the build plan");
            }
            foreach (var tile in miner.Equipment.Entries) Assert.AreNotEqual(HotbarKind.Building, tile.Kind, "no automatic building tile");
        }

        [UnityTest]
        public IEnumerator Dev06_PresetsGiveDistinctStartMidAndEndStates()
        {
            yield return Load();
            var (miner, developer) = Find();
            var freight = miner.Elevator.Freight;
            int count = freight.Program.Contracts.Count;
            Assert.IsTrue(Cheat(developer, "ApplyPreset", "start"));
            Assert.AreEqual(0, freight.CompletedContracts);
            Assert.AreEqual(0, freight.Credits);
            Assert.IsTrue(Cheat(developer, "ApplyPreset", "mid"));
            int mid = freight.CompletedContracts;
            Assert.Greater(mid, 0);
            Assert.Less(mid, count);
            long midCredits = freight.Credits;
            Assert.IsTrue(Cheat(developer, "ApplyPreset", "end"));
            Assert.Greater(freight.CompletedContracts, mid);
            Assert.Greater(freight.Credits, midCredits);
            Assert.AreEqual(MiningTools.AllOwned, miner.Equipment.Tools.Ownership);
            Assert.IsFalse(Cheat(developer, "ApplyPreset", "unbekannt"));
        }

        [UnityTest]
        public IEnumerator Dev07_CheatedItemsSurviveSaveAndLoad()
        {
            yield return Load();
            var (miner, developer) = Find();
            Assert.IsTrue(Cheat(developer, "GiveMaterial", MaterialId.CoreMaterial, 300 * Unit));
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                Assert.IsTrue(ExpeditionSnapshot.Read(path).developer);
                yield return Load();
                (miner, developer) = Find();
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(300 * Unit, miner.Inventory.AmountOf(MaterialId.CoreMaterial));
                Assert.IsTrue(DeveloperMode.Tainted);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        [UnityTest]
        public IEnumerator Dev09_EndlessBackpackStaysOpenAndSaves()
        {
            yield return Load();
            var (miner, developer) = Find();
            var pack = miner.Inventory;
            Assert.IsFalse(DeveloperMode.EndlessPack, "off in a fresh scene");
            Assert.IsTrue(Cheat(developer, "SetEndlessPack", true));
            Assert.AreEqual(DeveloperMode.EndlessCapacity, pack.Capacity);
            Assert.AreEqual("∞", UI.UiText.PackCapacity(pack));
            Assert.IsTrue(DeveloperMode.Tainted);
            // An upgrade reset shrinks the pack; the endless pack reopens on the next frame.
            Assert.IsTrue(Cheat(developer, "SetUpgradeLevel", UpgradeAxis.Capacity, 0));
            yield return null;
            Assert.AreEqual(DeveloperMode.EndlessCapacity, pack.Capacity);
            // More than the former developer limit of 100 000 m³.
            Assert.IsTrue(Cheat(developer, "GiveMaterial", MaterialId.Stone, 150000 * Unit));
            Assert.AreEqual(DeveloperMode.EndlessCapacity, pack.Capacity, "giving never shrinks the endless pack");
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                yield return Load();
                (miner, developer) = Find();
                Assert.IsFalse(DeveloperMode.EndlessPack, "the switch is not part of the save");
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                pack = miner.Inventory;
                Assert.AreEqual(150000 * Unit, pack.AmountOf(MaterialId.Stone));
                Assert.IsTrue(Cheat(developer, "SetEndlessPack", true));
                Assert.IsTrue(Cheat(developer, "SetEndlessPack", false));
                Assert.IsFalse(DeveloperMode.EndlessPack);
                Assert.AreEqual(pack.Amount, pack.Capacity, "switched off, the pack keeps what it holds");
                Assert.AreEqual(150000 * Unit, pack.AmountOf(MaterialId.Stone));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        /// <summary>The station section of the panel: pictures and visits leave the session clean, only the orbit marks it.</summary>
        [UnityTest]
        public IEnumerator Dev10_TheStationIsVisitedAndShownWithoutMarkingTheSession()
        {
            yield return Load();
            var (miner, developer) = Find();
            var hub = miner.Hub;
            Vector3 Local() => hub.ToLocal(miner.transform.position);
            Assert.IsTrue(Cheat(developer, "BoardStation"));
            Assert.AreEqual(CrewLocation.Station, miner.Location);
            Assert.IsTrue(hub.OnPad(Local()), "arrives on the pad");
            for (int i = 0; i < StationDesks.Count; i++)
            {
                Assert.IsTrue(Cheat(developer, "StandAtDesk", (StationDesk)i, 0), ((StationDesk)i).ToString());
                Assert.IsTrue(hub.NearDesk((StationDesk)i, Local()), "stands at " + (StationDesk)i);
            }
            Assert.IsTrue(Cheat(developer, "StandAtPad"));
            Assert.IsTrue(Cheat(developer, "StandAtArcades"));
            Assert.Greater(hub.ArcadeAt(Local()), 0, "an arcade machine is in reach");
            Assert.IsFalse(miner.AtWardrobe);
            Assert.IsTrue(Cheat(developer, "StandAtWardrobe"));
            Assert.IsTrue(miner.AtWardrobe, "the wardrobe is in reach");
            Assert.AreEqual(0, hub.ArcadeAt(Local()), "and no arcade machine takes the key");
            Assert.IsTrue(Cheat(developer, "StandAtStatus"));

            Assert.IsTrue(Cheat(developer, "StandAtFitting", StationDesk.Machines));
            Assert.IsTrue(Cheat(developer, "PlayFitting", StationDesk.Machines, UpgradeBayRules.HighestLevel, 0));
            yield return null;
            Assert.IsTrue(hub.Bay.Running, "the arms work");
            Vector3 watcher = Local() - hub.Layout.Turntable.position;
            watcher.y = 0;
            Assert.AreEqual(5f, watcher.magnitude, .5f, "the player watches from the door of the upgrade room");
            Assert.IsFalse(Cheat(developer, "PlayFitting", StationDesk.Tools, 0, 0), "the tool wall has no turntable");
            Assert.IsFalse(Cheat(developer, "PlayFitting", StationDesk.Pack, UpgradeBayRules.HighestLevel + 1, 0));
            Assert.IsTrue(Cheat(developer, "PlayFittings", StationDesk.Beam, -1));
            Assert.IsTrue(developer.PlayingFittings, "more stages follow");
            developer.StopFittings();
            Assert.IsFalse(developer.PlayingFittings);

            Assert.IsTrue(Cheat(developer, "ShowTeleporter", CrewLocation.Station));
            Assert.IsTrue(Cheat(developer, "ShowTeleporter", CrewLocation.Planet));
            Assert.AreEqual(CrewLocation.Station, miner.Location, "nobody travels");
            for (int state = 2; state >= -1; state--)
            {
                Assert.IsTrue(Cheat(developer, "PreviewTools", state), "tool wall " + state);
                yield return null;
            }
            Assert.IsFalse(Cheat(developer, "PreviewTools", 3));
            Assert.IsTrue(Cheat(developer, "SetStationTextures", false));
            yield return null;
            Assert.IsTrue(Cheat(developer, "SetStationTextures", true));
            Assert.IsTrue(Cheat(developer, "CheerStation"));
            Assert.IsTrue(Cheat(developer, "StandAtWindow"));
            yield return new WaitForSeconds(.3f);
            Assert.IsFalse(DeveloperMode.Tainted, "pictures and visits do not mark the session");

            // The station jumps to the other side of the planet and takes the player along.
            Vector3 before = Local();
            Assert.IsTrue(Cheat(developer, "SetOrbitPhase", .5f));
            Assert.AreEqual(.5f, hub.Phase, .01f);
            yield return new WaitForSeconds(.3f);
            Assert.Less(Vector3.Distance(before, Local()), .4f, "still at the window");
            Assert.IsTrue(DeveloperMode.Tainted, "the orbit is saved");
            Assert.IsTrue(Cheat(developer, "LeaveStation"));
            Assert.AreEqual(CrewLocation.Planet, miner.Location);
        }

        [UnityTest]
        public IEnumerator Dev08_RegularSaveStaysClean()
        {
            yield return Load();
            var (miner, _) = Find();
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Soil, 3);
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                Assert.IsFalse(ExpeditionSnapshot.Read(path).developer);
                miner.Crew.Load(path);
                Assert.IsFalse(DeveloperMode.Tainted);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }
    }
}
