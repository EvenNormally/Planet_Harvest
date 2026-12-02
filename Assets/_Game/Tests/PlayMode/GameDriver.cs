using System.Collections;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Drives the game like a player: scene load, keyboard input, UI clicks by the names of Docs/QA/Testvertrag.md.
    /// Create it in a using block; it adds its own keyboard and routes input to the game view while unfocused.
    /// </summary>
    internal sealed class GameDriver : System.IDisposable
    {
        public const long Unit = HarvestInventory.CubicMetre;
        public readonly Keyboard Keys;
        public EarthMining Miner { get; private set; }
        public RadialPlayer Player { get; private set; }
        private readonly bool background;
#if UNITY_EDITOR
        private readonly InputSettings.EditorInputBehaviorInPlayMode routing;
#endif

        private static GameDriver current;
        private bool disposed;

        /// <summary>Call from [TearDown]: a failing nested coroutine never reaches the end of the using block.</summary>
        public static void DisposeCurrent() => current?.Dispose();

        public GameDriver()
        {
            DisposeCurrent();
            current = this;
            background = Application.runInBackground;
            Application.runInBackground = true;
#if UNITY_EDITOR
            routing = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            Keys = InputSystem.AddDevice<Keyboard>();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (current == this) current = null;
            InputSystem.RemoveDevice(Keys);
            Application.runInBackground = background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
#endif
            Time.timeScale = 1;
        }

        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.5f);
            Miner = Object.FindFirstObjectByType<EarthMining>();
            Player = Miner.GetComponent<RadialPlayer>();
        }

        /// <summary>Looks up (negative) or down (positive) like the mouse does: sets the player's pitch.</summary>
        public void Look(float pitch) => typeof(RadialPlayer).GetField("pitch", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance).SetValue(Player, pitch);

        public void Hold(params Key[] held) => InputSystem.QueueStateEvent(Keys, new KeyboardState(held));

        public void Release() => InputSystem.QueueStateEvent(Keys, new KeyboardState());

        public IEnumerator Press(Key key)
        {
            Hold(key);
            yield return null;
            yield return null;
            Release();
            yield return null;
            yield return null;
        }

        public IEnumerator HoldFor(float seconds, params Key[] held)
        {
            Hold(held);
            float end = Time.time + seconds;
            while (Time.time < end) yield return new WaitForFixedUpdate();
            Release();
            yield return null;
        }

        /// <summary>Active UI or world object with this exact name, or null.</summary>
        public static GameObject Find(string name) => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Where(t => t.name == name && t.gameObject.activeInHierarchy).Select(t => t.gameObject).FirstOrDefault();

        public static GameObject Require(string name)
        {
            var found = Find(name);
            Assert.IsNotNull(found, $"'{name}' fehlt (Testvertrag)");
            return found;
        }

        public static string TextOf(GameObject root, string child)
        {
            var label = root.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t.name == child);
            Assert.IsNotNull(label, $"Text '{child}' unter '{root.name}' fehlt");
            return label.text;
        }

        /// <summary>First whole number in a label (prices, balances).</summary>
        public static long NumberIn(string text)
        {
            var match = Regex.Match(text, @"\d+");
            Assert.IsTrue(match.Success, $"Keine Zahl in '{text}'");
            return long.Parse(match.Value, CultureInfo.InvariantCulture);
        }

        public static void Click(string name)
        {
            var button = Require(name).GetComponent<Button>();
            Assert.IsNotNull(button, $"'{name}' ist kein Button");
            if (button.interactable) button.onClick.Invoke();
        }

        /// <summary>Earns credits through a real elevator delivery of harvested stone (regular ledger, no cheats).</summary>
        public void EarnCredits(int cubicMetres)
        {
            var freight = Miner.Elevator.Freight;
            while (cubicMetres > 0)
            {
                int step = Mathf.Min(cubicMetres, 12);
                EarthEquipmentTests.Harvest(Miner.Planet, Miner.Inventory, MaterialId.Stone, step);
                freight.Load(Miner.Inventory, MaterialId.Stone);
                if (freight.Flying == MaterialId.None) freight.Ship(MaterialId.Stone);
                freight.Advance(EarthFreight.LegSeconds * 4);
                cubicMetres -= step;
            }
        }
    }
}
