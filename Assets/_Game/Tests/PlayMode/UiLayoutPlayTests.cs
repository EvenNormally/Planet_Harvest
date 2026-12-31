using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Opens every screen (HUD, menus with their sub pages, all inventory tabs and filters, shipping terminal; HUD, backpack
    /// and shipping also with 2, 6 and 12 unlocked materials) and the window of every kind of device in German and English
    /// at 1280×720, 1920×1080, 2560×1440, 3440×1440 (21:9), 1920×1200 (16:10) and 1361×804 with 75, 100 and 150 % UI scale
    /// and checks: no text overflows or is cut, no sibling buttons, labels or cards overlap, nothing leaves the screen. The
    /// canvas is emulated in world space at the logical size the CanvasScaler would produce (match height, reference
    /// 720 / UI scale), so the editor's game view size does not matter.
    /// </summary>
    public class UiLayoutPlayTests
    {
        private static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3440, 1440), new Vector2Int(1920, 1200),
            // Small laptop screen of the build plan order (plan §2: the 1180 × 700 sheet must fit 1361 × 804).
            new Vector2Int(1361, 804)
        };
        private static readonly float[] Scales = { .75f, 1, 1.5f };

        private enum Screen
        {
            Hud, Pause, Settings, Inventory, BankToolStages, BankPack, BankVehicles, BankMachines, BankBeam, Title, Ending,
            InventoryOres, InventoryLiquid, Shipping,
            // Build plan: logistics cards with the detail view (mast with the beam line), construction kit, hotbar overlay.
            BuildPlan, BuildPlanConstruction, BuildPlanHotbar,
            // Logistics overview (#301).
            Logistics,
            // Guide page of the pause menu: the running chapter, the longest one and the one with the longest texts.
            Tutorial, TutorialLanding, TutorialBeams,
            // The three tabs of the skill tree, in the order of SkillMenu.Tabs.
            SkillsMove, SkillsCarry, SkillsSense,
            Teleport, Character, Shader, Minigame, MinigameBall,
            // Sub pages of the pause menu ("Mehrspieler") and of the settings ("Erweitert").
            PauseCrew, SettingsAdvanced
        }

        private static bool IsBuildPlan(Screen screen) => screen >= Screen.BuildPlan && screen <= Screen.BuildPlanHotbar;

        private static bool IsMinigame(Screen screen) => screen == Screen.Minigame || screen == Screen.MinigameBall;

        /// <summary>Key that opens the sub page of a screen and the key that leads back from it; null without a sub page.</summary>
        private static (string open, string back) SubPage(Screen screen) => screen switch
        {
            Screen.PauseCrew => ("Pause:Mehrspieler", "Mehrspieler:Zurück"),
            Screen.SettingsAdvanced => ("Einstellungen:Erweitert", "Erweitert:Zurück"),
            _ => (null, null)
        };

        /// <summary>
        /// The canvas in world space at the logical size the CanvasScaler would produce; Dispose puts it back on the screen.
        /// </summary>
        private sealed class WorldCanvas : System.IDisposable
        {
            private readonly RectTransform root;
            private readonly Canvas canvas;
            private readonly CanvasScaler scaler;

            public WorldCanvas(RectTransform root)
            {
                this.root = root;
                canvas = root.GetComponent<Canvas>();
                scaler = root.GetComponent<CanvasScaler>();
                scaler.enabled = false;
                canvas.renderMode = RenderMode.WorldSpace;
                root.position = new Vector3(0, -5000, 0);
            }

            public void Size(Vector2Int resolution, float scale)
            {
                float reference = 720 / scale;
                root.sizeDelta = new Vector2(resolution.x * reference / resolution.y, reference);
                root.localScale = Vector3.one;
            }

            public void Dispose()
            {
                if (!root) return;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                scaler.enabled = true;
            }
        }

        /// <summary>A failing nested coroutine never reaches the end of the using block.</summary>
        [TearDown]
        public void Clean() => GameDriver.DisposeCurrent();

        /// <summary>Unlocked materials per pass: start (2), mid game (6), everything (12) with a full backpack.</summary>
        private static readonly int[] Unlocked = { 2, 6, 12 };

        private static bool Varies(Screen screen) => screen == Screen.Hud || screen == Screen.Inventory || screen == Screen.Shipping;

        /// <summary>Unlocks the first <paramref name="count"/> program materials and puts one m³ of each in the backpack.</summary>
        private static void SetProgress(EarthMining mining, int count)
        {
            var freight = mining.Elevator.Freight;
            int mask = 0;
            for (int i = 0; i < count && i < freight.Program.Materials.Count; i++) mask |= 1 << (int)freight.Program.Materials[i].Id;
            var state = freight.Capture();
            state.unlocked = mask;
            freight.Restore(state);
            var pack = mining.Inventory;
            foreach (var spec in freight.Program.Materials) pack.TransferTo(new HarvestInventory(1000 * HarvestInventory.CubicMetre), spec.Id);
            for (int i = 0; i < count && i < freight.Program.Materials.Count; i++)
                pack.TryAdd(freight.Program.Materials[i].Id, HarvestInventory.CubicMetre * (1 + i % 3));
            // Late game: every tool owned and both buildings unlocked, so the hotbar holds its widest set.
            bool late = count >= 12;
            mining.Equipment.Tools.Restore(late ? Player.MiningTools.AllOwned : 1, Player.MiningTool.Pick);
            // The landing contract stays done in every pass (buildings in the hotbar); toggling it would replay the
            // contract celebration between screens.
            state = freight.Capture();
            state.deliveredByMaterial[(int)MaterialId.Soil] = 20 * HarvestInventory.CubicMetre;
            state.deliveredByMaterial[(int)MaterialId.Stone] = 12 * HarvestInventory.CubicMetre;
            state.stage = state.rewardedContracts = 1;
            freight.Restore(state);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator EveryScreenFitsInBothLanguagesAtEveryResolutionAndScale()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.3f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var hud = mining.GetComponent<EarthHud>();
            var root = hud.CanvasRoot;
            var bank = mining.GetComponent<BankMenu>();
            var skills = mining.GetComponent<SkillMenu>();
            var inventory = hud.Inventory;
            int savedMask = mining.Elevator.Freight.Unlocks.Mask;
            var previous = Localization.Language;
            var failures = new List<string>();
            int checkedStates = 0;
            var reached = new HashSet<Screen>();
            using var world = new WorldCanvas(root);
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    foreach (var resolution in Resolutions)
                    foreach (float scale in Scales)
                    {
                        world.Size(resolution, scale);
                        foreach (int unlocked in Unlocked)
                        foreach (Screen screen in System.Enum.GetValues(typeof(Screen)))
                        {
                            if (unlocked != Unlocked[0] && !Varies(screen)) continue;
                            SetProgress(mining, unlocked);
                            // The game is chosen before its window opens.
                            if (IsMinigame(screen)) hud.Minigame.Scrapball = screen == Screen.MinigameBall;
                            mining.OpenMenu(Menu(screen));
                            if (screen >= Screen.SkillsMove && screen <= Screen.SkillsSense) skills.ShowTab(screen - Screen.SkillsMove);
                            // The tool wall has no window (#524): the desks of the upgrade room start at the tool stages.
                            if (screen >= Screen.BankToolStages && screen <= Screen.BankBeam)
                                bank.ShowDesk(Station.StationDesk.ToolStages + (screen - Screen.BankToolStages));
                            if (Menu(screen) == FieldMenu.Inventory)
                            {
                                inventory.ShowFilter(screen == Screen.InventoryOres ? ResourceFilter.Ores
                                    : screen == Screen.InventoryLiquid ? ResourceFilter.Liquid : ResourceFilter.All);
                            }
                            if (IsBuildPlan(screen))
                            {
                                // The panel opens in its own Update; then pick the category (and the overlay).
                                yield return null;
                                var builds = hud.Builds;
                                Assert.IsTrue(builds.Open, "build plan open");
                                builds.ShowCategory(screen == Screen.BuildPlanConstruction ? (int)Buildings.BuildingCategory.Construction
                                    : (int)Buildings.BuildingCategory.Logistics);
                                if (screen == Screen.BuildPlan) Assert.IsTrue(BuildCardOf(root, builds, "mast"), "mast card");
                                if (screen == Screen.BuildPlanHotbar)
                                {
                                    // The overlay belongs to a placeable card (the card remembered above is another one).
                                    Assert.IsTrue(BuildCardOf(root, builds, "hopper"), "hopper card");
                                    Assert.IsTrue(builds.OpenHotbarOverlay(), "hotbar overlay");
                                }
                            }
                            if (screen == Screen.TutorialLanding || screen == Screen.TutorialBeams)
                            {
                                // The page opens at the running chapter in its own LateUpdate; then choose another one.
                                yield return null;
                                hud.TutorialPage.Choose(screen == Screen.TutorialLanding ? Progression.TutorialChapter.Landing : Progression.TutorialChapter.Beams);
                            }
                            var (open, back) = SubPage(screen);
                            if (open != null)
                            {
                                // The window opens in its own LateUpdate; then its key opens the page.
                                yield return null;
                                GameDriver.Click(open);
                            }
                            // A long status message in the toast area must fit between the HUD columns.
                            if (screen == Screen.Hud) mining.Notify(Localization.Format("msg.vehicleParked", "HoverHauler") + " · " +
                                Localization.Text("msg.dismountFirst"));
                            yield return null;
                            yield return null;
                            Canvas.ForceUpdateCanvases();
                            if (screen >= Screen.SkillsMove) Assert.AreEqual(Menu(screen), mining.Menu, screen + " is open");
                            if (back != null) Assert.IsNotNull(GameDriver.Find(back), screen + ": the sub page is open");
                            Check(root, $"{language} {resolution.x}×{resolution.y} {scale * 100:F0}% {screen} ({unlocked} Rohstoffe)", failures);
                            // Once per screen: keyboard and gamepad reach every control (#602).
                            // The hotbar overlay holds the focus on purpose: the cards behind it are not to be reached.
                            // The minigames are played with the d-pad themselves and the shader panel is a tool for the
                            // mouse: both switch the navigation of their controls off.
                            if (Menu(screen) != FieldMenu.Closed && screen != Screen.BuildPlanHotbar && screen != Screen.Shader && !IsMinigame(screen)
                                && reached.Add(screen))
                                GamepadMenuPlayTests.Unreached(root, screen.ToString(), failures);
                            checkedStates++;
                            // Closing leads back to the main page, and the next game starts anew.
                            if (back == null && !IsMinigame(screen)) continue;
                            mining.CloseMenu();
                            yield return null;
                            if (back != null) Assert.IsNull(GameDriver.Find(back), screen + ": the sub page is closed");
                        }
                        mining.CloseMenu();
                    }
                }
                // Every action hint in both languages fits the hint box above the hotbar.
                var hint = FindLabel(root, "Aktion");
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    world.Size(new Vector2Int(1280, 720), 1);
                    foreach (var entry in Localization.All)
                    {
                        if (!(entry.Key.StartsWith("hint.") || entry.Key.StartsWith("teleport.") || entry.Key.StartsWith("vehicle.") ||
                              entry.Key.StartsWith("build.hint") || entry.Key.StartsWith("unload.") || entry.Key.StartsWith("ship."))) continue;
                        hint.text = UiText.Keys(string.Format(Localization.Text(entry.Key), "Alien-Legierung", "arbeitet", 99, 99));
                        hint.GetComponentInParent<AutoBox>(true).Fit();
                        Canvas.ForceUpdateCanvases();
                        hint.ForceMeshUpdate();
                        if (hint.isTextOverflowing) failures.Add($"{language} hint {entry.Key}: overflows its box");
                    }
                }
            }
            finally
            {
                Localization.Language = previous;
                mining.CloseMenu();
                mining.Equipment.Tools.Restore(1, Player.MiningTool.Pick);
                var state = mining.Elevator.Freight.Capture();
                state.unlocked = savedMask;
                state.deliveredByMaterial[(int)MaterialId.Soil] = 0;
                state.deliveredByMaterial[(int)MaterialId.Stone] = 0;
                state.stage = state.rewardedContracts = 0;
                mining.Elevator.Freight.Restore(state);
            }
            var report = new StringBuilder();
            for (int i = 0; i < Mathf.Min(40, failures.Count); i++) report.AppendLine(failures[i]);
            Assert.Greater(checkedStates, 1300);
            Dump("screens", failures);
            Assert.IsEmpty(failures, $"{failures.Count} layout problems in {checkedStates} screens:\n{report}");
        }

        private static FieldMenu Menu(Screen screen) => screen switch
        {
            Screen.Pause => FieldMenu.Pause,
            Screen.Settings => FieldMenu.Settings,
            Screen.Inventory or Screen.InventoryOres or Screen.InventoryLiquid => FieldMenu.Inventory,
            Screen.Shipping => FieldMenu.Shipping,
            Screen.BankToolStages or Screen.BankPack or Screen.BankVehicles or Screen.BankMachines
                or Screen.BankBeam => FieldMenu.Workshop,
            Screen.Title => FieldMenu.Title,
            Screen.Ending => FieldMenu.Ending,
            Screen.BuildPlan or Screen.BuildPlanConstruction or Screen.BuildPlanHotbar => FieldMenu.Build,
            Screen.Logistics => FieldMenu.Logistics,
            Screen.Tutorial or Screen.TutorialLanding or Screen.TutorialBeams => FieldMenu.Tutorial,
            Screen.SkillsMove or Screen.SkillsCarry or Screen.SkillsSense => FieldMenu.Skills,
            Screen.Teleport => FieldMenu.Teleport,
            Screen.Character => FieldMenu.Character,
            Screen.Shader => FieldMenu.Shader,
            Screen.Minigame or Screen.MinigameBall => FieldMenu.Minigame,
            Screen.PauseCrew => FieldMenu.Pause,
            Screen.SettingsAdvanced => FieldMenu.Settings,
            _ => FieldMenu.Closed
        };

        /// <summary>Selects a card of the shown category by clicking it (the detail view then shows that card).</summary>
        private static bool BuildCardOf(RectTransform root, BuildPanel panel, string id)
        {
            foreach (var button in root.GetComponentsInChildren<Button>())
                if (button.name == BuildPanel.EntryPrefix + id)
                {
                    button.onClick.Invoke();
                    return panel.SelectedId == id;
                }
            return false;
        }

        /// <summary>
        /// Every next-step tip (tip.*) fits its card in both languages at 1280×720 and 1920×1080 without being cut
        /// (tip.beam was cut at 1920×1080), and the grown card stays on the screen.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryTipFitsTheNextStepCard()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.3f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var hud = mining.GetComponent<EarthHud>();
            var root = hud.CanvasRoot;
            var previous = Localization.Language;
            var failures = new List<string>();
            int tips = 0;
            using var world = new WorldCanvas(root);
            try
            {
                hud.TipCard.gameObject.SetActive(true);
                var label = hud.TipCard.GetComponentsInChildren<TextMeshProUGUI>(true)[1];
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    foreach (var resolution in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080) })
                    {
                        world.Size(resolution, 1);
                        foreach (var entry in Localization.All)
                        {
                            if (!entry.Key.StartsWith("tip.")) continue;
                            string text = UiText.Keys(string.Format(Localization.Text(entry.Key), 99, 99, 99));
                            hud.ShowTip(text);
                            Canvas.ForceUpdateCanvases();
                            label.ForceMeshUpdate();
                            tips++;
                            if (label.text != text) failures.Add($"{language} {entry.Key}: wrong label");
                            if (label.isTextOverflowing || label.isTextTruncated)
                                failures.Add($"{language} {resolution.x}×{resolution.y} {entry.Key}: cut");
                            var b = Bounds(root, hud.TipCard);
                            if (b.yMin < root.rect.yMin) failures.Add($"{language} {resolution.x}×{resolution.y} {entry.Key}: leaves the screen");
                        }
                    }
                }
            }
            finally { Localization.Language = previous; }
            Assert.Greater(tips, 8);
            Assert.IsEmpty(failures, string.Join(" | ", failures));
        }

        /// <summary>
        /// The docked window of every kind of device with a face of its own: the face, the pages of the stores, both modes of
        /// the sorter, and on one store the menu behind the three dots and the guide. The teleporter list with a field
        /// teleporter in it stands here too, because the first test has none.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator EveryDeviceWindowFitsInBothLanguagesAtEveryResolutionAndScale()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            Assert.IsTrue(developer.SetCredits(1000000));
            yield return null;

            var ids = new Dictionary<BuildingKind, int>();
            yield return BuildingWindowPlayTests.PlaceKinds(game, ids);
            var devices = new List<(string name, DeviceTarget target)>();
            foreach (var kind in BuildingWindowPlayTests.Kinds) devices.Add((kind.ToString(), DeviceTarget.Building(ids[kind])));

            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            yield return BuildingWindowPlayTests.BuildChain(game, ids[BuildingKind.Buffer]);
            var line = beams.Lines.First(l => l.NodeCount > 1);
            yield return BuildingWindowPlayTests.DrawFrom(game, ids[BuildingKind.Buffer]);
            var drawing = beams.LastBuilt;
            // The mast beside the funnel becomes a junction with a mast behind each of two outlets.
            Assert.IsTrue(beams.TryBranch(line, 1, freight, out string refused), refused);
            yield return BuildingWindowPlayTests.NextMast(game);
            Assert.IsTrue(beams.TryBranch(line, 1, freight, out refused), refused);
            yield return BuildingWindowPlayTests.NextMast(game);
            var branch = beams.LastBuilt;
            Assert.IsNotNull(beams.JunctionOf(line, line.MastCount), "a junction mast");
            devices.Add(("Trichter", DeviceTarget.Of(line, 0)));
            devices.Add(("Knoten", DeviceTarget.Of(line, line.MastCount)));
            devices.Add(("Mast", DeviceTarget.Of(branch, branch.MastCount)));
            devices.Add(("Mast_Quelle", DeviceTarget.Of(drawing, 0)));

            yield return PumpDriver.Place(game, BuildingKind.ShorePump, 0);
            Assert.Greater(PumpDriver.Built, 0, $"shore pump: {PumpDriver.Refused}");
            devices.Add(("ShorePump", DeviceTarget.Building(PumpDriver.Built)));

            // A robot, stopped so that it does not dig during the passes.
            var fleet = miner.Precision;
            var ground = DrillRobotPlayTests.FarGround(miner.Planet);
            var order = DrillRobotPlayTests.OrderAt(fleet, miner.Planet, ground.point);
            Assert.IsTrue(fleet.TryPlace(in order, ground.point, out refused, 0, ground.normal), refused);
            var robot = fleet.Robot(fleet.Count - 1);
            if (robot.State != Machines.RobotState.Stopped) robot.Toggle();
            Assert.AreEqual(Machines.RobotState.Stopped, robot.State, "the robot stands still");
            devices.Add(("Roboter", DeviceTarget.Robot(RobotFleet.Precision, robot.Id)));

            var hud = miner.GetComponent<EarthHud>();
            var root = hud.CanvasRoot;
            var window = (RectTransform)root.Find(BuildingScreen.ObjectName);
            var previous = Localization.Language;
            var failures = new List<string>();
            int checkedStates = 0;
            var reached = new HashSet<string>();
            // No nested coroutine from here on: a failure inside one would skip the clean-up.
            using var world = new WorldCanvas(root);
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    foreach (var resolution in Resolutions)
                    foreach (float scale in Scales)
                    {
                        world.Size(resolution, scale);
                        string pass = $"{language} {resolution.x}×{resolution.y} {scale * 100:F0}%";
                        foreach (var (name, target) in devices)
                        {
                            Assert.IsTrue(miner.OpenDevice(target), $"{name}: the window opens");
                            yield return null;
                            yield return null;
                            Assert.IsTrue(Visible(window), $"{name}: the window is visible");
                            Assert.IsFalse(hud.Building.HelpShown, name + " opens with its face");
                            foreach (string page in Pages(hud.Building.Face))
                            {
                                if (page != null)
                                {
                                    Press(window, page);
                                    yield return null;
                                    yield return null;
                                }
                                Canvas.ForceUpdateCanvases();
                                Check(root, $"{pass} {name} {page}", failures);
                                if (reached.Add(name + " " + page)) GamepadMenuPlayTests.Unreached(root, name + " " + page, failures);
                                checkedStates++;
                            }
                            if (name != nameof(BuildingKind.Buffer)) continue;

                            // The menu and the plate that explains its entry lie over the face on purpose: each for itself.
                            Press(window, BuildingScreen.MoreButton);
                            yield return null;
                            yield return null;
                            Canvas.ForceUpdateCanvases();
                            var menu = (RectTransform)GameDriver.Child(window.gameObject, CasingMenu.ListName).transform;
                            var tip = (RectTransform)GameDriver.Child(window.gameObject, BuildingScreen.TipName).transform;
                            Assert.IsTrue(Visible(menu), name + ": the menu is open");
                            Check(root, menu, $"{pass} {name} menu", failures);
                            if (Visible(tip)) Check(root, tip, $"{pass} {name} explanation", failures);
                            checkedStates++;

                            // A choice closes the menu, so the guide stands alone in the window.
                            Press(window, BuildingScreen.HelpButton);
                            yield return null;
                            yield return null;
                            Canvas.ForceUpdateCanvases();
                            Assert.IsTrue(hud.Building.HelpShown, name + " shows its guide");
                            Assert.IsFalse(Visible(menu), name + ": the menu is closed");
                            Check(root, $"{pass} {name} guide", failures);
                            if (reached.Add(name + " guide")) GamepadMenuPlayTests.Unreached(root, name + " guide", failures);
                            checkedStates++;
                        }
                        miner.CloseMenu();
                        miner.OpenMenu(FieldMenu.Teleport);
                        yield return null;
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        Assert.Greater(hud.Teleports.RowCount, 1, "the field teleporter is listed");
                        Check(root, $"{pass} teleporter list", failures);
                        checkedStates++;
                        miner.CloseMenu();
                        yield return null;
                    }
                }
            }
            finally
            {
                Localization.Language = previous;
                miner.CloseMenu();
            }
            var report = new StringBuilder();
            for (int i = 0; i < Mathf.Min(40, failures.Count); i++) report.AppendLine(failures[i]);
            Assert.Greater(checkedStates, 1100);
            Dump("devices", failures);
            Assert.IsEmpty(failures, $"{failures.Count} layout problems in {checkedStates} device windows:\n{report}");
        }

        /// <summary>
        /// Keys that are pressed one after the other in a face, null for the face as it opens. The mode of a sorter is part of
        /// the building and stays, so it ends with the one it began with.
        /// </summary>
        private static string[] Pages(DevicePart face) => face switch
        {
            StoragePart => new[] { null, StoragePart.PagePrefix + StoragePart.MaterialPage, StoragePart.PagePrefix + StoragePart.PortPage },
            SorterScreen => new[] { null, SorterScreen.SplitButton, SorterScreen.SortButton },
            _ => new string[] { null }
        };

        private static void Press(RectTransform window, string name)
        {
            var key = GameDriver.Child(window.gameObject, name);
            Assert.IsTrue(key && key.activeInHierarchy, name + " can be pressed");
            key.GetComponent<Button>().onClick.Invoke();
        }

        private static TextMeshProUGUI FindLabel(RectTransform root, string panel)
        {
            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
                if (rect.name == panel) return rect.GetComponentInChildren<TextMeshProUGUI>(true);
            Assert.Fail(panel + " missing");
            return null;
        }

        /// <summary>Rect of a UI element in the canvas' local space.</summary>
        private static Rect Bounds(RectTransform root, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = root.InverseTransformPoint(corners[0]), max = root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }

        /// <summary>The drawn glyphs of a label under <paramref name="under"/> reach under the mark (not its mere box).</summary>
        private static bool CoversWriting(RectTransform root, RectTransform mark, RectTransform under)
        {
            Rect plate = Bounds(root, mark);
            foreach (var label in under.GetComponentsInChildren<TMP_Text>())
            {
                if (!Visible(label.rectTransform) || !Drawn(label)) continue;
                label.ForceMeshUpdate();
                Bounds ink = label.textBounds;
                Vector2 min = root.InverseTransformPoint(label.transform.TransformPoint(ink.min));
                Vector2 max = root.InverseTransformPoint(label.transform.TransformPoint(ink.max));
                float w = Mathf.Min(plate.xMax, Mathf.Max(min.x, max.x)) - Mathf.Max(plate.xMin, Mathf.Min(min.x, max.x));
                float h = Mathf.Min(plate.yMax, Mathf.Max(min.y, max.y)) - Mathf.Max(plate.yMin, Mathf.Min(min.y, max.y));
                if (w > 1.5f && h > 1.5f) return true;
            }
            return false;
        }

        private static bool Visible(RectTransform rect)
        {
            if (!rect.gameObject.activeInHierarchy) return false;
            foreach (var group in rect.GetComponentsInParent<CanvasGroup>())
                if (group.alpha < .05f) return false;
            return true;
        }

        /// <summary>
        /// A label that puts text on the screen. A switched-off label draws nothing (the placeholder of a text field
        /// that holds text), and an empty text field holds only a zero-width space.
        /// </summary>
        private static bool Drawn(TMP_Text label) => label.enabled && !string.IsNullOrWhiteSpace((label.text ?? "").Replace("\u200B", ""));

        /// <summary>Elements that must not overlap a sibling: buttons, labels with text, cards (images that hold a label).</summary>
        private static bool Block(RectTransform rect)
        {
            if (!Visible(rect)) return false;
            if (rect.GetComponent<Selectable>()) return true;
            var label = rect.GetComponent<TMP_Text>();
            if (label) return Drawn(label);
            // Panels and containers that hold text (cards, hint box, info box, gauge rows, the hotbar); plain bars and
            // tracks without text may sit under their value labels.
            return rect.GetComponentInChildren<TMP_Text>() != null;
        }

        /// <summary>The whole list of a failed run as "Logs/ui-layout-&lt;name&gt;.txt" (the message of the test shows the first 40).</summary>
        private static void Dump(string name, List<string> failures)
        {
            string path = System.IO.Path.Combine("Logs", "ui-layout-" + name + ".txt");
            if (failures.Count == 0) System.IO.File.Delete(path);
            else System.IO.File.WriteAllLines(path, failures);
        }

        private static void Check(RectTransform root, string state, List<string> failures) => Check(root, root, state, failures);

        /// <summary>Checks everything in <paramref name="part"/> against the screen <paramref name="root"/>.</summary>
        private static void Check(RectTransform root, RectTransform part, string state, List<string> failures)
        {
            Rect screen = root.rect;
            foreach (var label in part.GetComponentsInChildren<TMP_Text>())
            {
                if (!Visible(label.rectTransform) || !Drawn(label)) continue;
                label.ForceMeshUpdate();
                if (label.isTextOverflowing || label.isTextTruncated)
                    failures.Add($"{state}: \"{Short(label.text)}\" ({Path(label.transform)}) is cut");
            }
            foreach (var rect in part.GetComponentsInChildren<RectTransform>())
            {
                // Scrolling text inside a mask (credits crawl) leaves its window on purpose.
                if (rect == root || !Visible(rect) || !Block(rect) || rect.GetComponentInParent<RectMask2D>()) continue;
                var b = Bounds(root, rect);
                if (b.xMin < screen.xMin - 1 || b.yMin < screen.yMin - 1 || b.xMax > screen.xMax + 1 || b.yMax > screen.yMax + 1)
                    failures.Add($"{state}: {Path(rect)} leaves the screen ({b})");
            }
            foreach (var parent in part.GetComponentsInChildren<RectTransform>())
            {
                if (!Visible(parent) || parent.childCount < 2) continue;
                var blocks = new List<RectTransform>();
                foreach (Transform child in parent)
                    if (child is RectTransform r && Block(r)) blocks.Add(r);
                for (int i = 0; i < blocks.Count; i++)
                for (int j = i + 1; j < blocks.Count; j++)
                {
                    // A "new" mark sits on its card or tab on purpose; what it must never do is cover writing.
                    bool markI = blocks[i].GetComponent<CasingBadge>(), markJ = blocks[j].GetComponent<CasingBadge>();
                    if (markI != markJ)
                    {
                        var mark = markI ? blocks[i] : blocks[j];
                        var under = markI ? blocks[j] : blocks[i];
                        if (CoversWriting(root, mark, under))
                            failures.Add($"{state}: {Path(mark)} covers writing in {Path(under)}");
                        continue;
                    }
                    var a = Bounds(root, blocks[i]);
                    var c = Bounds(root, blocks[j]);
                    float w = Mathf.Min(a.xMax, c.xMax) - Mathf.Max(a.xMin, c.xMin);
                    float h = Mathf.Min(a.yMax, c.yMax) - Mathf.Max(a.yMin, c.yMin);
                    if (w > 1.5f && h > 1.5f)
                        failures.Add($"{state}: {Path(blocks[i])} overlaps {Path(blocks[j])}");
                }
            }
        }

        private static string Short(string text) => text.Length > 40 ? text.Substring(0, 40) + "…" : text;

        private static string Path(Transform t)
        {
            string path = t.name;
            for (int i = 0; i < 3 && t.parent; i++) { t = t.parent; path = t.name + "/" + path; }
            return path;
        }
    }
}
