using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Scene side of the tutorial: reads the live game into a <see cref="TutorialState"/>, notices what leaves no trace
    /// (a window opened, a walk, a sale) and asks <see cref="Tutorial"/> for the step to show. One instance belongs to the
    /// HUD; the next-step card, the way mark and the guide page all read it, so they can never disagree. Counters are
    /// compared, no events; after a world was loaded nothing counts as just done.
    /// </summary>
    public sealed class TutorialGuide
    {
        private readonly EarthMining mining;
        private int world = -1, slot;
        private long soldSeen;
        private int standingSeen;
        private Vector3 walkedFrom;
        private float walked, onwardShown, lookedAt;
        private bool guest, hadStep, started;
        private TutorialChapter chapterSeen;
        private TutorialSeen marks;
        private TutorialState state;
        private string text, heading;
        private int textStamp = -1;
        private TutorialStep textStep;
        private long textMissing = -1;

        public TutorialGuide(EarthMining owner) => mining = owner;

        /// <summary>The state the last look read (the guide page lists every step against it).</summary>
        public ref readonly TutorialState State => ref state;
        /// <summary>A step is open; false once the tutorial is through.</summary>
        public bool HasStep { get; private set; }
        public TutorialStep Step { get; private set; }
        public TutorialChapter Chapter => Tutorial.Chapter(Step);
        /// <summary>The hints show on the card (switch on the guide page, kept on this machine).</summary>
        public bool Tips => TutorialMemory.Current.Tips;
        /// <summary>A chapter was finished by the last look, and which; the HUD says so once.</summary>
        public bool ChapterDone { get; private set; }
        public TutorialChapter DoneChapter { get; private set; }
        /// <summary>The last step was finished by the last look.</summary>
        public bool Finished { get; private set; }
        public TutorialText.Facts Facts => new TutorialText.Facts(
            mining.Beams ? mining.Beams.RangeOf(mining.Beams.BuildTier) : 0, mining.Beams ? mining.Beams.PortRange : 0);

        /// <summary>Card text of the open step; rebuilt only when the step, the missing credits, the keys or the language change.</summary>
        public string Text
        {
            get
            {
                long missing = Tutorial.Short(Step, state);
                int stamp = Localization.Revision * 397 ^ InputHints.Revision;
                if (text == null || textStep != Step || textMissing != missing || textStamp != stamp)
                {
                    textStep = Step;
                    textMissing = missing;
                    textStamp = stamp;
                    text = TutorialText.Card(Step, state, Facts);
                    heading = TutorialText.Heading(Chapter);
                }
                return text;
            }
        }

        /// <summary>"KAPITEL 2/5 · TRICHTER" of the open step (valid after <see cref="Text"/>).</summary>
        public string Heading => heading;

        /// <summary>Share of the open chapter that is done (0 … 1).</summary>
        public float ChapterShare
        {
            get
            {
                int done = Tutorial.Progress(Chapter, state, out int total);
                return total > 0 ? (float)done / total : 0;
            }
        }

        public void SetTips(bool on) => TutorialMemory.Current.SetTips(on);

        /// <summary>The marks are those of the world that is loaded now (not before the first look at it).</summary>
        public bool Ready => mining && world >= 0 && world == mining.WorldLoads;
        /// <summary>This player has seen the planet from the cupola (<see cref="PlanetReveal"/>).</summary>
        public bool PlanetSeen => (marks & TutorialSeen.Planet) != 0;

        /// <summary>The planet was seen from the cupola: kept per save slot, for a guest once for all expeditions.</summary>
        public void NotePlanet()
        {
            if (!Ready || PlanetSeen) return;
            marks |= TutorialSeen.Planet;
            state.Seen = marks;
            if (guest) TutorialMemory.Current.RememberGuestPlanet();
            else TutorialMemory.Current.Remember(slot, marks);
        }

        /// <summary>
        /// One look at the game; called by the HUD at its own pace, also while a menu is open (that is when windows are
        /// seen). <paramref name="shown"/>: the card is on the screen, so reading time of the closing step counts.
        /// </summary>
        public void Look(bool shown)
        {
            ChapterDone = Finished = false;
            if (!mining || mining.Elevator == null || mining.Equipment == null) { HasStep = false; return; }
            var freight = mining.Elevator.Freight;
            var pack = mining.Inventory;
            float now = Time.unscaledTime, passed = lookedAt > 0 ? Mathf.Min(now - lookedAt, .5f) : 0;
            lookedAt = now;
            bool fresh = world != mining.WorldLoads;
            if (fresh) Begin(freight, pack);

            const long unit = HarvestInventory.CubicMetre;
            var contract = freight.Contracts.Current;
            state.Carried = pack.Amount / unit;
            state.PackFull = pack.Free <= 0;
            state.StageProgress = freight.StageProgressTotal / unit;
            state.StageFull = contract != null && freight.StageProgressTotal >= contract.RequiredVolume;
            state.Covered = contract != null;
            if (contract != null)
            {
                var requirements = contract.Requirements;
                for (int i = 0; i < requirements.Count; i++)
                    if (pack.AmountOf(requirements[i].Material) + freight.StageProgress(requirements[i].Material) < requirements[i].Volume)
                        state.Covered = false;
            }
            state.Delivered = freight.TotalDelivered / unit;
            var fire = freight.CheckFire();
            state.FireReady = fire == FireCheck.Ready || fire == FireCheck.Held;
            state.ShotFlying = freight.ShotFlying;
            state.Contracts = freight.CompletedContracts;
            state.Credits = freight.Credits;
            state.OnStation = mining.Location == CrewLocation.Station;
            state.ToolStages = Onboarding.ToolStagesBought(mining.Equipment.Tools);
            state.PackLevel = mining.Equipment.Upgrades.Level(UpgradeAxis.Capacity);
            state.ToolStagePrice = Onboarding.CheapestToolStage(mining.Equipment.Tools, freight);
            state.PackPrice = mining.Equipment.Upgrades.NextPrice(UpgradeAxis.Capacity);

            bool fed = false;
            int standing = 0;
            state.FunnelStands = state.ChainHasMast = state.ChainHasTarget = false;
            var beams = mining.Beams;
            if (beams)
            {
                state.FunnelPrice = beams.HopperPriceOf(beams.BuildTier);
                state.MastPrice = beams.MastPriceOf(beams.BuildTier);
                var lines = beams.Lines;
                for (int i = 0; i < lines.Count; i++)
                {
                    var line = lines[i];
                    standing += line.NodeCount;
                    if (line.NodeCount == 0) continue;
                    bool funnel = line.IsFunnel(0);
                    state.FunnelStands |= funnel;
                    state.ChainHasMast |= line.HasMast;
                    state.ChainHasTarget |= line.HasTarget;
                    fed |= funnel && (line.Chain.Delivered > 0 || line.Chain.Volume > 0 || line.Chain.Hopper.Amount > 0);
                }
            }
            state.Parts = (mining.Buildings ? mining.Buildings.Ledger.Count : 0) + (mining.Modules ? mining.Modules.Count : 0);
            standing += state.Parts;

            // What leaves no trace: seen now, or never.
            bool sold = freight.SoldCredits > soldSeen, removed = standingSeen >= 0 && standing < standingSeen;
            soldSeen = freight.SoldCredits;
            standingSeen = standing;
            if (!state.OnStation && (marks & TutorialSeen.Walked) == 0)
            {
                Vector3 here = mining.CrewPosition;
                float step = Vector3.Distance(here, walkedFrom);
                // A jump of several metres between two looks is a teleport or a load, no walk.
                if (step < 4) walked += step;
                walkedFrom = here;
            }
            if (shown && HasStep && Step == TutorialStep.Onward && mining.Menu == FieldMenu.Closed) onwardShown += passed;
            state.Seen = marks;
            var menu = mining.Menu;
            marks = Tutorial.Notice(state, sold, fed, removed, menu == FieldMenu.Shipping, menu == FieldMenu.Skills,
                menu == FieldMenu.Logistics || mining.LogisticsMode, menu == FieldMenu.Building, walked, onwardShown);
            state.Seen = marks;
            if (!guest) TutorialMemory.Current.Remember(slot, marks);

            bool had = hadStep;
            var chapter = chapterSeen;
            HasStep = Tutorial.Next(state, out var next);
            Step = next;
            if (started && !fresh && had)
            {
                if (!HasStep) Finished = true;
                else if (Chapter > chapter) { ChapterDone = true; DoneChapter = chapter; }
            }
            started = true;
            hadStep = HasStep;
            if (HasStep) chapterSeen = Chapter;
        }

        /// <summary>
        /// A world was loaded: counters start where it stands. A game without any progress forgets the marks of its slot,
        /// so a new expedition explains everything again; a guest keeps marks for the session only.
        /// </summary>
        private void Begin(EarthFreight freight, HarvestInventory pack)
        {
            world = mining.WorldLoads;
            slot = SaveSlots.Active;
            guest = mining.Crew != null && mining.Crew.IsGuest;
            marks = guest ? TutorialSeen.None : TutorialMemory.Current.Seen(slot);
            bool untouched = freight.CompletedContracts == 0 && freight.TotalDelivered == 0 && freight.Credits == 0 && pack.Amount == 0;
            if (untouched) marks = TutorialSeen.None;
            if (guest && TutorialMemory.Current.GuestPlanet) marks |= TutorialSeen.Planet;
            soldSeen = freight.SoldCredits;
            standingSeen = -1;
            walkedFrom = mining.CrewPosition;
            walked = onwardShown = 0;
            started = hadStep = false;
            text = null;
        }
    }
}
