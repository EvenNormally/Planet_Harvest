using PlanetHarvest.Progression;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Wording of the tutorial steps: the text key of a step plus the keys that are really bound (<see cref="InputHints"/>)
    /// and the numbers of the game (prices, ranges). Where the device in hand has no key for a way, the ".pad" variant of
    /// the text names the way through the build plan instead. Allocates; callers rebuild only when something changed.
    /// </summary>
    public static class TutorialText
    {
        /// <summary>Numbers the texts quote, read from the live catalogues by the HUD.</summary>
        public readonly struct Facts
        {
            public readonly float MastRange, PortRange;
            public Facts(float mastRange, float portRange) { MastRange = mastRange; PortRange = portRange; }
        }

        private static string Interact => InputHints.Key(ActionGuide.Interact);

        /// <summary>Text key of a step for the device used last: the ".pad" variant where the direct key is missing.</summary>
        public static string Key(TutorialStep step)
        {
            GuideKey raw = RawKey(step);
            return raw != GuideKey.None && InputHints.Raw(raw) == InputHints.Unbound ? Tutorial.Key(step) + ".pad" : Tutorial.Key(step);
        }

        /// <summary>The directly read key a step names (none for steps that name input actions only).</summary>
        public static GuideKey RawKey(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Skills: return GuideKey.Skills;
                case TutorialStep.Masts: return GuideKey.Beam;
                case TutorialStep.Overview: return GuideKey.Logistics;
                case TutorialStep.Remove: return GuideKey.Demolish;
                default: return GuideKey.None;
            }
        }

        /// <summary>The card text of a step, or how to earn the credits its purchase lacks.</summary>
        public static string Card(TutorialStep step, in TutorialState state, in Facts facts)
        {
            long missing = Tutorial.Short(step, state);
            return missing > 0
                ? Localization.Format("tip.short", missing, Localization.Text("tutorial.goal." + step.ToString().ToLowerInvariant()))
                : Step(step, state, facts);
        }

        /// <summary>The text of a step as the guide page lists it (never the credits variant).</summary>
        public static string Step(TutorialStep step, in TutorialState state, in Facts facts)
        {
            string key = Key(step);
            switch (step)
            {
                case TutorialStep.Move:
                    return Localization.Format(key, InputHints.Raw(GuideKey.Walk), InputHints.Key(ActionGuide.Sprint), InputHints.Key(ActionGuide.Jump));
                case TutorialStep.Mine: return Localization.Format(key, InputHints.Key(ActionGuide.Fire));
                case TutorialStep.Unload:
                case TutorialStep.Fire:
                case TutorialStep.Stand:
                case TutorialStep.Teleport:
                case TutorialStep.Return:
                case TutorialStep.Feed:
                case TutorialStep.Window: return Localization.Format(key, Interact);
                case TutorialStep.ToolStage: return Localization.Format(key, Interact, Price(state.ToolStagePrice));
                case TutorialStep.Backpack: return Localization.Format(key, Interact, Price(state.PackPrice));
                case TutorialStep.Skills: return Localization.Format(key, Interact, InputHints.Raw(GuideKey.Skills));
                case TutorialStep.Funnel: return Localization.Format(key, InputHints.Key(ActionGuide.BuildPlan), Price(state.FunnelPrice));
                case TutorialStep.Masts:
                    return Localization.Format(key, InputHints.Raw(GuideKey.Beam), Metres(facts.MastRange), Price(state.MastPrice));
                case TutorialStep.Port: return Localization.Format(key, Metres(facts.PortRange));
                case TutorialStep.Overview: return Localization.Format(key, InputHints.Raw(GuideKey.Logistics));
                case TutorialStep.Place:
                    return Localization.Format(key, InputHints.Key(ActionGuide.BuildPlan), InputHints.Key("Build/Confirm"), InputHints.Key("Build/Cancel"));
                case TutorialStep.Remove: return Localization.Format(key, InputHints.Raw(GuideKey.Demolish));
                default: return Localization.Text(key);
            }
        }

        /// <summary>"KAPITEL 2/5 · TRICHTER": where the step stands in the tutorial.</summary>
        public static string Heading(TutorialChapter chapter) =>
            Localization.Format("tutorial.heading", (int)chapter + 1, Tutorial.ChapterCount, ChapterName(chapter).ToUpperInvariant());

        public static string ChapterName(TutorialChapter chapter) => Localization.Text("tutorial.chapter." + (int)chapter);

        private static string Price(long price) => Localization.Number(price > 0 && price != long.MaxValue ? price : 0);
        private static string Metres(float metres) => Localization.Number((long)System.Math.Round(metres));
    }
}
