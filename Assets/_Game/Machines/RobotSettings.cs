using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Tuning of the precision robot. Values are placeholders for play tests; the robot catalog mirrors them
    /// (<see cref="RobotCatalog.Precision"/>, checked by a test) and the precision fleet reads them through
    /// <see cref="RobotCatalog.From"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Bohrroboter")]
    public sealed class RobotSettings : ScriptableObject
    {
        [SerializeField, Min(0)] private int price = 80;
        [SerializeField, Min(0)] private int unlockAfterContracts = 3;
        [SerializeField, Range(1, 200)] private int hopperCubicMetres = 48;
        [SerializeField, Range(10, 2000), Tooltip("Rohleistung in m³ je Minute")] private float cubicMetresPerMinute = 240;
        [SerializeField, Range(4, 30), Tooltip("Kein Roboterstandplatz näher an Lift oder Werkbank")] private float protectedRadius = 11;
        [SerializeField, Range(2, 12), Tooltip("Abstand vom Zonenrand, in dem Abnehmer entladen")] private float unloadRange = 7;

        public int Price => price;
        public int UnlockAfterContracts => unlockAfterContracts;
        public int HopperCubicMetres => hopperCubicMetres;
        public float CubicMetresPerMinute => cubicMetresPerMinute;
        public float ProtectedRadius => protectedRadius;
        public float UnloadRange => unloadRange;
    }
}
