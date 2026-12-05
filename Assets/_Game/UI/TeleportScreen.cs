using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Destination list of the base teleporter (FieldMenu.Teleport, plan §5): E at the base pad opens it. First row the
    /// orbital station, then one row per built field teleporter ("Feldteleporter 2 · 212 m", <see cref="TeleportTargets"/>);
    /// a pad that is being moved, switched off or without support is listed with its reason and cannot be chosen. The
    /// list follows the building revision while it is open, so a pad that disappears leaves the list at once. A choice
    /// is checked again by <see cref="EarthMining.TeleportToField"/>; if the target is gone or blocked meanwhile, the
    /// player stays at the base with the reason. Esc/B/RMB close it. Rows are a fixed pool; texts are rebuilt only when
    /// buildings, language or the whole-metre distances changed.
    /// </summary>
    public sealed class TeleportScreen : MonoBehaviour
    {
        public const string ObjectName = "Teleporterziele";
        /// <summary>Row buttons (test contract): <c>TeleportZiel:station</c> and <c>TeleportZiel:&lt;building id&gt;</c>.</summary>
        public const string RowPrefix = "TeleportZiel:";
        public const int MaxRows = 9;
        private const float Width = 640, RowHeight = 46, RowGap = 6, ListY = 96, RowMargin = 34;
        private const float Height = ListY + MaxRows * (RowHeight + RowGap) + 56;

        private sealed class Row
        {
            public int Id;
            public Button Button;
            public TextMeshProUGUI Label, State;
        }

        private EarthMining mining;
        private RectTransform veil, card;
        private readonly Row[] rows = new Row[MaxRows];
        private readonly List<TeleportTarget> targets = new List<TeleportTarget>(MaxRows);
        private TextMeshProUGUI title, hint, footer;
        private bool open;
        private int shownSignature = int.MinValue;

        /// <summary>Rows shown now: the station plus the listed field teleporters.</summary>
        public int RowCount { get; private set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);
            title = UiKit.Label(card, UiKit.Font, 28, 14, Width - 56, 36, 30, UiKit.Paper, TextRole.Title, true);
            title.name = "Titel";
            hint = UiKit.Label(card, UiKit.Font, 28, 56, Width - 56, 26, 14, UiKit.Mint, TextRole.Value, false);
            hint.name = "Hinweis";
            for (int i = 0; i < MaxRows; i++) rows[i] = MakeRow(ListY + i * (RowHeight + RowGap));
            footer = ScreenKit.KeyHint(card, 28, Height - 36, Width - 56, TextAlignmentOptions.Midline);
            footer.name = "Fußzeile";
        }

        private Row MakeRow(float y)
        {
            var row = new Row();
            TextMeshProUGUI label;
            // Margin for the selection scale: the highlighted row stays inside the card.
            (row.Button, label) = ScreenKit.Pill(card, RowMargin, y, Width - 2 * RowMargin, RowHeight, 16, () => Choose(row));
            // The selection scale grows from the pivot: centred, so the highlighted row stays symmetric in the card.
            var rect = (RectTransform)row.Button.transform;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition += new Vector2(rect.sizeDelta.x * .5f, -rect.sizeDelta.y * .5f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.margin = new Vector4(18, 0, 200, 0);
            row.Label = label;
            row.State = UiKit.Label((RectTransform)row.Button.transform, UiKit.Font, Width - 2 * RowMargin - 216, 4, 200, RowHeight - 8, 13, UiKit.Muted,
                TextRole.Body, false, TextAlignmentOptions.MidlineRight);
            row.State.name = "Zustand";
            row.State.raycastTarget = false;
            row.Button.gameObject.SetActive(false);
            return row;
        }

        private void Choose(Row row)
        {
            if (!mining || mining.Menu != FieldMenu.Teleport) return;
            if (row.Id == 0)
            {
                mining.CloseMenu();
                mining.Travel();
                return;
            }
            // The target is checked again; a pad that vanished or lost its support keeps the player here with the reason
            // (the list stays open and shows the new state).
            if (mining.TeleportToField(row.Id)) return;
            shownSignature = int.MinValue;
        }

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Teleport;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                shownSignature = int.MinValue;
                if (open) veil.SetAsLastSibling();
            }
            if (!open) return;
            if (Signature() == shownSignature) return;
            Refresh();
            if (EventSystem.current && (!EventSystem.current.currentSelectedGameObject ||
                    !EventSystem.current.currentSelectedGameObject.activeInHierarchy))
                EventSystem.current.SetSelectedGameObject(rows[0].Button.gameObject);
        }

        /// <summary>Building revision, language and the player's position in whole metres. No allocation.</summary>
        private int Signature()
        {
            unchecked
            {
                int hash = Localization.Revision;
                hash = hash * 31 + (mining.Buildings ? mining.Buildings.Revision : 0);
                Vector3 p = mining.Planet ? mining.Planet.transform.InverseTransformPoint(mining.CrewPosition) : Vector3.zero;
                hash = hash * 31 + Mathf.RoundToInt(p.x);
                hash = hash * 31 + Mathf.RoundToInt(p.y);
                hash = hash * 31 + Mathf.RoundToInt(p.z);
                return hash;
            }
        }

        private void Refresh()
        {
            shownSignature = Signature();
            title.text = Localization.Text("teleport.title");
            footer.text = UiText.Keys(Localization.Text("teleport.footer"));
            targets.Clear();
            if (mining.Buildings && mining.Sites != null && mining.Planet)
                TeleportTargets.List(mining.Buildings.Ledger, mining.Sites,
                    mining.Planet.transform.InverseTransformPoint(mining.CrewPosition), targets);
            Show(rows[0], 0, Localization.Text("teleport.station"), string.Empty, true);
            int used = 1;
            for (int i = 0; i < targets.Count && used < MaxRows; i++)
            {
                var target = targets[i];
                Show(rows[used++], target.Id, Localization.Format("teleport.field", target.Number, Mathf.RoundToInt(target.Distance)),
                    target.Usable ? string.Empty : Localization.Text(target.ReasonKey), target.Usable);
            }
            for (int i = used; i < MaxRows; i++) rows[i].Button.gameObject.SetActive(false);
            RowCount = used;
            hint.text = targets.Count == 0 ? Localization.Text("teleport.noField") : Localization.Text("teleport.choose");
        }

        private static void Show(Row row, int id, string label, string state, bool usable)
        {
            row.Id = id;
            row.Button.name = RowPrefix + (id == 0 ? "station" : id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            row.Button.gameObject.SetActive(true);
            row.Button.interactable = usable;
            row.Label.text = label;
            row.State.text = state;
        }
    }
}
