using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The key list ("what can I do right now", ENTSCHEIDUNGEN.md #331): every situation offers something, every
    /// offered action has a key on the keyboard and wording in both languages, blocked actions say why, and nothing is
    /// offered for a key the device in hand does not have.
    /// </summary>
    public class ActionGuideTests
    {
        private InputActionMap player;
        private readonly List<GuideAction> actions = new List<GuideAction>();
        private readonly List<GuideRow> rows = new List<GuideRow>();

        [SetUp]
        public void SetUp()
        {
            InputHints.Detach();
            InputHints.Use(InputScheme.KeyboardMouse);
            // The field actions the guide names, bound as in InputSystem_Actions.inputactions.
            player = new InputActionMap("Player");
            Add("Interact", "<Keyboard>/e", "<Gamepad>/buttonNorth");
            Add("Attack", "<Mouse>/leftButton", "<Gamepad>/buttonWest");
            Add("OpenBuildPanel", "<Keyboard>/v", "<Gamepad>/dpad/up");
            Add("CallCollector", "<Keyboard>/l", "<Gamepad>/dpad/down");
            Add("Dash", "<Keyboard>/q", "<Gamepad>/rightStickPress");
            Add("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Add("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            InputHints.AttachMap(player);
        }

        private void Add(string name, string key, string pad)
        {
            var action = player.AddAction(name, InputActionType.Button);
            action.AddBinding(key);
            action.AddBinding(pad);
        }

        [TearDown]
        public void TearDown()
        {
            InputHints.Detach();
            InputHints.Use(InputScheme.KeyboardMouse);
            player.Dispose();
            Localization.Language = GameLanguage.German;
        }

        private static GuideContext Everything(GuideSpot spot, GuideHand hand) => new GuideContext
        {
            OnPlanet = true, Spot = spot, SpotName = "Stein", SpotAmount = 12, Hand = hand, HandName = "Handbohrer", ToolOptions = 3,
            ScannerFilter = true, ToolBusy = true, AimsRock = true, TargetName = "Erde", Scanner = true, Sonar = true, Collector = true,
            Beams = true, Robots = true, GiantRobots = true, Removable = true, Skills = true, Dynamite = true, Dash = true, Thrust = true
        };

        [Test]
        public void EverySpotAndHandOffersActionsWithKeyAndWordingInBothLanguages()
        {
            var problems = new List<string>();
            foreach (GuideSpot spot in System.Enum.GetValues(typeof(GuideSpot)))
            foreach (GuideHand hand in System.Enum.GetValues(typeof(GuideHand)))
            {
                ActionGuide.OnFoot(Everything(spot, hand), actions);
                Assert.Greater(actions.Count, 4, $"{spot}/{hand}");
                foreach (var action in actions)
                {
                    string key = ActionGuide.KeyOf(action);
                    if (key == InputHints.Unknown || key == InputHints.Unbound) problems.Add($"{spot}/{hand}: {action.Text} has no keyboard key");
                    foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                    {
                        Localization.Language = language;
                        if (Localization.Text(action.Text) == action.Text) problems.Add($"{language}: {action.Text} has no wording");
                    }
                }
                if (spot != GuideSpot.None)
                {
                    Assert.AreEqual(GuideTier.Spot, actions[0].Tier, $"{spot}: what stands in front of the player comes first");
                    Assert.AreEqual(ActionGuide.Interact, actions[0].Action);
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void TheCompactListNeverNeedsMoreThanItsRows()
        {
            foreach (GuideSpot spot in System.Enum.GetValues(typeof(GuideSpot)))
            foreach (GuideHand hand in System.Enum.GetValues(typeof(GuideHand)))
            {
                ActionGuide.OnFoot(Everything(spot, hand), actions);
                int near = 0;
                foreach (var action in actions) if (action.Tier <= GuideTier.Common) near++;
                Assert.LessOrEqual(near, ActionGuide.CompactRows + 2, $"{spot}/{hand}: the nearest actions stay a short list");
                // The help key that opens the whole list is always among them.
                Assert.IsTrue(actions.Exists(a => a.Key == GuideKey.Help && a.Tier <= GuideTier.Common), $"{spot}/{hand}");
            }
        }

        [Test]
        public void ABlockedActionStaysInTheListAndSaysWhy()
        {
            var context = Everything(GuideSpot.Intake, GuideHand.Tool);
            context.SpotBlocked = true;
            context.SpotReason = "guide.reason.packEmpty";
            context.PackFull = true;
            ActionGuide.OnFoot(context, actions);
            Assert.IsFalse(actions[0].Enabled);
            Assert.AreEqual("guide.reason.packEmpty", actions[0].Reason);
            var mine = actions.Find(a => a.Text == "guide.mine");
            Assert.IsFalse(mine.Enabled, "A full backpack blocks mining.");
            Assert.AreEqual("guide.reason.packFull", mine.Reason);
            ActionGuide.Resolve(actions, rows);
            Assert.AreEqual(Localization.Text("guide.reason.packEmpty"), rows[0].Reason);
            Assert.AreEqual("E", rows[0].Keys);

            context = Everything(GuideSpot.None, GuideHand.Tool);
            context.TargetLocked = true;
            ActionGuide.OnFoot(context, actions);
            Assert.AreEqual("guide.reason.tooHard", actions.Find(a => a.Text == "guide.mine").Reason);
            context.AimsHeart = true;
            ActionGuide.OnFoot(context, actions);
            Assert.AreEqual("guide.reason.heart", actions.Find(a => a.Text == "guide.mine").Reason);
        }

        [Test]
        public void EveryReasonHasWordingInBothLanguages()
        {
            foreach (string reason in new[] { "notNow", "packFull", "packEmpty", "heart", "tooHard", "nothingToLoad", "binFull" })
            foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
            {
                Localization.Language = language;
                Assert.AreNotEqual("guide.reason." + reason, Localization.Text("guide.reason." + reason), $"{language} {reason}");
            }
        }

        [Test]
        public void NothingIsOfferedThatIsNotUnlocked()
        {
            var bare = new GuideContext { OnPlanet = true, Hand = GuideHand.Tool, HandName = "Handbohrer", ToolOptions = 1 };
            ActionGuide.OnFoot(bare, actions);
            foreach (string locked in new[] { "guide.scan", "guide.sonar", "guide.collector", "guide.beam", "guide.link", "guide.robot", "guide.giant",
                         "guide.demolish", "guide.logistics", "guide.dash", "guide.option", "guide.cancel", "guide.quickThrow" })
                Assert.IsFalse(actions.Exists(a => a.Text == locked), locked);
            Assert.IsTrue(actions.Exists(a => a.Text == "guide.use"), "The tool in hand always works.");
            Assert.IsTrue(actions.Exists(a => a.Text == "guide.buildPlan"));

            var station = new GuideContext { OnPlanet = false, Hand = GuideHand.Tool, HandName = "Handbohrer", Beams = true, Robots = true };
            ActionGuide.OnFoot(station, actions);
            Assert.IsFalse(actions.Exists(a => a.Text == "guide.use" || a.Text == "guide.buildPlan" || a.Text == "guide.beam"),
                "On the station nothing is mined or built.");
            Assert.IsFalse(actions.Exists(a => a.Text == "guide.map"), "The world map opens on the planet only.");
        }

        [Test]
        public void TheWorldMapHasItsOwnKeyOnFootAndInVehicles()
        {
            ActionGuide.OnFoot(new GuideContext { OnPlanet = true }, actions);
            var map = actions.Find(a => a.Text == "guide.map");
            Assert.AreEqual(GuideTier.More, map.Tier, "One of the less common actions.");
            Assert.AreEqual("M", ActionGuide.KeyOf(map));
            ActionGuide.Riding("Quad", actions);
            Assert.IsTrue(actions.Exists(a => a.Key == GuideKey.Map && a.Text == "guide.map"));
        }

        [Test]
        public void AVehicleWithAnOpenHoldOffersStowingOnTheHeldInteractKey()
        {
            // On foot next to the hauler: a press gets on, holding the same key stows the backpack (#475).
            ActionGuide.OnFoot(new GuideContext { OnPlanet = true, Spot = GuideSpot.Vehicle, SpotName = "Hoverhauler", SpotHold = true }, actions);
            var ride = actions.Find(a => a.Text == "guide.ride");
            var stow = actions.Find(a => a.Text == "guide.stow");
            Assert.IsFalse(ride.Hold);
            Assert.IsTrue(stow.Hold, "held");
            Assert.AreEqual(GuideTier.Spot, stow.Tier);
            Assert.AreEqual(ActionGuide.KeyOf(ride), ActionGuide.KeyOf(stow), "the same key");
            Assert.AreNotEqual(Localization.Text("guide.stow"), "guide.stow", "worded");

            ActionGuide.OnFoot(new GuideContext { OnPlanet = true, Spot = GuideSpot.Vehicle, SpotName = "Hoverbike" }, actions);
            Assert.IsFalse(actions.Exists(a => a.Text == "guide.stow"), "other vehicles do not offer it");

            // In the saddle: get off, or hold to stow.
            ActionGuide.Riding("Hoverhauler", actions, true);
            Assert.IsTrue(actions.Exists(a => a.Text == "guide.stow" && a.Hold));
            Assert.IsTrue(actions.Exists(a => a.Text == "guide.dismount" && !a.Hold));
            ActionGuide.Riding("Hoverbike", actions);
            Assert.IsFalse(actions.Exists(a => a.Text == "guide.stow"));
        }

        [Test]
        public void TheKeysFollowTheDeviceAndKeysTheGamepadLacksAreLeftOut()
        {
            ActionGuide.OnFoot(Everything(GuideSpot.Device, GuideHand.Tool), actions);
            ActionGuide.Resolve(actions, rows);
            Assert.AreEqual("E", rows[0].Keys);
            Assert.IsTrue(rows.Exists(r => r.Keys == "Z"), "Scan is on Z on the keyboard.");
            int keyboardRows = rows.Count;

            InputHints.Use(InputScheme.Gamepad);
            ActionGuide.Resolve(actions, rows);
            Assert.AreEqual("Y", rows[0].Keys, "Interact on the gamepad.");
            Assert.Less(rows.Count, keyboardRows, "Keyboard-only actions are not offered on a gamepad.");
            foreach (var row in rows)
            {
                Assert.AreNotEqual(InputHints.Unbound, row.Keys);
                Assert.AreNotEqual("Z", row.Keys);
            }
        }

        [Test]
        public void AMaterialIntroducesItselfOnceForAFewSeconds()
        {
            var first = new FirstLook();
            Assert.IsFalse(first.Card(MaterialId.None, false, 10), "No material, no card.");
            Assert.IsFalse(first.Running(10));

            Assert.IsTrue(first.Card(MaterialId.Stone, false, 10));
            Assert.IsTrue(first.Running(10 + FirstLook.Seconds - .1f));
            // Mined within the seconds: now it is in the backpack, the card still runs its time.
            Assert.IsTrue(first.Card(MaterialId.Stone, true, 11));
            Assert.IsFalse(first.Running(10 + FirstLook.Seconds));
            Assert.IsFalse(first.Card(MaterialId.Stone, false, 10 + FirstLook.Seconds), "Looking on brings no second card.");
            Assert.IsFalse(first.Card(MaterialId.Stone, false, 1000), "Nor does looking again later.");

            Assert.IsFalse(first.Card(MaterialId.Soil, true, 1000), "Carried or delivered before: known.");
            Assert.IsFalse(first.Card(MaterialId.Soil, false, 1001), "And it stays known with an empty backpack.");

            // The next new material takes the card over.
            Assert.IsTrue(first.Card(MaterialId.IronOre, false, 2000));
            Assert.IsTrue(first.Card(MaterialId.Gold, false, 2001));
            Assert.IsFalse(first.Card(MaterialId.IronOre, false, 2002));
            Assert.IsTrue(first.Card(MaterialId.Gold, false, 2002));
        }

        [Test]
        public void EveryDirectlyReadKeyHasAKeyboardName()
        {
            foreach (GuideKey key in System.Enum.GetValues(typeof(GuideKey)))
            {
                if (key == GuideKey.None) continue;
                string name = InputHints.Raw(key, InputScheme.KeyboardMouse);
                Assert.AreNotEqual(InputHints.Unknown, name, key.ToString());
                Assert.AreNotEqual(InputHints.Unbound, name, key.ToString());
                Assert.AreNotEqual(InputHints.Unknown, InputHints.Raw(key, InputScheme.Gamepad), key.ToString());
            }
        }

        [Test]
        public void AKeyLineOfAModeBecomesRows()
        {
            ActionGuide.Parse("[LMB]/[E] Bauen   [RMB]/[Esc] Abbrechen   [Q]/[R] Drehen   [Shift]+[Mausrad] Größe   [G] Raster an", rows);
            Assert.AreEqual(5, rows.Count);
            Assert.AreEqual("LMB/E", rows[0].Keys);
            Assert.AreEqual("Bauen", rows[0].Label);
            Assert.AreEqual("RMB/Esc", rows[1].Keys);
            Assert.AreEqual("Shift+Mausrad", rows[3].Keys);
            Assert.AreEqual("Raster an", rows[4].Label);

            // Heavy vehicles divide with a centre dot and have parts without a key.
            ActionGuide.Parse("Maus lenkt  ·  [W]/[S] laufen  ·  [F]/[LMB] halten: Puls laden, loslassen: Krater  ·  [E] Abladen/Absteigen", rows, out string plain);
            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual("Maus lenkt", plain);
            Assert.AreEqual("W/S", rows[0].Keys);
            Assert.AreEqual("halten: Puls laden, loslassen: Krater", rows[1].Label);
            Assert.AreEqual("E", rows[2].Keys);

            // One space around the dot (mast preview) divides too.
            ActionGuide.Parse("Auf einen Port zielen · [LMB]/[E] Bauen · [RMB] Zurück", rows, out plain);
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual("Auf einen Port zielen", plain);
            Assert.AreEqual("Zurück", rows[1].Label);
        }

        [Test]
        public void EveryModeKeyLineInTheTextsCanBeRead()
        {
            // All key lines the modes hand to the list: every part with a bracket yields a key cap and wording.
            var problems = new List<string>();
            foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
            {
                Localization.Language = language;
                foreach (var entry in Localization.All)
                {
                    string key = entry.Key;
                    if (!(key.StartsWith("heavy.hint.") || key.StartsWith("panel.hint") || key.StartsWith("robot.hint") || key == "build.hint" ||
                          key == "build.hintMast" || key == "build.hintMastFree" || key == "demolish.hint" || key == "link.hint" || key == "logistics.hudKeys" || key.StartsWith("route.hint")))
                        continue;
                    string line = string.Format(Localization.Text(key), "[A]", "[B]", "[C]", "[D]", "II");
                    ActionGuide.Parse(line, rows);
                    if (rows.Count < 2) problems.Add($"{language} {key}: only {rows.Count} rows");
                    foreach (var row in rows)
                        if (row.Keys.Length == 0 || row.Label.IndexOf('[') >= 0) problems.Add($"{language} {key}: \"{row.Keys}\" \"{row.Label}\"");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
