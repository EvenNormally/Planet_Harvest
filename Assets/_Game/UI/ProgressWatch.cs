using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Net;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Scene side of the small successes between two shots: the marks of the planet, the moments of a stage, achievements,
    /// times and the pinned goal. Belongs to the HUD, which asks it with every refresh. It only compares the state of this
    /// machine with the last look (no events, nothing sent), so solo, host and guest work the same way, and after a world
    /// was loaded or joined nothing counts as just happened. Credits are paid elsewhere (Mining/EarthMiningMarks).
    /// </summary>
    public sealed class ProgressWatch
    {
        /// <summary>Seconds between two looks at what changes slowly.</summary>
        private const float SlowSeconds = .5f;

        private readonly EarthMining mining;
        private readonly Toaster toaster;
        private readonly StatusChips chips;
        private readonly ContractStrip strip;
        private readonly MinigameView minigame;
        private readonly StageBeats beats = new StageBeats();
        private readonly AchievementWatch deeds = new AchievementWatch();
        private readonly GoalHoldings holdings;
        private int world = -1, markLevel, contracts, bestScores;
        private int highFives, tableWins, highFivesStart, tableWinsStart, bestScoresStart;
        private int digsSeen = -1, findsSeen = -1, builtSeen = -1, cities, cityCount, finds;
        private bool guest, finaleSeen;
        private float nextSlow;
        private string goalKey;
        private StageUnlock goalUnlock;
        private GoalState goalState;
        private string goalText;
        private long goalMissing = -1;
        private int goalStamp = -1;
        private AchievementFacts facts;

        /// <summary>Takes earned achievements besides the local file (Steam, later); null = nobody.</summary>
        public static IAchievementSink Sink { get; set; }

        public ProgressWatch(EarthMining owner, Toaster messages, StatusChips statusChips, ContractStrip contractStrip, MinigameView games)
        {
            mining = owner;
            toaster = messages;
            chips = statusChips;
            strip = contractStrip;
            minigame = games;
            holdings = new GoalHoldings(owner);
        }

        /// <summary>The page of the logbook for the running world; null on the title screen and before the first look.</summary>
        public LogbookPage Page => world >= 0 && world == mining.WorldLoads ? LogbookMemory.Current.Page : null;
        /// <summary>What the last look read (the logbook lists it).</summary>
        public ref readonly AchievementFacts Facts => ref facts;

        /// <summary>One look at the game, with the planet's progress the HUD has measured already.</summary>
        public void Look(in PlanetProgress planet)
        {
            // The planet behind the title screen is no expedition yet, and its slot is not chosen.
            if (mining.TitleOpen || mining.Elevator == null || mining.Equipment == null) return;
            var freight = mining.Elevator.Freight;
            // Joining turns this machine into a guest a moment before the host's world arrives: both begin anew.
            bool fresh = world != mining.WorldLoads || guest != (mining.Crew != null && mining.Crew.IsGuest);
            if (fresh) Begin(freight, planet);
            LookAtMarks(planet);
            LookAtStage(freight);
            if (!fresh && Time.unscaledTime < nextSlow) return;
            nextSlow = Time.unscaledTime + SlowSeconds;
            Keep();
            LookAtGoal();
            LookAtDeeds(freight, planet);
        }

        private void Begin(EarthFreight freight, in PlanetProgress planet)
        {
            world = mining.WorldLoads;
            guest = mining.Crew != null && mining.Crew.IsGuest;
            bool untouched = freight.CompletedContracts == 0 && freight.TotalDelivered == 0 && freight.Credits == 0 && mining.Inventory.Amount == 0;
            LogbookMemory.Current.Open(SaveSlots.Active, guest, untouched);
            RecordMemory.Current.Open(SaveSlots.Active, guest, untouched, freight.CompletedContracts, mining.FinaleDone);
            markLevel = mining.Marks != null ? mining.Marks.Level(planet.RemovedCells) : 0;
            contracts = freight.CompletedContracts;
            finaleSeen = mining.FinaleDone;
            beats.Reset();
            deeds.Begin();
            var fun = mining.Fun;
            highFives = highFivesStart = fun ? fun.HighFives : 0;
            tableWins = tableWinsStart = fun ? fun.TableWins : 0;
            bestScoresStart = minigame ? minigame.BestScores : 0;
            digsSeen = findsSeen = builtSeen = -1;
            goalKey = null;
            goalState = GoalState.None;
        }

        // ------------------------------------------------------------------ marks of the planet

        /// <summary>
        /// One message for the highest mark passed, with the premium of all of them. Where the cannon comments the same
        /// moment, its line stands alone.
        /// </summary>
        private void LookAtMarks(in PlanetProgress planet)
        {
            var marks = mining.Marks;
            if (marks == null || planet.RemovedCells < marks.NextAt(markLevel)) return;
            int from = markLevel;
            markLevel = marks.Level(planet.RemovedCells);
            if (markLevel <= from || mining.FinaleDone) return;
            chips.Lift(HudChip.Planet);
            var mark = marks.At(markLevel - 1);
            if (PlanetMarks.Commented(mark)) return;
            SoundBoard.Play(SoundId.Milestone);
            toaster.Show(MarkLine(marks, from, markLevel), mark.Great);
        }

        /// <summary>Message for the marks between two levels.</summary>
        public static string MarkLine(PlanetMarks marks, int from, int to)
        {
            var mark = marks.At(to - 1);
            string credits = Localization.Number(marks.CreditsBetween(from, to));
            string line = mark.Percent > 0 ? Localization.Format("mark.percent", mark.Percent, credits)
                : Localization.Format("mark.volume", Localization.Number(mark.Cells), credits);
            if (to >= marks.Count) return line;
            var next = marks.At(to);
            return line + "  ·  " + (next.Percent > 0 ? Localization.Format("mark.nextPercent", next.Percent)
                : Localization.Format("mark.nextVolume", Localization.Number(next.Cells)));
        }

        // ------------------------------------------------------------------ the running stage

        private void LookAtStage(EarthFreight freight)
        {
            if (beats.Look(freight, out var beat))
            {
                strip.Celebrate();
                toaster.Show(BeatLine(beat), false);
            }
            if (freight.CompletedContracts != contracts)
            {
                if (freight.CompletedContracts > contracts)
                    RecordMemory.Current.StageDone(freight.CompletedContracts, mining.PlaySeconds, !DeveloperMode.Tainted);
                contracts = freight.CompletedContracts;
            }
            if (mining.FinaleDone == finaleSeen) return;
            finaleSeen = mining.FinaleDone;
            if (finaleSeen) RecordMemory.Current.FinaleReached(mining.PlaySeconds, !DeveloperMode.Tainted);
        }

        public static string BeatLine(in StageBeat beat)
        {
            switch (beat.Kind)
            {
                case BeatKind.MaterialFull: return Localization.Format("beat.full", beat.Material.Name(), beat.Open, beat.Total);
                case BeatKind.AllFull: return Localization.Format("beat.allFull", beat.Material.Name());
                case BeatKind.Quarter: return Localization.Format("beat.quarter", beat.Percent);
                default: return string.Empty;
            }
        }

        // ------------------------------------------------------------------ logbook and counters

        /// <summary>Writes the page after the HUD has added a biome, a layer or a sign.</summary>
        public void Changed() => LogbookMemory.Current.Save();

        private void Keep()
        {
            var ledger = mining.Buildings ? mining.Buildings.Ledger : null;
            if (ledger != null && ledger.Revision != builtSeen)
            {
                builtSeen = ledger.Revision;
                int built = Page.built;
                for (int i = 0; i < ledger.Count; i++) built |= 1 << (int)ledger[i].Kind;
                if (built != Page.built)
                {
                    Page.built = built;
                    Changed();
                }
            }
            var fun = mining.Fun;
            if (!fun) return;
            RecordMemory.Current.Count(fun.HighFives - highFives, fun.TableWins - tableWins);
            highFives = fun.HighFives;
            tableWins = fun.TableWins;
        }

        // ------------------------------------------------------------------ pinned goal

        /// <summary>A goal is pinned and still open: the next-step card may show it.</summary>
        public bool HasGoal => Page != null && goalState >= GoalState.Locked;
        /// <summary>Share of the credits that are there; -1 while the goal is not on sale yet.</summary>
        public float GoalShare { get; private set; }
        public string GoalText => goalText;

        private void LookAtGoal()
        {
            var page = Page;
            if (page.goal != goalKey)
            {
                goalKey = page.goal;
                goalState = GoalState.None;
                goalText = null;
                if (!GoalKey.TryParse(goalKey, out goalUnlock))
                {
                    if (string.IsNullOrEmpty(goalKey)) return;
                    Unpin(page);
                    return;
                }
            }
            if (string.IsNullOrEmpty(goalKey)) return;
            var goal = SavingsGoal.Of(goalUnlock, holdings, page.goalBase);
            var before = goalState;
            if (!goal.Pinnable)
            {
                // Bought (or gone from the catalogue): the pin comes off, buying has its own message.
                Unpin(page);
                return;
            }
            goalState = goal.State;
            GoalShare = goal.State == GoalState.Locked || goal.State == GoalState.Delivery ? -1 : goal.Share;
            long missing = goal.State == GoalState.Locked ? goal.Contracts : goal.State == GoalState.Delivery ? goal.MissingDelivery : goal.Missing;
            if (goalText == null || missing != goalMissing || before != goalState || goalStamp != Localization.Revision)
            {
                goalMissing = missing;
                goalStamp = Localization.Revision;
                goalText = SavingsGoalPin.Line(goalUnlock, goal);
            }
            if (before == GoalState.Saving && goalState == GoalState.Affordable)
                toaster.Show(Localization.Format("goal.reached", StageUnlocks.Name(goalUnlock)), true);
        }

        private void Unpin(LogbookPage page)
        {
            page.goal = goalKey = string.Empty;
            page.goalBase = 0;
            goalState = GoalState.None;
            goalText = null;
            Changed();
        }

        // ------------------------------------------------------------------ achievements

        private void LookAtDeeds(EarthFreight freight, in PlanetProgress planet)
        {
            Read(freight, planet);
            var memory = AchievementMemory.Current;
            int fresh = deeds.Look(facts, memory.Earned, guest, DeveloperMode.Tainted);
            if (fresh != 0)
            {
                memory.Grant(fresh);
                for (int i = 0; Sink != null && i < Achievements.Count; i++) if ((fresh & 1 << i) != 0) Sink.Earned((AchievementId)i);
            }
            // One at a time, and never over the messages of the moment that earned it.
            if (deeds.Waiting == 0 || mining.Menu != FieldMenu.Closed || toaster.Current != null || toaster.Pending > 0) return;
            if (!deeds.TryNext(out var id)) return;
            SoundBoard.Play(SoundId.Achievement);
            toaster.Show(DeedLine(id), true);
        }

        public static string DeedLine(AchievementId id)
        {
            string line = Localization.Format("deed.earned", Localization.Text(Achievements.TitleKey(id)));
            string reward = RewardLine(id);
            return reward != null ? line + "  ·  " + reward : line;
        }

        /// <summary>What an achievement brings ("neue Gebäudefarbe …"), null for nothing.</summary>
        public static string RewardLine(AchievementId id)
        {
            if (Rewards.PaletteOf(id, out var colours))
                return Localization.Format("deed.palette", Localization.Text(Art.BuildingPalette.NameKey(colours)));
            var face = Rewards.FaceOf(id);
            return face != null ? Localization.Format("deed.face", Localization.Text(face.NameKey)) : null;
        }

        private void Read(EarthFreight freight, in PlanetProgress planet)
        {
            facts.Contracts = freight.CompletedContracts;
            facts.StageCount = freight.Contracts.Count;
            facts.Removed = planet.RemovedCells;
            facts.Mined = planet.MinedFraction;
            facts.FinaleDone = mining.FinaleDone;

            var tools = mining.Equipment.Tools;
            int hardness = 0;
            for (int t = 0; t < MiningTools.Count; t++)
            {
                var tool = (MiningTool)t;
                if (tools.Owns(tool)) hardness = Mathf.Max(hardness, HandToolCatalog.ClearanceAt(tool, tools.Level(tool)).Max);
            }
            facts.Hardness = hardness;
            facts.SecondTool = tools.Ownership > 1;

            facts.ChainDelivered = false;
            var lines = mining.Beams ? mining.Beams.Lines : null;
            for (int i = 0; lines != null && i < lines.Count && !facts.ChainDelivered; i++)
                facts.ChainDelivered = lines[i].HasTarget && lines[i].Chain.Delivered > 0;
            facts.Robot = mining.RobotCount(RobotFleet.Precision) + mining.RobotCount(RobotFleet.Sweeper) + mining.RobotCount(RobotFleet.Giant) > 0;
            facts.Vehicle = false;
            var bay = mining.Vehicles;
            for (int v = 0; bay != null && v < VehicleBay.Count; v++) facts.Vehicle |= bay.Owned((VehicleKind)v);
            facts.Leviathan = bay != null && bay.Owned(VehicleKind.Leviathan);

            var page = Page;
            facts.Biomes = Logbook.Bits(page.biomes);
            facts.BiomeCount = Planets.SurfaceBiomes.Count;
            facts.Layer = page.layer;

            var digs = mining.Digs;
            if (digs != null && digs.Revision != digsSeen)
            {
                digsSeen = digs.Revision;
                cities = cityCount = 0;
                for (int g = 0; g < digs.GroupCount; g++)
                {
                    if (!digs.IsCity(g)) continue;
                    digs.GroupState(digs.GroupName(g), out int done, out int all);
                    cityCount++;
                    if (all > 0 && done >= all) cities++;
                }
            }
            facts.Sites = digs != null ? digs.DoneCount : 0;
            facts.SiteCount = digs != null ? digs.Count : 0;
            facts.Cities = cities;
            facts.CityCount = cityCount;

            var sea = mining.Finds;
            if (sea != null && sea.Revision != findsSeen)
            {
                findsSeen = sea.Revision;
                finds = 0;
                for (int i = 0; i < sea.Count; i++) if (sea.IsDiscovered(i)) finds++;
            }
            facts.Finds = finds;
            facts.FindCount = sea != null ? sea.Count : 0;

            facts.HighFives = highFives - highFivesStart;
            facts.TableWins = tableWins - tableWinsStart;
            facts.BestScores = minigame ? minigame.BestScores - bestScoresStart : 0;
            facts.ShotOfFour = freight.ShotFlying && CrewCount() >= CrewRoster.MaxPlayers;
        }

        private int CrewCount()
        {
            var crew = mining.Crew;
            if (crew == null) return 1;
            int count = 1;
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++) if (crew.IsLinked(seat)) count++;
            return count;
        }
    }
}
