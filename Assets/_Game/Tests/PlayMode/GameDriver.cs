using System.Collections;
using System.Globalization;
using System.IO;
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
        private readonly InputSettings.BackgroundBehavior focus;
#endif

        private static GameDriver current;
        private bool disposed;
        private Mouse mouse;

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
            // A hidden batch editor has no focused Game view. Keep synthetic key and pad events alive.
            focus = InputSystem.settings.backgroundBehavior;
            if (Application.isBatchMode) InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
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
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            mouse = null;
            Application.runInBackground = background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
            if (Application.isBatchMode) InputSystem.settings.backgroundBehavior = focus;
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

        /// <summary>
        /// Uses the device under the crosshair like a player (#246): E opens its window, E again runs the main action,
        /// Esc closes the window if the action left it open.
        /// </summary>
        public IEnumerator UseDevice()
        {
            yield return Press(Key.E);
            NUnit.Framework.Assert.AreEqual(Mining.FieldMenu.Building, Miner.Menu, $"E opens the window of the device: {Miner.BuildMessage}");
            yield return Press(Key.E);
            if (Miner.Menu == Mining.FieldMenu.Building) yield return Press(Key.Escape);
        }

        /// <summary>
        /// Clicks a mouse button like a player (2 frames down, 2 frames up) on the driver's own mouse, which becomes
        /// <see cref="Mouse.current"/> when it is added. The pointer stays where it is (no UI hover is simulated).
        /// </summary>
        public IEnumerator PressMouse(MouseButton button)
        {
            if (mouse == null)
            {
                mouse = InputSystem.AddDevice<Mouse>();
                yield return null;
            }
            mouse.MakeCurrent();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            yield return null;
        }

        /// <summary>Holds a mouse button for some seconds (drilling needs a held button), then releases it.</summary>
        public IEnumerator HoldMouse(MouseButton button, float seconds)
        {
            if (mouse == null)
            {
                mouse = InputSystem.AddDevice<Mouse>();
                yield return null;
            }
            mouse.MakeCurrent();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button));
            yield return new WaitForSeconds(seconds);
            InputSystem.QueueStateEvent(mouse, new MouseState());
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
        /// <summary>
        /// Evidence images for acceptance reports are taken only while this file exists in the project folder; its
        /// first line names the target folder (relative to the project). Without it the calls below do nothing.
        /// </summary>
        public const string EvidenceFlag = "Temp/ph-evidence";
        public static bool EvidenceOn => File.Exists(EvidenceFlag);

        /// <summary>Saves the game view as "&lt;folder&gt;/&lt;name&gt;.jpg" (see <see cref="EvidenceFlag"/>).</summary>
        public static IEnumerator Evidence(string name, float settle = .4f)
        {
            if (!EvidenceOn) yield break;
            string folder = File.ReadAllText(EvidenceFlag).Trim();
            if (folder.Length == 0) folder = "Temp/Evidence";
            Directory.CreateDirectory(folder);
            string png = Path.Combine("Temp", "evidence-" + name + ".png");
            if (File.Exists(png)) File.Delete(png);
            // Real time: a pause menu stops the game clock, the picture is still due.
            yield return new WaitForSecondsRealtime(settle);
            ScreenCapture.CaptureScreenshot(png);
            var image = new Texture2D(2, 2, TextureFormat.RGB24, false);
            bool loaded = false;
            for (float end = Time.realtimeSinceStartup + 4; Time.realtimeSinceStartup < end && !loaded;)
            {
                yield return null;
                if (!File.Exists(png)) continue;
                try { loaded = image.LoadImage(File.ReadAllBytes(png)) && image.width > 8; }
                catch (IOException) { }   // still being written
            }
            if (loaded) File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), image.EncodeToJPG(86));
            else Debug.LogWarning("Evidence image missing: " + name);
            Object.Destroy(image);
            if (File.Exists(png)) File.Delete(png);
        }

        /// <summary>
        /// Evidence image from a free camera: the view is moved to <paramref name="eye"/> looking at
        /// <paramref name="target"/> for the picture only; the player stays where they are.
        /// </summary>
        public IEnumerator EvidenceFrom(string name, Vector3 eye, Vector3 target)
        {
            if (!EvidenceOn) yield break;
            var view = Miner.GetComponentInChildren<Camera>().transform;
            var body = Miner.GetComponent<Rigidbody>();
            Vector3 centre = Miner.Planet.transform.position;
            Vector3 up = (eye - centre).normalized;
            // Never from inside the rock.
            if (Miner.Placement.Ground.Cast(eye + up * 40, -up, 80, out float distance, out _) && distance < 41.5f)
                eye += up * (41.5f - distance);
            Vector3 localPosition = view.localPosition;
            Quaternion localRotation = view.localRotation;
            bool kinematic = body.isKinematic, enabled = Player.enabled;
            Player.enabled = false;
            body.isKinematic = true;
            view.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, up));
            yield return Evidence(name);
            if (!view) yield break;
            view.localPosition = localPosition;
            view.localRotation = localRotation;
            body.isKinematic = kinematic;
            Player.enabled = enabled;
        }

        /// <summary>Evidence image of a placed building (root at the middle of its front edge) from the front right.</summary>
        public IEnumerator EvidenceOfBuilding(string name, Transform root, float size = 1)
        {
            if (!EvidenceOn) yield break;
            yield return EvidenceFrom(name, root.position + (root.forward * 11 + root.right * 8 + root.up * 6) * size,
                root.position + (-root.forward * 3 + root.up * 1.5f) * size);
        }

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
            // Large numbers stand in groups of three with a no-break space (Localization.Number).
            var match = Regex.Match(text, @"\d+(?:\u00A0\d{3})*");
            Assert.IsTrue(match.Success, $"Keine Zahl in '{text}'");
            return long.Parse(match.Value.Replace("\u00A0", ""), CultureInfo.InvariantCulture);
        }

        public static void Click(string name)
        {
            var button = Require(name).GetComponent<Button>();
            Assert.IsNotNull(button, $"'{name}' ist kein Button");
            if (button.interactable) button.onClick.Invoke();
        }

        /// <summary>The build plan (UI/BuildPanel) of the loaded scene.</summary>
        public static UI.BuildPanel BuildPanel => Object.FindFirstObjectByType<UI.BuildPanel>();

        /// <summary>
        /// In the open build plan: clicks the category pill of the entry, selects its card and presses "Platzieren"
        /// (plan §2). The preview starts and the panel closes when the entry can be placed.
        /// </summary>
        public static void ChooseBuild(string id)
        {
            int category = UI.BuildPanel.CategoryOf(id);
            Assert.GreaterOrEqual(category, 0, $"'{id}' ist kein Bauplan-Eintrag");
            Click(UI.BuildPanel.CategoryPrefix + UI.BuildPanel.CategoryId(category));
            Click(UI.BuildPanel.EntryPrefix + id);
            Click(UI.BuildPanel.PlaceName);
        }

        /// <summary>In the open build plan: shows the category of the entry and selects its card (no placing).</summary>
        public static GameObject SelectBuild(string id)
        {
            int category = UI.BuildPanel.CategoryOf(id);
            Assert.GreaterOrEqual(category, 0, $"'{id}' ist kein Bauplan-Eintrag");
            Click(UI.BuildPanel.CategoryPrefix + UI.BuildPanel.CategoryId(category));
            Click(UI.BuildPanel.EntryPrefix + id);
            return Require(UI.BuildPanel.EntryPrefix + id);
        }

        /// <summary>Descendant of an object by exact name (active or not), or null.</summary>
        public static GameObject Child(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).Select(t => t.gameObject).FirstOrDefault();

        /// <summary>
        /// Earns credits by really selling harvested stone (regular ledger, no cheats). What the running stage still takes
        /// is harvested on top, because only the rest is paid on the spot.
        /// </summary>
        public void EarnCredits(int cubicMetres)
        {
            var freight = Miner.Elevator.Freight;
            cubicMetres += (int)((freight.NeededForContract(MaterialId.Stone) + Unit - 1) / Unit);
            while (cubicMetres > 0)
            {
                int step = Mathf.Min(cubicMetres, 12);
                EarthEquipmentTests.Harvest(Miner.Planet, Miner.Inventory, MaterialId.Stone, step);
                freight.Load(Miner.Inventory, MaterialId.Stone);
                cubicMetres -= step;
            }
        }
    }

    /// <summary>Shortcuts through the freight rules of the orbital cannon for tests that only need the result.</summary>
    internal static class CannonDriver
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>Volume of a material that reached the cannon: stage container, loader arm, barrel, delivered or sold.</summary>
        public static long Arrived(EarthFreight freight, MaterialId material) =>
            freight.Delivered(material) + freight.StageLoad(material) + freight.Chambered(material) +
            (freight.Flying == material && !freight.Returning ? freight.CabinLoad : 0);

        /// <summary>
        /// Lets the loader finish, fires as soon as the cannon is ready and waits for the shot, until nothing moves any
        /// more. A stage whose containers are not all full stays as it is.
        /// </summary>
        public static void Settle(EarthFreight freight)
        {
            for (int second = 0; second < 600; second++)
            {
                if (freight.CheckFire() == FireCheck.Ready) Assert.IsTrue(freight.Fire(), "Ready means the cannon fires");
                else if (freight.Flying == MaterialId.None && !freight.ShotFlying) return;
                freight.Advance(1);
            }
            Assert.Fail($"The cannon never comes to rest: {freight.CheckFire()}, loader {freight.Flying}");
        }

        /// <summary>Winds a running firing sequence on until just before the shot leaves the barrel.</summary>
        public static void SkipIgnition(EarthFreight freight, float left = .2f)
        {
            Assert.IsTrue(freight.Igniting, "The firing sequence runs");
            if (freight.ShotRemaining > left) freight.Advance(freight.ShotRemaining - left);
            Assert.IsTrue(freight.Igniting, "The shot is still in the barrel");
        }

        /// <summary>Brings in what the running stage still needs without touching the planet (such a save has no balance).</summary>
        public static void Fill(EarthFreight freight)
        {
            foreach (var need in freight.Contracts.Current.Requirements)
            {
                long missing = freight.NeededForContract(need.Material);
                if (missing <= 0) continue;
                var pack = new HarvestInventory(missing);
                Assert.IsTrue(pack.TryAdd(need.Material, missing));
                freight.Load(pack, need.Material);
            }
        }

        /// <summary>Brings in what the running stage still needs from real terrain, sea and plants, so the save balance holds.</summary>
        public static void Harvest(EarthMining miner)
        {
            var freight = miner.Elevator.Freight;
            foreach (var need in freight.Contracts.Current.Requirements)
            {
                long missing = (freight.NeededForContract(need.Material) + Unit - 1) / Unit;
                if (missing <= 0) continue;
                if (need.Material == MaterialId.Water || need.Material == MaterialId.Biomass) Gather(miner, need.Material, missing);
                else Sell(miner, need.Material, missing);
            }
        }

        /// <summary>
        /// Water from the sea's reservoir and biomass on the plants' account: neither is terrain, both are booked where the
        /// save's balance looks for them.
        /// </summary>
        private static void Gather(EarthMining miner, MaterialId material, long cubicMetres)
        {
            long volume = cubicMetres * Unit;
            if (material == MaterialId.Water)
                Assert.AreEqual(volume, miner.Water.Draw(miner.Planet.Earth.SeaIndex, volume), "The sea holds enough water");
            else
                typeof(EarthMining).GetProperty(nameof(EarthMining.PlantBiomass)).GetSetMethod(true)
                    .Invoke(miner, new object[] { miner.PlantBiomass + volume });
            var pack = new HarvestInventory(volume);
            Assert.IsTrue(pack.TryAdd(material, volume));
            Assert.AreEqual(volume, miner.Elevator.Freight.Load(pack, material), "The cannon never refuses material");
        }

        /// <summary>Hands harvested material to the cannon: the stage takes what it still needs, the rest is sold.</summary>
        public static void Sell(EarthMining miner, MaterialId material, long cubicMetres)
        {
            var pack = new HarvestInventory(cubicMetres * Unit);
            EarthEquipmentTests.Harvest(miner.Planet, pack, material, cubicMetres);
            Assert.AreEqual(cubicMetres * Unit, miner.Elevator.Freight.Load(pack, material), "The cannon never refuses material");
        }

        /// <summary>Fills the running stage from real terrain, fires it and waits for its arrival.</summary>
        public static void CompleteStage(EarthMining miner)
        {
            var freight = miner.Elevator.Freight;
            int completed = freight.CompletedContracts;
            // An earlier, already full stage may still be on its way.
            Settle(freight);
            if (freight.CompletedContracts > completed) return;
            Harvest(miner);
            Settle(freight);
            Assert.AreEqual(completed + 1, freight.CompletedContracts, "The stage arrived in orbit");
        }
    }
}
