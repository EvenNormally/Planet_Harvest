using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The tutorial on the real planet: the next-step card follows the first stage from the first cut to the shot, then
    /// the hopper chapter, with the way mark at the place each step names and the guide page of the pause menu. Material
    /// comes from real terrain; what the player would do with keys is done on the rules, the card only reads the state.
    /// </summary>
    public class TutorialPlayTests
    {
        private string folder, folderBefore;
        private GameLanguage languageBefore;

        [SetUp]
        public void OwnMemory()
        {
            folderBefore = SaveSlots.FolderOverride;
            languageBefore = Localization.Language;
            folder = Path.Combine(Application.temporaryCachePath, "ph-tutorial-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
            TutorialMemory.Reset();
            Localization.Language = GameLanguage.German;
        }

        [TearDown]
        public void Restore()
        {
            Time.timeScale = 1;
            Localization.Language = languageBefore;
            SaveSlots.FolderOverride = folderBefore;
            TutorialMemory.Reset();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        /// <summary>Several looks of the HUD (it reads the game every 0.08 s).</summary>
        private static IEnumerator Looks()
        {
            yield return new WaitForSecondsRealtime(.3f);
            yield return null;
        }

        private static void ExpectMark(EarthMining mining, TutorialMarker mark, TutorialGoal goal)
        {
            Assert.IsTrue(mark.TryPlace(goal, out Vector3 place), $"{goal}: the model names the place");
            bool near = Vector3.Distance(mining.transform.position, place) < TutorialMarker.NearMetres;
            Assert.AreEqual(near ? TutorialGoal.None : goal, mark.Shown, $"{goal}: the way mark stands at the place of the step");
        }

        [UnityTest]
        public IEnumerator TheCardLeadsThroughTheFirstStageAndTheHopper()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.5f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var hud = mining.GetComponent<EarthHud>();
            var guide = hud.TutorialGuide;
            var freight = mining.Elevator.Freight;
            var pack = mining.Inventory;
            var labels = hud.TipCard.GetComponentsInChildren<TextMeshProUGUI>(true);
            const long unit = HarvestInventory.CubicMetre;
            yield return Looks();

            Assert.IsTrue(guide.HasStep);
            Assert.AreEqual(TutorialStep.Move, guide.Step, "a new expedition starts with the first step");
            Assert.IsTrue(hud.TipCard.gameObject.activeSelf, "the card is up");
            StringAssert.Contains("1/5", labels[0].text, "the heading names the chapter");
            StringAssert.Contains("LANDEVERTRAG", labels[0].text);
            StringAssert.DoesNotContain("{", labels[1].text, "every key and number is filled in");
            StringAssert.Contains("<mark", labels[1].text, "keys show as key chips");
            Assert.AreEqual(TutorialGoal.None, hud.TutorialMark.Shown, "walking has no place");

            // The first cut: whoever carries something has walked.
            EarthEquipmentTests.Harvest(mining.Planet, pack, MaterialId.Soil, 3);
            yield return Looks();
            Assert.AreEqual(TutorialStep.Gather, guide.Step);
            EarthEquipmentTests.Harvest(mining.Planet, pack, MaterialId.Soil, 9);
            EarthEquipmentTests.Harvest(mining.Planet, pack, MaterialId.Stone, 8);
            yield return Looks();
            Assert.AreEqual(TutorialStep.Unload, guide.Step, "the backpack holds the whole stage");
            ExpectMark(mining, hud.TutorialMark, TutorialGoal.Intake);
            yield return GameDriver.Evidence("tutorial-karte-abladen");

            // Unloading at the hopper fills both capsules; the loader arm needs its time.
            freight.Load(pack, MaterialId.Soil);
            freight.Load(pack, MaterialId.Stone);
            yield return Looks();
            Assert.AreEqual(TutorialStep.Arm, guide.Step, "full capsules: the arm carries them");
            for (int second = 0; second < 200 && freight.CheckFire() != FireCheck.Ready; second++) freight.Advance(1);
            Assert.AreEqual(FireCheck.Ready, freight.CheckFire());
            yield return Looks();
            Assert.AreEqual(TutorialStep.Fire, guide.Step);
            ExpectMark(mining, hud.TutorialMark, TutorialGoal.Console);
            Assert.IsTrue(freight.Fire());
            yield return Looks();
            Assert.AreEqual(TutorialStep.Shot, guide.Step);
            Assert.AreEqual(TutorialChapter.Landing, guide.Chapter);
            for (int second = 0; second < 60 && freight.CompletedContracts == 0; second++) freight.Advance(1);
            Assert.AreEqual(1, freight.CompletedContracts, "the shot arrived");
            yield return Looks();

            // Chapter two: the hopper pays for what the second stage does not ask.
            Assert.AreEqual(TutorialStep.Sell, guide.Step);
            yield return GameDriver.Evidence("tutorial-karte-trichter");
            StringAssert.Contains("2/5", labels[0].text);
            long sold = freight.SoldCredits;
            EarthEquipmentTests.Harvest(mining.Planet, pack, MaterialId.Soil, 5);
            freight.Load(pack, MaterialId.Soil);
            Assert.Greater(freight.SoldCredits, sold, "soil is no part of the second stage: sold on the spot");
            yield return Looks();
            Assert.AreEqual(TutorialStep.Stand, guide.Step);
            ExpectMark(mining, hud.TutorialMark, TutorialGoal.Terminal);
            mining.OpenMenu(FieldMenu.Shipping);
            yield return Looks();
            Assert.AreEqual(TutorialGoal.None, hud.TutorialMark.Shown, "no sign in the world behind a window");
            mining.CloseMenu();
            yield return Looks();
            Assert.AreEqual(TutorialStep.Teleport, guide.Step, "the loading station was seen");
            Assert.AreEqual(TutorialChapter.Upgrades, guide.Chapter);
            Assert.AreEqual(TutorialSeen.Sold | TutorialSeen.Stand, TutorialMemory.Current.Seen(SaveSlots.Active) & (TutorialSeen.Sold | TutorialSeen.Stand),
                "what leaves no trace in the save is remembered for the slot");

            // The guide page opens at the running chapter and can switch the hints off.
            mining.OpenMenu(FieldMenu.Tutorial);
            yield return Looks();
            var page = GameObject.Find(TutorialScreen.ObjectName);
            Assert.IsTrue(page && page.activeInHierarchy, "the guide page is open");
            Assert.AreEqual(TutorialChapter.Upgrades, hud.TutorialPage.Chosen);
            hud.TutorialPage.Choose(TutorialChapter.Landing);
            yield return Looks();
            var firstRow = page.transform.Find(TutorialScreen.ObjectName + " · Karte/Schritte/" + TutorialScreen.StepPrefix + "0");
            Assert.IsNotNull(firstRow, "the first chapter lists its steps");
            Assert.IsTrue(firstRow.Find("Erledigt").GetComponent<UnityEngine.UI.Image>().enabled, "what is done is ticked");
            yield return GameDriver.Evidence("tutorial-anleitung-kapitel1");
            guide.SetTips(false);
            mining.CloseMenu();
            yield return Looks();
            Assert.IsFalse(guide.Tips);
            if (hud.TipCard.gameObject.activeSelf)
                Assert.AreEqual(Localization.Text("hud.nextStep"), labels[0].text, "hints off: only the ore hint may stand on the card");
            Assert.AreEqual(TutorialGoal.None, hud.TutorialMark.Shown, "hints off: no way mark");
            guide.SetTips(true);
            yield return Looks();
            Assert.IsTrue(hud.TipCard.gameObject.activeSelf);
            StringAssert.Contains("3/5", labels[0].text, "hints on again: the card is where the player stands");
        }
    }
}
