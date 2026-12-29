using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PlanetHarvest.Vehicles;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Net;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The playable characters (ENTSCHEIDUNGEN.md #261): the character screen edits a draft and applies it to the
    /// profile; looks travel between host and guest over the real TCP crew link (the test itself is the guest);
    /// the title show and the inventory use the character models.
    /// </summary>
    public class CharacterPlayTests
    {
        private const int Port = 24793;
        private string folder;
        private TcpCrewTransport guest;

        [Serializable]
        private sealed class Wire
        {
            public string kind, world, id, name, text;
            public int version, seat, epoch, act, location;
            public Vector3 position;
            public Quaternion rotation = Quaternion.identity;
        }

        [SetUp]
        public void UseTemporaryProfile()
        {
            folder = Path.Combine(Application.temporaryCachePath, "chars-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
            CharacterProfile.Reset();
        }

        [TearDown]
        public void Restore()
        {
            guest?.Dispose();
            guest = null;
            CharacterProfile.Reset();
            SaveSlots.FolderOverride = null;
            GameBoot.ShowTitle = false;
            Time.timeScale = 1;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static IEnumerator LoadPlanet()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
        }

        private static CharacterLook Look(int character, string template) =>
            new CharacterLook(character, FaceTemplates.Find(template).Create());

        [UnityTest]
        public IEnumerator CharacterScreenEditsADraftAndAppliesItToTheProfile()
        {
            yield return LoadPlanet();
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            var screen = UnityEngine.Object.FindFirstObjectByType<CharacterScreen>();
            Assert.IsNotNull(screen, "the HUD builds the character screen");
            var saved = CharacterProfile.Current.Look.Clone();

            mining.OpenMenu(FieldMenu.Character);
            yield return null;
            Assert.IsTrue(screen.IsOpen);
            Assert.IsTrue(screen.Draft.Equals(saved), "the draft starts as the saved look");
            screen.ChooseCharacter(1);
            Assert.AreEqual(1, screen.Draft.Character);
            Assert.IsTrue(screen.Draft.Face.Equals(FaceTemplates.Default(1)), "an untouched face follows the character");
            screen.PickColor(FaceTemplates.Pink);
            Assert.IsTrue(screen.Paint(0, 0));
            Assert.IsTrue(screen.Draft.Face.IsOn(0, 0));
            screen.Undo();
            Assert.IsFalse(screen.Draft.Face.IsOn(0, 0), "undo takes the pixel back");
            screen.Redo();
            Assert.IsTrue(screen.Draft.Face.IsOn(0, 0), "redo brings it again");
            yield return null;
            Assert.AreEqual(1, screen.Preview.Avatar.Look.Character, "the 3D preview shows the draft");
            Assert.IsTrue(screen.Preview.Avatar.Rig, "the preview uses the character prefab");

            // cancel drops the draft
            screen.Cancel();
            yield return null;
            Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            Assert.IsTrue(CharacterProfile.Current.Look.Equals(saved), "cancel keeps the saved look");

            // a preset survives, apply saves the profile beside the save games
            mining.OpenMenu(FieldMenu.Character);
            yield return null;
            screen.ChooseCharacter(3);
            screen.ApplyTemplate(FaceTemplates.Find("love"));
            screen.ChoosePreset(2);
            screen.SavePreset();
            var applied = screen.Draft.Clone();
            CharacterLook heard = null;
            Action<CharacterLook> listen = l => heard = l;
            CharacterProfile.LookChanged += listen;
            try { screen.Apply(); }
            finally { CharacterProfile.LookChanged -= listen; }
            Assert.IsNotNull(heard, "listeners (crew, inventory) hear the change");
            Assert.IsTrue(CharacterProfile.Current.Look.Equals(applied));
            Assert.IsTrue(File.Exists(CharacterProfile.FilePath), "the profile is written to the save folder");
            CharacterProfile.Reset();
            Assert.IsTrue(CharacterProfile.Current.Look.Equals(applied), "and read back");
            Assert.IsTrue(CharacterProfile.Current.Preset(2).Equals(applied.Face), "preset 3 holds the face");
        }

        [UnityTest]
        public IEnumerator TheCharacterScreenClosesIntoTheGame()
        {
            yield return LoadPlanet();
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            Assert.IsFalse(mining.AtWardrobe, "no wardrobe on the planet");
            mining.OpenMenu(FieldMenu.Character);
            Assert.AreEqual(FieldMenu.Character, mining.Menu);
            mining.CloseMenu();
            Assert.AreEqual(FieldMenu.Closed, mining.Menu, "the look is no page of the inventory any more (#561)");
        }

        [UnityTest]
        public IEnumerator LooksTravelBetweenHostAndGuestAndAreValidated()
        {
            CharacterProfile.Current.Apply(Look(2, "wink"), false);
            yield return LoadPlanet();
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            mining.Crew.Host(Port);
            Assert.IsTrue(mining.Crew.Hosting, mining.Crew.Status);

            var heard = new List<Wire>();
            yield return Connect(mining, heard, "guest-a");
            Assert.IsTrue(heard.Exists(w => w.kind == "world"), "the guest got its world");
            var hostLook = heard.Find(w => w.kind == ExpeditionCrew.LookKind && w.seat == 0);
            Assert.IsNotNull(hostLook, "joining brings the host's look");
            Assert.IsTrue(CharacterLook.TryDecode(hostLook.text, out var decoded) && decoded.Equals(Look(2, "wink")));

            // the guest's own look arrives on its avatar on the host
            var mine = Look(3, "love");
            Send(new Wire { kind = ExpeditionCrew.LookKind, text = mine.Encode(), seat = 0 });
            var avatar = default(CharacterAvatar);
            for (float limit = Time.realtimeSinceStartup + 5; Time.realtimeSinceStartup < limit; )
            {
                guest.Tick(Time.unscaledTime);
                avatar = Avatar(1);
                if (avatar && avatar.Look != null && avatar.Look.Equals(mine)) break;
                yield return null;
            }
            Assert.IsTrue(avatar, "the guest has a character avatar on the host");
            Assert.IsTrue(avatar.Look.Equals(mine), "and it shows the guest's look");
            Assert.IsTrue(avatar.Rig, "the avatar is the character prefab");
            Assert.AreEqual(3, avatar.Character);

            // broken looks and looks for someone else's seat change nothing
            yield return new WaitForSecondsRealtime(ExpeditionCrew.LookInterval + .05f);
            Send(new Wire { kind = ExpeditionCrew.LookKind, text = "L1|9|F1.16.10.ffffff.00" });
            Send(new Wire { kind = ExpeditionCrew.LookKind, text = "nonsense" });
            for (int i = 0; i < 10; i++) { guest.Tick(Time.unscaledTime); yield return null; }
            Assert.IsTrue(avatar.Look.Equals(mine), "invalid looks are dropped");
            var hostAvatar = Avatar(0);
            Assert.IsFalse(hostAvatar, "the host has no avatar of itself");

            // a live change of the host reaches the guest
            heard.Clear();
            CharacterProfile.Current.Apply(Look(0, "laughing"), false);
            for (float limit = Time.realtimeSinceStartup + 3; Time.realtimeSinceStartup < limit && !heard.Exists(w => w.kind == ExpeditionCrew.LookKind); )
            {
                guest.Tick(Time.unscaledTime);
                yield return null;
            }
            var live = heard.Find(w => w.kind == ExpeditionCrew.LookKind);
            Assert.IsNotNull(live, "the host sends its new look at once");
            Assert.AreEqual(0, live.seat);
            Assert.IsTrue(CharacterLook.TryDecode(live.text, out var liveLook) && liveLook.Equals(Look(0, "laughing")));

            // disconnect hides the avatar and forgets the look; a rejoin starts with the default until the guest sends one
            guest.Dispose();
            guest = null;
            for (float limit = Time.realtimeSinceStartup + 3; Time.realtimeSinceStartup < limit && avatar.gameObject.activeSelf; ) yield return null;
            Assert.IsFalse(avatar.gameObject.activeSelf, "the avatar of a gone guest is hidden");
            heard.Clear();
            yield return Connect(mining, heard, "guest-a");
            Assert.IsTrue(heard.Exists(w => w.kind == ExpeditionCrew.LookKind && w.seat == 0), "rejoin brings the host's look again");
            var mine2 = Look(1, "surprised");
            Send(new Wire { kind = ExpeditionCrew.LookKind, text = mine2.Encode() });
            for (float limit = Time.realtimeSinceStartup + 5; Time.realtimeSinceStartup < limit && !(Avatar(1) && Avatar(1).Look.Equals(mine2)); )
            {
                guest.Tick(Time.unscaledTime);
                yield return null;
            }
            Assert.IsTrue(Avatar(1) && Avatar(1).Look.Equals(mine2), "the rejoined guest shows its new look");
            Assert.AreEqual(1, Avatar(1).Character, "the figure was swapped to the new character");
            mining.Crew.StopSession();
        }

        [UnityTest]
        public IEnumerator SwimmingRidingAndGesturesShowOnTheOtherClients()
        {
            yield return LoadPlanet();
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            mining.Crew.Host(Port);
            Assert.IsTrue(mining.Crew.Hosting, mining.Crew.Status);
            var heard = new List<Wire>();
            var raw = new List<string>();
            yield return Connect(mining, heard, "guest-b", raw);
            var world = heard.Find(w => w.kind == "world");
            Assert.IsNotNull(world, "the guest got its world");
            Vector3 spot = mining.transform.position;
            Quaternion facing = mining.transform.rotation;
            CharacterRig rig = null;

            IEnumerator Pose(int act, Func<CharacterRig, bool> until, string what)
            {
                for (float limit = Time.realtimeSinceStartup + 5; Time.realtimeSinceStartup < limit; )
                {
                    Send(new Wire { kind = "pose", epoch = world.epoch, position = spot, rotation = facing, act = act });
                    guest.Tick(Time.unscaledTime);
                    var avatar = Avatar(1);
                    rig = avatar ? avatar.Rig : null;
                    if (rig && rig.Animator && until(rig)) yield break;
                    yield return new WaitForSeconds(.1f);
                }
                Assert.Fail(what);
            }

            int Mode(CharacterRig r) => r.Animator.GetInteger("Mode");
            yield return Pose(ExpeditionCrew.ActSwimming, r => Mode(r) == (int)BodyMode.Swim, "a swimming guest swims on the host");
            yield return new WaitForSeconds(.5f);
            Assert.IsTrue(rig.Animator.GetCurrentAnimatorStateInfo(0).IsName("Schwimmen") ||
                          rig.Animator.GetNextAnimatorStateInfo(0).IsName("Schwimmen"), "the base layer is in the swim state");
            yield return Pose(ExpeditionCrew.ActRiding, r => Mode(r) == (int)BodyMode.Ride, "a riding guest kneels on its vehicle");

            // On a hover vehicle the figure is on the model's seat, not at the lower end of the player's capsule (#575).
            var bay = mining.Vehicles;
            const VehicleKind bike = VehicleKind.HoverBike;
            typeof(VehicleBay).GetMethod("SetOwned", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(bay, new object[] { bike, true });
            yield return null;
            Assert.IsTrue(bay.TryMount(bike, 1, bay.Body(bike).position), "the guest takes the bike");
            float OffSeat(CharacterRig r) => Vector3.Distance(Art.ModelLibrary.Find(r.transform, "Hips").position,
                Art.ModelLibrary.Find(bay.Body(bike), "Sitzpunkt").position);
            float settled = Time.time + 1;
            yield return Pose(ExpeditionCrew.ActRiding, r => Time.time > settled && OffSeat(r) < .2f, "the guest sits on the seat of the bike");
            Assert.IsTrue(bay.Dismount(1, spot, facing));
            yield return Pose(0, r => Mathf.Abs(r.transform.localPosition.y + CharacterAvatar.CentreHeight) < .001f, "and stands on the ground afterwards");

            yield return Pose(ExpeditionCrew.ActClimbing, r => Mode(r) == (int)BodyMode.Climb, "a climbing guest climbs on the host");
            yield return Pose(ExpeditionCrew.ActClimbing | ExpeditionCrew.ActHanging, r => Mode(r) == (int)BodyMode.Hang, "and hangs under a ceiling");
            yield return Pose(0, r => Mode(r) == (int)BodyMode.Ground, "back on foot");

            // a gesture plays once when the counter moves: Deliver (code 2), counter 1
            int deliver = (int)Gesture.Deliver << ExpeditionCrew.ActGestureShift | 1 << ExpeditionCrew.ActCounterShift;
            bool InDeliver(CharacterRig r) => r.Animator.GetCurrentAnimatorStateInfo(1).IsName("Deliver") ||
                                             r.Animator.GetNextAnimatorStateInfo(1).IsName("Deliver");
            yield return Pose(deliver, InDeliver, "the guest's unload shows as the Deliver gesture");

            // the host's own gesture goes out with its pose in the crew state
            raw.Clear();
            mining.Crew.ShowGesture(Gesture.Wave);
            bool waved = false;
            for (float limit = Time.realtimeSinceStartup + 5; Time.realtimeSinceStartup < limit && !waved; )
            {
                guest.Tick(Time.unscaledTime);
                foreach (var json in raw)
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(json, "\"act\":(\\d+)"))
                        if ((int.Parse(m.Groups[1].Value) >> ExpeditionCrew.ActGestureShift & 3) == (int)Gesture.Wave) waved = true;
                yield return null;
            }
            Assert.IsTrue(waved, "the host's wave travels to the guest");
            mining.Crew.StopSession();
        }

        private static CharacterAvatar Avatar(int seat)
        {
            foreach (var avatar in UnityEngine.Object.FindObjectsByType<CharacterAvatar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (avatar.name == "Crew " + (seat + 1)) return avatar;
            return null;
        }

        private IEnumerator Connect(EarthMining mining, List<Wire> heard, string id, List<string> raw = null)
        {
            guest = new TcpCrewTransport();
            guest.Received += (_, json) =>
            {
                heard.Add(JsonUtility.FromJson<Wire>(json));
                raw?.Add(json);
            };
            guest.Join("127.0.0.1", Port, Time.unscaledTime);
            for (float limit = Time.realtimeSinceStartup + 5; Time.realtimeSinceStartup < limit && !guest.Joined; )
            {
                guest.Tick(Time.unscaledTime);
                yield return null;
            }
            Assert.IsTrue(guest.Joined, "the test guest connected");
            Send(new Wire
            {
                kind = "hello", world = mining.Planet.WorldKey, version = ExpeditionSnapshot.CurrentVersion, id = id, name = "Testgast"
            });
            for (float limit = Time.realtimeSinceStartup + 10; Time.realtimeSinceStartup < limit && !heard.Exists(w => w.kind == ExpeditionCrew.LookKind); )
            {
                guest.Tick(Time.unscaledTime);
                yield return null;
            }
        }

        private void Send(Wire wire) => guest.Send(CrewPeers.HostPeer, JsonUtility.ToJson(wire));

        [UnityTest]
        public IEnumerator TitleShowAndInventoryUseTheCharacterModels()
        {
            GameBoot.ShowTitle = true;
            yield return LoadPlanet();
            var title = UnityEngine.Object.FindFirstObjectByType<TitleScreen>();
            for (float limit = Time.realtimeSinceStartup + 20; (!title.Show || !title.Show.Ready) && Time.realtimeSinceStartup < limit; )
                yield return null;
            Assert.IsTrue(title.Show && title.Show.Ready);
            var figures = title.Show.GetComponentsInChildren<CharacterAvatar>();
            Assert.GreaterOrEqual(figures.Length, 2, "the miners of the title are the playable characters");
            var seen = new HashSet<int>();
            foreach (var figure in figures)
            {
                Assert.IsTrue(figure.Rig, figure.name);
                seen.Add(figure.Character);
            }
            Assert.Greater(seen.Count, 1, "more than one character is at work");
        }
    }
}
