using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>Thresholds of the sinking platform (Paket 4, ENTSCHEIDUNGEN.md #75); data, not code.</summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Plattform-Absenkung")]
    public sealed class PlatformSettings : ScriptableObject
    {
        [SerializeField, Range(.1f, 1), Tooltip("Anteil der Teleskopbeine, die Bodenkontakt verloren haben müssen")]
        private float lostLegShare = .5f;
        [SerializeField, Range(.5f, 10), Tooltip("Mindestabsenkung in m (kleinere Senken lösen nichts aus)")]
        private float minimumDrop = 2f;
        [SerializeField, Range(.2f, 6), Tooltip("Sinkgeschwindigkeit in m/s")] private float speed = 1.5f;
        [SerializeField, Range(0, 10), Tooltip("Warnung (Sirene, Leuchten, Toast) vor dem Absenken in s")] private float warningSeconds = 3f;
        [SerializeField, Range(.2f, 5), Tooltip("Abstand der Bodenprüfungen in s")] private float checkSeconds = 1.5f;
        [SerializeField, Range(2, 40), Tooltip("Mindestabstand des Ursprungs über dem Kernradius in m")] private float coreMargin = 12f;
        [SerializeField, Range(.5f, 3), Tooltip("Rastermaß der Bodenproben unter der Plattform in m")] private float sampleSpacing = 1.5f;

        public float LostLegShare => lostLegShare;
        public float MinimumDrop => minimumDrop;
        public float Speed => speed;
        public float WarningSeconds => warningSeconds;
        public float CheckSeconds => checkSeconds;
        public float CoreMargin => coreMargin;
        public float SampleSpacing => sampleSpacing;

        private static PlatformSettings defaults;
        /// <summary>Shipped values for code paths without an asset (tests, older prefabs).</summary>
        public static PlatformSettings Defaults => defaults ? defaults : defaults = CreateInstance<PlatformSettings>();
    }
}
