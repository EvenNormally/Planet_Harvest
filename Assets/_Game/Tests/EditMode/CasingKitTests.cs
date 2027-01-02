using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The "Gehäuse" look of menus and device windows (ENTSCHEIDUNGEN.md #594 ff.): what stands on paint, glass and rubber
    /// reads there, instruments rebuild their mesh only when the value changes, and Esc closes an open list before the
    /// page, and the page before the window (#598).
    /// </summary>
    public class CasingKitTests
    {
        private static readonly (string name, Color32 colour)[] Dark =
        {
            ("Glass", CasingKit.Glass), ("GlassTile", CasingKit.GlassTile), ("Rubber", CasingKit.Rubber), ("Slot", CasingKit.Slot)
        };

        private static readonly (string name, Color32 colour)[] Signals =
        {
            ("Cream", CasingKit.Cream), ("Dim", CasingKit.Dim), ("Readout", CasingKit.Readout), ("Primary", CasingKit.Primary),
            ("LampOk", CasingKit.LampOk), ("LampWarn", CasingKit.LampWarn), ("LampFault", CasingKit.LampFault)
        };

        private GameObject canvas;

        [SetUp]
        public void Open()
        {
            CasingBack.Clear();
            canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1280, 720);
        }

        [TearDown]
        public void Close()
        {
            CasingBack.Clear();
            Object.DestroyImmediate(canvas);
        }

        private CasingWindow Window(string name, float w, float h)
        {
            var card = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            card.SetParent(canvas.transform, false);
            card.sizeDelta = new Vector2(w, h);
            return CasingFrame.Dress(card, name, () => { }, true);
        }

        [Test]
        public void OnlyCreamStandsOnThePaintAndEverySignalReadsOnGlassAndRubber()
        {
            var problems = new List<string>();
            // #599: paint carries the cream text only.
            foreach (var paint in new[] { CasingKit.Lacquer, CasingKit.LacquerShade })
            {
                float contrast = UiText.Contrast(CasingKit.Cream, paint);
                if (contrast < 4.5f) problems.Add($"Cream on paint {paint}: {contrast:F2}");
            }
            foreach (var ground in Dark)
            foreach (var ink in Signals)
            {
                float contrast = UiText.Contrast(ink.colour, ground.colour);
                if (contrast < 4.5f) problems.Add($"{ink.name} on {ground.name}: {contrast:F2}");
            }
            float primary = UiText.Contrast(CasingKit.OnPrimary, CasingKit.Primary);
            if (primary < 4.5f) problems.Add($"OnPrimary on Primary: {primary:F2}");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void SurfacesAreOpaque()
        {
            foreach (var colour in new[] { CasingKit.Lacquer, CasingKit.LacquerShade, CasingKit.Rubber, CasingKit.Glass, CasingKit.GlassTile, CasingKit.Slot,
                         CasingKit.Primary })
                Assert.AreEqual(255, colour.a, "A surface of a window hides the world behind it (#334): " + colour);
        }

        [Test]
        public void TheSignalColoursAreThoseOfTheHud()
        {
            // Icons and lamps speak one language in the HUD and in the windows.
            Assert.AreEqual(UiKit.Paper, CasingKit.Cream);
            Assert.AreEqual(UiKit.Muted, CasingKit.Dim);
            Assert.AreEqual(UiKit.Cyan, CasingKit.Readout);
            Assert.AreEqual(UiKit.Mint, CasingKit.LampOk);
            Assert.AreEqual(UiKit.Selection, CasingKit.LampWarn);
            Assert.AreEqual(UiKit.Pink, CasingKit.LampFault);
        }

        [Test]
        public void AnInstrumentRebuildsItsMeshOnlyWhenItsValueChanges()
        {
            var host = (RectTransform)canvas.transform;
            var bar = CasingGauges.Bar(host, "Balken", 0, 0, 200, 12, 8, CasingKit.Readout);
            var scale = CasingGauges.Scale(host, "Skala", 0, 20, 26, 110);
            var path = CasingGauges.Path(host, "Weg", 0, 140, 200, 40, CasingKit.Readout, true);
            path.Shape.SetPoint(0, 0, .5f);
            path.Shape.SetPoint(1, 1, .5f);
            bar.Snap(.5f);
            scale.Snap(.25f);
            Canvas.ForceUpdateCanvases();
            int barBuilds = bar.Shape.Rebuilds, scaleBuilds = scale.Shape.Rebuilds, pathBuilds = path.Shape.Rebuilds;
            Assert.Greater(barBuilds, 0, "The bar was drawn.");

            bar.Snap(.5f);
            bar.Set(.5f);
            scale.Snap(.25f);
            path.Shape.SetPoint(0, 0, .5f);
            path.Shape.SetPoint(1, 1, .5f);
            path.Shape.TrimPoints(2);
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(barBuilds, bar.Shape.Rebuilds, "Same value: no rebuild.");
            Assert.AreEqual(scaleBuilds, scale.Shape.Rebuilds, "Same value: no rebuild.");
            Assert.AreEqual(pathBuilds, path.Shape.Rebuilds, "Same points: no rebuild.");

            bar.Snap(.75f);
            path.Shape.SetPoint(1, 1, .8f);
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(barBuilds + 1, bar.Shape.Rebuilds);
            Assert.AreEqual(pathBuilds + 1, path.Shape.Rebuilds);
        }

        [Test]
        public void ADialKeepsItsNeedleInsideItsRectangle()
        {
            var host = (RectTransform)canvas.transform;
            foreach (float sweep in new[] { 180f, 240f, 300f })
            {
                var dial = CasingGauges.Dial(host, "Zeiger " + sweep, 0, 0, 220, 190, 11, sweep);
                dial.Shape.DialGeometry(out Vector2 centre, out float radius);
                Rect rect = dial.Shape.rectTransform.rect;
                Assert.GreaterOrEqual(centre.x - radius, rect.xMin - .5f, $"{sweep}°: left");
                Assert.LessOrEqual(centre.x + radius, rect.xMax + .5f, $"{sweep}°: right");
                Assert.LessOrEqual(centre.y + radius, rect.yMax + .5f, $"{sweep}°: top");
                float below = Mathf.Max(0, -Mathf.Cos(sweep * .5f * Mathf.Deg2Rad)) * radius;
                Assert.GreaterOrEqual(centre.y - below, rect.yMin - .5f, $"{sweep}°: bottom");
            }
        }

        [Test]
        public void AListShowsItsOptionsAndAChoiceClosesIt()
        {
            var window = Window("Fenster", 440, 520);
            string[] options = { "Bei voller Ladung", "Ab halber Ladung", "Nur von Hand" };
            int chosen = 0, calls = 0;
            var dropdown = CasingControls.Dropdown(window.Main, "Start", 0, 0, 300, CasingKit.Row, "Start");
            dropdown.Bind(() => options.Length, i => options[i], () => chosen, i => { chosen = i; calls++; });
            Assert.AreEqual(options[0], dropdown.Shown, "The row shows what is chosen.");
            Assert.IsFalse(dropdown.IsOpen);

            dropdown.Open();
            Assert.IsTrue(dropdown.IsOpen, "A click opens the list.");
            Assert.AreEqual(1, CasingBack.Count, "The open list is what Esc closes.");
            for (int i = 0; i < options.Length; i++)
                Assert.IsNotNull(window.Card.Find(CasingDropdown.ListName + "/" + CasingDropdown.OptionName + i), "Every option is on the list: " + i);

            dropdown.Pick(2);
            Assert.IsFalse(dropdown.IsOpen, "A choice closes the list.");
            Assert.AreEqual(2, chosen);
            Assert.AreEqual(1, calls, "One choice, one request.");
            Assert.AreEqual(options[2], dropdown.Shown);
            Assert.AreEqual(0, CasingBack.Count);
        }

        [Test]
        public void ChoosingADepthKeepsTheLiveReadout()
        {
            var window = Window("Fenster", 440, 520);
            var row = CasingControls.Dropdown(window.Main, "Ziel", 0, 0, 300, CasingKit.Row, "Tiefe");
            int chosen = 0;
            row.Bind(() => 2, i => i == 0 ? "8 m" : "16 m", () => chosen, i =>
            {
                chosen = i;
                row.Write("3 / 16 m");
            }, showOption: false);
            row.Open();
            row.Pick(1);
            Assert.AreEqual(1, chosen);
            Assert.AreEqual("3 / 16 m", row.Shown);
            Assert.IsFalse(row.IsOpen);
        }

        [Test]
        public void BackClosesTheListThenThePageAndOnlyThenTheWindow()
        {
            var window = Window("Fenster", 440, 520);
            var dropdown = CasingControls.Dropdown(window.Main, "Start", 0, 0, 300, CasingKit.Row, "Start");
            dropdown.Bind(() => 2, i => i.ToString(), () => 0, _ => { });
            var pick = new CasingPick(window);
            int applied = 0;
            pick.Open("Material", 6, i => i.ToString(), null, i => i == 1, (_, _) => applied++);
            Assert.IsTrue(pick.IsOpen);
            Assert.IsFalse(window.Main.gameObject.activeSelf, "The page takes the place of the body.");
            dropdown.Open();
            Assert.AreEqual(2, CasingBack.Count);

            Assert.IsTrue(CasingBack.Handle(), "First Esc: the list.");
            Assert.IsFalse(dropdown.IsOpen);
            Assert.IsTrue(pick.IsOpen, "The page is still there.");

            Assert.IsTrue(CasingBack.Handle(), "Second Esc: the page.");
            Assert.IsFalse(pick.IsOpen);
            Assert.IsTrue(window.Main.gameObject.activeSelf, "Back at the body of the window.");
            Assert.AreEqual(0, applied, "Leaving a page applies nothing.");

            Assert.IsFalse(CasingBack.Handle(), "Third Esc belongs to the window.");
        }

        [Test]
        public void LongPickPagesKeepTheSideControlsWithinReach()
        {
            var window = Window("Fenster", 440, 520);
            var pick = new CasingPick(window);
            foreach (bool one in new[] { false, true })
            {
                pick.Open("Material", 14, i => i.ToString(), null, _ => false, (_, _) => { }, one);
                var first = pick.First.GetComponent<UnityEngine.UI.Button>();
                Assert.AreEqual(one ? CasingPick.BackName : CasingPick.CancelName, first.navigation.selectOnLeft.name);
                Assert.IsInstanceOf<UnityEngine.UI.Scrollbar>(first.navigation.selectOnRight);
                Assert.AreEqual(CasingPick.RowName + 1, first.navigation.selectOnDown.name);
                pick.Close();
            }
        }

        [Test]
        public void APageAppliesSeveralChoicesAtOnceAndASingleChoiceWithItsClick()
        {
            var window = Window("Fenster", 440, 520);
            var pick = new CasingPick(window);
            int applied = 0;
            bool[] result = null;
            pick.Open("Material", 6, i => i.ToString(), null, i => i == 1, (states, count) => { applied++; result = (bool[])states.Clone(); });
            Assert.AreEqual(1, pick.Chosen);
            pick.Press(3);
            pick.Press(4);
            pick.Press(1);
            Assert.AreEqual(2, pick.Chosen);
            Assert.AreEqual(0, applied, "Nothing is sent before 'apply' (a guest sends one request).");
            pick.Finish();
            Assert.AreEqual(1, applied);
            Assert.IsFalse(pick.IsOpen);
            Assert.IsFalse(result[1]);
            Assert.IsTrue(result[3] && result[4]);

            pick.Open("Empfänger", 3, i => i.ToString(), null, i => i == 0, (states, count) => { applied++; result = (bool[])states.Clone(); }, true);
            pick.Press(2);
            Assert.AreEqual(2, applied, "One choice: the click applies.");
            Assert.IsFalse(pick.IsOpen);
            Assert.IsTrue(result[2]);
            Assert.IsFalse(result[0]);
            Assert.AreEqual(0, CasingBack.Count);
        }

        [Test]
        public void AWindowFollowsItsSize()
        {
            var window = Window("Fenster", 440, 520);
            Vector2 small = window.BodySize;
            window.Resize(new Vector2(600, 460));
            Assert.AreEqual(new Vector2(600, 460), window.Size);
            Assert.AreEqual(small.x + 160, window.BodySize.x, .01f);
            Assert.AreEqual(small.y - 60, window.BodySize.y, .01f);
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(window.BodySize.x, window.Body.rect.width, .5f, "The body is what is left inside the edge.");
            Assert.AreEqual(window.BodySize.y, window.Body.rect.height, .5f);
        }

        /// <summary>Layout pixels from the top left corner, as the windows are written; y points down here.</summary>
        private static Rect At(float x, float y, float w, float h) => new Rect(x, -y - h, w, h);

        /// <summary>The pause menu: one wide key, then rows of two keys whose seams do not line up (#602).</summary>
        private static readonly Rect[] PauseRows =
        {
            At(0, 0, 468, 44),                             // 0 continue
            At(0, 54, 178, 44), At(188, 54, 280, 44),      // 1 save, 2 load
            At(0, 108, 228, 44), At(238, 108, 230, 44),    // 3 settings, 4 guide
            At(0, 162, 468, 44),                           // 5 crew
            At(0, 216, 278, 44), At(288, 216, 180, 44)     // 6 title, 7 quit
        };

        [Test]
        public void UpAndDownGoRowByRowAndSkipNone()
        {
            int from = 0;
            int[] rows = { 0, 1, 2, 3, 3 };
            for (int step = 1; step < rows.Length; step++)
            {
                from = CasingNav.Next(PauseRows, PauseRows.Length, from, CasingNav.Down);
                Assert.GreaterOrEqual(from, 0);
                Assert.AreEqual(-54f * step, PauseRows[from].yMax, .01f, $"step {step} lands in the next row");
            }
            Assert.AreEqual(-1, CasingNav.Next(PauseRows, PauseRows.Length, 6, CasingNav.Down), "nothing below the last row");
            Assert.AreEqual(-1, CasingNav.Next(PauseRows, PauseRows.Length, 0, CasingNav.Up));
            Assert.AreEqual(0, CasingNav.Next(PauseRows, PauseRows.Length, 1, CasingNav.Up));
            Assert.AreEqual(0, CasingNav.Next(PauseRows, PauseRows.Length, 2, CasingNav.Up));
        }

        [Test]
        public void LeftAndRightStayInTheRow()
        {
            Assert.AreEqual(2, CasingNav.Next(PauseRows, PauseRows.Length, 1, CasingNav.Right));
            Assert.AreEqual(1, CasingNav.Next(PauseRows, PauseRows.Length, 2, CasingNav.Left));
            Assert.AreEqual(-1, CasingNav.Next(PauseRows, PauseRows.Length, 2, CasingNav.Right), "the row ends, no jump to another row");
            Assert.AreEqual(-1, CasingNav.Next(PauseRows, PauseRows.Length, 0, CasingNav.Right));
            Assert.AreEqual(-1, CasingNav.Next(PauseRows, PauseRows.Length, 5, CasingNav.Left));
        }

        // The tall bank bench can overlap several rows of offers. Unity reports the controls in no fixed order.
        [Test]
        public void ScrollingAnOfferListPastTheBenchCannotSkipARow()
        {
            const int count = 10;
            var rects = new Rect[count + 3];
            rects[count] = At(361, 16, 6, 400);
            rects[count + 1] = At(404, 266, 248, 184);
            rects[count + 2] = At(727, 392, 138, 38);
            Assert.AreEqual(count + 2, CasingNav.Next(rects, rects.Length, count + 1, CasingNav.Right));
            Assert.AreEqual(count + 1, CasingNav.Next(rects, rects.Length, count + 2, CasingNav.Left));
            for (int step = -1; step <= 1; step += 2)
            for (int offset = 0; offset < 70; offset++)
            {
                for (int row = 0; row < count; row++)
                    rects[row] = At(12, 12 + (step > 0 ? row : count - row - 1) * 70 - offset, 344, 64);
                for (int row = 1; row < count - 1; row++)
                {
                    Assert.AreEqual(row + step, CasingNav.Next(rects, rects.Length, row, CasingNav.Down), $"down at {row}, scroll {offset}");
                    Assert.AreEqual(row - step, CasingNav.Next(rects, rects.Length, row, CasingNav.Up), $"up at {row}, scroll {offset}");
                }
            }
        }

        [Test]
        public void DownTakesTheControlBelowTheMiddle()
        {
            // The middle of the wide key (234) lies over "load" (188–468), the middle of "save" (89) over "settings".
            Assert.AreEqual(2, CasingNav.Next(PauseRows, PauseRows.Length, 0, CasingNav.Down));
            Assert.AreEqual(3, CasingNav.Next(PauseRows, PauseRows.Length, 1, CasingNav.Down));
            Assert.AreEqual(4, CasingNav.Next(PauseRows, PauseRows.Length, 2, CasingNav.Down));
            // Nothing stands below: the nearest control of the row takes it.
            var apart = new[] { At(0, 0, 100, 40), At(300, 50, 60, 40), At(380, 50, 60, 40) };
            Assert.AreEqual(1, CasingNav.Next(apart, apart.Length, 0, CasingNav.Down));
            Assert.AreEqual(0, CasingNav.Next(apart, apart.Length, 2, CasingNav.Up));
        }

        /// <summary>
        /// A row of a device window: a list, two small keys to its right, and in the next row a list that is switched off
        /// with its two keys. With automatic navigation the second key of such a row could not be reached.
        /// </summary>
        [Test]
        public void EveryControlOfAWindowCanBeReached()
        {
            var layouts = new[]
            {
                PauseRows,
                new[]
                {
                    At(0, 0, 300, 44), At(310, 6, 32, 32), At(350, 6, 32, 32),
                    At(0, 54, 300, 44), At(310, 60, 32, 32), At(350, 60, 32, 32),
                    At(310, 114, 32, 32), At(350, 114, 32, 32),
                    At(0, 170, 120, 48), At(130, 170, 120, 48), At(260, 170, 122, 48)
                },
                // A tall list beside a column of keys, a close key in the corner above.
                new[] { At(400, 0, 34, 34), At(0, 50, 240, 300), At(250, 50, 184, 44), At(250, 104, 184, 44), At(250, 306, 184, 44) }
            };
            foreach (var rects in layouts)
            {
                var seen = new bool[rects.Length];
                var open = new System.Collections.Generic.Queue<int>();
                seen[0] = true;
                open.Enqueue(0);
                while (open.Count > 0)
                {
                    int at = open.Dequeue();
                    for (int direction = 0; direction < 4; direction++)
                    {
                        int next = CasingNav.Next(rects, rects.Length, at, direction);
                        Assert.AreNotEqual(at, next);
                        if (next < 0 || seen[next]) continue;
                        seen[next] = true;
                        open.Enqueue(next);
                    }
                }
                for (int i = 0; i < seen.Length; i++) Assert.IsTrue(seen[i], $"control {i} of {rects.Length} can be reached");
            }
        }
    }
}
