using System.Collections.Generic;
using System.Globalization;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// A field teleporter projects the selected destination inside its arch. The landing sockets and their distance
    /// gauges are travel keys. Two destinations fit the glass, additional ones can scroll.
    /// </summary>
    public sealed class TeleportPanel : DevicePart
    {
        public const string PartName = "Feldziele", RowPrefix = "Feldziel:";
        private const int Rows = 5;
        private const float Width = 456, RowStep = 106, RowHeight = RowStep - 4, ListPad = 8, Height = RowStep * 2 + ListPad * 3;

        private const float GateWidth = 584, GateStep = 156, GateRow = 148, GateHeight = 2 * GateStep + 3 * ListPad;
        private const float Socket = 124, SocketX = 8, InfoX = 143;

        private sealed class Target
        {
            public Button Button;
            public Image Picture, Lamp;
            public TextMeshProUGUI Name, Reason;
            public PointerWatch Watch;
            public bool Available;
            public int Number;
            public CasingReadout Distance;
            public CasingGlide Bar;
            public int MetresSeen = -1, Revision = -1;
        }

        private readonly Target[] rows = new Target[Rows];
        private readonly int[] ids = new int[Rows];
        private readonly List<TeleportTarget> targets = new List<TeleportTarget>(Rows);
        private ScrollRect scroll;
        private TextMeshProUGUI alone, hint, source;
        private Image emptyGate, projection;
        private int lastDeparture = -1, language = -1, retryId;

        protected override string ObjectName => PartName;
        public override Vector2 Size => projection ? new Vector2(GateWidth, GateHeight) : new Vector2(Width, Height);
        public override bool Glazed => false;
        public override GameObject First => rows[0].Button.gameObject;

        protected override void Build(float w, float h)
        {
            var arch = DeviceArtLibrary.Get("Teleporter/TransitArch");
            var ring = DeviceArtLibrary.Get("Teleporter/ArrivalPortal");
            if (arch && ring && GameIcons.Library.Build("elevatorBase") && GameIcons.Library.Build("teleporter"))
            {
                BuildGates(arch, ring);
                return;
            }
            var glass = CasingKit.Pane(root, "Glas", 0, 0, w, h, false).rectTransform;
            scroll = CasingControls.Scroll(glass, "Liste", ListPad, ListPad, w - ListPad * 2, h - ListPad * 2);
            float width = w - ListPad * 2 - CasingControls.ScrollInset;
            for (int i = 0; i < Rows; i++) rows[i] = MakeRow(i, width);
            alone = CasingKit.Text(scroll.content, "Hinweis", 16, RowStep, width - 32, RowHeight, 15, CasingKit.Dim, TextRole.Body, false,
                TextAlignmentOptions.Center);
        }

        private void BuildGates(Sprite arch, Sprite ring)
        {
            const float panelX = 206, artX = 14, artY = 87, artW = 178, artH = 148, preview = 82;
            const float sampleX = 59, sampleY = 120, nameY = 25, nameH = 54, hintY = 251, hintH = 38;
            var glass = CasingKit.Pane(root, "Glas", 0, 0, GateWidth, GateHeight, false).rectTransform;
            source = CasingKit.Text(glass, "Abreise", artX, nameY, artW, nameH, 17, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            CasingKit.Picture(glass, "Tor", arch, artX, artY, artW, artH, Color.white);
            projection = CasingKit.Picture(glass, "Projektion", null, sampleX, sampleY, preview, preview, Color.white);
            hint = CasingKit.Text(glass, "Vorschau", artX, hintY, artW, hintH, 14, CasingKit.Dim, TextRole.Hint, false, TextAlignmentOptions.Center);
            glass.gameObject.AddComponent<CasingPageLeft>().Left = () => retryId = 0;
            float slot = GateWidth - panelX - ListPad;
            scroll = CasingControls.Scroll(glass, "Liste", panelX, ListPad, slot, GateHeight - 2 * ListPad);
            float width = slot - CasingControls.ScrollInset;
            for (int i = 0; i < Rows; i++) rows[i] = MakeGate(i, width, ring);

            var empty = CasingKit.Box(scroll.content, 0, GateStep, width, GateRow, Color.clear);
            empty.name = "Freies Ziel";
            emptyGate = empty;
            DrawSocket(empty.rectTransform, "Fassung", ring).color = CasingKit.Track;
            alone = CasingKit.Text(empty.rectTransform, "Hinweis", InfoX, 0, width - InfoX - ListPad, GateRow, 15, CasingKit.Dim, TextRole.Body);
        }

        private static Image DrawSocket(RectTransform rect, string name, Sprite ring) =>
            CasingKit.Picture(rect, name, ring, SocketX, (GateRow - Socket) * .5f, Socket, Socket, Color.white);

        private Target MakeGate(int index, float w, Sprite ring)
        {
            const float icon = 92, gap = 4, titleY = 11, digitsY = 43, lineY = 80, wordY = 96, wordH = 40;
            const float lamp = 14, key = 20, inset = 11, textGap = 9;
            float width = w - InfoX - inset, commandX = InfoX + lamp + textGap;
            var row = new Target();
            var hit = CasingKit.Box(scroll.content, 0, index * GateStep, w, GateRow, Color.clear);
            var rect = hit.rectTransform;
            if (index > 0) CasingKit.Hair(rect, ListPad, -gap, w - ListPad * 2, 1);
            // The named base socket and the E key share one input surface. Both hit the existing primary command.
            var port = DrawSocket(rect, index == 0 ? RowPrefix + "basis" : "Fassung", ring);
            port.raycastTarget = true;
            row.Picture = CasingKit.Picture(rect, "Bild", null, SocketX + (Socket - icon) * .5f, (GateRow - icon) * .5f, icon, icon, Color.white);
            row.Name = CasingKit.Text(rect, "Name", InfoX, titleY, width, 28, 17, CasingKit.Cream, TextRole.Value, true);
            row.Distance = CasingGauges.Readout(rect, "Meter", InfoX, digitsY, width, 29, TextAlignmentOptions.MidlineLeft, false);
            row.Bar = CasingGauges.Bar(rect, "Entfernung", InfoX, lineY, width, 7, 1, CasingKit.Readout);
            row.Lamp = CasingKit.Lamp(rect, "Bereit", InfoX, wordY + (wordH - lamp) * .5f, lamp);
            float wordW = w - commandX - inset - (index == 0 ? key + gap : 0);
            row.Reason = CasingKit.Text(rect, "Zustand", commandX, wordY, wordW, wordH, 14, CasingKit.Cream, TextRole.Value, true);

            if (index == 0)
            {
                var cap = UiGauges.KeyCap(rect, "Taste", w - inset - key, wordY + (wordH - key) * .5f, key);
                MainOnGlass(hit, port, row.Reason, cap);
                row.Button = Main.Button;
            }
            else
            {
                hit.name = RowPrefix + index;
                row.Button = CasingControls.DiagramKey(port, () => Go(index), hit: hit);
            }
            row.Watch = hit.gameObject.AddComponent<PointerWatch>();
            hit.gameObject.AddComponent<CasingInView>().Scroll = scroll;
            hit.gameObject.SetActive(false);
            return row;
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
            if (projection && !mining.AtDevice(target))
            {
                window.Redraw();
                return;
            }
            if (id == 0 ? mining.TeleportToBase() : mining.TeleportToField(id)) mining.CloseMenu();
            else
            {
                // A failed landing leaves the destination available. Only the next jump can check the space again.
                retryId = id;
                window.Redraw();
            }
        }

        protected override void Fill()
        {
            targets.Clear();
            TeleportTargets.List(mining.Buildings.Ledger, mining.Sites, mining.Planet.transform.InverseTransformPoint(mining.CrewPosition), targets);
            float home = mining.BasePad ? Vector3.Distance(mining.CrewPosition, mining.BasePad.transform.position) : -1;
            float farthest = Mathf.Max(1, home);
            int departure = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i].Id == target.Id) departure = targets[i].Number;
                else farthest = Mathf.Max(farthest, targets[i].Distance);
            }

            bool near = !projection || mining.AtDevice(target);
            Row(0, 0, 0, home, farthest, null, near);
            int used = 1;
            for (int i = 0; i < targets.Count && used < Rows; i++)
            {
                var place = targets[i];
                if (place.Id == target.Id) continue;
                Row(used++, place.Id, place.Number, place.Distance, farthest, place.Usable ? null : place.ReasonKey, near);
            }
            for (int i = used; i < Rows; i++) FaceParts.Show(rows[i].Button, false);
            if (projection)
            {
                FaceParts.Show(emptyGate, used == 1);
                if (departure != lastDeparture || language != Localization.Revision)
                {
                    lastDeparture = departure;
                    language = Localization.Revision;
                    source.text = Localization.Format("teleport.departure", departure);
                    hint.text = Localization.Text("teleport.preview");
                }
                Preview(used);
            }
            else FaceParts.Show(alone, used == 1);
            if (used == 1) alone.text = Localization.Text("teleport.onlyBase");
            float step = projection ? GateStep : RowStep;
            CasingControls.SetScrollHeight(scroll, (Mathf.Max(2, used) - 1) * step + (projection ? GateRow : RowHeight));
        }

        /// <summary>The opening in the departure arch projects the destination under the pointer or in focus.</summary>
        private void Preview(int count)
        {
            var events = EventSystem.current;
            Target chosen = null;
            for (int i = 0; i < count; i++)
            {
                var row = rows[i];
                if (row.Watch.Over)
                {
                    chosen = row;
                    break;
                }
                if (events && events.currentSelectedGameObject == row.Button.gameObject) chosen = row;
            }
            bool available = chosen != null && chosen.Available;
            projection.enabled = available;
            if (available) projection.sprite = chosen.Picture.sprite;
        }

        /// <summary>Shows a destination. Negative distance means unknown. A problem with the landing locks the key.</summary>
        private void Row(int index, int id, int number, float distance, float farthest, string reasonKey, bool near)
        {
            var row = rows[index];
            bool other = ids[index] != id || row.Revision < 0, usable = reasonKey == null, measured = distance >= 0;
            ids[index] = id;
            FaceParts.Show(row.Button, true);
            if (other || row.Revision != Localization.Revision || row.Number != number)
            {
                row.Revision = Localization.Revision;
                row.Number = number;
                row.MetresSeen = -1;
                if (!projection || id != 0) row.Button.name = RowPrefix + (id == 0 ? "basis" : id.ToString(CultureInfo.InvariantCulture));
                row.Picture.sprite = GameIcons.Build(id == 0 ? "elevatorBase" : "teleporter");
                row.Name.text = id == 0 ? Localization.Text("device.toBase") : Localization.Format("teleport.name", number);
            }

            row.Available = usable && near && measured;
            if (projection)
            {
                bool retry = id != 0 && id == retryId && row.Available;
                CasingKit.SetLamp(row.Lamp, !usable || retry ? CasingKit.LampWarn : row.Available ? CasingKit.LampOk : CasingKit.Track, false);
                if (id != 0)
                {
                    row.Reason.text = Localization.Text(reasonKey ?? (retry ? "teleport.retry" : "teleport.travel"));
                    row.Reason.color = !usable || retry ? CasingKit.LampWarn : near ? CasingKit.Readout : CasingKit.Dim;
                    usable &= near;
                }
            }
            else row.Reason.text = usable ? string.Empty : Localization.Text(reasonKey);

            if (row.Button.interactable != usable) row.Button.interactable = usable;
            bool bright = projection ? row.Available : usable;
            row.Picture.color = bright ? Color.white : CasingKit.KeyOff;
            row.Name.color = bright ? CasingKit.Cream : CasingKit.Dim;
            FaceParts.Show(row.Distance.Root, measured);
            FaceParts.Show(row.Bar, bright && measured);
            if (!measured) return;
            row.Distance.Colour = bright ? CasingKit.Readout : CasingKit.Dim;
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
