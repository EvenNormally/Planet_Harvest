using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Localization completeness, readable contrast and no hard-coded wording in the UI code.</summary>
    public class UiTextTests
    {
        private GameLanguage previous;

        [SetUp] public void German() { previous = Localization.Language; Localization.Language = GameLanguage.German; }
        [TearDown] public void Restore() => Localization.Language = previous;

        [TestCase(GameLanguage.German, 1, "1 Drohne unterwegs")]
        [TestCase(GameLanguage.German, 3, "3 Drohnen unterwegs")]
        [TestCase(GameLanguage.English, 1, "1 drone in flight")]
        [TestCase(GameLanguage.English, 3, "3 drones in flight")]
        public void FlightCountMatchesTheStatusSentence(GameLanguage language, int count, string expected)
        {
            Localization.Language = language;
            var status = new SheetStatus(SheetTone.Good, "sheet.sender.away", SheetFix.None, count, 10);
            StringAssert.StartsWith(expected, DeviceText.Status(status));
            var collector = new SheetStatus(SheetTone.Good, "sheet.collector.flying", SheetFix.None, count, 1);
            StringAssert.StartsWith(expected, DeviceText.Status(collector));
            StringAssert.EndsWith(language == GameLanguage.German ? "Kisten gewählt: 1" : "Boxes selected: 1", DeviceText.Status(collector));
        }

        [Test]
        public void EveryKeyHasGermanAndEnglishWithMatchingPlaceholders()
        {
            var placeholder = new Regex(@"\{(\d+)");
            foreach (var entry in Localization.All)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.Value.de), $"{entry.Key}: German missing");
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.Value.en), $"{entry.Key}: English missing");
                var de = new HashSet<string>();
                foreach (Match m in placeholder.Matches(entry.Value.de)) de.Add(m.Groups[1].Value);
                var en = new HashSet<string>();
                foreach (Match m in placeholder.Matches(entry.Value.en)) en.Add(m.Groups[1].Value);
                CollectionAssert.AreEquivalent(de, en, $"{entry.Key}: placeholders differ");
                Assert.AreEqual(entry.Value.de.Split('[').Length, entry.Value.en.Split('[').Length, $"{entry.Key}: key chips differ");
                StringAssert.DoesNotContain("…", entry.Value.de + entry.Value.en, $"{entry.Key}: the UI font has no ellipsis glyph");
            }
        }

        [Test]
        public void EveryDataTextHasAnEnglishTranslation()
        {
            var missing = new List<string>();
            void Need(string german) { if (!string.IsNullOrEmpty(german) && !Localization.HasData(german)) missing.Add(german); }
            foreach (MaterialId id in System.Enum.GetValues(typeof(MaterialId))) Need(id.GermanName());
            var contracts = AssetDatabase.LoadAssetAtPath<Progression.ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset");
            var program = contracts.CreateProgram();
            foreach (var contract in program.Contracts) { Need(contract.AuthoredTitle); Need(contract.AuthoredAct); }
            foreach (var material in program.Materials) Need(material.Name);
            for (int i = 0; i < MiningTools.Count; i++) { Need(MiningTools.Spec((MiningTool)i).Name); Need(MiningTools.Spec((MiningTool)i).Description); }
            for (int i = 0; i < Vehicles.VehicleBay.Count; i++)
            {
                Need(Vehicles.VehicleBay.Spec((Vehicles.VehicleKind)i).Name);
                Need(Vehicles.VehicleBay.Spec((Vehicles.VehicleKind)i).Description);
            }
            var upgrades = AssetDatabase.LoadAssetAtPath<ToolUpgradeSet>("Assets/_Game/ScriptableObjects/ToolUpgrades.asset").CreateCatalog();
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++) Need(upgrades.Name((UpgradeAxis)i));
            Assert.IsEmpty(missing, "No English for: " + string.Join(", ", missing));
            Localization.Language = GameLanguage.English;
            Assert.AreEqual("Iron ore", MaterialId.IronOre.Name());
            Assert.AreEqual("Landing contract", program.Contracts[0].Title);
        }

        [Test]
        public void TextColoursReachWcagAaOnTheirPanels()
        {
            // Worst case: the translucent panel over a bright sky (white).
            Color sky = Color.white;
            var pairs = new (string name, Color text, Color panel)[]
            {
                ("Text auf Navy", UiKit.Paper, UiText.Over(UiKit.Navy, sky)),
                ("Nebentext auf Navy", UiKit.Muted, UiText.Over(UiKit.Navy, sky)),
                ("Mint auf Navy", UiKit.Mint, UiText.Over(UiKit.Navy, sky)),
                ("Text auf Ink", UiKit.Paper, UiText.Over(UiKit.Ink, sky)),
                ("Nebentext auf Ink", UiKit.Muted, UiText.Over(UiKit.Ink, sky)),
                ("Buttontext auf Slate", UiKit.Paper, UiText.Over(UiKit.Slate, sky)),
                ("Dunkel auf Gelb", new Color32(28, 33, 64, 255), UiText.Over(UiKit.Selection, sky)),
            };
            foreach (var (name, text, panel) in pairs)
                Assert.GreaterOrEqual(UiText.Contrast(text, panel), 4.5f, $"{name}: {UiText.Contrast(text, panel):F2} : 1");
            Assert.GreaterOrEqual(UiKit.Navy.a / 255f, .9f, "Panels at least 90 % opaque");
        }

        [Test]
        public void UiCodeHasNoHardCodedWording()
        {
            // Literals assigned to visible text must come from Localization; numbers, units and symbols are fine.
            var literal = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
            var visible = new Regex(@"\.text\s*\+?=|Notify\(|Show\(|\.Set\(");
            var allowed = new HashSet<string> { "m", "m³", "Cr", "h", "min", "s", "FPS", "b", "color", "size", "mark", "padding" };
            var problems = new List<string>();
            foreach (var path in Directory.GetFiles("Assets/_Game/UI", "*.cs"))
            {
                if (Path.GetFileName(path).StartsWith("Localization")) continue;
                var lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!visible.IsMatch(lines[i])) continue;
                    foreach (Match m in literal.Matches(lines[i]))
                    {
                        string raw = m.Groups[1].Value;
                        // Localization keys ("bank.tools", "compass.") are the right way.
                        if (Regex.IsMatch(raw, @"^[a-z]+(\.[A-Za-z0-9]*)+$")) continue;
                        // Interpolation code and rich-text tags are not wording; fragments between inner quotes may
                        // start or end inside a {...} hole.
                        string text = Regex.Replace(raw, @"^[^{]*\}", " ");
                        text = Regex.Replace(text, @"\{[^}]*(\}|$)|<[^>]*>|\\n", " ");
                        foreach (Match word in Regex.Matches(text, @"[A-Za-zÄÖÜäöüß]{2,}"))
                            if (!allowed.Contains(word.Value)) { problems.Add($"{Path.GetFileName(path)}:{i + 1} \"{m.Groups[1].Value}\""); break; }
                    }
                }
            }
            Assert.IsEmpty(problems, "Hard-coded UI text:\n" + string.Join("\n", problems));
        }

        [Test]
        public void KeyChipsMarkEveryBracketedKey()
        {
            string chips = UiText.Keys("[E] Laden  [Esc] Zurück");
            StringAssert.Contains("<mark", chips);
            StringAssert.Contains("<b>E</b>", chips);
            StringAssert.Contains("<b>Esc</b>", chips);
            StringAssert.DoesNotContain("[", chips);
        }

        [Test]
        public void LargeNumbersAreGroupedFromFiveDigitsOn()
        {
            Assert.AreEqual("0", Localization.Number(0));
            Assert.AreEqual("9999", Localization.Number(9999), "four digits stay together, as a year does");
            Assert.AreEqual("10\u00A0000", Localization.Number(10000));
            Assert.AreEqual("2\u00A0209\u00A0354", Localization.Number(2209354));
            Assert.AreEqual("-1\u00A0875\u00A0000", Localization.Number(-1875000));
        }

        [Test]
        public void TheUpgradeRoomFooterNamesOnlyTheKeysOfTheDesksInReach()
        {
            // Every purchase needs its own desk in reach: at the vehicle and machine desks no number key buys anything.
            int Bit(Station.StationDesk desk) => 1 << (int)desk;
            InputHints.Use(InputScheme.KeyboardMouse);
            string back = Localization.Format("bank.keyBack", "[" + InputHints.Raw(GuideKey.Pause) + "]"),
                stage = Localization.Text("bank.keyStage"), pack = Localization.Text("bank.keyPack");
            Assert.AreEqual(back, BankMenu.Footer(Bit(Station.StationDesk.Vehicles) | Bit(Station.StationDesk.Machines) | Bit(Station.StationDesk.Beam)));
            // The tool wall has no window and so no keys in it (#524): its tools are bought at their mounts.
            Assert.AreEqual(back, BankMenu.Footer(Bit(Station.StationDesk.Tools)));
            string atStages = BankMenu.Footer(Bit(Station.StationDesk.ToolStages));
            StringAssert.StartsWith(stage, atStages);
            StringAssert.EndsWith(back, atStages);
            StringAssert.DoesNotContain(pack, atStages);
            string between = BankMenu.Footer(Bit(Station.StationDesk.ToolStages) | Bit(Station.StationDesk.Pack) | Bit(Station.StationDesk.Vehicles));
            StringAssert.Contains(stage, between);
            StringAssert.Contains(pack, between);
            StringAssert.EndsWith(back, between);

            // A gamepad has no number keys: the footer names the button that buys the focused card, and its own way back.
            InputHints.Use(InputScheme.Gamepad);
            try
            {
                string pad = BankMenu.Footer(Bit(Station.StationDesk.ToolStages) | Bit(Station.StationDesk.Pack));
                StringAssert.DoesNotContain(stage, pad);
                StringAssert.DoesNotContain(pack, pad);
                StringAssert.DoesNotContain(back, pad);
                StringAssert.Contains(Localization.Text("bank.buy"), pad);
                StringAssert.Contains(InputHints.Raw(GuideKey.Pause), pad);
            }
            finally
            {
                InputHints.Use(InputScheme.KeyboardMouse);
            }
        }
    }
}
