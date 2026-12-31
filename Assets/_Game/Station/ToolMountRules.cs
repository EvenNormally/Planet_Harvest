using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// Motion of a mount of the tool wall (pure): the lamp changes at once, the bar gives a little against its way so its latch lets
    /// go, swings over and comes to rest with a small damped swing. A bought tool comes far out of its niche, waits there and goes
    /// back. The kit checks the bars over the whole range (<see cref="Shut"/> − <see cref="Slack"/> … <see cref="Open"/> + <see cref="Slack"/>).
    /// What a stage has just put on sale stays behind its bar until the crew member sees the mount, and its lamp breathes until
    /// they look at the thing itself.
    /// </summary>
    public static class ToolMountRules
    {
        /// <summary>Angles of a bar (degrees), and how far it may go beyond either.</summary>
        public const float Shut = 0, Open = 90, Slack = 3;
        /// <summary>Seconds the latch takes, the swing over, and the rest of the movement after it.</summary>
        public const float Latch = .14f, Swing = .8f, Rest = .5f;
        /// <summary>The tool looked at, and one that was just bought, come this far out of the niche (metres).</summary>
        public const float LookOut = .08f, BoughtOut = .22f;
        /// <summary>Seconds a bought tool comes out, waits, and goes back.</summary>
        public const float BoughtRise = .35f, BoughtHold = .6f, BoughtBack = .55f;
        public const float BoughtSeconds = BoughtRise + BoughtHold + BoughtBack, BarSeconds = Latch + Swing + Rest;

        /// <summary>
        /// Angle of a bar <paramref name="seconds"/> after it set off from <paramref name="from"/> to <paramref name="to"/> (degrees).
        /// Only a bar that hangs in its latch has to be let go first.
        /// </summary>
        public static float Bar(float from, float to, float seconds)
        {
            if (seconds <= 0) return from;
            float way = to - from, late = Mathf.Abs(from - Shut) < .01f && to > from ? Latch : 0;
            if (seconds < late) return from - Slack * Mathf.Sin(seconds / late * Mathf.PI);
            float after = seconds - late - Swing;
            if (after >= Rest) return to;
            if (after <= 0) return from + way * RobotIk.Ease(0, Swing, seconds - late);
            // Short ways hardly swing.
            return to + Mathf.Clamp(way / Open, -1, 1) * Slack * Mathf.Sin(after / Rest * Mathf.PI * 3) * Mathf.Exp(-after * 9) * (1 - after / Rest);
        }

        /// <summary>Metres from which a crew member sees a bar swing, and how near to the middle of the picture the mount has to be (cosine).</summary>
        public const float Sight = 4.5f, SightCone = .75f;
        /// <summary>Metres from which the lamp of a new thing breathes, seconds of a breath, and its brightness from … to.</summary>
        public const float BreathReach = 20, BreathSeconds = 2.4f, BreathLow = .35f, BreathHigh = 2.2f;

        /// <summary>
        /// Whether the bar stays shut although the thing is on sale: it is <paramref name="fresh"/> (not looked at yet) and nobody
        /// has <paramref name="met"/> the mount since. Only a picture; what can be bought says <see cref="ToolOffer"/>.
        /// </summary>
        public static bool Held(MountState state, bool fresh, bool met) => state == MountState.Offered && fresh && !met;

        /// <summary>
        /// Whether an eye that looks along <paramref name="gaze"/> (unit length) sees the mount: near, before its wall and in the
        /// middle of the picture. All in the frame of the station.
        /// </summary>
        public static bool InSight(Vector3 eye, Vector3 gaze, Pose mount)
        {
            Vector3 way = mount.position - eye;
            float metres = way.magnitude;
            return metres < Sight && Vector3.Dot(way, mount.rotation * Vector3.forward) < 0 && Vector3.Dot(way, gaze) > SightCone * metres;
        }

        /// <summary>Brightness of the lamp of a new thing; <paramref name="calm"/> (reduce motion) = steadily bright.</summary>
        public static float Breath(float seconds, bool calm) =>
            calm ? BreathHigh : Mathf.Lerp(BreathLow, BreathHigh, .5f - .5f * Mathf.Cos(seconds / BreathSeconds * Mathf.PI * 2));

        /// <summary>How far a bought tool is out of its niche (0 … 1).</summary>
        public static float Bought(float seconds) =>
            RobotIk.Ease(0, BoughtRise, seconds) * (1 - RobotIk.Ease(BoughtRise + BoughtHold, BoughtSeconds, seconds));
    }
}
