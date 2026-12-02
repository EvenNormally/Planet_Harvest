using System;

namespace PlanetHarvest.Progression
{
    /// <summary>Phases of the core pickup at the end of the campaign, in playing order.</summary>
    public enum FinalePhase { Approach, BeamLock, Lift, Depart, Fade, Done }

    /// <summary>
    /// Timeline of the finale cutscene (ENTSCHEIDUNGEN.md #104) without any Unity objects: the ship descends to the
    /// heart, locks its tractor beam, lifts the heart, departs, the picture fades. <c>UI/FinaleCutscene</c> turns the
    /// phase and its progress into camera, ship and light poses; host and guest run the same timeline.
    /// </summary>
    public sealed class FinaleSequence
    {
        public const float ApproachSeconds = 7f, BeamLockSeconds = 3f, LiftSeconds = 5f, DepartSeconds = 4.5f, FadeSeconds = 2.5f;

        private float elapsed;

        public FinalePhase Phase { get; private set; } = FinalePhase.Approach;

        /// <summary>True once the timeline ended (after the fade or a skip during the fade).</summary>
        public bool Done => Phase == FinalePhase.Done;

        /// <summary>Progress of the current phase, 0..1 (1 when done).</summary>
        public float PhaseProgress => Phase == FinalePhase.Done ? 1 : Math.Min(1, elapsed / Duration(Phase));

        /// <summary>Seconds played since the start (skips count the skipped time).</summary>
        public float TotalElapsed
        {
            get
            {
                float before = 0;
                for (var phase = FinalePhase.Approach; phase < Phase; phase++) before += Duration(phase);
                return Phase == FinalePhase.Done ? before : before + elapsed;
            }
        }

        public static float TotalSeconds => ApproachSeconds + BeamLockSeconds + LiftSeconds + DepartSeconds + FadeSeconds;

        public static float Duration(FinalePhase phase) => phase switch
        {
            FinalePhase.Approach => ApproachSeconds,
            FinalePhase.BeamLock => BeamLockSeconds,
            FinalePhase.Lift => LiftSeconds,
            FinalePhase.Depart => DepartSeconds,
            FinalePhase.Fade => FadeSeconds,
            _ => 0,
        };

        /// <summary>Back to the first phase.</summary>
        public void Restart()
        {
            Phase = FinalePhase.Approach;
            elapsed = 0;
        }

        /// <summary>Advances the timeline; long steps run through several phases. Negative or NaN steps are ignored.</summary>
        public void Advance(float seconds)
        {
            if (!(seconds > 0)) return;
            elapsed += seconds;
            while (Phase != FinalePhase.Done && elapsed >= Duration(Phase))
            {
                elapsed -= Duration(Phase);
                Phase++;
            }
            if (Phase == FinalePhase.Done) elapsed = 0;
        }

        /// <summary>Esc: jumps to the fade (the picture still goes to black); a second skip during the fade ends at once.</summary>
        public void Skip()
        {
            Phase = Phase < FinalePhase.Fade ? FinalePhase.Fade : FinalePhase.Done;
            elapsed = 0;
        }
    }
}
