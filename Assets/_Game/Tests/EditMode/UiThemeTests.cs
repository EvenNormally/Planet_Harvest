using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The "Feldgerät" look (ENTSCHEIDUNGEN.md #328): every text colour reads on every plate it is used on, plates are
    /// opaque enough to carry text over a bright sky, gauges rebuild their mesh only when the value changes, and
    /// "reduce motion" makes values jump.
    /// </summary>
    public class UiThemeTests
    {
        private static readonly (string name, Color32 colour)[] Plates =
        {
            ("Navy", UiKit.Navy), ("Ink", UiKit.Ink), ("Deep", UiKit.Deep), ("DeepTile", UiKit.DeepTile), ("Slate", UiKit.Slate),
            ("TileActive", UiKit.TileActive), ("TileHover", UiKit.TileHover), ("Well", ScreenKit.Well)
        };

        private static readonly (string name, Color32 colour)[] Inks =
        {
            ("Paper", UiKit.Paper), ("Muted", UiKit.Muted), ("Mint", UiKit.Mint), ("Selection", UiKit.Selection), ("Cyan", UiKit.Cyan),
            ("Orange", UiKit.Orange)
        };

        [Test]
        public void EveryTextColourReadsOnEveryPlateOverSkyAndOverRock()
        {
            var problems = new List<string>();
            foreach (var backdrop in new[] { Color.white, new Color(.08f, .07f, .1f) })
            foreach (var plate in Plates)
            {
                Color ground = UiText.Over(plate.colour, backdrop);
                foreach (var ink in Inks)
                {
                    float contrast = UiText.Contrast(ink.colour, ground);
                    if (contrast < 4.5f) problems.Add($"{ink.name} on {plate.name} over {(backdrop == Color.white ? "sky" : "rock")}: {contrast:F2}");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void TheFaultColourReadsOnTheDarkPlatesAndDarkTextOnTheBrightOnes()
        {
            foreach (var plate in new[] { UiKit.Navy, UiKit.Ink, UiKit.Deep, UiKit.DeepTile, ScreenKit.Well })
                Assert.GreaterOrEqual(UiText.Contrast(UiKit.Pink, UiText.Over(plate, Color.white)), 4.5f, "fault red on " + plate);
            foreach (var bright in new[] { UiKit.Selection, UiKit.Orange, UiKit.Mint, UiKit.Cyan, UiKit.Paper })
                Assert.GreaterOrEqual(UiText.Contrast(UiKit.OnBright, bright), 4.5f, "dark text on " + bright);
        }

        [Test]
        public void PlatesCarryTextOverABrightSky()
        {
            foreach (var plate in Plates) Assert.GreaterOrEqual(plate.colour.a / 255f, .9f, plate.name + " is at least 90 % opaque");
        }

        [Test]
        public void TheRichTextTagsAreTheKitColours()
        {
            StringAssert.Contains(ColorUtility.ToHtmlStringRGB(UiKit.Mint), UiKit.GoodTag);
            StringAssert.Contains(ColorUtility.ToHtmlStringRGB(UiKit.Pink), UiKit.BadTag);
            StringAssert.Contains(ColorUtility.ToHtmlStringRGB(UiKit.Selection), UiKit.WarnTag);
            StringAssert.Contains(ColorUtility.ToHtmlStringRGB(UiKit.Muted), UiKit.MutedTag);
        }

        [Test]
        public void AGaugeRebuildsItsMeshOnlyWhenItsValueChanges()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var host = (RectTransform)canvas.transform;
                var ring = UiGauges.Ring(host, "Ring", 0, 0, 40, UiKit.Orange);
                var stack = UiGauges.Stack(host, "Stapel", 0, 50, 200, 8);
                ring.Snap(.5f);
                stack.SetPart(0, .25f, UiKit.Orange);
                stack.SetPart(1, .25f, UiKit.Cyan);
                stack.TrimParts(2);
                Canvas.ForceUpdateCanvases();
                int ringBuilds = ring.Shape.Rebuilds, stackBuilds = stack.Rebuilds;
                Assert.Greater(ringBuilds, 0, "The ring was drawn.");

                ring.Snap(.5f);
                ring.Shape.Value = .5f;
                stack.SetPart(0, .25f, UiKit.Orange);
                stack.SetPart(1, .25f, UiKit.Cyan);
                stack.TrimParts(2);
                Canvas.ForceUpdateCanvases();
                Assert.AreEqual(ringBuilds, ring.Shape.Rebuilds, "Same value: no rebuild.");
                Assert.AreEqual(stackBuilds, stack.Rebuilds, "Same parts: no rebuild.");

                ring.Snap(.75f);
                stack.SetPart(1, .4f, UiKit.Cyan);
                Canvas.ForceUpdateCanvases();
                Assert.AreEqual(ringBuilds + 1, ring.Shape.Rebuilds);
                Assert.AreEqual(stackBuilds + 1, stack.Rebuilds);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void ValuesGlideWithoutOvershootAndJumpWithReducedMotion()
        {
            bool before = UiMotion.Reduced;
            try
            {
                UiMotion.Reduced = false;
                float shown = 0;
                for (int i = 0; i < 200; i++)
                {
                    float next = UiMotion.Approach(shown, 1, 1f / 60);
                    Assert.GreaterOrEqual(next, shown, "never back");
                    Assert.LessOrEqual(next, 1.0001f, "never past the target");
                    shown = next;
                }
                Assert.AreEqual(1, shown, .001f, "arrives");
                Assert.Less(UiMotion.Approach(0, 1, 1f / 60), .5f, "one frame is a step, not a jump");
                UiMotion.Reduced = true;
                Assert.AreEqual(1, UiMotion.Approach(0, 1, 1f / 60), "reduced motion: at once");
            }
            finally
            {
                UiMotion.Reduced = before;
            }
        }
    }
}
