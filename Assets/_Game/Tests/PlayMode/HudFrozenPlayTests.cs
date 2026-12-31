using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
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
    /// The gameplay HUD does not change with the look of the menus (ENTSCHEIDUNGEN.md #594, #595). The test takes a print
    /// of everything the HUD is built from (every graphic with its size, colour, plate, typeface and gauge settings) and
    /// compares it with the print kept in <c>Docs/QA/HUD-Abdruck.txt</c>, written on 30.12.2026 before the first menu was
    /// touched. Texts and positions are left out: they follow the game. A deliberate change to the HUD deletes the file,
    /// runs the test once (it writes the new print and reports that) and checks the file in.
    /// </summary>
    public class HudFrozenPlayTests
    {
        private static string PrintPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/QA/HUD-Abdruck.txt"));

        [UnityTest]
        public IEnumerator TheHudIsBuiltAsItWasBeforeTheMenusChanged()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            // At rest: the find feed and the messages of the first seconds are gone.
            yield return new WaitForSeconds(OreList.Seconds + 1.5f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var hud = mining.GetComponent<EarthHud>();
            Canvas.ForceUpdateCanvases();
            var now = Print(hud.HudRoot);
            Assert.Greater(now.Count, 40, "The HUD is there.");
            if (!File.Exists(PrintPath))
            {
                File.WriteAllLines(PrintPath, now, new UTF8Encoding(false));
                Assert.Inconclusive($"No print was kept; wrote {now.Count} lines to {PrintPath}. Check the file in.");
            }
            var kept = File.ReadAllLines(PrintPath);
            var problems = new List<string>();
            var known = new HashSet<string>(kept);
            var seen = new HashSet<string>(now);
            foreach (string line in now) if (!known.Contains(line) && problems.Count < 24) problems.Add("new or changed: " + line);
            foreach (string line in kept) if (!seen.Contains(line) && problems.Count < 24) problems.Add("gone or changed: " + line);
            Assert.IsEmpty(problems, "The HUD differs from its print:\n" + string.Join("\n", problems));
            Assert.AreEqual(kept.Length, now.Count, "Number of HUD graphics.");
        }

        /// <summary>World signs keep the HUD plate too: they are seen during play.</summary>
        [UnityTest]
        public IEnumerator WorldSignsKeepThePlateOfTheHud()
        {
            var holder = new GameObject("Schildprobe");
            try
            {
                var label = WorldLabel.Create(holder.transform, "Schild", Vector3.zero, new Vector2(2, .5f), TextAlignmentOptions.Center);
                WorldLabel.Write(label, "Probe");
                yield return null;
                Assert.AreSame(UiKit.Font, label.font);
                Assert.AreEqual((Color)UiKit.Paper, label.color);
                var plate = label.transform.Find("Tafel").GetComponent<SpriteRenderer>();
                Assert.AreSame(UiKit.Plate, plate.sprite);
                Assert.AreEqual((Color)UiKit.Navy, plate.color);
                Assert.AreEqual((Color)UiKit.Cyan, label.transform.Find("Zustandskante").GetComponent<SpriteRenderer>().color);
            }
            finally
            {
                Object.Destroy(holder);
            }
        }

        /// <summary>One line per graphic under <paramref name="root"/>, hidden ones included, in the order of the hierarchy.</summary>
        private static List<string> Print(RectTransform root)
        {
            var lines = new List<string>();
            var line = new StringBuilder();
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                if (Follows(graphic.transform, root)) continue;
                line.Clear();
                line.Append(PathOf(graphic.transform, root)).Append(" | ").Append(graphic.GetType().Name);
                Color32 colour = graphic.color;
                line.Append(" | #").Append(colour.r.ToString("X2")).Append(colour.g.ToString("X2")).Append(colour.b.ToString("X2"));
                switch (graphic)
                {
                    case Image image:
                        line.Append(" | ").Append(image.sprite ? image.sprite.name : "-").Append(' ').Append(image.type);
                        if (image.type == Image.Type.Sliced || image.type == Image.Type.Tiled)
                            line.Append(' ').Append(image.pixelsPerUnitMultiplier.ToString("0.##", CultureInfo.InvariantCulture));
                        break;
                    case TMP_Text text:
                        line.Append(" | ").Append(text.font ? text.font.name : "-").Append(' ')
                            .Append(text.fontSize.ToString("0.#", CultureInfo.InvariantCulture)).Append(' ').Append(text.fontStyle).Append(' ')
                            .Append(text.alignment);
                        break;
                    case UiShape shape:
                        Color32 track = shape.Track;
                        line.Append(" | ").Append(shape.Kind).Append(' ').Append(shape.Thickness.ToString("0.#", CultureInfo.InvariantCulture))
                            .Append(' ').Append(shape.Count).Append(" #").Append(track.r.ToString("X2")).Append(track.g.ToString("X2"))
                            .Append(track.b.ToString("X2"));
                        break;
                }
                lines.Add(line.ToString());
            }
            return lines;
        }

        /// <summary>
        /// Parts that come and go with the game (messages, finds, the rows of the key list) are not part of the print: how
        /// many there are depends on what just happened.
        /// </summary>
        private static bool Follows(Transform part, Transform root)
        {
            for (var at = part; at && at != root; at = at.parent)
                if (at.GetComponent<Toaster>() || at.GetComponent<OreList>()) return true;
            return false;
        }

        private static string PathOf(Transform part, Transform root)
        {
            var names = new List<string>();
            for (var at = part; at && at != root; at = at.parent)
            {
                int same = 0, index = 0;
                foreach (Transform sibling in at.parent)
                {
                    if (sibling.name != at.name) continue;
                    if (sibling == at) index = same;
                    same++;
                }
                names.Add(same > 1 ? at.name + "[" + index + "]" : at.name);
            }
            names.Reverse();
            return string.Join("/", names);
        }
    }
}
