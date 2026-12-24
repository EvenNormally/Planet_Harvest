using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>How far the vegetation is drawn (setting "Pflanzen-Sichtweite"; stored in settings.json, append only).</summary>
    public enum FloraReach
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>How much of the vegetation stays in memory (setting "Pflanzen vorladen"; stored in settings.json, append only).</summary>
    public enum FloraPreload
    {
        /// <summary>Only what is in range; sectors left behind are dropped after a few seconds.</summary>
        Off = 0,
        /// <summary>Twice the drawing range is generated ahead and kept for minutes.</summary>
        Around = 1,
        /// <summary>Every sector of the planet is generated once and never dropped.</summary>
        Planet = 2
    }

    /// <summary>
    /// Drawing limits of one <see cref="FloraReach"/> in metres (pure). They are fixed: a limit that followed the height of
    /// the eye moved the own end of every plant with it, so the forest grew and shrank whenever the camera rose or sank.
    /// </summary>
    public readonly struct FloraRange
    {
        /// <summary>No tree, no undergrowth and no decoration sector is drawn farther away.</summary>
        public readonly float Trees, Under, Props;

        private FloraRange(float trees, float under, float props)
        {
            Trees = trees;
            Under = under;
            Props = props;
        }

        private static readonly FloraRange[] Table =
        {
            new FloraRange(160, 70, 95),
            new FloraRange(220, 100, 160),
            new FloraRange(300, 130, 220)
        };

        public static int Count => Table.Length;

        public static FloraRange Of(FloraReach reach) => Table[Mathf.Clamp((int)reach, 0, Table.Length - 1)];

        /// <summary>Metres over which a tree or a bush grows out of the ground before its own end: a share of the limit, so a fast ride does not shoot them up.</summary>
        public const float BandShare = .1f;

        public float TreeBand => Trees * BandShare;
        public float UnderBand => Under * BandShare;

        /// <summary>
        /// Metres round the eye within which sectors are generated ahead and kept (0 = only the drawing range, infinite =
        /// the whole planet).
        /// </summary>
        public float Kept(FloraPreload preload) =>
            preload == FloraPreload.Planet ? float.PositiveInfinity : preload == FloraPreload.Around ? Trees * AroundFactor : 0;

        /// <summary>"Around" keeps this many drawing ranges, for so many seconds after the eye has left.</summary>
        public const float AroundFactor = 2, AroundSeconds = 300;
        /// <summary>Seconds a sector outside every range stays in memory, and after which the instance data of a sector that is not drawn is given back.</summary>
        public const float KeepSeconds = 8;

        /// <summary>Seconds a kept sector stays after it was last in its range.</summary>
        public static float KeptFor(FloraPreload preload) =>
            preload == FloraPreload.Planet ? float.PositiveInfinity : preload == FloraPreload.Around ? AroundSeconds : KeepSeconds;
    }

    /// <summary>The vegetation settings in force (set by the settings panel; the same for everything that draws plants).</summary>
    public static class FloraQuality
    {
        public const FloraReach DefaultReach = FloraReach.Medium;
        public const FloraPreload DefaultPreload = FloraPreload.Around;

        public static FloraReach Reach { get; set; } = DefaultReach;
        public static FloraPreload Preload { get; set; } = DefaultPreload;
        public static FloraRange Range => FloraRange.Of(Reach);

        // Without a domain reload on entering play mode the values would outlive the session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Reach = DefaultReach;
            Preload = DefaultPreload;
        }

        public static FloraReach Sanitize(FloraReach reach) => (FloraReach)Mathf.Clamp((int)reach, 0, FloraRange.Count - 1);
        public static FloraPreload Sanitize(FloraPreload preload) => (FloraPreload)Mathf.Clamp((int)preload, 0, (int)FloraPreload.Planet);
    }
}
