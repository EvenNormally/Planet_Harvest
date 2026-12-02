using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The planet every player gets: the baked base world referenced by StarterEarth.asset (cached).</summary>
    internal static class ShippedWorld
    {
        public const string SettingsPath = "Assets/_Game/ScriptableObjects/StarterEarth.asset";
        private static EarthPlanetField field;

        public static EarthPlanetSettings Settings =>
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.LoadAssetAtPath<EarthPlanetSettings>(SettingsPath);
#else
            null;
#endif

        public static EarthPlanetField Field => field ??= Settings.CreateField();

        public static BakedWorld World => Field.Baked;

        public static Vector3 Fibonacci(int i, int count) => CoastWorldSurvey.Fibonacci(i, count);

        /// <summary>True if a direction is under water (its basin's level above the ground).</summary>
        public static bool Wet(Vector3 n)
        {
            int body = Field.WaterBodyAt(n);
            return body >= 0 && Field.SurfaceRadius(n) < Field.LevelOf(body);
        }
    }
}
