using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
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
    /// Opens every screen (HUD, menus, all inventory tabs and filters, shipping terminal; HUD, backpack and shipping
    /// also with 2, 6 and 12 unlocked materials) in German and English at 1280×720, 1920×1080, 2560×1440, 3440×1440 (21:9) and 1920×1200
    /// (16:10) with 75, 100 and 150 % UI scale and checks: no text overflows or is cut, no sibling buttons, labels
    /// or cards overlap, nothing leaves the screen. The canvas is emulated in world space at the logical size the
    /// CanvasScaler would produce (match height, reference 720 / UI scale), so the editor's game view size does not
    /// matter.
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
            Tutorial, TutorialLanding, TutorialBeams
        }

        private static bool IsBuildPlan(Screen screen) => screen >= Screen.BuildPlan && screen <= Screen.BuildPlanHotbar;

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

        [UnityTest]
        public IEnumerator EveryScreenFitsInBothLanguagesAtEveryResolutionAndScale()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.3f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var hud = mining.GetComponent<EarthHud>();
            var root = hud.CanvasRoot;
            var canvas = root.GetComponent<Canvas>();
            var scaler = root.GetComponent<CanvasScaler>();
            var bank = mining.GetComponent<BankMenu>();
            var inventory = hud.Inventory;
            int savedMask = mining.Elevator.Freight.Unlocks.Mask;
            var previous = Localization.Language;
            var failures = new List<string>();
            int checkedStates = 0;
            try
            {
                scaler.enabled = false;
                canvas.renderMode = RenderMode.WorldSpace;
                root.position = new Vector3(0, -5000, 0);
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    foreach (var resolution in Resolutions)
                    foreach (float scale in Scales)
                    {
                        float reference = 720 / scale;
                        root.sizeDelta = new Vector2(resolution.x * reference / resolution.y, reference);
                        root.localScale = Vector3.one;
                        foreach (int unlocked in Unlocked)
                        foreach (Screen screen in System.Enum.GetValues(typeof(Screen)))
                        {
                            if (unlocked != Unlocked[0] && !Varies(screen)) continue;
                            SetProgress(mining, unlocked);
                            mining.OpenMenu(Menu(screen));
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
                            // A long status message in the toast area must fit between the HUD columns.
                            if (screen == Screen.Hud) mining.Notify(Localization.Format("msg.vehicleParked", "HoverHauler") + " · " +
                                Localization.Text("msg.dismountFirst"));
                            yield return null;
                            yield return null;
                            Canvas.ForceUpdateCanvases();
                            Check(root, $"{language} {resolution.x}×{resolution.y} {scale * 100:F0}% {screen} ({unlocked} Rohstoffe)", failures);
                            checkedStates++;
                        }
                        mining.CloseMenu();
                    }
                }
                // Every action hint in both languages fits the hint box above the hotbar.
                var hint = FindLabel(root, "Aktion");
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    root.sizeDelta = new Vector2(1280, 720);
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
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                scaler.enabled = true;
            }
            var report = new StringBuilder();
            for (int i = 0; i < Mathf.Min(40, failures.Count); i++) report.AppendLine(failures[i]);
            Assert.Greater(checkedStates, 500);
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
            var canvas = root.GetComponent<Canvas>();
            var scaler = root.GetComponent<CanvasScaler>();
            var previous = Localization.Language;
            var failures = new List<string>();
            int tips = 0;
            try
            {
                scaler.enabled = false;
                canvas.renderMode = RenderMode.WorldSpace;
                root.position = new Vector3(0, -5000, 0);
                hud.TipCard.gameObject.SetActive(true);
                var label = hud.TipCard.GetComponentsInChildren<TextMeshProUGUI>(true)[1];
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    foreach (var resolution in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080) })
                    {
                        root.sizeDelta = new Vector2(resolution.x * 720f / resolution.y, 720);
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
            finally
            {
                Localization.Language = previous;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                scaler.enabled = true;
            }
            Assert.Greater(tips, 8);
            Assert.IsEmpty(failures, string.Join(" | ", failures));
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

        private static bool Visible(RectTransform rect)
        {
            if (!rect.gameObject.activeInHierarchy) return false;
            foreach (var group in rect.GetComponentsInParent<CanvasGroup>())
                if (group.alpha < .05f) return false;
            return true;
        }

        /// <summary>Elements that must not overlap a sibling: buttons, labels with text, cards (images that hold a label).</summary>
        private static bool Block(RectTransform rect)
        {
            if (!Visible(rect)) return false;
            if (rect.GetComponent<Selectable>()) return true;
            var label = rect.GetComponent<TMP_Text>();
            if (label) return !string.IsNullOrWhiteSpace(label.text);
            // Panels and containers that hold text (cards, hint box, info box, gauge rows, the hotbar); plain bars and
            // tracks without text may sit under their value labels.
            return rect.GetComponentInChildren<TMP_Text>() != null;
        }

        private static void Check(RectTransform root, string state, List<string> failures)
        {
            Rect screen = root.rect;
            foreach (var label in root.GetComponentsInChildren<TMP_Text>())
            {
                if (!Visible(label.rectTransform) || string.IsNullOrWhiteSpace(label.text)) continue;
                label.ForceMeshUpdate();
                if (label.isTextOverflowing || label.isTextTruncated)
                    failures.Add($"{state}: \"{Short(label.text)}\" ({Path(label.transform)}) is cut");
            }
            foreach (var rect in root.GetComponentsInChildren<RectTransform>())
            {
                // Scrolling text inside a mask (credits crawl) leaves its window on purpose.
                if (rect == root || !Visible(rect) || !Block(rect) || rect.GetComponentInParent<RectMask2D>()) continue;
                var b = Bounds(root, rect);
                if (b.xMin < screen.xMin - 1 || b.yMin < screen.yMin - 1 || b.xMax > screen.xMax + 1 || b.yMax > screen.yMax + 1)
                    failures.Add($"{state}: {Path(rect)} leaves the screen ({b})");
            }
            foreach (var parent in root.GetComponentsInChildren<RectTransform>())
            {
                if (!Visible(parent) || parent.childCount < 2) continue;
                var blocks = new List<RectTransform>();
                foreach (Transform child in parent)
                    if (child is RectTransform r && Block(r)) blocks.Add(r);
                for (int i = 0; i < blocks.Count; i++)
                for (int j = i + 1; j < blocks.Count; j++)
                {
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
