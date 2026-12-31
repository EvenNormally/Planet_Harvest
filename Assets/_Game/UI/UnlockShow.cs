using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The reveal after a finished stage: a plate at the top centre that lays out what the stage opened, card by card, and
    /// ends with what the next one is played for. It watches the number of finished stages, so host and guests show the
    /// same without any message, and stays silent when a world is loaded or joined. The same moment tells
    /// <see cref="UnlockMemory"/> what is new for the menus.
    /// <para>A canvas of its own like <see cref="ShotShow"/>: no part of the HUD, nothing to click, and it waits while a
    /// menu, the banner of a large shot or the finale has the screen (<see cref="UnlockTimeline"/>).</para>
    /// </summary>
    public sealed class UnlockShow : MonoBehaviour
    {
        private const float Width = 700, Height = 162, Side = 14, CardWidth = 130, CardHeight = 92, CardGap = 5.5f;

        private sealed class Slot
        {
            public RectTransform Rect;
            public Image Plate, Picture;
            public TextMeshProUGUI Name, Where;
            public Punch Punch;
        }

        private readonly UnlockTimeline timeline = new UnlockTimeline();
        private readonly List<UnlockCard> cards = new List<UnlockCard>();
        private readonly Slot[] slots = new Slot[UnlockTimeline.MaxCards];
        private EarthMining mining;
        private ShotShow shot;
        private GameObject overlay;
        private RectTransform plate;
        private CanvasGroup group;
        private TextMeshProUGUI title, more, next;
        private Punch punch;
        private int seenWorld = -1, seenStages, stage, shown, language = -1;
        private bool seenGuest;

        /// <summary>A reveal runs or waits for its turn.</summary>
        public bool Running => timeline.Running;
        /// <summary>The plate is on screen.</summary>
        public bool Visible => overlay && overlay.activeSelf;
        /// <summary>The stage it tells about.</summary>
        public int Stage => stage;
        public int CardsShown => Visible ? shown : 0;
        /// <summary>Everything the stage opened, in the order it is told.</summary>
        public IReadOnlyList<UnlockCard> Cards => cards;

        public void Initialize(EarthMining owner)
        {
            mining = owner;
            shot = GetComponent<ShotShow>();
            Build();
        }

        private void OnDestroy()
        {
            if (overlay) Destroy(overlay);
        }

        private void Update()
        {
            var freight = mining && mining.Elevator ? mining.Elevator.Freight : null;
            if (freight == null) return;
            Watch(freight);
            if (!timeline.Running) return;
            if (mining.FinaleDone) timeline.Stop();
            bool taken = mining.Menu != FieldMenu.Closed || (mining.Finale && mining.Finale.Playing) || (shot && (shot.Cutting || shot.BannerShown));
            timeline.Advance(Time.unscaledDeltaTime, taken);
            Draw(taken);
        }

        /// <summary>Compares the finished stages with the last look; a loaded or joined world only sets the count.</summary>
        private void Watch(EarthFreight freight)
        {
            int completed = freight.CompletedContracts;
            bool guest = mining.Crew != null && mining.Crew.IsGuest;
            if (seenWorld != mining.WorldLoads || seenGuest != guest || completed < seenStages)
            {
                seenWorld = mining.WorldLoads;
                seenGuest = guest;
                seenStages = completed;
                timeline.Stop();
                overlay.SetActive(false);
                UnlockMemory.Current.Begin(SaveSlots.Active, guest, completed, Packs);
                return;
            }
            if (completed == seenStages) return;
            while (seenStages < completed) UnlockMemory.Current.Announce(++seenStages, Packs);
            stage = completed;
            UnlockFeed.Build(stage, cards, Packs, freight.Program);
            shown = 0;
            timeline.Start(cards.Count);
            Fill();
        }

        private UpgradeCatalog Packs => mining.Equipment && mining.Equipment.Upgrades != null ? mining.Equipment.Upgrades.Catalog : null;

        // ------------------------------------------------------------------ picture

        private void Draw(bool taken)
        {
            bool visible = timeline.Visible && !taken;
            if (overlay.activeSelf != visible)
            {
                overlay.SetActive(visible);
                if (visible && shown == 0) punch.Play();
            }
            if (!visible) return;
            if (language != Localization.Revision) Fill();
            group.alpha = timeline.Alpha;
            int due = timeline.CardsShown;
            while (shown < due)
            {
                var slot = slots[shown];
                slot.Rect.gameObject.SetActive(true);
                slot.Punch.Play(1.6f);
                SoundBoard.Play(SoundId.UnlockCard, 1, UnlockTimeline.Pitch(shown));
                shown++;
            }
            if (timeline.NextShown == next.gameObject.activeSelf) return;
            next.gameObject.SetActive(true);
            more.gameObject.SetActive(cards.Count > UnlockTimeline.MaxCards);
        }

        /// <summary>Writes the texts and pictures of the stage; cards that are not out yet stay hidden.</summary>
        private void Fill()
        {
            language = Localization.Revision;
            title.text = Localization.Format("unlock.title", stage);
            more.text = cards.Count > slots.Length ? Localization.Format("unlock.more", cards.Count - slots.Length) : string.Empty;
            var contracts = mining.Elevator.Freight.Program.Contracts;
            next.text = stage < contracts.Count
                ? Localization.Format("unlock.next", contracts[stage].Title, StageUnlocks.PrizeName(stage + 1))
                : Localization.Text("unlock.nextNone");
            int count = Mathf.Min(cards.Count, slots.Length);
            // A stage with few cards keeps them in the middle of the plate.
            float left = (Width - count * CardWidth - Mathf.Max(0, count - 1) * CardGap) / 2;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                slot.Rect.gameObject.SetActive(i < shown);
                if (i >= count) continue;
                var card = cards[i];
                bool prize = card.Group == UnlockGroup.Prize;
                // The pivot sits in the middle, so a card grows on the spot.
                slot.Rect.anchoredPosition = new Vector2(left + i * (CardWidth + CardGap) + CardWidth / 2, -(38 + CardHeight / 2));
                slot.Plate.color = prize ? UiKit.Selection : UiKit.Navy;
                slot.Picture.sprite = UnlockArt.Of(card, prize ? UiKit.OnBright : UiKit.Paper);
                slot.Name.text = UnlockFeed.Name(card);
                slot.Name.color = prize ? UiKit.OnBright : UiKit.Paper;
                slot.Where.text = UnlockFeed.Where(card);
                slot.Where.color = prize ? UiKit.OnBright : UiKit.Mint;
            }
            bool ending = timeline.NextShown;
            next.gameObject.SetActive(ending);
            more.gameObject.SetActive(ending && cards.Count > slots.Length);
        }

        private void Build()
        {
            overlay = new GameObject("Freischaltungen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            overlay.transform.SetParent(transform, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 41;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;
            plate = UiKit.Panel((RectTransform)overlay.transform, "Tafel", new Vector2(Width, Height), UiKit.Deep);
            plate.anchorMin = plate.anchorMax = plate.pivot = new Vector2(.5f, 1);
            // Below the compass and the messages (Toaster: 46 px down, 32 high).
            plate.anchoredPosition = new Vector2(0, -88);
            // The timeline sets the opacity; the kit's panel fader would fight over it.
            Destroy(plate.GetComponent<UiFader>());
            if (!plate.TryGetComponent(out group)) group = plate.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            punch = plate.gameObject.AddComponent<Punch>();
            var font = UiKit.Font;
            title = UiKit.Label(plate, font, 150, 7, Width - 300, 28, 20, UiKit.Orange, TextRole.Title, true, TextAlignmentOptions.Center);
            title.name = "Titel";
            more = UiKit.Label(plate, font, Width - Side - 130, 9, 130, 24, 13, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            more.name = "Weitere";
            next = UiKit.Label(plate, font, Side, 133, Width - 2 * Side, 24, 14, UiKit.Mint, TextRole.Caption, true, TextAlignmentOptions.Center);
            next.name = "Als Nächstes";
            for (int i = 0; i < slots.Length; i++) slots[i] = MakeSlot(i, font);
            overlay.SetActive(false);
        }

        private Slot MakeSlot(int index, TMP_FontAsset font)
        {
            var slot = new Slot { Plate = UiKit.Box(plate, 0, 0, CardWidth, CardHeight, UiKit.Navy) };
            slot.Plate.name = "Karte " + index;
            UiKit.Round(slot.Plate, 14);
            slot.Rect = slot.Plate.rectTransform;
            slot.Rect.pivot = new Vector2(.5f, .5f);
            slot.Picture = UiKit.Picture(slot.Rect, "Bild", null, (CardWidth - 38) / 2, 5, 38, 38);
            // Two lines: "Gestein der Härte 3", "Uferpumpe: jetzt 2".
            slot.Name = UiKit.Label(slot.Rect, font, 5, 42, CardWidth - 10, 32, 13, UiKit.Paper, TextRole.Hint, true, TextAlignmentOptions.Center);
            slot.Name.name = "Name";
            slot.Where = UiKit.Label(slot.Rect, font, 5, 73, CardWidth - 10, 15, 11, UiKit.Mint, TextRole.Caption, false, TextAlignmentOptions.Center);
            slot.Where.name = "Ort";
            slot.Punch = slot.Rect.gameObject.AddComponent<Punch>();
            slot.Rect.gameObject.SetActive(false);
            return slot;
        }
    }
}
