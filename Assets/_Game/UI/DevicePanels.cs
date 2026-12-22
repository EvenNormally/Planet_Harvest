using System.Collections.Generic;
using System.Globalization;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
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
            Icon icon, UnityEngine.Events.UnityAction action)
        {
            var (button, label) = ScreenKit.Pill(parent, x, y, w, h, 12, action);
            button.name = name;
            var symbol = UiKit.Picture((RectTransform)button.transform, "Symbol", Glyph(icon), IconX, (h - IconSize) * .5f, IconSize, IconSize);
            label.rectTransform.anchoredPosition = new Vector2(WordX, -1);
            label.rectTransform.sizeDelta = new Vector2(w - WordX - 5, h - 2);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            return (button, label, symbol);
        }

        /// <summary>Tile that is only a symbol.</summary>
        public static Button Symbol(RectTransform parent, string name, float x, float y, float size, Icon icon, UnityEngine.Events.UnityAction action)
        {
            var (button, _, symbol) = Make(parent, name, x, y, size, size, icon, action);
            symbol.rectTransform.anchoredPosition = new Vector2((size - IconSize) * .5f, -(size - IconSize) * .5f);
            return button;
        }

        /// <summary>Every symbol on a tile in the colour of its word.</summary>
        public static Sprite Glyph(Icon icon) => IconKit.Get(icon, UiKit.Paper);
    }

    /// <summary>
    /// Connections of a device (part of the building window): inlet on top, outlet below, one row per connection with a
    /// state symbol, its name, what it does and the tiles "Lösen" and "Zeigen". "Verbinden" turns the part into a list of
    /// every possible partner, nearest first, with its distance as a bar or the reason why it cannot be linked; one click
    /// links it. What does not fit is on further pages.
    /// </summary>
    public sealed class LinksPanel : DevicePart
    {
        public const string PartName = "Verbindungen";
        public const string ActionPrefix = "LinkAction:", ShowPrefix = "LinkShow:", AddIn = "LinkAdd:In", AddOut = "LinkAdd:Out", Back = "LinkBack",
            More = "LinkMore";
        private const int Rows = 12, ChoiceRows = 6;
        private const float HeadHeight = 26, HeadStep = 30, SideGap = 8, RowGap = 3, MoreHeight = 26, NoteHeight = 32;
        /// <summary>Row height: name and state; a second line of the name; the distance bar.</summary>
        private const float RowHeight = 34, SecondLine = 15, BarSpace = 6;
        private const float TextX = 30, ActionWidth = 106, TileHeight = 26, Edge = 5;

        private sealed class Row
        {
            public RectTransform Root;
            public Image Stripe, Symbol, ActionSymbol;
            public TextMeshProUGUI Name, State, ActionLabel;
            public UiShape Distance;
            public Button Action, Show;
            public DeviceLink Link;
            /// <summary>Name as given and the width it was fitted to.</summary>
            public string Written;
            public float WrittenWidth;
            public bool WrittenTall, Tall;
        }

        private sealed class Head
        {
            public RectTransform Root;
            public TextMeshProUGUI Title, AddLabel;
            public Button Add;
        }

        private readonly Row[] rows = new Row[Rows];
        private Head inlet, outlet;
        private TextMeshProUGUI note, chooseTitle, backLabel, moreLabel, buildLabel;
        private Button back, more, build;
        private readonly List<DeviceLink> links = new List<DeviceLink>(16), leaving = new List<DeviceLink>(16);
        private bool choosing, incoming;
        private int page, used;
        private float width, height;

        protected override string ObjectName => PartName;
        public override GameObject First => choosing ? (used > 0 && rows[0].Action.gameObject.activeSelf && rows[0].Action.interactable ? rows[0].Action.gameObject : back.gameObject)
            : inlet.Root.gameObject.activeSelf && inlet.Add.gameObject.activeSelf ? inlet.Add.gameObject
            : outlet.Root.gameObject.activeSelf && outlet.Add.gameObject.activeSelf ? outlet.Add.gameObject : null;

        /// <summary>The partner list is shown instead of the overview.</summary>
        public bool Choosing => choosing;
        /// <summary>Rows shown now.</summary>
        public int RowCount => used;
        public DeviceLink LinkAt(int row) => rows[row].Link;

        protected override void Build(float w, float h)
        {
            width = w;
            height = h;
            inlet = MakeHead("Eingang", AddIn, Icon.ActLoad, true);
            outlet = MakeHead("Ausgang", AddOut, Icon.ActUnload, false);
            for (int i = 0; i < Rows; i++) rows[i] = MakeRow(i);
            note = Text(root, "Hinweis", 4, 0, w - 8, NoteHeight, 12, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            chooseTitle = Text(root, "Auswahl", 4, 0, w - 112, HeadHeight, 13, UiKit.Cyan, TextRole.Caption, true);
            (more, moreLabel, _) = PartTile.Make(root, More, w - 130, h - MoreHeight, 130, MoreHeight, Icon.ActList, NextPage);
            (back, backLabel) = Pill(root, Back, w - 100, 0, 100, HeadHeight, 12, () => Choose(false, incoming));
            (build, buildLabel, _) = PartTile.Make(root, "LinkBuild", 4, HeadStep + 46, 190, 30, Icon.ActBuild, () => { mining.CloseMenu(); mining.OpenBuildPanel(); });
        }

        private Head MakeHead(string name, string add, Icon icon, bool into)
        {
            const float addWidth = 134;
            var head = new Head { Root = UiKit.Box(root, 0, 0, width, HeadHeight, Color.clear).rectTransform };
            head.Root.name = name;
            UiKit.Picture(head.Root, "Symbol", IconKit.Get(icon, UiKit.Cyan), 3, 5, 16, 16);
            head.Title = Text(head.Root, "Titel", 25, 0, width - addWidth - 33, HeadHeight, 13, UiKit.Cyan, TextRole.Caption, true);
            (head.Add, head.AddLabel, _) = PartTile.Make(head.Root, add, width - addWidth, 0, addWidth, HeadHeight, Icon.ActLink, () => Choose(true, into));
            return head;
        }

        private Row MakeRow(int index)
        {
            var row = new Row { Root = ScreenKit.Panel(root, "Verbindung:" + index, 0, 0, width, RowHeight, 14).rectTransform };
            row.Stripe = UiKit.Box(row.Root, 3, 9, 3, RowHeight - 14, UiKit.Steel);
            row.Stripe.name = "Zustandskante";
            row.Symbol = UiKit.Picture(row.Root, "Zustandssymbol", null, 10, 0, 15, 15);
            row.Name = Text(row.Root, "Name", TextX, 1, 100, 17, 13, UiKit.Paper, TextRole.Value, true);
            row.State = Text(row.Root, "Zustand", TextX, 17, 100, 16, 12, UiKit.Muted, TextRole.Caption);
            row.Distance = UiGauges.Stack(row.Root, "Entfernung", TextX, RowHeight, 100, 3);
            (row.Action, row.ActionLabel, row.ActionSymbol) = PartTile.Make(row.Root, ActionPrefix + index, ActionX, 4, ActionWidth, TileHeight,
                Icon.ActLink, () => Act(row));
            row.Show = PartTile.Symbol(row.Root, ShowPrefix + index, width - Edge - TileHeight, 4, TileHeight, Icon.ActScan, () => ShowInWorld(row));
            return row;
        }

        private float ActionX => width - Edge - TileHeight - 4 - ActionWidth;

        /// <summary>Opens the partner list of one side, or goes back to the overview.</summary>
        public void Choose(bool open, bool into)
        {
            // Drone routes are chosen where the whole route is set.
            if (open && DeviceLinks.ByDrone(mining, target, into)) { window.ShowSpecial(); return; }
            choosing = open;
            incoming = into;
            page = 0;
            window.Redraw(true);
        }

        private void NextPage()
        {
            page++;
            window.Redraw();
        }

        private void Act(Row row)
        {
            var link = row.Link;
            if (link.Partner != 0) { mining.OpenDevice(DeviceTarget.Building(link.Partner)); return; }
            if (DeviceLinks.Apply(mining, link, !choosing) && choosing) Choose(false, incoming);
            else window.Redraw();
        }

        private void ShowInWorld(Row row)
        {
            if (row.Link.Line != null) mining.ShowLine(row.Link.Line, !row.Link.IsTarget);
        }

        protected override void Fill()
        {
            used = 0;
            bool hasIn = DeviceLinks.HasInlet(mining, target), hasOut = DeviceLinks.HasOutlet(mining, target);
            if (choosing && !(incoming ? hasIn : hasOut)) choosing = false;
            inlet.Root.gameObject.SetActive(!choosing && hasIn);
            outlet.Root.gameObject.SetActive(!choosing && hasOut);
            chooseTitle.gameObject.SetActive(choosing);
            back.gameObject.SetActive(choosing);
            build.gameObject.SetActive(false);
            note.gameObject.SetActive(false);
            if (choosing) FillChoice();
            else FillOverview(hasIn, hasOut);
            for (int i = used; i < Rows; i++) rows[i].Root.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ overview

        private void FillOverview(bool hasIn, bool hasOut)
        {
            links.Clear();
            leaving.Clear();
            if (hasIn) DeviceLinks.Existing(mining, target, true, links);
            if (hasOut) DeviceLinks.Existing(mining, target, false, leaving);
            // An empty side still takes one row ("nothing connected").
            int arriving = hasIn ? Mathf.Max(1, links.Count) : 0, going = hasOut ? Mathf.Max(1, leaving.Count) : 0;
            float heads = (hasIn ? HeadStep : 0) + (hasOut ? HeadStep : 0) + (hasIn && hasOut ? SideGap : 0);
            float free = height - heads;
            int fit = Fitting(free);
            bool paged = arriving + going > fit;
            if (paged)
            {
                free -= MoreHeight + RowGap;
                fit = Fitting(free);
            }
            int outRoom = Mathf.Min(going, Mathf.Max(fit / 2, fit - arriving)), inRoom = Mathf.Min(arriving, fit - outRoom);
            int inPages = Pages(arriving, inRoom), outPages = Pages(going, outRoom);
            ShowPages(Mathf.Max(inPages, outPages));
            // Long names get a second line while there is room for it in every row.
            bool tall = !paged && (arriving + going) * (RowHeight + SecondLine + RowGap) <= free;
            float y = 0;
            if (hasIn) y = FillSide(inlet, true, links, Mathf.Min(page, inPages - 1) * inRoom, inRoom, tall, y) + SideGap;
            if (hasOut) y = FillSide(outlet, false, leaving, Mathf.Min(page, outPages - 1) * outRoom, outRoom, tall, y) + SideGap;
            if (y + NoteHeight > height - (paged ? MoreHeight + RowGap : 0)) return;
            note.gameObject.SetActive(true);
            Place(note.rectTransform, y);
            note.text = Localization.Text(BuildingSheet.PortsKey(DeviceText.EntryId(mining, target)));
        }

        private static int Fitting(float free) => Mathf.Clamp(Mathf.FloorToInt((free + RowGap) / (RowHeight + RowGap)), 2, Rows);

        private static int Pages(int count, int room) => room > 0 ? Mathf.Max(1, (count + room - 1) / room) : 1;

        private void ShowPages(int pages)
        {
            page %= pages;
            more.gameObject.SetActive(pages > 1);
            if (pages > 1) moreLabel.text = Localization.Format("device.more", page + 1, pages);
        }

        private float FillSide(Head head, bool into, List<DeviceLink> list, int from, int room, bool tall, float y)
        {
            bool route = DeviceLinks.ByDrone(mining, target, into);
            Place(head.Root, y);
            head.Title.text = Localization.Format(into ? "device.inlet" : "device.outlet", list.Count);
            head.AddLabel.text = Localization.Text(target.Kind == DeviceKind.Node && !into && list.Count > 0 ? "device.changeTarget" : "device.connect");
            // Routes are set at the sender; a receiver only lists who flies to it.
            head.Add.gameObject.SetActive(!(route && into));
            y += HeadStep;
            if (list.Count == 0)
            {
                Row none = rows[used++];
                none.Action.gameObject.SetActive(false);
                none.Show.gameObject.SetActive(false);
                y = Show(none, new DeviceLink { Name = Localization.Text(into ? "device.noneIn" : "device.noneOut"), State = string.Empty, Tone = SheetTone.Warning },
                    Icon.StateRing, UiKit.Selection, false, y);
                return y;
            }
            for (int i = from; i < list.Count && i < from + room && used < Rows; i++)
            {
                var row = rows[used++];
                bool partner = list[i].Partner != 0;
                row.ActionLabel.text = Localization.Text(partner ? "device.openOther" : "device.disconnect");
                row.ActionSymbol.sprite = PartTile.Glyph(partner ? Icon.ActOpen : Icon.StateCross);
                row.Action.gameObject.SetActive(true);
                row.Action.interactable = true;
                row.Show.gameObject.SetActive(!partner);
                row.Distance.gameObject.SetActive(false);
                y = Show(row, list[i], Symbol(list[i].Tone), DeviceText.Tone(list[i].Tone), tall, y);
            }
            return y;
        }

        private static Icon Symbol(SheetTone tone) => tone == SheetTone.Good ? Icon.StateTick : tone == SheetTone.Idle ? Icon.StateHourglass
            : tone == SheetTone.Warning ? Icon.StateTriangle : Icon.StateCross;

        // ------------------------------------------------------------------ choosing a partner

        private void FillChoice()
        {
            DeviceLinks.Candidates(mining, target, incoming, links);
            chooseTitle.text = Localization.Text(incoming ? "device.chooseIn" : "device.chooseOut");
            backLabel.text = Localization.Text("panel.back");
            ShowPages(Pages(links.Count, ChoiceRows));
            float farthest = 1;
            for (int i = 0; i < links.Count; i++) farthest = Mathf.Max(farthest, links[i].Distance);
            float y = HeadStep;
            for (int i = page * ChoiceRows; i < links.Count && used < ChoiceRows; i++)
            {
                var row = rows[used++];
                bool possible = links[i].Possible;
                row.ActionLabel.text = Localization.Text("device.connect");
                row.ActionSymbol.sprite = PartTile.Glyph(Icon.ActLink);
                // What cannot be linked keeps its reason but offers no button.
                row.Action.interactable = possible;
                row.Action.gameObject.SetActive(possible);
                row.Show.gameObject.SetActive(true);
                row.Distance.gameObject.SetActive(true);
                row.Distance.SetPart(0, links[i].Distance / farthest, possible ? UiKit.Cyan : UiKit.Steel);
                y = Show(row, links[i], possible ? Icon.StateTick : Icon.StateTriangle, possible ? UiKit.Mint : UiKit.Selection, true, y);
                if (!possible) row.Name.color = UiKit.Muted;
            }
            if (links.Count > 0) return;
            note.gameObject.SetActive(true);
            Place(note.rectTransform, HeadStep + 6);
            note.text = Localization.Text(target.Kind == DeviceKind.Node && incoming ? "device.nothingToDraw" : "device.nothingToLink");
            build.gameObject.SetActive(true);
            buildLabel.text = Localization.Text("device.openPlan");
        }

        // ------------------------------------------------------------------ rows

        /// <summary>Fills a row whose tiles are already set and returns where the next one starts.</summary>
        private float Show(Row row, in DeviceLink link, Icon symbol, Color32 tone, bool tall, float y)
        {
            row.Link = link;
            row.Root.gameObject.SetActive(true);
            bool action = row.Action.gameObject.activeSelf, show = row.Show.gameObject.activeSelf, plain = string.IsNullOrEmpty(link.State);
            if (plain) row.Distance.gameObject.SetActive(false);
            float right = action ? ActionX : show ? width - Edge - TileHeight : width - Edge;
            float texts = right - 4 - TextX;
            WriteName(row, link.Name, texts, tall);
            float line = row.Tall ? SecondLine : 0, h = RowHeight + line + (row.Distance.gameObject.activeSelf ? BarSpace : 0);
            row.Root.sizeDelta = new Vector2(width, h);
            Place(row.Root, y);
            row.Stripe.rectTransform.sizeDelta = new Vector2(3, h - 14);
            row.Stripe.color = tone;
            row.Symbol.sprite = IconKit.Get(symbol, tone);
            Place(row.Symbol.rectTransform, (h - 15) * .5f);
            // Without a state the name stands in the middle of the row.
            Place(row.Name.rectTransform, plain ? (h - 17) * .5f : 1);
            row.Name.rectTransform.sizeDelta = new Vector2(texts, 17 + line);
            row.Name.color = UiKit.Paper;
            Place(row.State.rectTransform, 17 + line);
            row.State.rectTransform.sizeDelta = new Vector2(texts, 16);
            row.State.text = link.State;
            row.State.color = tone;
            Place(row.Distance.rectTransform, h - 7);
            row.Distance.rectTransform.sizeDelta = new Vector2(texts, 3);
            Place((RectTransform)row.Action.transform, (h - TileHeight) * .5f);
            Place((RectTransform)row.Show.transform, (h - TileHeight) * .5f);
            return y + h + RowGap;
        }

        /// <summary>
        /// Names can be long ("A:  Nordleitung → Industrie-Großlager"): they take a second line where the row may grow,
        /// otherwise the end is left out. Measured only when name or width changed.
        /// </summary>
        private void WriteName(Row row, string name, float texts, bool tall)
        {
            if (row.Written == name && Mathf.Approximately(row.WrittenWidth, texts) && row.WrittenTall == tall) return;
            var label = row.Name;
            // Measured at the largest size; the label may still shrink to its smallest one.
            float room = (texts - 3) * label.fontSizeMax / label.fontSizeMin;
            row.Tall = false;
            row.Written = null;
            string shown = name;
            if (root.gameObject.activeInHierarchy)
            {
                float wide = label.GetPreferredValues(name, 9999, 0).x;
                row.Tall = tall && wide > room;
                if (row.Tall) room *= 1.7f;
                for (int keep = name.Length; wide > room && keep > 4; wide = label.GetPreferredValues(shown, 9999, 0).x)
                {
                    keep = Mathf.Min(keep - 1, Mathf.FloorToInt(keep * room / wide));
                    shown = name.Substring(0, Mathf.Max(1, keep)).TrimEnd() + "...";
                }
                row.Written = name;
                row.WrittenWidth = texts;
                row.WrittenTall = tall;
            }
            label.textWrappingMode = row.Tall ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.text = shown;
        }

        private static void Place(RectTransform rect, float y) => rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
    }

    /// <summary>Destinations of a field teleporter: the base and every other field teleporter with its distance as a bar.</summary>
    public sealed class TeleportPanel : DevicePart
    {
        public const string PartName = "Feldziele", RowPrefix = "Feldziel:";
        private const int Rows = 9;
        private const float RowHeight = 40, RowStep = 45;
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
                rows[i] = new TeleportRow(root, 2, i * RowStep, w - 4, RowHeight, () => Go(index));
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
    /// "So geht's": up to three pictured steps for every device (number, symbol of the action, short sentence) and what
    /// can be connected to it. The guide texts are numbered lines; what goes beyond three joins the last step.
    /// </summary>
    public sealed class HelpPanel : DevicePart
    {
        public const string PartName = "Anleitung";
        private const int MaxSteps = 3;
        private const float StepHeight = 80, StepGap = 6, TextX = 92;

        private sealed class Step
        {
            public GameObject Root;
            public Image Symbol;
            public TextMeshProUGUI Text;
        }

        private readonly Step[] steps = new Step[MaxSteps];
        private readonly string[] texts = new string[MaxSteps];
        private TextMeshProUGUI portsHeading, ports;
        private string shownId;
        private int shownRevision = -1;

        protected override string ObjectName => PartName;

        protected override void Build(float w, float h)
        {
            for (int i = 0; i < MaxSteps; i++)
            {
                var box = ScreenKit.Panel(root, "Schritte", 0, i * (StepHeight + StepGap), w, StepHeight, 20).rectTransform;
                var plate = UiKit.Box(box, 12, (StepHeight - 32) * .5f, 32, 32, UiKit.TileActive);
                plate.name = "Nummer";
                UiKit.Round(plate, 16);
                var number = Text(plate.rectTransform, "Zahl", 0, 0, 32, 31, 17, UiKit.Cyan, TextRole.Value, true, TextAlignmentOptions.Center);
                number.text = (i + 1).ToString(CultureInfo.InvariantCulture);
                steps[i] = new Step
                {
                    Root = box.gameObject, Symbol = UiKit.Picture(box, "Symbol", null, 54, (StepHeight - 26) * .5f, 26, 26),
                    Text = Text(box, "Text", TextX, 6, w - TextX - 14, StepHeight - 12, 13, UiKit.Paper, TextRole.Body)
                };
            }
            const float y = MaxSteps * (StepHeight + StepGap) + 6;
            UiKit.Picture(root, "Anschluss-Symbol", IconKit.Get(Icon.ActLink, UiKit.Cyan), 4, y, 16, 16);
            portsHeading = Text(root, "Anschlüsse:Titel", 26, y, w - 30, 16, 12, UiKit.Cyan, TextRole.Caption, true);
            portsHeading.characterSpacing = 2;
            ports = Text(root, "Anschlüsse", 4, y + 22, w - 8, h - y - 22, 13, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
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
            portsHeading.text = Localization.Text("device.ports");
            ports.text = Localization.Text(BuildingSheet.PortsKey(id));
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
                case "mast": return Pick(step, Icon.ActFlow, Icon.ActRotate, Icon.ActUpgrade);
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
