using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The start screen: pages, the scene behind it and the four save slots (ENTSCHEIDUNGEN.md #260).</summary>
    public class TitleScreenPlayTests
    {
        private string folder;

        [SetUp]
        public void UseTemporarySaves()
        {
            folder = Path.Combine(Application.temporaryCachePath, "title-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
        }

        [TearDown]
        public void Restore()
        {
            SaveSlots.FolderOverride = null;
            SaveSlots.Select(0);
            GameBoot.ShowTitle = false;
            Time.timeScale = 1;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static IEnumerator LoadWithTitle()
        {
            GameBoot.ShowTitle = true;
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TitleShowsTheCrewAtWorkAndStartsANewExpeditionOnAnUntouchedWorld()
        {
            yield return LoadWithTitle();
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            var title = UnityEngine.Object.FindFirstObjectByType<TitleScreen>();
            Assert.AreEqual(FieldMenu.Title, mining.Menu);
            Assert.IsTrue(mining.TitleOpen);
            Assert.AreEqual(0, Time.timeScale, "the solo world rests behind the title");
            Assert.AreEqual(TitleScreen.Page.Main, title.Current);
            foreach (var slot in title.Slots) Assert.IsFalse(slot.Exists, "the temporary save folder is empty");

            // The scene builds once the ground round the site is meshed (time is frozen: wait in real time).
            for (float limit = Time.realtimeSinceStartup + 20; (!title.Show || !title.Show.Ready) && Time.realtimeSinceStartup < limit;)
                yield return null;
            Assert.IsTrue(title.Show && title.Show.Ready, "the title scene is built");
            Assert.GreaterOrEqual(title.Show.Actors, 3, "aliens are at work");
            var view = Camera.main.transform;
            Vector3 home = view.localPosition;
            yield return null;
            Assert.Greater(view.localPosition.magnitude, 3, "the camera left the player's eyes for the title scene");
            Vector3 first = view.position;
            yield return new WaitForSecondsRealtime(.4f);
            Assert.AreNotEqual(first, view.position, "the camera moves although the game time stands still");

            // Pages: Esc/B (Back) steps back, never starts the game.
            title.OpenSlots(false);
            Assert.AreEqual(TitleScreen.Page.Slots, title.Current);
            title.Back();
            Assert.AreEqual(TitleScreen.Page.Main, title.Current);
            title.Back();
            Assert.AreEqual(FieldMenu.Title, mining.Menu, "back on the main page keeps the title open");
            title.ShowPage(TitleScreen.Page.Info);
            title.Back();
            Assert.AreEqual(TitleScreen.Page.Main, title.Current);

            // Settings opened from the title return to the title; the world stays frozen meanwhile.
            mining.OpenMenu(FieldMenu.Settings);
            Assert.IsTrue(mining.TitleOpen);
            Assert.AreEqual(0, Time.timeScale);
            yield return null;
            mining.CloseMenu();
            Assert.AreEqual(FieldMenu.Title, mining.Menu);
            yield return null;

            // A new expedition in slot 3: nothing was mined by the show, the camera is back, the game runs.
            title.Play(2);
            Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            Assert.AreEqual(2, SaveSlots.Active);
            Assert.AreEqual(1, Time.timeScale);
            yield return null;
            Assert.IsNull(title.Show, "the title scene is gone");
            Assert.Less(view.localPosition.magnitude, 3, "the camera is back at the player's eyes");
            Assert.AreEqual(0, mining.Planet.Data.RemovedCount, "the show mines nothing");
            Assert.AreEqual(SaveSlots.SavePath(folder, 2), mining.Crew.SavePath, "the expedition saves to its slot");
            Assert.IsFalse(SaveSlots.HasSave(folder, 2), "starting writes nothing yet");
        }

        [UnityTest]
        public IEnumerator SlotsListContinueAndDeleteSaves()
        {
            yield return LoadWithTitle();
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            var title = UnityEngine.Object.FindFirstObjectByType<TitleScreen>();

            // A played expedition is saved to slot 2.
            title.Play(1);
            Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            yield return null;
            var freight = mining.Elevator.Freight.Capture();
            freight.credits += 77;
            mining.Elevator.Freight.Restore(freight);
            long credits = mining.Elevator.Freight.Credits;
            mining.Crew.Save();
            Assert.IsFalse(mining.Crew.LastFailed, mining.Crew.Status);
            Assert.IsTrue(File.Exists(SaveSlots.SavePath(folder, 1)));
            Assert.IsFalse(SaveSlots.HasSave(folder, 0), "slot 1 stays empty");

            // The title lists it and offers it as the one to continue.
            yield return LoadWithTitle();
            mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            title = UnityEngine.Object.FindFirstObjectByType<TitleScreen>();
            Assert.AreEqual(FieldMenu.Title, mining.Menu);
            Assert.IsTrue(title.Slots[1].Playable);
            Assert.AreEqual(credits, title.Slots[1].Credits);
            Assert.AreEqual(1, SaveSlots.MostRecent(title.Slots));
            Assert.AreEqual(0, SaveSlots.FirstEmpty(title.Slots));
            Assert.AreNotEqual(credits, mining.Elevator.Freight.Credits, "the world under the title is fresh");

            // A damaged slot cannot be started.
            File.WriteAllText(SaveSlots.SavePath(folder, 3), "broken");
            title.ReadSlots();
            title.OpenSlots(false);
            title.Play(3);
            Assert.AreEqual(FieldMenu.Title, mining.Menu, "a damaged slot stays on the title");
            Assert.IsNotEmpty(title.StatusText);

            // Deleting asks first; cancel keeps the file.
            title.AskDelete(3);
            Assert.AreEqual(3, title.PendingDelete);
            title.Play(1);
            Assert.AreEqual(FieldMenu.Title, mining.Menu, "nothing starts behind the question");
            title.Back();
            Assert.AreEqual(-1, title.PendingDelete);
            Assert.IsTrue(SaveSlots.HasSave(folder, 3));
            title.AskDelete(3);
            title.ConfirmDelete();
            Assert.IsFalse(SaveSlots.HasSave(folder, 3));
            Assert.IsFalse(title.Slots[3].Exists);
            Assert.IsTrue(title.Slots[1].Exists, "other slots are untouched");

            // Continue loads the slot.
            title.Play(1);
            Assert.AreEqual(FieldMenu.Closed, mining.Menu, mining.Crew.Status);
            Assert.AreEqual(1, SaveSlots.Active);
            Assert.AreEqual(credits, mining.Elevator.Freight.Credits);
        }

        [UnityTest]
        public IEnumerator PauseMenuReturnsToAFreshTitle()
        {
            GameBoot.ShowTitle = false;
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            mining.OpenMenu(FieldMenu.Pause);
            Assert.IsTrue(mining.Crew.LeaveToTitle(), "leaving works (the autosave is suspended in tests)");
            for (float limit = Time.realtimeSinceStartup + 60; Time.realtimeSinceStartup < limit;)
            {
                yield return null;
                var next = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
                if (next && next != mining && next.Menu == FieldMenu.Title) { mining = next; break; }
            }
            Assert.AreEqual(FieldMenu.Title, mining.Menu, "the planet loaded again with the title");
            Assert.AreEqual(0, Time.timeScale);
            Assert.AreEqual(0, mining.Planet.Data.RemovedCount);
        }
    }
}
