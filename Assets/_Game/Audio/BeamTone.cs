using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The pure rules of how tractor beams sound: how loud and how high a beam hums, where on its length it is heard, when a
    /// packet passes a mast and when a jam is worth telling.
    /// </summary>
    public static class BeamTone
    {
        /// <summary>Distance (m) up to which a beam hums, packets are plucked at masts, and a port of the cannon is heard drawing in.</summary>
        public const float HumReach = 35, PacketReach = 25, PortReach = 40;
        /// <summary>Beams and ports that sound at the same time.</summary>
        public const int HumVoices = 4, PortVoices = 2;
        /// <summary>Share of a step at which a packet is inside the mast (the core flares then, <c>BeamNetwork.Flash</c>).</summary>
        public const float PassAt = .85f;

        /// <summary>Level of a standing beam: full while cargo flows, lower when it is jammed, a breath when it is empty.</summary>
        public static float HumLevel(bool flows, bool jammed) => jammed ? .5f : flows ? .9f : .3f;

        /// <summary>Every chain hums at a pitch of its own, a hair beside its neighbours; water lower.</summary>
        public static float HumPitch(int chain, bool water)
        {
            int step = chain * 3 % 5 - 2;
            return (water ? .94f : 1) * (1 + step * .012f);
        }

        /// <summary>The point of a beam nearest to the ear: walking along a beam it stays beside the listener.</summary>
        public static Vector3 Nearest(Vector3 from, Vector3 to, Vector3 ear)
        {
            Vector3 way = to - from;
            float square = way.sqrMagnitude;
            return square < 1e-6f ? from : from + way * Mathf.Clamp01(Vector3.Dot(ear - from, way) / square);
        }

        /// <summary>
        /// Whether the packets of a chain went through their masts between two frames (progress of the step, 0 … 1; a smaller
        /// value now means that the next step has begun).
        /// </summary>
        public static bool Passes(float before, float now) => before < PassAt && (now >= PassAt || now < before);
    }

    /// <summary>
    /// Tells a jam once: only after it has lasted a moment (a full target takes something now and then), and again only after
    /// the chain ran freely for a while.
    /// </summary>
    public struct JamWatch
    {
        public const float TellAfter = 1.2f, CalmFor = 4;

        private float jammedFor, calmFor;
        private bool told;

        /// <summary>One frame; true in the frame in which the jam is to be heard.</summary>
        public bool Step(bool jammed, float seconds)
        {
            if (!jammed)
            {
                jammedFor = 0;
                calmFor += seconds;
                if (calmFor >= CalmFor) told = false;
                return false;
            }
            calmFor = 0;
            jammedFor += seconds;
            if (told || jammedFor < TellAfter) return false;
            told = true;
            return true;
        }

        /// <summary>The chain comes from a save or the host: whatever holds it up is old news.</summary>
        public void Know()
        {
            told = true;
            jammedFor = calmFor = 0;
        }
    }
}
