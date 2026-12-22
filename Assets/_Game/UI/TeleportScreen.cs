using System.Collections.Generic;
using System.Globalization;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// One destination as a tile: picture, name, distance in metres and as a bar (or the reason why it cannot be used).
    /// Shared by the list of the base teleporter and the window of a field teleporter.
    /// </summary>
    internal sealed class TeleportRow
    {
        private const float Pad = 12, MetresWidth = 72, NameHeight = 18;
        public readonly Button Button;
        private readonly TextMeshProUGUI metres, name, reason;
        private readonly Image picture;
        private readonly UiShape bar;
        private readonly float height;

        public TeleportRow(RectTransform parent, float x, float y, float w, float h, UnityEngine.Events.UnityAction action)
        {
            height = h;
            // The tile's own label carries the distance (tests read the first text of the row).
            (Button, metres) = ScreenKit.Pill(parent, x, y, w, h, 12, action);
            var rect = (RectTransform)Button.transform;
            // The selection scale grows from the pivot: centred, so the highlighted row stays symmetric in the card.
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition += new Vector2(w * .5f, -h * .5f);
            metres.name = "Meter";
            metres.alignment = TextAlignmentOptions.MidlineRight;
            metres.rectTransform.anchoredPosition = new Vector2(w - Pad - MetresWidth, -3);
            metres.rectTransform.sizeDelta = new Vector2(MetresWidth, NameHeight);
            float side = h - 10, textX = Pad + side + 8, textW = w - textX - Pad;
            picture = UiKit.Picture(rect, "Bild", null, Pad, 5, side, side);
            name = Label(rect, "Name", textX, textW - MetresWidth - 6, 13, UiKit.Paper, TextRole.Value, true);
            reason = Label(rect, "Zustand", textX, textW, 12, UiKit.Selection, TextRole.Caption, false);
            reason.rectTransform.anchoredPosition = new Vector2(textX, -(h - 19));
            reason.rectTransform.sizeDelta = new Vector2(textW, 16);
            bar = UiGauges.Stack(rect, "Entfernung", textX, h - 14, textW, 5);
            Button.gameObject.SetActive(false);
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, float x, float w, int size, Color32 colour, TextRole role, bool bold)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, 3, w, NameHeight, size, colour, role, bold);
            label.name = name;
            return label;
        }

        /// <summary>Shows a destination; a distance below 0 is not known, a reason key locks the row.</summary>
        public void Fill(Sprite image, string title, float distance, float farthest, string reasonKey)
        {
            bool usable = reasonKey == null, measured = distance >= 0;
            Button.gameObject.SetActive(true);
            Button.interactable = usable;
            picture.sprite = image;
            var tint = picture.color;
            tint.a = usable ? 1 : .45f;
            picture.color = tint;
            name.text = title;
            name.color = usable ? UiKit.Paper : UiKit.Muted;
            // Without a second line the name stands in the middle.
            float y = measured || !usable ? 3 : (height - NameHeight) * .5f;
            name.rectTransform.anchoredPosition = new Vector2(name.rectTransform.anchoredPosition.x, -y);
            metres.text = measured ? Localization.Format("unit.m", Mathf.RoundToInt(distance)) : string.Empty;
            reason.text = usable ? string.Empty : Localization.Text(reasonKey);
            bar.gameObject.SetActive(usable && measured);
            if (usable && measured) bar.SetPart(0, distance / Mathf.Max(1, farthest), UiKit.Cyan);
        }
    }

    /// <summary>
    /// Destination list of the base teleporter (FieldMenu.Teleport, plan §5): E at the base pad opens it. First row the
    /// orbital station, then one row per built field teleporter with its distance as number and bar
    /// (<see cref="TeleportTargets"/>); a pad that is being moved, switched off or without support is listed with its
    /// reason and cannot be chosen. The card is as high as its list. The list follows the building revision while it is
    /// open, so a pad that disappears leaves the list at once. A choice is checked again by
    /// <see cref="EarthMining.TeleportToField"/>; if the target is gone or blocked meanwhile, the player stays at the base
    /// with the reason. Esc/B/RMB close it. Rows are a fixed pool; texts are rebuilt only when buildings, language, input
    /// device or the whole-metre distances changed.
    /// </summary>
    public sealed class TeleportScreen : MonoBehaviour
    {
        public const string ObjectName = "Teleporterziele";
        /// <summary>Row buttons (test contract): <c>TeleportZiel:station</c> and <c>TeleportZiel:&lt;building id&gt;</c>.</summary>
        public const string RowPrefix = "TeleportZiel:";
        public const int MaxRows = 9;
        private const float Width = 448, RowHeight = 38, RowStep = 42, ListY = 64, RowMargin = 14, FooterSpace = 38;

        private EarthMining mining;
        private RectTransform veil, card, edge;
        private readonly TeleportRow[] rows = new TeleportRow[MaxRows];
        private readonly int[] ids = new int[MaxRows];
        private readonly List<TeleportTarget> targets = new List<TeleportTarget>(MaxRows);
        private TextMeshProUGUI title, hint, footer;
        private bool open;
        private int shownSignature = int.MinValue;

        /// <summary>Rows shown now: the station plus the listed field teleporters.</summary>
        public int RowCount { get; private set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out card, new Vector2(Width, CardHeight(1)));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 22);
            // Light strip on the left edge, as on the device window.
            var strip = UiKit.Box(card, 0, 14, 3, 10, UiKit.Cyan);
            strip.name = "Leuchtkante";
            edge = strip.rectTransform;
            title = UiKit.Label(card, UiKit.Font, 18, 8, Width - 36, 30, 20, UiKit.Paper, TextRole.Title, true);
            title.name = "Titel";
            hint = UiKit.Label(card, UiKit.Font, 18, 38, Width - 36, 18, 12, UiKit.Muted, TextRole.Caption);
            hint.name = "Hinweis";
            for (int i = 0; i < MaxRows; i++)
            {
                int index = i;
                rows[i] = new TeleportRow(card, RowMargin, ListY + i * RowStep, Width - 2 * RowMargin, RowHeight, () => Choose(index));
            }
            footer = ScreenKit.KeyHint(card, 18, 0, Width - 36, TextAlignmentOptions.MidlineLeft);
            footer.name = "Fußzeile";
        }

        private static float CardHeight(int used) => ListY + used * RowStep + FooterSpace;

        private void Choose(int index)
        {
            if (!mining || mining.Menu != FieldMenu.Teleport) return;
            if (ids[index] == 0)
            {
                mining.CloseMenu();
                mining.Travel();
                return;
            }
            // The target is checked again; a pad that vanished or lost its support keeps the player here with the reason
            // (the list stays open and shows the new state).
            if (mining.TeleportToField(ids[index])) return;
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

        /// <summary>Building revision, language, key names and the player's position in whole metres. No allocation.</summary>
        private int Signature()
        {
            unchecked
            {
                int hash = Localization.Revision;
                hash = hash * 31 + InputHints.Revision;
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
            // The list is operated by the event system: click or the pad's south button.
            string choose = InputHints.Short(InputHints.Scheme == InputScheme.Gamepad ? "<Gamepad>/buttonSouth" : "<Mouse>/leftButton");
            footer.text = UiText.Keys(Localization.Format("teleport.keys", choose, InputHints.Raw(GuideKey.Pause)));
            targets.Clear();
            if (mining.Buildings && mining.Sites != null && mining.Planet)
                TeleportTargets.List(mining.Buildings.Ledger, mining.Sites,
                    mining.Planet.transform.InverseTransformPoint(mining.CrewPosition), targets);
            float farthest = 1;
            for (int i = 0; i < targets.Count; i++) farthest = Mathf.Max(farthest, targets[i].Distance);
            Fill(0, 0, IconKit.Get(Icon.Teleport), Localization.Text("teleport.station"), -1, farthest, null);
            int used = 1;
            for (int i = 0; i < targets.Count && used < MaxRows; i++)
            {
                var target = targets[i];
                Fill(used++, target.Id, GameIcons.Build("teleporter"), Localization.Format("teleport.name", target.Number), target.Distance, farthest,
                    target.Usable ? null : target.ReasonKey);
            }
            for (int i = used; i < MaxRows; i++) rows[i].Button.gameObject.SetActive(false);
            RowCount = used;
            float height = CardHeight(used);
            card.sizeDelta = new Vector2(Width, height);
            edge.sizeDelta = new Vector2(3, height - 28);
            footer.rectTransform.anchoredPosition = new Vector2(18, -(height - 34));
            hint.text = targets.Count == 0 ? Localization.Text("teleport.noField") : Localization.Text("teleport.choose");
        }

        private void Fill(int index, int id, Sprite image, string name, float distance, float farthest, string reasonKey)
        {
            ids[index] = id;
            rows[index].Button.name = RowPrefix + (id == 0 ? "station" : id.ToString(CultureInfo.InvariantCulture));
            rows[index].Fill(image, name, distance, farthest, reasonKey);
        }
    }
}
