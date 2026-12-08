using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Rings on the water around swimmers and pump intakes: a ring buffer of <see cref="Count"/> world positions with
    /// their start time, read by the water shader (<c>_PH_WaterRipples</c>). Purely visual and per client. The owner of
    /// the water clock (<c>EarthLandscape</c>) calls <see cref="Publish"/> once per frame. No allocation.
    /// </summary>
    public static class WaterRipples
    {
        public const int Count = 8;
        /// <summary>Seconds a ring lives (the shader fades it out over this time).</summary>
        public const float Life = 4f;

        private static readonly Vector4[] rings = new Vector4[Count];
        private static readonly Vector4[] strengths = new Vector4[2];
        private static readonly int RingsId = Shader.PropertyToID("_PH_WaterRipples"),
            StrengthId = Shader.PropertyToID("_PH_WaterRippleStrength"), CountId = Shader.PropertyToID("_PH_WaterRippleCount");
        private static int next;
        private static bool dirty = true;
        private static float now, latest = -100, shownActive = -1;

        /// <summary>Rings started since the last reset (tests).</summary>
        public static int Started { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            for (int i = 0; i < Count; i++) rings[i] = new Vector4(0, 0, 0, -100);
            strengths[0] = strengths[1] = Vector4.zero;
            next = 0;
            Started = 0;
            latest = -100;
            dirty = true;
            shownActive = -1;
        }

        /// <summary>Starts a ring at a world position on the water (strength 1 = a swimmer's stroke).</summary>
        public static void Add(Vector3 world, float strength = 1)
        {
            rings[next] = new Vector4(world.x, world.y, world.z, now);
            var row = strengths[next / 4];
            row[next % 4] = strength;
            strengths[next / 4] = row;
            next = (next + 1) % Count;
            latest = now;
            dirty = true;
            Started++;
        }

        /// <summary>Sets the clock of new rings and hands changes to the shader.</summary>
        public static void Publish(float time)
        {
            // A clock that jumped back (new scene): old rings must not come to life again.
            if (time < now - 1) Reset();
            now = time;
            if (dirty)
            {
                dirty = false;
                Shader.SetGlobalVectorArray(RingsId, rings);
                Shader.SetGlobalVectorArray(StrengthId, strengths);
            }
            float active = now - latest < Life + .5f ? 1 : 0;
            if (active == shownActive) return;
            shownActive = active;
            Shader.SetGlobalFloat(CountId, active);
        }
    }
}
