using System.Collections.Generic;
using System.Globalization;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Connections of a device (part of the building window): inlet on top, outlet below, one row per connection with what
    /// it does, "Lösen" and "Zeigen". "Verbinden" turns the part into a list of every possible partner, nearest first,
    /// with its distance or the reason why it cannot be linked; one click links it.
    /// </summary>
    public sealed class LinksPanel : DevicePart
    {
        public const string PartName = "Verbindungen";
        public const string ActionPrefix = "LinkAction:", ShowPrefix = "LinkShow:", AddIn = "LinkAdd:In", AddOut = "LinkAdd:Out", Back = "LinkBack",
            More = "LinkMore";
        private const int Rows = 12;
        private const float RowStep = 35, RowHeight = 31, HeadStep = 34;

        private sealed class Row
        {
            public RectTransform Root;
            public Image Stripe;
            public TextMeshProUGUI Name, State, ActionLabel, ShowLabel;
            public Button Action, Show;
            public DeviceLink Link;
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
        private readonly List<DeviceLink> links = new List<DeviceLink>(16);
        private bool choosing, incoming;
        private int page, used;
        private float height;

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
            height = h;
            inlet = MakeHead("Eingang", AddIn, w, true);
            outlet = MakeHead("Ausgang", AddOut, w, false);
            for (int i = 0; i < Rows; i++) rows[i] = MakeRow(i, w);
            note = Text(root, "Hinweis", 12, 0, w - 24, 40, 13, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            chooseTitle = Text(root, "Auswahl", 4, 0, w - 270, 28, 15, UiKit.Cyan, TextRole.Heading, true);
            (more, moreLabel) = Pill(root, More, w - 252, 0, 120, 28, 12, NextPage);
            (back, backLabel) = Pill(root, Back, w - 124, 0, 120, 28, 12, () => Choose(false, incoming));
            (build, buildLabel) = Pill(root, "LinkBuild", 12, 84, 220, 34, 13, () => { mining.CloseMenu(); mining.OpenBuildPanel(); });
        }

        private Head MakeHead(string name, string add, float w, bool into)
        {
            var head = new Head { Root = UiKit.Box(root, 0, 0, w, 30, Color.clear).rectTransform };
            head.Root.name = name;
            head.Title = Text(head.Root, "Titel", 4, 0, w - 180, 28, 15, UiKit.Cyan, TextRole.Heading, true);
            (head.Add, head.AddLabel) = Pill(head.Root, add, w - 164, 0, 160, 28, 13, () => Choose(true, into));
            return head;
        }

        private Row MakeRow(int index, float w)
        {
            var row = new Row { Root = ScreenKit.Panel(root, "Verbindung:" + index, 0, 0, w, RowHeight, 10).rectTransform };
            row.Stripe = UiKit.Box(row.Root, 0, 0, 6, RowHeight, Color.white);
            const float action = 92, show = 72;
            float texts = w - action - show - 36;
            row.Name = Text(row.Root, "Name", 14, 1, texts * .5f - 8, RowHeight - 2, 13, UiKit.Paper, TextRole.Value, true);
            row.State = Text(row.Root, "Zustand", 14 + texts * .5f, 1, texts * .5f - 8, RowHeight - 2, 12, UiKit.Muted, TextRole.Body);
            row.Name.overflowMode = row.State.overflowMode = TextOverflowModes.Truncate;
            (row.Action, row.ActionLabel) = Pill(row.Root, ActionPrefix + index, w - action - show - 16, 3, action, RowHeight - 6, 12, () => Act(row));
            (row.Show, row.ShowLabel) = Pill(row.Root, ShowPrefix + index, w - show - 8, 3, show, RowHeight - 6, 12, () => ShowInWorld(row));
            return row;
        }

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
            more.gameObject.SetActive(false);
            build.gameObject.SetActive(false);
            note.gameObject.SetActive(false);
            if (choosing) FillChoice();
            else
            {
                float y = 0;
                if (hasIn) y = FillSide(inlet, true, y);
                if (hasOut) y = FillSide(outlet, false, y + 10);
                note.gameObject.SetActive(true);
                Place(note.rectTransform, Mathf.Min(y + 14, height - 40));
                note.text = Localization.Text(BuildingSheet.PortsKey(DeviceText.EntryId(mining, target)));
            }
            for (int i = used; i < Rows; i++) rows[i].Root.gameObject.SetActive(false);
        }

        private float FillSide(Head head, bool into, float y)
        {
            DeviceLinks.Existing(mining, target, into, links);
            bool route = DeviceLinks.ByDrone(mining, target, into);
            Place(head.Root, y);
            head.Title.text = Localization.Format(into ? "device.inlet" : "device.outlet", links.Count);
            head.AddLabel.text = Localization.Text(target.Kind == DeviceKind.Node && !into && links.Count > 0 ? "device.changeTarget" : "device.connect");
            // Routes are set at the sender; a receiver only lists who flies to it.
            head.Add.gameObject.SetActive(!(route && into));
            y += HeadStep;
            int room = Mathf.Min(links.Count, into ? Rows - 2 : Rows);
            for (int i = 0; i < room && used < Rows; i++, y += RowStep)
            {
                var row = rows[used++];
                Show(row, links[i], y);
                bool partner = links[i].Partner != 0;
                row.ActionLabel.text = Localization.Text(partner ? "device.openOther" : "device.disconnect");
                row.Action.interactable = true;
                row.Show.gameObject.SetActive(!partner);
            }
            if (links.Count > 0) return y;
            var empty = rows[Mathf.Min(used, Rows - 1)];
            used = Mathf.Min(used + 1, Rows);
            Show(empty, new DeviceLink { Name = Localization.Text(into ? "device.noneIn" : "device.noneOut"), State = string.Empty, Tone = SheetTone.Stopped }, y);
            empty.Action.gameObject.SetActive(false);
            empty.Show.gameObject.SetActive(false);
            return y + RowStep;
        }

        private void FillChoice()
        {
            DeviceLinks.Candidates(mining, target, incoming, links);
            chooseTitle.text = Localization.Text(incoming ? "device.chooseIn" : "device.chooseOut");
            backLabel.text = Localization.Text("panel.back");
            const int perPage = Rows;
            int pages = Mathf.Max(1, (links.Count + perPage - 1) / perPage);
            page %= pages;
            more.gameObject.SetActive(pages > 1);
            moreLabel.text = Localization.Format("device.more", page + 1, pages);
            for (int i = page * perPage; i < links.Count && used < Rows; i++)
            {
                var row = rows[used];
                Show(row, links[i], HeadStep + used * RowStep);
                row.ActionLabel.text = Localization.Text("device.connect");
                // What cannot be linked keeps its reason but offers no button.
                row.Action.interactable = links[i].Possible;
                row.Action.gameObject.SetActive(links[i].Possible);
                row.Name.color = links[i].Possible ? UiKit.Paper : UiKit.Muted;
                row.Show.gameObject.SetActive(true);
                used++;
            }
            if (links.Count > 0) return;
            note.gameObject.SetActive(true);
            Place(note.rectTransform, HeadStep + 4);
            note.text = Localization.Text(target.Kind == DeviceKind.Node && incoming ? "device.nothingToDraw" : "device.nothingToLink");
            build.gameObject.SetActive(true);
            buildLabel.text = Localization.Text("device.openPlan");
        }

        private static void Show(Row row, in DeviceLink link, float y)
        {
            row.Link = link;
            row.Root.gameObject.SetActive(true);
            row.Action.gameObject.SetActive(true);
            Place(row.Root, y);
            row.Stripe.color = DeviceText.Tone(link.Tone);
            row.Name.text = link.Name;
            row.Name.color = UiKit.Paper;
            row.State.text = link.State;
            row.State.color = DeviceText.Tone(link.Tone);
            row.ShowLabel.text = Localization.Text("device.show");
        }

        private static void Place(RectTransform rect, float y) => rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
    }

    /// <summary>Destinations of a field teleporter: the base and every other field teleporter with its distance.</summary>
    public sealed class TeleportPanel : DevicePart
    {
        public const string PartName = "Feldziele", RowPrefix = "Feldziel:";
        private const int Rows = 9;
        private readonly Button[] buttons = new Button[Rows];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[Rows];
        private readonly int[] ids = new int[Rows];
        private readonly List<TeleportTarget> targets = new List<TeleportTarget>(Rows);

        protected override string ObjectName => PartName;
        public override GameObject First => buttons[0].gameObject;

        protected override void Build(float w, float h)
        {
            for (int i = 0; i < Rows; i++)
            {
                int index = i;
                (buttons[i], labels[i]) = Pill(root, RowPrefix + i, 6, 4 + i * 50, w - 12, 44, 15, () => Go(index));
                labels[i].alignment = TextAlignmentOptions.MidlineLeft;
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
            Row(0, 0, Localization.Text("device.toBase"), true);
            int used = 1;
            for (int i = 0; i < targets.Count && used < Rows; i++)
            {
                if (targets[i].Id == target.Id) continue;
                string name = Localization.Format("teleport.field", targets[i].Number, Mathf.RoundToInt(targets[i].Distance));
                Row(used++, targets[i].Id, targets[i].Usable ? name : name + "  ·  " + Localization.Text(targets[i].ReasonKey), targets[i].Usable);
            }
            for (int i = used; i < Rows; i++) buttons[i].gameObject.SetActive(false);
        }

        private void Row(int index, int id, string text, bool usable)
        {
            ids[index] = id;
            buttons[index].name = RowPrefix + (id == 0 ? "basis" : id.ToString(CultureInfo.InvariantCulture));
            buttons[index].gameObject.SetActive(true);
            buttons[index].interactable = usable;
            labels[index].text = text;
        }
    }

    /// <summary>"So geht's": three short steps for every device.</summary>
    public sealed class HelpPanel : DevicePart
    {
        public const string PartName = "Anleitung";
        private TextMeshProUGUI steps, ports;

        protected override string ObjectName => PartName;

        protected override void Build(float w, float h)
        {
            var box = ScreenKit.Panel(root, "Schritte", 0, 0, w, 250, 16).rectTransform;
            steps = Text(box, "Text", 22, 18, w - 44, 214, 16, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            steps.lineSpacing = 22;
            ports = Text(root, "Anschlüsse", 12, 266, w - 24, 60, 13, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
        }

        protected override void Fill()
        {
            string id = DeviceText.EntryId(mining, target);
            steps.text = Localization.Text("help." + id);
            ports.text = Localization.Text(BuildingSheet.PortsKey(id));
        }
    }
}
