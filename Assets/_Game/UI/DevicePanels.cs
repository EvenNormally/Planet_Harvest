using System.Collections.Generic;
using System.Globalization;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Destinations of a field teleporter: on the glass a list with the base and every other field teleporter, each with its
    /// picture, its distance as a digital value and as a bar; a click travels there. Two of them fill the glass (a game has
    /// at most two field teleporters), further ones scroll.
    /// </summary>
    public sealed class TeleportPanel : DevicePart
    {
        public const string PartName = "Feldziele", RowPrefix = "Feldziel:";
        private const int Rows = 5;
        private const float Width = 456, RowStep = 106, RowHeight = RowStep - 4, ListPad = 8, Height = RowStep * 2 + ListPad * 3;

        private sealed class Target
        {
            public Button Button;
            public Image Picture;
            public TextMeshProUGUI Name, Reason;
            public CasingReadout Distance;
            public CasingGlide Bar;
            public int MetresSeen = -1, Revision = -1;
        }

        private readonly Target[] rows = new Target[Rows];
        private readonly int[] ids = new int[Rows];
        private readonly List<TeleportTarget> targets = new List<TeleportTarget>(Rows);
        private ScrollRect scroll;
        private TextMeshProUGUI alone;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;
        public override GameObject First => rows[0].Button.gameObject;

        protected override void Build(float w, float h)
        {
            var glass = CasingKit.Pane(root, "Glas", 0, 0, w, h, false).rectTransform;
            scroll = CasingControls.Scroll(glass, "Liste", ListPad, ListPad, w - ListPad * 2, h - ListPad * 2);
            float width = w - ListPad * 2 - CasingControls.ScrollInset;
            for (int i = 0; i < Rows; i++) rows[i] = MakeRow(i, width);
            alone = CasingKit.Text(scroll.content, "Hinweis", 16, RowStep, width - 32, RowHeight, 15, CasingKit.Dim, TextRole.Body, false,
                TextAlignmentOptions.Center);
        }

        private Target MakeRow(int index, float w)
        {
            const float picture = 76, textX = picture + 24, metres = 120;
            var row = new Target();
            row.Button = CasingControls.ListRow(scroll.content, RowPrefix + index, 0, index * RowStep, w, RowHeight, () => Go(index), ButtonVoice.Click, scroll);
            var rect = (RectTransform)row.Button.transform;
            if (index > 0) CasingKit.Hair(rect, 6, -2.5f, w - 12, 1);
            row.Picture = CasingKit.Picture(rect, "Bild", null, 10, (RowHeight - picture) * .5f, picture, picture, Color.white);
            row.Name = CasingKit.Text(rect, "Name", textX, 15, w - textX - metres - 18, 28, 17, CasingKit.Cream, TextRole.Value, true);
            row.Distance = CasingGauges.Readout(rect, "Meter", w - metres - 10, 11, metres, 28, TextAlignmentOptions.MidlineRight, false);
            row.Bar = CasingGauges.Bar(rect, "Entfernung", textX, 54, w - textX - 10, 8, 1, CasingKit.Readout);
            row.Reason = CasingKit.Text(rect, "Zustand", textX, 66, w - textX - 10, 24, 13, CasingKit.LampWarn, TextRole.Caption, true);
            row.Button.gameObject.SetActive(false);
            return row;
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
            for (int i = used; i < Rows; i++) FaceParts.Show(rows[i].Button, false);
            // Only the base: the free place says why.
            FaceParts.Show(alone, used == 1);
            if (used == 1) alone.text = Localization.Text("teleport.noField");
            CasingControls.SetScrollHeight(scroll, Mathf.Max(2, used) * RowStep - 4);
        }

        /// <summary>Shows a destination; a distance below 0 is not known, a reason key locks the row.</summary>
        private void Row(int index, int id, string name, float distance, float farthest, string reasonKey)
        {
            var row = rows[index];
            bool other = ids[index] != id || row.MetresSeen < 0, usable = reasonKey == null, measured = distance >= 0;
            ids[index] = id;
            FaceParts.Show(row.Button, true);
            if (other || row.Revision != Localization.Revision)
            {
                row.Revision = Localization.Revision;
                row.MetresSeen = -1;
                row.Button.name = RowPrefix + (id == 0 ? "basis" : id.ToString(CultureInfo.InvariantCulture));
                row.Picture.sprite = GameIcons.Build(id == 0 ? "elevatorBase" : "teleporter");
            }
            if (row.Button.interactable != usable) row.Button.interactable = usable;
            row.Picture.color = new Color(1, 1, 1, usable ? 1 : .45f);
            row.Name.text = name;
            row.Name.color = usable ? CasingKit.Cream : CasingKit.Dim;
            row.Reason.text = usable ? string.Empty : Localization.Text(reasonKey);
            FaceParts.Show(row.Distance.Root, measured);
            FaceParts.Show(row.Bar, usable && measured);
            if (!measured) return;
            row.Distance.Colour = usable ? CasingKit.Readout : CasingKit.Dim;
            int metres = Mathf.RoundToInt(distance);
            if (metres != row.MetresSeen)
            {
                row.MetresSeen = metres;
                row.Distance.Set(Localization.Number(metres), Localization.Text("radar.metre"));
            }
            float share = distance / Mathf.Max(1, farthest);
            if (other) row.Bar.Snap(share);
            else row.Bar.Set(share);
        }
    }

    /// <summary>
    /// "So geht's": up to three pictured steps for every device as tiles on the glass of the window (number, symbol of the
    /// action, short sentence); the menu of the window lays it over the face. The guide texts are numbered lines; what goes
    /// beyond three joins the last step.
    /// </summary>
    public sealed class HelpPanel : DevicePart
    {
        public const string PartName = "Anleitung";
        private const int MaxSteps = 3;
        private const float Width = 440, StepHeight = 100, StepGap = CasingKit.Gap, NumberSize = 36, SymbolSize = 40, TextX = 116;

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
        public override Vector2 Size => new Vector2(Width, MaxSteps * StepHeight + (MaxSteps - 1) * StepGap);

        protected override void Build(float w, float h)
        {
            for (int i = 0; i < MaxSteps; i++)
            {
                var box = CasingKit.Tile(root, "Schritte", 0, i * (StepHeight + StepGap), w, StepHeight).rectTransform;
                var plate = CasingKit.Picture(box, "Nummer", CasingArt.Socket, 12, (StepHeight - NumberSize) * .5f, NumberSize, NumberSize, Color.white);
                var number = CasingKit.Text(plate.rectTransform, "Zahl", 0, 0, NumberSize, NumberSize, 19, CasingKit.Readout, TextRole.Value, true,
                    TextAlignmentOptions.Center);
                number.text = (i + 1).ToString(CultureInfo.InvariantCulture);
                steps[i] = new Step
                {
                    Root = box.gameObject,
                    Symbol = CasingKit.Picture(box, "Symbol", null, 62, (StepHeight - SymbolSize) * .5f, SymbolSize, SymbolSize, Color.white),
                    Text = CasingKit.Text(box, "Text", TextX, 6, w - TextX - 14, StepHeight - 12, 15, CasingKit.Cream, TextRole.Body)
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
                steps[i].Symbol.sprite = IconKit.Get(Symbol(id, i), CasingKit.Cream);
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
