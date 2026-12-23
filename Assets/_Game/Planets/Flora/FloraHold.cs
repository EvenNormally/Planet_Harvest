using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// How long the sorted vegetation of <see cref="FloraRenderer"/> stays valid (pure). The eye may move and the view may
    /// turn a little before the plants are sorted again; the sectors at the edge of the picture are taken in with
    /// <see cref="EdgeSlack"/>, so nothing is missing on screen in the meantime.
    /// </summary>
    public static class FloraHold
    {
        /// <summary>Way of the eye in metres. Less than the metre between the end of the fade and the drawing limit.</summary>
        public const float EyeSlack = .25f;
        /// <summary>Turn of the view in degrees.</summary>
        public const float TurnSlack = 1.5f;

        /// <summary>The levels of detail sorted for one eye position are still right for another.</summary>
        public static bool EyeHolds(Vector3 sorted, Vector3 now) => (now - sorted).sqrMagnitude <= EyeSlack * EyeSlack;

        /// <summary>The sectors found for one view direction still cover another.</summary>
        public static bool TurnHolds(Quaternion sorted, Quaternion now) => Quaternion.Angle(sorted, now) <= TurnSlack;

        /// <summary>
        /// Metres a point this far from the sorted eye can come nearer to a side plane of the picture while both rules
        /// hold. The planes may belong to an eye <see cref="EyeSlack"/> beside the sorted one, hence twice the way.
        /// </summary>
        public static float EdgeSlack(float distance) => 2 * EyeSlack + (distance + EyeSlack) * TurnSlack * Mathf.Deg2Rad;
    }
}
