using System.Collections.Generic;
using System.Globalization;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>Small button with a symbol on the left and one word beside it, shared by the general parts of the window.</summary>
    internal static class PartTile
    {
        private const float IconSize = 14, IconX = 9, WordX = 27;

        public static (Button button, TextMeshProUGUI label, Image symbol) Make(RectTransform parent, string name, float x, float y, float w, float h,
            Icon icon, UnityEngine.Events.UnityAction action, ButtonVoice voice = ButtonVoice.Click)
        {
            var (button, label) = ScreenKit.Pill(parent, x, y, w, h, 12, action, voice);
            button.name = name;
            var symbol = UiKit.Picture((RectTransform)button.transform, "Symbol", Glyph(icon), IconX, (h - IconSize) * .5f, IconSize, IconSize);
            label.rectTransform.anchoredPosition = new Vector2(WordX, -1);
            label.rectTransform.sizeDelta = new Vector2(w - WordX - 5, h - 2);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            return (button, label, symbol);
        }

        /// <summary>Tile that is only a symbol.</summary>
        public static Button Symbol(RectTransform parent, string name, float x, float y, float size, Icon icon,
            UnityEngine.Events.UnityAction action, ButtonVoice voice = ButtonVoice.Click)
        {
            var (button, _, symbol) = Make(parent, name, x, y, size, size, icon, action, voice);
            symbol.rectTransform.anchoredPosition = new Vector2((size - IconSize) * .5f, -(size - IconSize) * .5f);
            return button;
        }

        /// <summary>Every symbol on a tile in the colour of its word.</summary>
        public static Sprite Glyph(Icon icon) => IconKit.Get(icon, UiKit.Paper);
    }

    /// <summary>
    /// Destinations of a field teleporter: the base and every other field teleporter with its distance as a bar. A game has
    /// at most two field teleporters, so the first two destinations are large tiles; further ones get plain rows.
    /// </summary>
    public sealed class TeleportPanel : DevicePart
    {
        public const string PartName = "Feldziele", RowPrefix = "Feldziel:";
        private const int LargeRows = 2, Rows = 5;
        private const float LargeHeight = 120, LargeStep = 128, RowHeight = 42, RowStep = 48;
        private readonly TeleportRow[] rows = new TeleportRow[Rows];
        private readonly int[] ids = new int[Rows];
        private readonly List<TeleportTarget> targets = new List<TeleportTarget>(Rows);

        protected override string ObjectName => PartName;
        public override GameObject First => rows[0].Button.gameObject;

        protected override void Build(float w, float h)
        {
            for (int i = 0; i < Rows; i++)
            {
                int index = i;
                bool large = i < LargeRows;
                rows[i] = new TeleportRow(root, 2, large ? i * LargeStep : LargeRows * LargeStep + (i - LargeRows) * RowStep, w - 4,
                    large ? LargeHeight : RowHeight, () => Go(index));
            }
        }

        private void Go(int index)
        {
            int id = ids[index];
            if (id == 0 ? mining.TeleportToBase() : mining.TeleportToField(id)) mining.CloseMenu();
            else window.Redraw();
        }

        protected override void Fill()
        {
            targets.Clear();
            TeleportTargets.List(mining.Buildings.Ledger, mining.Sites, mining.Planet.transform.InverseTransformPoint(mining.CrewPosition), targets);
            float home = mining.BasePad ? Vector3.Distance(mining.CrewPosition, mining.BasePad.transform.position) : -1;
            float farthest = Mathf.Max(1, home);
            for (int i = 0; i < targets.Count; i++) if (targets[i].Id != target.Id) farthest = Mathf.Max(farthest, targets[i].Distance);
            Row(0, 0, Localization.Text("device.toBase"), home, farthest, null);
            int used = 1;
            for (int i = 0; i < targets.Count && used < Rows; i++)
            {
                if (targets[i].Id == target.Id) continue;
                Row(used++, targets[i].Id, Localization.Format("teleport.name", targets[i].Number), targets[i].Distance, farthest,
                    targets[i].Usable ? null : targets[i].ReasonKey);
            }
            for (int i = used; i < Rows; i++) rows[i].Button.gameObject.SetActive(false);
        }

        private void Row(int index, int id, string name, float distance, float farthest, string reasonKey)
        {
            ids[index] = id;
            rows[index].Button.name = RowPrefix + (id == 0 ? "basis" : id.ToString(CultureInfo.InvariantCulture));
            rows[index].Fill(GameIcons.Build(id == 0 ? "elevatorBase" : "teleporter"), name, distance, farthest, reasonKey);
        }
    }

    /// <summary>
    /// "So geht's": up to three pictured steps for every device (number, symbol of the action, short sentence); "?" lays it
    /// over the face. The guide texts are numbered lines; what goes beyond three joins the last step.
    /// </summary>
    public sealed class HelpPanel : DevicePart
    {
        public const string PartName = "Anleitung";
        private const int MaxSteps = 3;
        private const float StepHeight = 128, StepGap = 10, NumberSize = 36, SymbolSize = 40, TextX = 118;

        private sealed class Step
        {
            public GameObject Root;
            public Image Symbol;
            public TextMeshProUGUI Text;
        }

        private readonly Step[] steps = new Step[MaxSteps];
        private readonly string[] texts = new string[MaxSteps];
        private string shownId;
        private int shownRevision = -1;

        protected override string ObjectName => PartName;

        protected override void Build(float w, float h)
        {
            for (int i = 0; i < MaxSteps; i++)
            {
                var box = ScreenKit.Panel(root, "Schritte", 0, i * (StepHeight + StepGap), w, StepHeight, 20).rectTransform;
                var plate = UiKit.Box(box, 12, (StepHeight - NumberSize) * .5f, NumberSize, NumberSize, UiKit.TileActive);
                plate.name = "Nummer";
                UiKit.Round(plate, 16);
                var number = Text(plate.rectTransform, "Zahl", 0, 0, NumberSize, NumberSize - 1, 19, UiKit.Cyan, TextRole.Value, true,
                    TextAlignmentOptions.Center);
                number.text = (i + 1).ToString(CultureInfo.InvariantCulture);
                steps[i] = new Step
                {
                    Root = box.gameObject, Symbol = UiKit.Picture(box, "Symbol", null, 62, (StepHeight - SymbolSize) * .5f, SymbolSize, SymbolSize),
                    Text = Text(box, "Text", TextX, 6, w - TextX - 14, StepHeight - 12, 14, UiKit.Paper, TextRole.Body)
                };
            }
        }

        protected override void Fill()
        {
            string id = DeviceText.EntryId(mining, target);
            if (id == shownId && shownRevision == Localization.Revision) return;
            shownId = id;
            shownRevision = Localization.Revision;
            int count = Split(Localization.Text("help." + id));
            for (int i = 0; i < MaxSteps; i++)
            {
                steps[i].Root.SetActive(i < count);
                if (i >= count) continue;
                steps[i].Text.text = texts[i];
                steps[i].Symbol.sprite = IconKit.Get(Symbol(id, i), UiKit.Paper);
            }
        }

        /// <summary>"1.  Text\n2.  Text": one entry per numbered line without its number; further lines join the last step.</summary>
        private int Split(string guide)
        {
            int count = 0;
            foreach (string line in guide.Split('\n'))
            {
                int start = 0;
                while (start < line.Length && char.IsDigit(line[start])) start++;
                bool numbered = start > 0 && start < line.Length && line[start] == '.';
                string text = (numbered ? line.Substring(start + 1) : line).Trim();
                if (text.Length == 0) continue;
                if (count == 0 || numbered && count < MaxSteps) texts[count++] = text;
                else texts[count - 1] += " " + text;
            }
            return count;
        }

        /// <summary>What the player does (or what happens) in a step of the guide, as a symbol.</summary>
        private static Icon Symbol(string id, int step)
        {
            switch (id)
            {
                case "workshop": return Pick(step, Icon.ActBuild, Icon.ActMount, Icon.ActUpgrade);
                case "survey": return Pick(step, Icon.ActScan, Icon.ActWalk, Icon.ActUpgrade);
                case "buffer": return Pick(step, Icon.ActLoad, Icon.ActLink, Icon.ActFlow);
                case "collector": return Pick(step, Icon.ActBuild, Icon.ActLink, Icon.ActList);
                case "dock": return Pick(step, Icon.ActList, Icon.ActLink, Icon.ActMount);
                case "silo": return Pick(step, Icon.ActList, Icon.ActLink, Icon.ActUnload);
                case "greatstore": return Pick(step, Icon.ActLoad, Icon.ActLink, Icon.ActList);
                case "teleporter": return Pick(step, Icon.ActWalk, Icon.ActRotate, Icon.ActLoad);
                case "depot": return Pick(step, Icon.ActUpgrade, Icon.ActBuild, Icon.ActList);
                case "pumphub": return Pick(step, Icon.ActBuild, Icon.ActUpgrade, Icon.ActFlow);
                case "suctiontower": return Pick(step, Icon.ActBuild, Icon.ActLink, Icon.StateDrop);
                case "balltank": return Pick(step, Icon.ActLoad, Icon.ActLink, Icon.ActFlow);
                case "sorter": return Pick(step, Icon.ActLoad, Icon.ActLink, Icon.ActList);
                case "merger": return Pick(step, Icon.ActLoad, Icon.ActLink, Icon.ActUpgrade);
                case "dronesender": return Pick(step, Icon.ActLoad, Icon.ActLink, Icon.ActList);
                case "dronereceiver": return Pick(step, Icon.ActLink, Icon.ActLink, Icon.ActUnload);
                case "hangar": return Pick(step, Icon.ActScan, Icon.ActFlow, Icon.ActPower);
                case "hopper": return Pick(step, Icon.ActLoad, Icon.ActBuild, Icon.ActFlow);
                case "waterbeam": return Pick(step, Icon.ActLink, Icon.ActBuild, Icon.StateDrop);
                case "mast": return Pick(step, Icon.ActBuild, Icon.ActLink, Icon.ActUpgrade);
                case "hovernode": return Pick(step, Icon.ActJump, Icon.ActFlow, Icon.ActRotate);
                case "robot": return Pick(step, Icon.ActMine, Icon.ActLink, Icon.ActList);
                case "sweeper":
                case "giant": return Pick(step, Icon.ActMine, Icon.ActLink, Icon.ActMove);
                // Pumps: set up, connect, lead away.
                default: return Pick(step, Icon.ActBuild, Icon.ActLink, Icon.ActFlow);
            }
        }

        private static Icon Pick(int step, Icon first, Icon second, Icon third) => step == 0 ? first : step == 1 ? second : third;
    }
}
