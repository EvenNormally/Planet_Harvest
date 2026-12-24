using System;
using PlanetHarvest.Logistics;

namespace PlanetHarvest.Progression
{
    /// <summary>Phases of the last shot of the campaign, in playing order.</summary>
    public enum FinalePhase
    {
        /// <summary>The cannon grips the heart of the planet.</summary>
        Clamp,
        /// <summary>The heart is torn loose, shrinks and climbs through the platform into the barrel.</summary>
        Swallow,
        /// <summary>All segments glow, lightning, the sky darkens.</summary>
        Overload,
        /// <summary>The shot, seen from afar.</summary>
        Shot,
        /// <summary>The camera follows the heart into space.</summary>
        Flight,
        /// <summary>The heart bursts; the planet hangs below it.</summary>
        Explosion,
        /// <summary>The blast wave reaches the planet (picture only).</summary>
        Shockwave,
        Fade,
        Done
    }

    /// <summary>
    /// Timeline of the finale cutscene without any Unity objects: the cannon grips the heart, swallows it, overloads, fires
    /// it into space, it bursts, the wave comes back, the picture fades. <c>UI/FinaleCutscene</c> turns phase and progress
    /// into camera and effects; host and guest run the same timeline. The cannon itself plays its own
    /// <see cref="FiringSequence"/> along <see cref="FiringAge"/>.
    /// </summary>
    public sealed class FinaleSequence
    {
        public const float ClampSeconds = 5, SwallowSeconds = 8, OverloadSeconds = FiringSequence.BlastAt - FiringSequence.LockSeconds,
            ShotSeconds = 3, FlightSeconds = 6.5f, ExplosionSeconds = 5, ShockwaveSeconds = 4.5f, FadeSeconds = 2.5f;

        private float elapsed;

        public FinalePhase Phase { get; private set; } = FinalePhase.Clamp;

        /// <summary>True once the timeline ended (after the fade or a skip during the fade).</summary>
        public bool Done => Phase == FinalePhase.Done;

        /// <summary>Progress of the current phase, 0..1 (1 when done).</summary>
        public float PhaseProgress => Phase == FinalePhase.Done ? 1 : Math.Min(1, elapsed / Duration(Phase));

        /// <summary>Seconds played since the start (skips count the skipped time).</summary>
        public float TotalElapsed => Phase == FinalePhase.Done ? TotalSeconds : StartOf(Phase) + elapsed;

        public static float TotalSeconds => StartOf(FinalePhase.Done);

        /// <summary>Seconds from the start of the scene to the start of a phase.</summary>
        public static float StartOf(FinalePhase phase)
        {
            float before = 0;
            for (var earlier = FinalePhase.Clamp; earlier < phase; earlier++) before += Duration(earlier);
            return before;
        }

        public static float Duration(FinalePhase phase) => phase switch
        {
            FinalePhase.Clamp => ClampSeconds,
            FinalePhase.Swallow => SwallowSeconds,
            FinalePhase.Overload => OverloadSeconds,
            FinalePhase.Shot => ShotSeconds,
            FinalePhase.Flight => FlightSeconds,
            FinalePhase.Explosion => ExplosionSeconds,
            FinalePhase.Shockwave => ShockwaveSeconds,
            FinalePhase.Fade => FadeSeconds,
            _ => 0,
        };

        /// <summary>Seconds since the heart left the barrel (negative before).</summary>
        public float SinceShot => TotalElapsed - StartOf(FinalePhase.Shot);
        /// <summary>Seconds since the heart burst (negative before).</summary>
        public float SinceBurst => TotalElapsed - StartOf(FinalePhase.Explosion);

        /// <summary>
        /// Age of the cannon's own firing sequence (s since its button): the breech locks while the last of the heart is
        /// swallowed, the charge fills the overload, the shot falls exactly on the start of <see cref="FinalePhase.Shot"/>.
        /// Negative while the cannon rests.
        /// </summary>
        public float FiringAge => SinceShot + FiringSequence.BlastAt;

        /// <summary>Back to the first phase.</summary>
        public void Restart()
        {
            Phase = FinalePhase.Clamp;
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
