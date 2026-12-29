using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The HUD stays small (ENTSCHEIDUNGEN.md #329): at rest (with the look line) its plates cover at most 9 % of a 16:9
    /// screen, with the next step and the aim card at most 14 %, at 100 % UI scale. Measured as the union of everything
    /// opaque the HUD draws (plates, tiles, key caps; not the glyphs of the texts), so stacking plates does not cheat the
    /// number. See-through plates (alpha below .35: empty hotbar frames, the quiet look line) do not count.
    /// </summary>
    public class HudCoveragePlayTests
    {
        private const int GridX = 320, GridY = 180;
        public const float RestLimit = .09f, BusyLimit = .14f;

        [UnityTest]
        public IEnumerator TheHudCoversLittleOfTheScreen()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            // At rest: the find feed and the messages of the first seconds are gone.
            yield return new WaitForSeconds(OreList.Seconds + 1.5f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var hud = mining.GetComponent<EarthHud>();
            var root = hud.CanvasRoot;
            var canvas = root.GetComponent<Canvas>();
            var scaler = root.GetComponent<CanvasScaler>();
            try
            {
                // The HUD stops following the game, so the parts shown here stay while they fade in.
                hud.enabled = false;
                scaler.enabled = false;
                canvas.renderMode = RenderMode.WorldSpace;
                root.position = new Vector3(0, -5000, 0);
                root.localScale = Vector3.one;
                foreach (var size in new[] { new Vector2(1280, 720), new Vector2(1920, 1080) })
                {
                    // 100 % UI scale: the layout is always 720 high, a bigger screen only draws it sharper.
                    root.sizeDelta = new Vector2(size.x * 720 / size.y, 720);
                    // At rest the look line stands there: the player nearly always looks at some ground.
                    hud.TipCard.gameObject.SetActive(false);
                    hud.Aim.Hide();
                    hud.Look.Show(MaterialId.Stone, MaterialId.Stone.Name(), Localization.Format("guide.hardness", 1), null);
                    yield return new WaitForSecondsRealtime(UiMotion.FadeSeconds * 2);
                    yield return null;
                    Assert.AreEqual(1, hud.Look.GetComponent<CanvasGroup>().alpha, .001f, "The look line is measured in full.");
                    Canvas.ForceUpdateCanvases();
                    float rest = Covered(root, hud.HudRoot);
                    Assert.Greater(rest, .01f, "The HUD is there.");
                    Assert.LessOrEqual(rest, RestLimit, $"HUD at rest at {size.x}×{size.y}: {rest:P1}");

                    // The aim card takes the place of the look line.
                    hud.Look.Hide();
                    hud.TipCard.gameObject.SetActive(true);
                    // The longest step of the tutorial, with its chapter heading and the bar of its steps.
                    hud.ShowTip(LongestTip(), TutorialText.Heading(Progression.TutorialChapter.Beams), .4f);
                    hud.Aim.Show("Pufferlager", Localization.Format("device.level", 2, 3), Localization.Text("guide.spot.terminalInfo"), UiKit.Mint, false,
                        .6f, "E", Localization.Text("guide.open"), true);
                    yield return new WaitForSecondsRealtime(UiMotion.FadeSeconds * 2);
                    yield return null;
                    Assert.IsFalse(hud.Look.gameObject.activeSelf, "The look line has faded out.");
                    Canvas.ForceUpdateCanvases();
                    float busy = Covered(root, hud.HudRoot);
                    Assert.Greater(busy, rest, "Tip and aim card add to the area.");
                    Assert.LessOrEqual(busy, BusyLimit, $"HUD with next step and aim card at {size.x}×{size.y}: {busy:P1}");
                    Debug.Log($"HUD coverage {size.x}×{size.y}: rest {rest:P1}, with tip and aim card {busy:P1}");
                }
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                scaler.enabled = true;
                hud.enabled = true;
            }
        }

        /// <summary>The longest text the next-step card can show in the current language, filled like the layout test fills it.</summary>
        private static string LongestTip()
        {
            string longest = string.Empty;
            foreach (var entry in Localization.All)
            {
                if (!entry.Key.StartsWith("tip.")) continue;
                string text = string.Format(Localization.Text(entry.Key), 99, 99, 99);
                if (text.Length > longest.Length) longest = text;
            }
            return longest;
        }

        /// <summary>Share of the canvas covered by opaque HUD graphics (union on a coarse grid).</summary>
        private static float Covered(RectTransform canvas, RectTransform hud)
        {
            var grid = new bool[GridX * GridY];
            Rect screen = canvas.rect;
            var corners = new Vector3[4];
            foreach (var graphic in hud.GetComponentsInChildren<Graphic>())
            {
                if (!graphic.isActiveAndEnabled || graphic is TMPro.TMP_Text || graphic.color.a < .35f) continue;
                bool hidden = false;
                foreach (var group in graphic.GetComponentsInParent<CanvasGroup>()) if (group.alpha < .35f) hidden = true;
                if (hidden) continue;
                graphic.rectTransform.GetWorldCorners(corners);
                Vector2 min = canvas.InverseTransformPoint(corners[0]), max = canvas.InverseTransformPoint(corners[2]);
                int x0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(min.x, max.x) - screen.xMin) / screen.width * GridX), 0, GridX);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(min.x, max.x) - screen.xMin) / screen.width * GridX), 0, GridX);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(min.y, max.y) - screen.yMin) / screen.height * GridY), 0, GridY);
                int y1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(min.y, max.y) - screen.yMin) / screen.height * GridY), 0, GridY);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) grid[y * GridX + x] = true;
            }
            int covered = 0;
            foreach (bool cell in grid) if (cell) covered++;
            return covered / (float)grid.Length;
        }
    }
}
