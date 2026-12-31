using System.Collections.Generic;
using System.Globalization;
using PlanetHarvest.Audio;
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
    /// Shared by the list of the base teleporter (inside a scrolling list: a click chooses) and the window of a field
    /// teleporter (a click travels). Works from about 40 px height; a higher row gets a larger picture and larger words.
    /// </summary>
    internal sealed class TeleportRow
    {
        private const float Pad = 12, MetresWidth = 80;
        public readonly Button Button;
        private readonly StationTile tile;
        private readonly TextMeshProUGUI metres, name, reason;
        private readonly Image picture;
        private readonly CasingGlide bar;
        private readonly float nameTop, nameAlone;

        public TeleportRow(RectTransform parent, float x, float y, float w, float h, UnityEngine.Events.UnityAction action, ScrollRect scroll = null)
        {
            tile = new StationTile(parent, "Ziel", x, y, w, h, action, scroll, scroll ? ButtonVoice.Pick : ButtonVoice.Click);
            Button = tile.Button;
            var rect = tile.Rect;
            bool large = h >= 60;
            float side = Mathf.Min(h - 12, 84), textX = Pad + side + 10, textW = w - textX - Pad, line = large ? 26 : 18, low = large ? 20 : 15;
            nameTop = large ? (h - line - low - 4) * .5f : 3;
            nameAlone = (h - line) * .5f;
            float lowTop = large ? nameTop + line + 4 : h - low - 4;
            // The first text of the row is the distance (tests read it).
            metres = CasingKit.Text(rect, "Meter", w - Pad - MetresWidth, nameTop, MetresWidth, line, large ? 17 : 14, CasingKit.Readout, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            picture = CasingKit.Picture(rect, "Bild", null, Pad, (h - side) * .5f, side, side, Color.white);
            name = CasingKit.Text(rect, "Name", textX, nameTop, textW - MetresWidth - 6, line, large ? 18 : 14, CasingKit.Cream, TextRole.Value, true);
            reason = CasingKit.Text(rect, "Zustand", textX, lowTop, textW, low, large ? 14 : 12, CasingKit.LampWarn, TextRole.Caption);
            bar = CasingGauges.Bar(rect, "Entfernung", textX, lowTop + (low - 6) * .5f, textW, 6, 1, CasingKit.Readout);
            Button.gameObject.SetActive(false);
        }

        /// <summary>Shows a destination; a distance below 0 is not known, a reason key locks the row.</summary>
        public void Fill(Sprite image, string title, float distance, float farthest, string reasonKey)
        {
            bool usable = reasonKey == null, measured = distance >= 0;
            Button.gameObject.SetActive(true);
            Button.interactable = usable;
            picture.sprite = image;
            picture.color = new Color(1, 1, 1, usable ? 1 : .45f);
            name.text = title;
            name.color = usable ? CasingKit.Cream : CasingKit.Dim;
            // Without a second line the name stands in the middle.
            name.rectTransform.anchoredPosition = new Vector2(name.rectTransform.anchoredPosition.x, -(measured || !usable ? nameTop : nameAlone));
            metres.text = measured ? Localization.Format("unit.m", Mathf.RoundToInt(distance)) : string.Empty;
            reason.text = usable ? string.Empty : Localization.Text(reasonKey);
            bar.gameObject.SetActive(usable && measured);
            if (usable && measured) bar.Set(distance / Mathf.Max(1, farthest));
        }

        /// <summary>The cyan frame of the chosen destination.</summary>
        public void Mark(bool on) => tile.Mark(on, CasingKit.Readout);
    }

    /// <summary>
    /// Destination list of the base teleporter (FieldMenu.Teleport, plan §5): E at the base pad opens it. First row the
    /// orbital station, then one row per built field teleporter with its distance as number and bar
    /// (<see cref="TeleportTargets"/>); a pad that is being moved, switched off or without support is listed with its
    /// reason and cannot be chosen. A click chooses a row, the yellow key <see cref="TravelName"/> travels there. The window is
    /// as high as its list (from five rows on the list scrolls). The list follows the building revision while it is
    /// open, so a pad that disappears leaves the list at once. The journey is checked again by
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
        public const string TravelName = "Teleport:Reisen";
        private const float Width = 480, Body = Width - CasingKit.Pad * 2, RowHeight = 72, RowStep = 78, FooterHeight = 28;
        private const int Visible = 4;

        private EarthMining mining;
        private CasingWindow window;
        private Image glass;
        private ScrollRect list;
        private CasingKey travel;
        private readonly TeleportRow[] rows = new TeleportRow[MaxRows];
        private readonly int[] ids = new int[MaxRows];
        private readonly List<TeleportTarget> targets = new List<TeleportTarget>(MaxRows);
        private TextMeshProUGUI footer;
        private bool open;
        private int shownSignature = int.MinValue, shownRows = -1;
        /// <summary>Row the key travels to, and the building it stands for (0 = station).</summary>
        private int chosen, chosenId;

        /// <summary>Rows shown now: the station plus the listed field teleporters.</summary>
        public int RowCount { get; private set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            window = CasingFrame.Window(screen, ObjectName, new Vector2(Width, CardHeight(1)), WindowPlace.Centre, () => mining.CloseMenu(), true);
            glass = CasingKit.Pane(window.Main, "Glas", 0, 0, Body, GlassHeight(1), false);
            list = CasingControls.Scroll(glass.rectTransform, "Ziele", 8, 8, Body - 16, ListHeight(1));
            for (int i = 0; i < MaxRows; i++)
            {
                int index = i;
                rows[i] = new TeleportRow(list.content, 0, i * RowStep, Body - 16 - CasingControls.ScrollInset, RowHeight, () => Choose(index), list);
            }
            footer = CasingKit.Text(glass.rectTransform, "Fußzeile", 16, 0, Body - 32, FooterHeight, 13, CasingKit.Dim, TextRole.Hint);
            travel = CasingControls.Key(window.Main, TravelName, 0, 0, Body, CasingKit.KeyHeight, Travel, KeyLook.Primary, ButtonVoice.Click, 18);
        }

        // The list keeps 4 px to its upper and lower edge.
        private static float ListHeight(int used) => Mathf.Min(used, Visible) * RowStep - (RowStep - RowHeight) + 8;
        private static float GlassHeight(int used) => 8 + ListHeight(used) + FooterHeight + 8;
        private static float CardHeight(int used) =>
            CasingFrame.FullHead + CasingKit.Gap + GlassHeight(used) + CasingKit.Gap + CasingKit.KeyHeight + CasingKit.Pad;

        /// <summary>The window grows and shrinks with its list.</summary>
        private void Lay(int used)
        {
            if (shownRows == used) return;
            shownRows = used;
            window.Resize(new Vector2(Width, CardHeight(used)));
            Size(glass, GlassHeight(used));
            Size((Image)list.GetComponent<Graphic>(), ListHeight(used));
            footer.rectTransform.anchoredPosition = new Vector2(16, -(GlassHeight(used) - FooterHeight - 4));
            travel.Rect.anchoredPosition = new Vector2(0, -(GlassHeight(used) + CasingKit.Gap));
            CasingControls.SetScrollHeight(list, used * RowStep - (RowStep - RowHeight));
        }

        private static void Size(Image plate, float height)
        {
            plate.rectTransform.sizeDelta = new Vector2(plate.rectTransform.sizeDelta.x, height);
            CasingKit.Slice(plate, plate.sprite);
        }

        /// <summary>A row was clicked. With a gamepad the focus moves on to the key, so a second press travels.</summary>
        private void Choose(int index)
        {
            Mark(index);
            var events = EventSystem.current;
            if (events && InputHints.Scheme == InputScheme.Gamepad) events.SetSelectedGameObject(travel.Object);
        }

        private void Mark(int index)
        {
            chosen = index;
            chosenId = ids[index];
            for (int i = 0; i < MaxRows; i++) rows[i].Mark(i == index);
        }

        /// <summary>The yellow key: travels to the chosen row.</summary>
        private void Travel()
        {
            if (!mining || mining.Menu != FieldMenu.Teleport) return;
            if (chosenId == 0)
            {
                mining.CloseMenu();
                mining.Travel();
                return;
            }
            // The target is checked again; a pad that vanished or lost its support keeps the player here with the reason
            // (the list stays open and shows the new state).
            if (mining.TeleportToField(chosenId)) return;
            shownSignature = int.MinValue;
        }

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Teleport;
            if (wanted != open)
            {
                open = wanted;
                if (!open) window.Reset();
                window.Root.gameObject.SetActive(open);
                shownSignature = int.MinValue;
                chosenId = 0;
                if (open) window.Root.SetAsLastSibling();
            }
            if (!open) return;
            if (Signature() == shownSignature) return;
            Refresh();
            if (EventSystem.current && (!EventSystem.current.currentSelectedGameObject ||
                    !EventSystem.current.currentSelectedGameObject.activeInHierarchy))
                EventSystem.current.SetSelectedGameObject(rows[chosen].Button.gameObject);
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
            window.SetTitle(Localization.Text("teleport.title"));
            travel.SetText(Localization.Text("teleport.travel"));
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
            Lay(used);
            // The choice follows its pad; when that is gone or blocked, it falls back to the station.
            int at = 0;
            for (int i = 0; i < used; i++) if (ids[i] == chosenId && rows[i].Button.interactable) at = i;
            Mark(at);
            bool none = targets.Count == 0;
            window.SetStatus(Localization.Text(none ? "teleport.noField" : "teleport.choose"), none ? CasingKit.LampWarn : CasingKit.LampOk, false);
        }

        private void Fill(int index, int id, Sprite image, string name, float distance, float farthest, string reasonKey)
        {
            ids[index] = id;
            rows[index].Button.name = RowPrefix + (id == 0 ? "station" : id.ToString(CultureInfo.InvariantCulture));
            rows[index].Fill(image, name, distance, farthest, reasonKey);
        }
    }
}
