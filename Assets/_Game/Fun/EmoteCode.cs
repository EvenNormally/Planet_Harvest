using PlanetHarvest.Characters;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// How gestures and held emotes ride in a member's display flags (<c>ExpeditionCrew.ActMask</c>, pure). The one-shot
    /// gesture keeps its two old bits (4-5) and gets two more (16-17), so the first three codes read the same as before;
    /// the held emote (dance, sitting, cheering, playing at a table) takes bits 12-15. Display only: never saved.
    /// </summary>
    public static class EmoteCode
    {
        public const int GestureLowShift = 4, GestureHighShift = 16, StateShift = 12;
        /// <summary>Every bit this class owns.</summary>
        public const int Bits = 3 << GestureLowShift | 3 << GestureHighShift | 15 << StateShift;
        /// <summary>Highest gesture code that fits (0 = none).</summary>
        public const int MaxGesture = 15;

        /// <summary>The gesture code in <paramref name="act"/> (0 = none; otherwise a <see cref="Gesture"/> value).</summary>
        public static int Gesture(int act) => (act >> GestureLowShift & 3) | (act >> GestureHighShift & 3) << 2;

        /// <summary>The bits of a gesture code.</summary>
        public static int GestureBits(int code) => (code & 3) << GestureLowShift | (code >> 2 & 3) << GestureHighShift;

        /// <summary>The held emote in <paramref name="act"/>; a code this build does not know shows as none.</summary>
        public static Emote State(int act)
        {
            int code = act >> StateShift & 15;
            return code <= (int)Emote.Play ? (Emote)code : Emote.None;
        }

        public static int StateBits(Emote emote) => ((int)emote & 15) << StateShift;

        /// <summary>A gesture code a figure can play: known and not the tool switch (which only the tool change plays).</summary>
        public static bool Playable(int code) => code > (int)Characters.Gesture.Switch && code <= (int)Characters.Gesture.HighFive;
    }
}
