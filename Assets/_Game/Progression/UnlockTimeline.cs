using System;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Course of the reveal after a finished stage (pure, <c>UI/UnlockShow</c> draws it): a pause that leaves the shot its
    /// moment, the title, up to <see cref="MaxCards"/> cards one after the other, then the line about the next stage, a
    /// moment to read and out. The clock stands still while somebody else has the screen (a menu, the finale, the banner of
    /// a large shot), so nothing passes unseen.
    /// </summary>
    public sealed class UnlockTimeline
    {
        /// <summary>Cards shown at most; the rest is a number.</summary>
        public const int MaxCards = 5;
        /// <summary>Seconds after the stage before the title comes.</summary>
        public const float StartDelay = 1.6f;
        /// <summary>Seconds from the title to the first card, from card to card, from the last card to the next-stage line.</summary>
        public const float TitleLead = .5f, CardStep = .45f, NextLead = .6f;
        /// <summary>Seconds everything stands: the shortest, and what each card adds.</summary>
        public const float ReadBase = 2.4f, ReadPerCard = .5f;
        public const float FadeIn = .2f, FadeOut = .4f;
        /// <summary>Nothing is on screen longer than this.</summary>
        public const float Longest = 9;
        /// <summary>Each card rings a little higher than the one before.</summary>
        public const float PitchStep = .08f;

        private float clock, wait;
        private int cards;

        public bool Running { get; private set; }
        /// <summary>The plate is on screen (the start pause is over).</summary>
        public bool Visible => Running && wait <= 0;
        /// <summary>Seconds since the title.</summary>
        public float Clock => clock;

        /// <summary>Seconds from the title to the end for a number of cards.</summary>
        public static float Duration(int cards)
        {
            int shown = Clamp(cards);
            return Math.Min(Longest, NextAt(shown) + ReadBase + ReadPerCard * shown + FadeOut);
        }

        /// <summary>Second at which card <paramref name="index"/> (0-based) appears.</summary>
        public static float CardAt(int index) => TitleLead + CardStep * index;

        private static float NextAt(int cards) => CardAt(Math.Max(0, cards - 1)) + NextLead;
        private static int Clamp(int cards) => Math.Max(0, Math.Min(MaxCards, cards));

        /// <summary>Pitch factor of the sound of a card.</summary>
        public static float Pitch(int index) => 1 + PitchStep * Clamp(index);

        /// <summary>Begins from the start; a reveal that still ran is replaced.</summary>
        public void Start(int cardCount, float delay = StartDelay)
        {
            cards = Clamp(cardCount);
            clock = 0;
            wait = Math.Max(0, delay);
            Running = true;
        }

        public void Stop()
        {
            Running = false;
            clock = wait = 0;
        }

        /// <summary>Moves on by <paramref name="seconds"/> unless <paramref name="paused"/>. True while it runs.</summary>
        public bool Advance(float seconds, bool paused)
        {
            if (!Running) return false;
            if (paused || seconds <= 0) return true;
            if (wait > 0)
            {
                wait -= seconds;
                if (wait > 0) return true;
                seconds = -wait;
                wait = 0;
            }
            clock += seconds;
            if (clock >= Duration(cards)) Stop();
            return Running;
        }

        /// <summary>How many cards are out.</summary>
        public int CardsShown
        {
            get
            {
                if (!Visible) return 0;
                int shown = 0;
                while (shown < cards && clock >= CardAt(shown)) shown++;
                return shown;
            }
        }

        /// <summary>The line about the next stage (and the number of further unlocks) is out.</summary>
        public bool NextShown => Visible && clock >= NextAt(cards);

        /// <summary>Opacity of the whole plate, 0 … 1.</summary>
        public float Alpha
        {
            get
            {
                if (!Visible) return 0;
                float up = clock / FadeIn, down = (Duration(cards) - clock) / FadeOut;
                return Math.Max(0, Math.Min(1, Math.Min(up, down)));
            }
        }
    }
}
