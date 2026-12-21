using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Shipping terminal at the tower foot (FieldMenu.Shipping): every unlocked container with fill (m³ and %), the
    /// value of its load, what the current contract still needs, "Send now" and an auto-shipping switch; on the right
    /// the cabin state, the trip queue with the remaining time of the current trip and "Send contract". Every action
    /// goes through EarthMining, which asks the host when the player is a guest.
    /// </summary>
    public sealed class ShippingMenu : MonoBehaviour
    {
        private const float Width = 940, Height = 664, ListWidth = 580, RowHeight = 66;

        private sealed class Row
        {
            public MaterialId Material;
            public RectTransform Rect;
            public Image Icon, Fill, Frame;
            public TextMeshProUGUI Name, Amount, Value, Need, SendLabel, AutoLabel;
            public Button Send, Auto;
        }

        private EarthMining mining;
        private RectTransform veil, card, content, viewport;
        private readonly List<Row> rows = new List<Row>();
        private readonly List<Row> shown = new List<Row>();
        private TextMeshProUGUI title, subtitle, wallet, listHeading, cabinHeading, cabin, remaining, queueHeading, queue,
            contractHeading, contract, contractLabel, footer, platformHeading, platformStatus, lowerLabel;
        private Button contractButton, routesButton, lowerButton, logisticsButton;
        private TextMeshProUGUI routesLabel, logisticsLabel;
        private float nextRefresh;
        private int language = -1, mask = -1;
        private bool open;
        private bool? lowerShown;

        /// <summary>Visible container rows (tests).</summary>
        public int RowCount => shown.Count;
        public RectTransform Root => veil;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, "Versandterminal", out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);
            var logo = UiKit.Box(card, 26, 18, 46, 46, Color.white);
            logo.name = "Logo";
            logo.sprite = IconKit.Get(Icon.Teleport, UiKit.Orange);
            title = UiKit.Label(card, UiKit.Font, 84, 14, 360, 36, 30, UiKit.Paper, TextRole.Title, true);
            subtitle = UiKit.Label(card, UiKit.Font, 86, 52, 360, 18, 12, UiKit.Muted, TextRole.Caption, true);
            var coin = UiKit.Box(card, Width - 250, 24, 34, 34, Color.white);
            coin.name = "Credits-Symbol";
            coin.sprite = IconKit.Get(Icon.Credits);
            wallet = UiKit.Label(card, UiKit.Font, Width - 208, 20, 180, 42, 24, UiKit.Selection, TextRole.Value, true);
            // Drone routes of every sender (#240).
            (routesButton, routesLabel) = ScreenKit.Pill(card, Width - 480, 24, 210, 34, 14, () => { if (mining.Buildings) mining.Buildings.OpenCourierRoutes(); });
            routesButton.name = "Drohnenrouten";

            var list = ScreenKit.Panel(card, "Containerliste", 20, 84, ListWidth, 448);
            listHeading = ScreenKit.Heading(list.rectTransform, IconKit.Get(Icon.Backpack, UiKit.Cyan), 16, 12, ListWidth - 32);
            viewport = (RectTransform)new GameObject("Ansicht", typeof(RectTransform), typeof(RectMask2D)).transform;
            viewport.SetParent(list.rectTransform, false);
            viewport.anchorMin = viewport.anchorMax = viewport.pivot = new Vector2(0, 1);
            viewport.anchoredPosition = new Vector2(12, -52);
            viewport.sizeDelta = new Vector2(ListWidth - 24, 384);
            content = (RectTransform)new GameObject("Inhalt", typeof(RectTransform)).transform;
            content.SetParent(viewport, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
            content.sizeDelta = new Vector2(ListWidth - 24, 10);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            foreach (var spec in mining.Elevator.Freight.Program.Materials) rows.Add(MakeRow(spec.Id));

            float right = 20 + ListWidth + 16, side = Width - right - 20;
            var cabinPanel = ScreenKit.Panel(card, "Kabine", right, 84, side, 448);
            var p = cabinPanel.rectTransform;
            cabinHeading = ScreenKit.Heading(p, IconKit.Get(Icon.Machine, UiKit.Cyan), 16, 12, side - 32);
            cabin = UiKit.Label(p, UiKit.Font, 18, 48, side - 36, 26, 17, UiKit.Paper, TextRole.Value, true);
            remaining = UiKit.Label(p, UiKit.Font, 18, 76, side - 36, 22, 14, UiKit.Mint, TextRole.Value);
            queueHeading = UiKit.Label(p, UiKit.Font, 18, 108, side - 36, 22, 14, UiKit.Cyan, TextRole.Heading, true);
            queue = UiKit.Label(p, UiKit.Font, 18, 132, side - 36, 112, 14, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            contractHeading = UiKit.Label(p, UiKit.Font, 18, 252, side - 36, 22, 14, UiKit.Cyan, TextRole.Heading, true);
            contract = UiKit.Label(p, UiKit.Font, 18, 276, side - 36, 88, 13, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            (contractButton, contractLabel) = ScreenKit.Pill(p, 18, 380, side - 36, 48, 18, () => mining.RequestShipContract());
            ScreenKit.SetActive(contractButton, contractLabel, true);

            // #255: the platform sinks only on this button, once everything under it and its ramps is mined.
            var platformPanel = ScreenKit.Panel(card, "Plattform", 20, 544, Width - 40, 60);
            var q = platformPanel.rectTransform;
            platformHeading = UiKit.Label(q, UiKit.Font, 18, 8, 200, 20, 14, UiKit.Cyan, TextRole.Heading, true);
            platformStatus = UiKit.Label(q, UiKit.Font, 18, 30, Width - 360, 22, 13, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            (lowerButton, lowerLabel) = ScreenKit.Pill(q, Width - 320, 10, 260, 40, 16, () => mining.RequestLowerPlatform());
            lowerButton.name = "Plattform absenken";
            ScreenKit.SetActive(lowerButton, lowerLabel, false);
            // Logistics overview (#301), bottom left beside the key hints.
            (logisticsButton, logisticsLabel) = ScreenKit.Pill(card, 20, Height - 50, 230, 36, 14, () => mining.OpenMenu(FieldMenu.Logistics));
            logisticsButton.name = "Logistikübersicht";
            footer = ScreenKit.KeyHint(card, 270, Height - 52, Width - 290, TextAlignmentOptions.MidlineRight);
        }

        private Row MakeRow(MaterialId material)
        {
            var row = new Row { Material = material };
            row.Frame = UiKit.Box(content, 0, 0, ListWidth - 36, RowHeight - 8, UiKit.DeepTile);
            row.Frame.name = "Container " + material;
            UiKit.Round(row.Frame, 14);
            row.Rect = row.Frame.rectTransform;
            row.Icon = UiKit.Box(row.Rect, 8, 7, 44, 44, Color.white);
            row.Icon.name = "Symbol";
            row.Icon.sprite = GameIcons.Material(material);
            row.Icon.preserveAspect = true;
            row.Name = UiKit.Label(row.Rect, UiKit.Font, 60, 4, 170, 24, 16, UiKit.Paper, TextRole.Value, true);
            row.Fill = ScreenKit.Bar(row.Rect, 60, 32, 170, 12);
            row.Amount = UiKit.Label(row.Rect, UiKit.Font, 238, 26, 112, 24, 13, UiKit.Paper, TextRole.Value);
            row.Value = UiKit.Label(row.Rect, UiKit.Font, 238, 4, 112, 22, 13, UiKit.Selection, TextRole.Value, true);
            row.Need = UiKit.Label(row.Rect, UiKit.Font, 60, 44, 290, 14, 11, UiKit.Mint, TextRole.Caption);
            row.Need.rectTransform.sizeDelta = new Vector2(170, 14);
            (row.Send, row.SendLabel) = ScreenKit.Pill(row.Rect, 360, 5, 90, 24, 13, () => mining.RequestShip(material));
            (row.Auto, row.AutoLabel) = ScreenKit.Pill(row.Rect, 360, 32, 180, 22, 12,
                () => mining.RequestAutoShip(material, !mining.Elevator.Freight.AutoShip(material)));
            row.Send.GetComponent<RectTransform>().sizeDelta = new Vector2(180, 24);
            row.SendLabel.rectTransform.sizeDelta = new Vector2(160, 22);
            row.Rect.gameObject.SetActive(false);
            return row;
        }

        private void Translate()
        {
            if (language == Localization.Revision) return;
            language = Localization.Revision;
            title.text = Localization.Text("ship.title");
            subtitle.text = Localization.Text("ship.subtitle");
            listHeading.text = Localization.Text("ship.containers");
            cabinHeading.text = Localization.Text("ship.cabin");
            queueHeading.text = Localization.Text("ship.queue");
            contractHeading.text = Localization.Text("ship.contract");
            contractLabel.text = Localization.Text("ship.sendContract");
            platformHeading.text = Localization.Text("platform.heading");
            lowerLabel.text = Localization.Text("platform.lowerButton");
            footer.text = UiText.Keys(Localization.Text("ship.keys"));
            foreach (var row in rows)
            {
                row.Name.text = row.Material.Name();
                row.SendLabel.text = Localization.Text("ship.send");
            }
            mask = -1;
        }

        private void LayoutRows(EarthFreight freight)
        {
            if (mask == freight.Unlocks.Mask) return;
            mask = freight.Unlocks.Mask;
            shown.Clear();
            foreach (var row in rows)
            {
                bool unlocked = freight.Unlocks.IsUnlocked(row.Material);
                row.Rect.gameObject.SetActive(unlocked);
                if (!unlocked) continue;
                row.Rect.anchoredPosition = new Vector2(0, -shown.Count * RowHeight);
                shown.Add(row);
            }
            content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(10, shown.Count * RowHeight - 8));
            // Gamepad: up/down walks the rows, left/right switches between send and auto.
            for (int i = 0; i < shown.Count; i++)
            {
                var up = i > 0 ? shown[i - 1] : null;
                var down = i + 1 < shown.Count ? shown[i + 1] : null;
                shown[i].Send.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnUp = up?.Send, selectOnDown = shown[i].Auto,
                    selectOnRight = contractButton
                };
                shown[i].Auto.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnUp = shown[i].Send, selectOnDown = down?.Send ?? (Selectable)contractButton,
                    selectOnRight = contractButton
                };
            }
            contractButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnLeft = shown.Count > 0 ? shown[0].Send : null, selectOnDown = lowerButton
            };
            lowerButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = contractButton };
        }

        private void Refresh()
        {
            var freight = mining.Elevator.Freight;
            const long unit = HarvestInventory.CubicMetre;
            LayoutRows(freight);
            wallet.text = Localization.Format("inv.credits", freight.Credits);
            routesLabel.text = Localization.Text("courier.open");
            logisticsLabel.text = Localization.Text("logistics.open");
            ScreenKit.SetActive(routesButton, routesLabel, mining.Buildings && mining.Buildings.Ledger.CountOf(Buildings.BuildingKind.DroneSender) > 0);
            foreach (var row in shown)
            {
                var bin = freight.Container(row.Material);
                float share = (float)bin.Amount / bin.Capacity;
                ScreenKit.SetBar(row.Fill, share, 170);
                row.Amount.text = Localization.Format("ship.fill", bin.Amount / unit, bin.Capacity / unit, share * 100);
                row.Value.text = Localization.Format("ship.value", freight.ValueOf(row.Material));
                long need = freight.NeededForContract(row.Material);
                row.Need.text = need > 0 ? Localization.Format("ship.need", (need + unit - 1) / unit) : string.Empty;
                bool auto = freight.AutoShip(row.Material);
                row.AutoLabel.text = Localization.Text(auto ? "ship.autoOn" : "ship.autoOff");
                ScreenKit.SetActive(row.Auto, row.AutoLabel, auto);
                bool queued = freight.IsQueued(row.Material);
                row.Send.interactable = !queued && bin.Amount >= System.Math.Min(EarthFreight.MinimumShipment, bin.Capacity);
                if (queued) row.SendLabel.text = Localization.Text("ship.queued");
                else row.SendLabel.text = Localization.Text("ship.send");
                ScreenKit.Rim(row.Frame, need > 0 ? new Color32(128, 236, 196, 150) : new Color32(255, 255, 255, 40), need > 0 ? 3 : 2);
            }
            cabin.text = freight.Flying == MaterialId.None ? Localization.Text("ship.cabinIdle")
                : freight.Returning ? Localization.Text("hud.cabinDown") : Localization.Format("hud.cabinUp", freight.Flying.Name());
            remaining.text = freight.Flying == MaterialId.None ? string.Empty : Localization.Format("ship.remaining", freight.TripRemaining);
            var lines = new System.Text.StringBuilder();
            if (freight.Flying != MaterialId.None && !freight.Returning)
                lines.Append("> ").Append(Localization.Format("ship.inCabin", freight.Flying.Name(), freight.CabinLoad / unit)).Append('\n');
            for (int i = 0; i < freight.Queue.Count && i < 5; i++)
                lines.Append(i + 1).Append(". ").Append(freight.Queue[i].Name()).Append("  ·  ")
                    .Append(freight.Container(freight.Queue[i]).Amount / unit).Append(" m³\n");
            if (freight.Queue.Count > 5) lines.Append(Localization.Format("ship.more", freight.Queue.Count - 5));
            if (lines.Length == 0) lines.Append(Localization.Text("ship.queueEmpty"));
            queue.text = lines.ToString();
            var current = freight.Contracts.Current;
            if (current == null) contract.text = Localization.Text("hud.contractsDone");
            else
            {
                var text = new System.Text.StringBuilder(current.Title).Append('\n');
                foreach (var requirement in current.Requirements)
                    text.Append(requirement.Material.Name()).Append(' ').Append(freight.Contracts.Progress(requirement.Material) / unit)
                        .Append('/').Append(requirement.CubicMetres).Append(" m³\n");
                contract.text = text.ToString();
            }
            contractButton.interactable = current != null;
            RefreshPlatform();
        }

        /// <summary>Platform strip: why it cannot sink yet, or the button (measured at most once a second).</summary>
        private void RefreshPlatform()
        {
            var elevator = mining.Elevator;
            var check = elevator.LowerStatus(out float drop);
            string key = check == Logistics.LowerCheck.Busy && elevator.LowerRequested ? "platform.requested" : Logistics.EarthElevator.LowerKey(check);
            platformStatus.text = Localization.Format(key, drop);
            bool ready = check == Logistics.LowerCheck.Ready;
            if (ready == lowerShown) return;
            lowerShown = ready;
            ScreenKit.SetActive(lowerButton, lowerLabel, ready);
            lowerButton.interactable = ready;
        }

        private void LateUpdate()
        {
            if (!mining || mining.Elevator == null) return;
            Translate();
            bool wanted = mining.Menu == FieldMenu.Shipping;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                if (open)
                {
                    mask = -1;
                    lowerShown = null;
                    Refresh();
                    EventSystem.current?.SetSelectedGameObject(contractButton.gameObject);
                }
            }
            if (!open || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .1f;
            Refresh();
            KeepSelectionVisible();
        }

        /// <summary>Scrolls the list so the gamepad selection stays inside the viewport.</summary>
        private void KeepSelectionVisible()
        {
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (!selected || !selected.transform.IsChildOf(content)) return;
            var rect = (RectTransform)selected.transform.parent;
            float top = -rect.anchoredPosition.y, bottom = top + RowHeight;
            float view = viewport.rect.height, offset = content.anchoredPosition.y;
            if (top < offset) offset = top;
            else if (bottom > offset + view) offset = bottom - view;
            content.anchoredPosition = new Vector2(0, Mathf.Max(0, offset));
        }
    }
}
