using PlanetHarvest.Characters;
using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// Who sits where (pure, #545): a place is taken when a body holds the fitting emote within a hand's breadth of it.
    /// That follows from the poses every machine already has, so sitting down and standing at a game table need no
    /// message and no state on the host. Two who took the same place in the same moment: the higher crew seat gets up.
    /// </summary>
    public static class SeatRule
    {
        /// <summary>A body this close to a place (metres, capsule centres) holds it.</summary>
        public const float Radius = .45f;

        /// <summary>True when a body at <paramref name="body"/> holding <paramref name="emote"/> takes the place.</summary>
        public static bool Holds(Vector3 place, Vector3 body, Emote emote, Emote wanted) =>
            emote == wanted && (body - place).sqrMagnitude <= Radius * Radius;

        /// <summary>The crew seat that keeps a place two want: the lower one.</summary>
        public static bool Yields(int ownSeat, int otherSeat) => otherSeat < ownSeat;

        /// <summary>Where the capsule centre of a body is that sits on a seat anchor (the anchor lies on the seat, its up is the floor's).</summary>
        public static Vector3 SeatCentre(Vector3 anchor, Vector3 up) =>
            anchor + up * (CharacterAvatar.CentreHeight - Furnishings.SeatHeight);

        /// <summary>Capsule centre of a body standing at a side anchor of a game table (the anchor lies on the floor).</summary>
        public static Vector3 SideCentre(Vector3 anchor, Vector3 up) => anchor + up * CharacterAvatar.CentreHeight;
    }

    /// <summary>
    /// The trampoline (pure, #546): whoever lands on the cloth leaves it faster than a jump, and a harder landing gives
    /// a higher flight up to a limit.
    /// </summary>
    public static class BounceRule
    {
        /// <summary>Slowest and fastest take-off (m/s), the share of the landing speed that comes back and the kick on top.</summary>
        public const float Least = 8f, Most = 17f, Return = .85f, Kick = 3.5f;
        /// <summary>Seconds until the same cloth throws the same body again.</summary>
        public const float Rest = .3f;
        /// <summary>Seconds the cloth swings after a bounce and how deep it dips (metres).</summary>
        public const float SwingSeconds = .7f, Dip = .22f;

        /// <summary>Take-off speed for a body that landed at <paramref name="landingSpeed"/> (m/s towards the cloth, 0 = walked on).</summary>
        public static float TakeOff(float landingSpeed) =>
            Mathf.Clamp(Mathf.Max(0, landingSpeed) * Return + Kick, Least, Most);

        /// <summary>Height of the cloth above its rest (negative = dipped) <paramref name="seconds"/> after a bounce.</summary>
        public static float Cloth(float seconds)
        {
            if (seconds < 0 || seconds >= SwingSeconds) return 0;
            float fade = 1 - seconds / SwingSeconds;
            return -Dip * fade * fade * Mathf.Cos(seconds * 26f);
        }
    }
}
