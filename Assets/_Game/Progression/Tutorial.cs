using System;

namespace PlanetHarvest.Progression
{
    /// <summary>Chapters of the tutorial, in the order a new player meets them.</summary>
    public enum TutorialChapter { Landing, Hopper, Upgrades, Beams, Building }

    /// <summary>
    /// Steps of the tutorial in their order. Neither saved nor sent, so the list may be reordered; the name of a step in
    /// lower case is the end of its text key (<see cref="Tutorial.Key"/>).
    /// </summary>
    public enum TutorialStep
    {
        Move, Mine, Gather, Unload, Fill, Arm, Fire, Shot,
        Sell, Stand,
        Teleport, Cupola, ToolStage, Backpack, Skills, Return,
        Funnel, Masts, Port, Feed, Overview,
        Place, Remove, Window, Onward
    }

    /// <summary>
    /// What a player was seen doing that the game state does not keep (opened a window, walked, visited the station). One
    /// bit per step that has no lasting trace; remembered per save slot on this machine (<see cref="TutorialMemory"/>),
    /// never in the save game and never sent. Values are a file format: append only.
    /// </summary>
    [Flags]
    public enum TutorialSeen
    {
        None = 0, Walked = 1, Sold = 2, Stand = 4, Station = 8, Skills = 16, Returned = 32, Fed = 64, Overview = 128,
        Placed = 256, Removed = 512, Window = 1024, Onward = 2048,
        /// <summary>The planet was seen from the cupola of the station (Station/PlanetReveal).</summary>
        Planet = 4096
    }

    /// <summary>Place the way mark of a step points at; where it lies comes from the models (UI/TutorialMarker).</summary>
    public enum TutorialGoal { None, Intake, Console, Terminal, Teleporter, ToolDesk, PackDesk, StationPad, Cupola }

    /// <summary>What the next-step card shows; the order of the values is the order of precedence.</summary>
    public enum CardTopic { None, Finale, FirstBuilding, Step, Prospect, Goal }

    /// <summary>What the tutorial reads of the game, filled by the HUD from live state (volumes in whole cubic metres).</summary>
    public struct TutorialState
    {
        /// <summary>Volume in the backpack, and whether it is full.</summary>
        public long Carried;
        public bool PackFull;
        /// <summary>Backpack and stage containers together hold what every requirement of the stage asks.</summary>
        public bool Covered;
        /// <summary>Volume that counts for the running stage (containers, arm, barrel), and whether that is all of it.</summary>
        public long StageProgress;
        public bool StageFull;
        /// <summary>Everything delivered so far, sales included.</summary>
        public long Delivered;
        /// <summary>The firing console would accept the shot now.</summary>
        public bool FireReady;
        public bool ShotFlying;
        public int Contracts;
        public long Credits;
        public bool OnStation;
        /// <summary>Tool stages bought and backpack sizes bought.</summary>
        public int ToolStages, PackLevel;
        /// <summary>A collector funnel stands; a chain has a mast; a chain has a target.</summary>
        public bool FunnelStands, ChainHasMast, ChainHasTarget;
        /// <summary>Construction parts, furniture and buildings standing.</summary>
        public int Parts;
        /// <summary>Prices of the next purchase a step asks for (0 = nothing to buy).</summary>
        public long ToolStagePrice, PackPrice, FunnelPrice, MastPrice;
        public TutorialSeen Seen;
    }

    /// <summary>
    /// The tutorial: the first stage of the cannon, selling at the intake hopper, upgrades at the station, the first
    /// tractor line and building, as a fixed list of steps in five chapters. There is no tutorial mode: whether a step is
    /// done follows from the game state (or from what the player was seen doing), so the same step shows after loading
    /// and for a guest. Pure rules; texts and keys come from UI/TutorialText.
    /// </summary>
    public static class Tutorial
    {
        public const int StepCount = (int)TutorialStep.Onward + 1, ChapterCount = (int)TutorialChapter.Building + 1;
        /// <summary>Metres a player walks before the first step counts as understood.</summary>
        public const float WalkMetres = 15;
        /// <summary>Seconds the closing step stays on the card.</summary>
        public const float OnwardSeconds = 25;

        private static readonly string[] keys = BuildKeys();

        private static string[] BuildKeys()
        {
            var result = new string[StepCount];
            for (int i = 0; i < StepCount; i++) result[i] = "tip." + ((TutorialStep)i).ToString().ToLowerInvariant();
            return result;
        }

        /// <summary>Text key of a step; also its stable name for sounds and tests.</summary>
        public static string Key(TutorialStep step) => keys[(int)step];

        public static TutorialChapter Chapter(TutorialStep step) =>
            step <= TutorialStep.Shot ? TutorialChapter.Landing
            : step <= TutorialStep.Stand ? TutorialChapter.Hopper
            : step <= TutorialStep.Return ? TutorialChapter.Upgrades
            : step <= TutorialStep.Overview ? TutorialChapter.Beams
            : TutorialChapter.Building;

        public static TutorialStep First(TutorialChapter chapter)
        {
            switch (chapter)
            {
                case TutorialChapter.Hopper: return TutorialStep.Sell;
                case TutorialChapter.Upgrades: return TutorialStep.Teleport;
                case TutorialChapter.Beams: return TutorialStep.Funnel;
                case TutorialChapter.Building: return TutorialStep.Place;
                default: return TutorialStep.Move;
            }
        }

        public static TutorialStep Last(TutorialChapter chapter) =>
            chapter == TutorialChapter.Building ? TutorialStep.Onward : First(chapter + 1) - 1;

        /// <summary>The bit that remembers a step without a lasting trace; None for steps the game state shows.</summary>
        public static TutorialSeen Bit(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Move: return TutorialSeen.Walked;
                case TutorialStep.Sell: return TutorialSeen.Sold;
                case TutorialStep.Stand: return TutorialSeen.Stand;
                case TutorialStep.Teleport: return TutorialSeen.Station;
                case TutorialStep.Cupola: return TutorialSeen.Planet;
                case TutorialStep.Skills: return TutorialSeen.Skills;
                case TutorialStep.Return: return TutorialSeen.Returned;
                case TutorialStep.Feed: return TutorialSeen.Fed;
                case TutorialStep.Overview: return TutorialSeen.Overview;
                case TutorialStep.Place: return TutorialSeen.Placed;
                case TutorialStep.Remove: return TutorialSeen.Removed;
                case TutorialStep.Window: return TutorialSeen.Window;
                case TutorialStep.Onward: return TutorialSeen.Onward;
                default: return TutorialSeen.None;
            }
        }

        /// <summary>
        /// The lasting fact behind a step: it shows in the game state itself, so it also holds for a save that never saw
        /// the tutorial. False for steps that leave no trace.
        /// </summary>
        public static bool Fact(TutorialStep step, in TutorialState s)
        {
            bool landed = s.Contracts >= 1, shot = s.ShotFlying || landed;
            switch (step)
            {
                case TutorialStep.Mine: return s.Carried > 0 || s.StageProgress > 0 || s.Delivered > 0 || shot;
                case TutorialStep.Gather: return s.Covered || s.PackFull || s.StageFull || s.FireReady || shot;
                case TutorialStep.Unload: return s.StageProgress > 0 || s.FireReady || shot;
                case TutorialStep.Fill: return s.StageFull || s.FireReady || shot;
                case TutorialStep.Arm: return s.FireReady || shot;
                case TutorialStep.Fire: return shot;
                case TutorialStep.Shot: return landed;
                case TutorialStep.ToolStage: return s.ToolStages > 0;
                case TutorialStep.Backpack: return s.PackLevel > 0;
                case TutorialStep.Funnel: return s.FunnelStands || s.ChainHasTarget;
                case TutorialStep.Masts: return s.ChainHasMast || s.ChainHasTarget;
                case TutorialStep.Port: return s.ChainHasTarget;
                case TutorialStep.Place: return s.Parts > 0;
                default: return false;
            }
        }

        /// <summary>
        /// What the game state says about a step that leaves no trace, for a save that never saw the tutorial: whoever
        /// carries something has walked, whoever bought at a desk has found the station, and whoever finished the
        /// second stage needs none of the explanations. Nothing else is assumed: a part built early must not skip the
        /// chapters before it.
        /// </summary>
        public static bool Implied(TutorialStep step, in TutorialState s)
        {
            if (Bit(step) == TutorialSeen.None) return false;
            if (s.Contracts >= 2) return true;
            bool bought = s.ToolStages > 0 || s.PackLevel > 0;
            switch (step)
            {
                case TutorialStep.Move: return Fact(TutorialStep.Mine, s);
                case TutorialStep.Teleport:
                case TutorialStep.Cupola: return bought;
                case TutorialStep.Return: return bought && !s.OnStation;
                default: return false;
            }
        }

        /// <summary>
        /// A step is done by its own fact, by its mark, or because the state implies it (<see cref="Implied"/>). A chain
        /// that has carried something keeps its chapter done even when the player takes it down again.
        /// </summary>
        public static bool Done(TutorialStep step, in TutorialState s)
        {
            if (Fact(step, s)) return true;
            TutorialSeen bit = Bit(step);
            if (bit != TutorialSeen.None && (s.Seen & bit) != 0) return true;
            if (step >= TutorialStep.Funnel && step <= TutorialStep.Port && (s.Seen & TutorialSeen.Fed) != 0) return true;
            return Implied(step, s);
        }

        /// <summary>The step the card shows: the first one that is not done. False once the tutorial is through.</summary>
        public static bool Next(in TutorialState s, out TutorialStep step)
        {
            for (int i = 0; i < StepCount; i++)
            {
                step = (TutorialStep)i;
                if (!Done(step, s)) return true;
            }
            step = TutorialStep.Onward;
            return false;
        }

        /// <summary>
        /// What the next-step card says: the way of the cannon in the finale, then the first building whose window was
        /// never opened (#246), then the open step of the tutorial, and only then where a missing ore lies (#257): the
        /// second stage needs ore at once, and its hint would otherwise hide every step after the first shot. With the
        /// hints switched off the steps are skipped, the rest stays.
        /// </summary>
        public static CardTopic Card(bool finale, bool firstBuilding, bool hasStep, bool tips, Mining.MaterialId prospect, bool goal = false) =>
            finale ? CardTopic.Finale
            : firstBuilding ? CardTopic.FirstBuilding
            : hasStep && tips ? CardTopic.Step
            : prospect != Mining.MaterialId.None ? CardTopic.Prospect
            : goal ? CardTopic.Goal
            : CardTopic.None;

        /// <summary>Steps of a chapter that are done, and how many it has.</summary>
        public static int Progress(TutorialChapter chapter, in TutorialState s, out int total)
        {
            int first = (int)First(chapter), last = (int)Last(chapter), done = 0;
            total = last - first + 1;
            for (int i = first; i <= last; i++)
                if (Done((TutorialStep)i, s)) done++;
            return done;
        }

        /// <summary>Price of what a step asks the player to buy; 0 for steps that cost nothing.</summary>
        public static long Price(TutorialStep step, in TutorialState s)
        {
            switch (step)
            {
                case TutorialStep.ToolStage: return s.ToolStagePrice;
                case TutorialStep.Backpack: return s.PackPrice;
                case TutorialStep.Funnel: return s.FunnelPrice;
                case TutorialStep.Masts: return s.MastPrice;
                default: return 0;
            }
        }

        /// <summary>Credits missing for the purchase of a step (0 = affordable): then the card says how to earn them.</summary>
        public static long Short(TutorialStep step, in TutorialState s)
        {
            long price = Price(step, s);
            return price > 0 && price != long.MaxValue && s.Credits < price ? price - s.Credits : 0;
        }

        /// <summary>Where the way mark of a step points; None when the place is wherever the player likes.</summary>
        public static TutorialGoal Goal(TutorialStep step, in TutorialState s)
        {
            switch (step)
            {
                case TutorialStep.Unload:
                case TutorialStep.Fill:
                case TutorialStep.Sell: return TutorialGoal.Intake;
                case TutorialStep.Fire: return TutorialGoal.Console;
                case TutorialStep.Stand: return TutorialGoal.Terminal;
                case TutorialStep.Teleport: return TutorialGoal.Teleporter;
                case TutorialStep.Cupola: return s.OnStation ? TutorialGoal.Cupola : TutorialGoal.Teleporter;
                // Short of credits the card sends the player to the hopper first.
                case TutorialStep.ToolStage:
                    return Short(step, s) > 0 ? TutorialGoal.Intake : s.OnStation ? TutorialGoal.ToolDesk : TutorialGoal.Teleporter;
                case TutorialStep.Backpack:
                    return Short(step, s) > 0 ? TutorialGoal.Intake : s.OnStation ? TutorialGoal.PackDesk : TutorialGoal.Teleporter;
                case TutorialStep.Return: return TutorialGoal.StationPad;
                default: return TutorialGoal.None;
            }
        }

        /// <summary>
        /// Marks a step leaves behind when the player was just seen doing it. <paramref name="sold"/>: something was sold
        /// at the hopper since the last look; <paramref name="removed"/>: a part or node was taken down;
        /// <paramref name="fed"/>: a chain carried something. Returns the marks including the old ones.
        /// </summary>
        public static TutorialSeen Notice(in TutorialState s, bool sold, bool fed, bool removed, bool standOpen, bool skillsOpen,
            bool overviewOpen, bool windowOpen, float walked, float onwardShown)
        {
            TutorialSeen seen = s.Seen;
            if (walked >= WalkMetres) seen |= TutorialSeen.Walked;
            // Only a sale after the first shot is "between the stages"; before it the hopper chapter has not begun.
            if (sold && s.Contracts >= 1) seen |= TutorialSeen.Sold;
            if (standOpen) seen |= TutorialSeen.Stand;
            if (s.OnStation) seen |= TutorialSeen.Station;
            else if ((seen & TutorialSeen.Station) != 0) seen |= TutorialSeen.Returned;
            if (skillsOpen) seen |= TutorialSeen.Skills;
            if (fed) seen |= TutorialSeen.Fed;
            if (overviewOpen) seen |= TutorialSeen.Overview;
            if (s.Parts > 0) seen |= TutorialSeen.Placed;
            if (removed) seen |= TutorialSeen.Removed;
            if (windowOpen) seen |= TutorialSeen.Window;
            if (onwardShown >= OnwardSeconds) seen |= TutorialSeen.Onward;
            return seen;
        }
    }
}
