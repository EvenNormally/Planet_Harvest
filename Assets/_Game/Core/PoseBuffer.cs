using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Shows a pose that arrives ten times a second without steps (#473): from where it is shown now it heads for the
    /// newest pose and would reach it after one and a half intervals between arrivals. So it is still on its way when the
    /// next pose comes, also when that one is late, and moves on evenly instead of standing and jumping. The shown pose is
    /// about one interval behind. Only a distance no one walks or drives in that time is shown at once (teleport, respawn).
    /// Pure; one per crew member.
    /// </summary>
    public struct PoseBuffer
    {
        /// <summary>Shortest and longest time (s) a pose is given to arrive; poses come every 0.1 s.</summary>
        public const float MinSpan = .05f, MaxSpan = .4f;
        /// <summary>Intervals between arrivals a pose is given to arrive: more than one, so a late pose finds it still moving.</summary>
        public const float Stretch = 1.5f;
        /// <summary>Metres from the newest pose beyond which it is shown at once.</summary>
        public const float SnapDistance = 12;

        private Vector3 fromPosition, toPosition;
        private Quaternion fromRotation, toRotation;
        private float began, span, arrived;
        private bool any;

        /// <summary>Forgets the way so far: the next pose is shown at once (change of place, new avatar).</summary>
        public void Reset() => any = false;

        /// <summary>
        /// Takes the newest known pose; calling it every frame with the same pose changes nothing. Returns the pose to show
        /// at <paramref name="now"/> (seconds, any steady clock).
        /// </summary>
        public void Follow(Vector3 position, Quaternion rotation, float now, out Vector3 shownPosition, out Quaternion shownRotation)
        {
            if (!any || (position - toPosition).sqrMagnitude > SnapDistance * SnapDistance)
            {
                fromPosition = toPosition = position;
                fromRotation = toRotation = rotation;
                began = arrived = now;
                span = 0;
                any = true;
            }
            else if (position != toPosition || rotation != toRotation)
            {
                Sample(now, out fromPosition, out fromRotation);
                span = Mathf.Clamp((now - arrived) * Stretch, MinSpan, MaxSpan);
                toPosition = position;
                toRotation = rotation;
                began = arrived = now;
            }
            Sample(now, out shownPosition, out shownRotation);
        }

        private readonly void Sample(float now, out Vector3 position, out Quaternion rotation)
        {
            float t = span <= 0 ? 1 : Mathf.Clamp01((now - began) / span);
            position = Vector3.Lerp(fromPosition, toPosition, t);
            rotation = Quaternion.Slerp(fromRotation, toRotation, t);
        }
    }
}
