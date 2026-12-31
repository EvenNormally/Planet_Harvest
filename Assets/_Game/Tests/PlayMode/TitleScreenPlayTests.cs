using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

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

        /// <summary>Reads the feet where they are drawn: after every LateUpdate that moves the figure or its legs.</summary>
        [DefaultExecutionOrder(400)]
        private sealed class FootProbe : MonoBehaviour
        {
            public PlanetHarvest.Characters.CharacterRig Rig;
            public Vector3 Centre;
            public int Frames;
            public float Sum, Highest = float.NegativeInfinity;
            private Transform[] ankles, balls;

            private void LateUpdate()
            {
                ankles ??= new[] { ModelLibrary.Find(Rig.transform, "Foot_L"), ModelLibrary.Find(Rig.transform, "Foot_R") };
                balls ??= new[] { ModelLibrary.Find(Rig.transform, "Toe_L"), ModelLibrary.Find(Rig.transform, "Toe_R") };
                float lower = float.PositiveInfinity;
                for (int i = 0; i < 2; i++)
                    lower = Mathf.Min(lower, Mathf.Min(Above(ankles[i].position) - Rig.SoleRest.x, Above(balls[i].position) - Rig.SoleRest.y));
                Frames++;
                Sum += lower;
                Highest = Mathf.Max(Highest, lower);
            }

            private float Above(Vector3 point)
            {
                Vector3 up = (point - Centre).normalized;
                return Physics.Raycast(point + up, -up, out var hit, 3, Planets.Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)
                    ? hit.distance - 1 : float.PositiveInfinity;
            }
        }

        [UnityTest]
        public IEnumerator TheTitleCarrierWalksOnTheGround()
        {
            yield return LoadWithTitle();
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            var title = UnityEngine.Object.FindFirstObjectByType<TitleScreen>();
            for (float limit = Time.realtimeSinceStartup + 20; (!title.Show || !title.Show.Ready) && Time.realtimeSinceStartup < limit;)
                yield return null;
            Assert.IsTrue(title.Show && title.Show.Ready, "the title scene is built");
            var rig = title.Show.Carrier;
            Assert.IsTrue(rig, "the carrier is a playable character");
            Assert.AreEqual(0, Time.timeScale, "the game time stands still");
            yield return new WaitForSecondsRealtime(.6f);

            var probe = new GameObject("Fußprobe").AddComponent<FootProbe>();
            probe.Rig = rig;
            probe.Centre = mining.Planet.transform.position;
            Vector3 from = rig.transform.position;
            Vector3 ahead = rig.transform.forward;
            float started = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(1.2f);
            float seconds = Time.realtimeSinceStartup - started;
            Vector3 way = rig.transform.position - from;
            Assert.IsTrue(rig.Animator.GetCurrentAnimatorStateInfo(0).IsName("Fortbewegung"), "the carrier is in the walking state");
            Assert.Greater(rig.Animator.GetFloat("Forward"), 1, "and really walks");
            Assert.That(way.magnitude / seconds, Is.InRange(1f, 2f), "it covers ground at a stroll");
            Assert.Greater(Vector3.Dot(way.normalized, ahead), .8f, "and looks where it goes");
            Assert.Greater(probe.Frames, 5);
            Assert.That(probe.Sum / probe.Frames, Is.InRange(-.05f, .05f), "the lower foot is on the ground");
            Assert.Less(probe.Highest, .1f, "at no moment both feet float");
            UnityEngine.Object.Destroy(probe.gameObject);

            if (!GameDriver.EvidenceOn) yield break;
            yield return GameDriver.Evidence("titel");
            // Two close shots from the side, a moment apart: the feet are on the ground and the stride moves on.
            var eye = new GameObject("Nahaufnahme").AddComponent<Camera>();
            eye.depth = 100;
            eye.fieldOfView = 35;
            eye.nearClipPlane = .05f;
            for (int shot = 1; shot <= 2; shot++)
            {
                var body = rig.transform;
                Vector3 aim = body.position + body.up * .85f + body.forward * .5f;
                eye.transform.position = aim + body.right * 3.4f + body.up * .15f;
                eye.transform.rotation = Quaternion.LookRotation(aim - eye.transform.position, body.up);
                yield return GameDriver.Evidence("titel_traeger_" + shot, .22f);
            }
            UnityEngine.Object.Destroy(eye.gameObject);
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
            Assert.AreEqual("Löschen bestätigen:Nein", EventSystem.current.currentSelectedGameObject.name, "the question starts on cancel");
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

        private static int YellowKeys()
        {
            int count = 0;
            foreach (var image in GameDriver.Require("Titelbild").GetComponentsInChildren<Image>())
                if (image.sprite == CasingArt.Primary) count++;
            return count;
        }

        /// <summary>Every page has exactly one yellow key, its main action, and a control for keyboard and gamepad.</summary>
        [UnityTest]
        public IEnumerator EveryTitlePageHasOneYellowKeyAndAFocus()
        {
            yield return LoadWithTitle();
            var title = UnityEngine.Object.FindFirstObjectByType<TitleScreen>();
            foreach (TitleScreen.Page page in Enum.GetValues(typeof(TitleScreen.Page)))
            {
                title.ShowPage(page);
                yield return null;
                Assert.AreEqual(1, YellowKeys(), page + ": one main action");
                var selected = EventSystem.current.currentSelectedGameObject;
                Assert.IsTrue(selected && selected.activeInHierarchy, page + ": something is selected");
            }
            title.OpenSlots(true);
            yield return null;
            Assert.AreEqual(1, YellowKeys(), "multiplayer slots: one main action");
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
