using PlanetHarvest.Fun;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>Whoever holds the emote wheel open: the planet's <see cref="FunDriver"/> or the lobby's <see cref="LobbyEmotes"/>.</summary>
    public interface IEmoteWheelSource
    {
        bool WheelOpen { get; }
        /// <summary>Pointer in units of the wheel radius (y up).</summary>
        Vector2 Pointer { get; }
        /// <summary>The field under the pointer (-1 = none).</summary>
        int WheelSlot { get; }
    }

    /// <summary>
    /// The emote wheel (#543): eight fields round the crosshair while the emote key is held; the pointer of
    /// its source (<see cref="IEmoteWheelSource"/>) picks one, letting go plays it. A view only: which field lies where says
    /// <see cref="EmoteWheelRule"/>, what happens says the driver.
    /// </summary>
    public sealed class EmoteWheel : MonoBehaviour
    {
        public const string PanelName = "Emote.Rad";
        private const float Size = 520, Radius = 178, TileW = 124, TileH = 92, Hub = 128;

        private static readonly Icon[] Icons =
            { Icon.Hand, Icon.Cheer, Icon.Note, Icon.Clap, Icon.HighFive, Icon.Point, Icon.Seat, Icon.Shrug };

        private System.Func<IEmoteWheelSource> source;
        private RectTransform root, pointer;
        private CanvasGroup group;
        private readonly Image[] tiles = new Image[EmoteWheelRule.Slots];
        private readonly Image[] symbols = new Image[EmoteWheelRule.Slots];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[EmoteWheelRule.Slots];
        private readonly float[] grown = new float[EmoteWheelRule.Slots];
        private TextMeshProUGUI title, hint;
        private float shown;
        private int chosen = -2, language = -1;

        /// <summary>The field under the pointer as it is drawn (-1 = none; tests).</summary>
        public int Chosen => chosen;
        public bool Visible => root && root.gameObject.activeSelf;

        /// <param name="owner">Asked every frame, so a driver that appears later is found (called once per frame, kept by the caller).</param>
        public void Initialize(System.Func<IEmoteWheelSource> owner, RectTransform screen)
        {
            source = owner;
            root = (RectTransform)new GameObject(PanelName, typeof(RectTransform)).transform;
            root.SetParent(screen, false);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.sizeDelta = new Vector2(Size, Size);
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            float middle = Size * .5f;
            for (int i = 0; i < EmoteWheelRule.Slots; i++)
            {
                EmoteWheelRule.Direction(i, out float x, out float y);
                var tile = UiKit.Box(root, middle + x * Radius - TileW * .5f, middle - y * Radius - TileH * .5f, TileW, TileH, UiKit.Deep);
                tile.name = "Feld." + EmoteWheelRule.Entries[i].Id;
                UiKit.Round(tile, 20);
                // grow from the middle of the tile
                var rect = tile.rectTransform;
                rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition += new Vector2(TileW * .5f, -TileH * .5f);
                symbols[i] = UiKit.Picture(rect, "Symbol", IconKit.Get(Icons[i], UiKit.Paper), TileW * .5f - 20, 10, 40, 40);
                labels[i] = UiKit.Label(rect, UiKit.Font, 4, 54, TileW - 8, 28, 16, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.Center);
                tiles[i] = tile;
            }
            var hub = UiKit.Box(root, middle - Hub * .5f, middle - Hub * .5f, Hub, Hub, UiKit.Deep);
            hub.name = "Mitte";
            UiKit.Round(hub, Hub * .5f);
            title = UiKit.Label(hub.rectTransform, UiKit.Font, 6, 34, Hub - 12, 30, 17, UiKit.Selection, TextRole.Heading, true, TextAlignmentOptions.Center);
            hint = UiKit.Label(hub.rectTransform, UiKit.Font, 10, 66, Hub - 20, 34, 12, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.Center);
            var dot = UiKit.Box(root, 0, 0, 16, 16, UiKit.Selection);
            dot.name = "Zeiger";
            UiKit.Round(dot, 8);
            pointer = dot.rectTransform;
            pointer.anchorMin = pointer.anchorMax = pointer.pivot = new Vector2(.5f, .5f);
            root.gameObject.SetActive(false);
        }

        private void Write()
        {
            for (int i = 0; i < EmoteWheelRule.Slots; i++) labels[i].text = Localization.Text(EmoteWheelRule.Entries[i].Key);
            hint.text = Localization.Text("emote.release");
        }

        private void LateUpdate()
        {
            var fun = source?.Invoke();
            bool open = fun != null && fun.WheelOpen;
            shown = UiMotion.Approach(shown, open ? 1 : 0, Time.unscaledDeltaTime * 2);
            if (!open && shown < .02f)
            {
                if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
                shown = 0;
                chosen = -2;
                return;
            }
            if (!root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
                root.SetAsLastSibling();
            }
            if (language != Localization.Revision)
            {
                language = Localization.Revision;
                Write();
                chosen = -2;
            }
            group.alpha = shown;
            root.localScale = Vector3.one * Mathf.Lerp(.9f, 1, shown);
            if (!open) return;
            Vector2 at = fun.Pointer;
            pointer.anchoredPosition = at * (Radius - 34);
            int slot = fun.WheelSlot;
            for (int i = 0; i < EmoteWheelRule.Slots; i++)
            {
                grown[i] = UiMotion.Approach(grown[i], i == slot ? 1 : 0, Time.unscaledDeltaTime * 2);
                tiles[i].rectTransform.localScale = Vector3.one * (1 + grown[i] * .1f);
            }
            if (slot == chosen) return;
            chosen = slot;
            for (int i = 0; i < EmoteWheelRule.Slots; i++)
            {
                bool on = i == slot;
                tiles[i].color = on ? (Color)UiKit.Orange : (Color)UiKit.Deep;
                labels[i].color = on ? (Color)UiKit.Deep : (Color)UiKit.Paper;
                symbols[i].sprite = IconKit.Get(Icons[i], on ? UiKit.Deep : UiKit.Paper);
            }
            title.text = slot >= 0 ? Localization.Text(EmoteWheelRule.Entries[slot].Key) : Localization.Text("emote.title");
            if (slot >= 0) Audio.SoundBoard.Play(Audio.SoundId.UiHover);
        }
    }
}
