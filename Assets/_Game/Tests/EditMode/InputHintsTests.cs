using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Tests
{
    /// <summary>Key hints show the control that is really bound, per device (ENTSCHEIDUNGEN.md #174).</summary>
    public class InputHintsTests
    {
        private InputActionMap map;

        [SetUp]
        public void SetUp()
        {
            InputHints.Detach();
            InputHints.Use(InputScheme.KeyboardMouse);
            map = BuildInput.CreateFallback();
            InputHints.AttachMap(map);
        }

        [TearDown]
        public void TearDown()
        {
            InputHints.Detach();
            InputHints.Use(InputScheme.KeyboardMouse);
            map.Dispose();
        }

        [Test]
        public void EverySchemeShowsItsOwnBinding()
        {
            InputAction panel = map.FindAction("Panel");
            Assert.AreEqual("V", InputHints.Display(panel, InputScheme.KeyboardMouse));
            Assert.AreEqual("R3", InputHints.Display(panel, InputScheme.Gamepad));

            InputAction cancel = map.FindAction("Cancel");
            Assert.AreEqual("RMB", InputHints.Display(cancel, InputScheme.KeyboardMouse), "The first binding wins.");
            Assert.AreEqual("RMB/Esc", InputHints.Keys(cancel, InputScheme.KeyboardMouse, 2));
            Assert.AreEqual("B", InputHints.Display(cancel, InputScheme.Gamepad));

            InputAction confirm = map.FindAction("Confirm");
            Assert.AreEqual("LMB/E", InputHints.Keys(confirm, InputScheme.KeyboardMouse, 2));
            Assert.AreEqual("RT/A", InputHints.Keys(confirm, InputScheme.Gamepad, 2));
            Assert.AreEqual("D-Pad Right", InputHints.Display(map.FindAction("Tier"), InputScheme.Gamepad));
        }

        [Test]
        public void AnActionWithoutABindingForTheSchemeSaysSo()
        {
            var bare = new InputActionMap("Bare");
            InputAction only = bare.AddAction("Only", InputActionType.Button);
            only.AddBinding("<Keyboard>/n");
            Assert.AreEqual("N", InputHints.Display(only, InputScheme.KeyboardMouse));
            Assert.AreEqual(InputHints.Unbound, InputHints.Display(only, InputScheme.Gamepad));
            bare.Dispose();
        }

        [Test]
        public void TheHintFollowsTheSchemeAndARebind()
        {
            Assert.AreEqual("V", InputHints.Key("Build/Panel"));
            Assert.AreEqual("[V]", InputHints.Chip("Build/Panel"));

            int revision = InputHints.Revision;
            InputHints.Use(InputScheme.Gamepad);
            Assert.Greater(InputHints.Revision, revision, "Views rebuild their hint when the device changes.");
            Assert.AreEqual("R3", InputHints.Key("Build/Panel"));
            Assert.AreEqual("[R3]", InputHints.Chip("Build/Panel"));

            InputHints.Use(InputScheme.KeyboardMouse);
            map.FindAction("Panel").ApplyBindingOverride(0, "<Keyboard>/b");
            revision = InputHints.Revision;
            InputHints.Invalidate();
            Assert.Greater(InputHints.Revision, revision);
            Assert.AreEqual("B", InputHints.Key("Build/Panel"), "The rebound key, not the default.");
        }

        [Test]
        public void TheSameTextObjectIsReturnedWhileNothingChanges()
        {
            string first = InputHints.Chip("Build/Cancel");
            Assert.AreSame(first, InputHints.Chip("Build/Cancel"), "Cached: reading a hint every frame allocates nothing.");
            Assert.AreSame(InputHints.Key("Build/Cancel"), InputHints.Key("Build/Cancel"));
        }

        [Test]
        public void AnUnknownActionGivesAQuestionMark()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.AreEqual(InputHints.Unknown, InputHints.Key("Build/NoSuchAction"));
            Assert.AreEqual(InputHints.Unknown, InputHints.Key(""));
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
        }

        [Test]
        public void KnownControlsHaveShortNames()
        {
            Assert.AreEqual("LMB", InputHints.Short("<Mouse>/leftButton"));
            Assert.AreEqual("Esc", InputHints.Short("<Keyboard>/escape"));
            Assert.AreEqual("PgUp", InputHints.Short("<Keyboard>/pageUp"));
            Assert.AreEqual("D-Pad Up", InputHints.Short("<Gamepad>/dpad/up"));
            Assert.IsNull(InputHints.Short("<Keyboard>/v"), "Letters come from the keyboard layout.");
        }
    }
}
