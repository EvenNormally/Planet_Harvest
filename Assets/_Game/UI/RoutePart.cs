using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The whole route a hopper or mast belongs to (part of the building window, ENTSCHEIDUNGEN.md #294): its name, what it
    /// carries and where to, and what can be done to it at once: raise every node, turn it around, take it down from this
    /// mast on or as a whole. Every change goes through <see cref="EarthMining"/> (a guest asks the host).
    /// </summary>
    public sealed class RoutePart : DevicePart
    {
        public const string PartName = "Strecke";
        public const string UpgradeButton = "Strecke:Aufrüsten", ReverseButton = "Strecke:Umdrehen", RemoveFromButton = "Strecke:AbHier",
            RemoveButton = "Strecke:Ganz", NameField = "Strecke:Name", RenameButton = "Strecke:Benennen";
        private const float RowsY = 118, RowHeight = 62, ConfirmSeconds = 4;

        private readonly Button[] buttons = new Button[4];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[4], notes = new TextMeshProUGUI[4];
        private TMP_InputField field;
        private TextMeshProUGUI heading, renameLabel, facts;
        private BeamLine shown;
        private int asked = -1;
        private float askedUntil;

        protected override string ObjectName => PartName;
        public override GameObject First => buttons[0].gameObject;
        /// <summary>The name is being typed: keys belong to the field.</summary>
        public bool Editing => field && field.isFocused;

        protected override void Build(float w, float h)
        {
            heading = Text(root, "Überschrift", 4, 0, 200, 34, 14, UiKit.Cyan, TextRole.Heading, true);
            var box = UiKit.Box(root, 210, 0, w - 210 - 138, 34, UiKit.Slate);
            box.name = NameField;
            UiKit.Round(box, 14);
            box.raycastTarget = true;
            field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = box.rectTransform;
            field.textComponent = Text(box.rectTransform, "Text", 14, 0, w - 210 - 138 - 28, 34, 15, UiKit.Paper, TextRole.Value);
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = BeamNetwork.MaxName;
            field.onSubmit.AddListener(_ => Rename());
            Button rename;
            (rename, renameLabel) = Pill(root, RenameButton, w - 130, 0, 130, 34, 13, Rename);
            facts = Text(root, "Kennzahlen", 4, 44, w - 8, 64, 14, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            string[] names = { UpgradeButton, ReverseButton, RemoveFromButton, RemoveButton };
            for (int i = 0; i < buttons.Length; i++)
            {
                var action = (RouteAction)i;
                float y = RowsY + i * RowHeight;
                (buttons[i], labels[i]) = Pill(root, names[i], 0, y, 270, 40, 14, () => Do(action));
                notes[i] = Text(root, "Hinweis", 286, y - 4, w - 290, 48, 13, UiKit.Muted, TextRole.Body);
            }
        }

        private void Rename()
        {
            if (target.Line == null) return;
            mining.NameRoute(target.Line, field.text);
            window.Redraw();
        }

        /// <summary>Taking down asks first: the second click within a few seconds does it.</summary>
        private void Do(RouteAction action)
        {
            bool removes = action == RouteAction.RemoveFrom || action == RouteAction.Remove;
            if (removes && !mining.AtDevice(target))
            {
                mining.Notify(Localization.Text("device.tooFar"));
                window.Redraw();
                return;
            }
            if (removes && !Asked(action))
            {
                asked = (int)action;
                askedUntil = Time.unscaledTime + ConfirmSeconds;
                window.Redraw();
                return;
            }
            asked = -1;
            mining.ChangeRoute(target.Line, target.Node, action);
            window.Redraw();
        }

        private bool Asked(RouteAction action) => asked == (int)action && Time.unscaledTime <= askedUntil;

        protected override void Fill()
        {
            var line = target.Line;
            var beams = mining.Beams;
            if (line == null || !beams) return;
            if (line != shown)
            {
                shown = line;
                asked = -1;
                field.DeactivateInputField();
                field.SetTextWithoutNotify(line.Name ?? string.Empty);
            }
            else if (!field.isFocused && !string.IsNullOrEmpty(line.Name) && field.text != line.Name) field.SetTextWithoutNotify(line.Name);
            heading.text = Localization.Text("route.name");
            renameLabel.text = Localization.Text("route.rename");

            int weakest = BeamTiers.Highest;
            for (int n = 0; n < line.NodeCount; n++) weakest = Mathf.Min(weakest, line.Tier(n));
            facts.text = Localization.Format("route.facts", DeviceLinks.LineName(mining, line), LinkHud.TargetName(mining, line), line.MastCount,
                BeamTiers.Numeral(weakest), Mathf.RoundToInt(BeamTiers.CubicMetresPerMinute(weakest, beams.Settings.StepSeconds, line.Water)));

            int tier = beams.NextRouteTier(line);
            bool highest = tier > BeamTiers.Highest;
            int price = highest ? 0 : beams.RouteUpgradePrice(line, tier);
            long credits = mining.Elevator.Freight.Credits;
            string problem = highest ? Localization.Text("device.highest")
                : tier > beams.License ? Localization.Format("beam.licenseNeeded", BeamTiers.Numeral(tier))
                : credits < price ? Localization.Format("place.credits", price) : null;
            Row(RouteAction.Upgrade, highest ? Localization.Text("route.upgradeMax") : Localization.Format("route.upgrade", BeamTiers.Numeral(tier), price),
                problem ?? Localization.Text("route.upgradeNote"), problem == null);

            string turn = beams.ReverseProblem(line, out int cost, out object argument);
            Row(RouteAction.Reverse, cost > 0 && turn == null ? Localization.Format("route.reversePrice", cost) : Localization.Text("route.reverse"),
                turn != null ? Localization.Format(turn, argument) : Localization.Text("route.reverseNote"), turn == null);

            bool part = target.Node > 0 && line.JunctionAt(target.Node) == null;
            Row(RouteAction.RemoveFrom, Localization.Text(Asked(RouteAction.RemoveFrom) ? "device.demolishSure" : "route.removeFrom"),
                part ? Localization.Format("route.refund", beams.RefundFrom(line, target.Node)) : Localization.Text("route.removeFromMast"), part);
            Row(RouteAction.Remove, Localization.Text(Asked(RouteAction.Remove) ? "device.demolishSure" : "route.removeAll"),
                Localization.Format("route.refund", beams.RefundFrom(line, 0)), true);
        }

        private void Row(RouteAction action, string label, string note, bool usable)
        {
            int i = (int)action;
            labels[i].text = label;
            labels[i].alpha = usable ? 1 : .45f;
            notes[i].text = note;
            buttons[i].interactable = usable;
        }
    }
}
