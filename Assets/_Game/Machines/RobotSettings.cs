using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Tuning of the precision robot (the former drill robot). Values are placeholders for play tests; the robot catalog
    /// mirrors them (<see cref="RobotCatalog.Precision"/>, checked by a test) and the precision fleet reads them through
    /// <see cref="RobotCatalog.From"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Bohrroboter")]
    public sealed class RobotSettings : ScriptableObject
    {
        [SerializeField, Min(0)] private int price = 80;
        [SerializeField, Min(0)] private int unlockAfterContracts = 3;
        [SerializeField, Range(2, 32)] private int width = 8;
        [SerializeField, Range(2, 32)] private int length = 8;
        [SerializeField, Range(1, 16)] private int depth = 4;
        [SerializeField, Range(1, 48)] private int hopperCubicMetres = 12;
        // 12 m³ per stroke every 3 s = 240 m³/min raw (Plan 5.1, precision robot). The stroke volume stays within the
        // 12-m³ hopper, so a robot that is unloaded every frame never waits full. Saves keep a timer below the stroke time;
        // older saves (0.8 s, and 3.25 s from the first wave of this branch) stay valid, see DrillRobot.Validate.
        [SerializeField, Range(.1f, 5)] private float strokeSeconds = 3;
        [SerializeField, Range(1, 48), Tooltip("Zellen je Arbeitstakt")] private int strokeCubicMetres = 12;
        [SerializeField, Range(.5f, 2)] private float cutScale = 1.2f;
        [SerializeField, Range(4, 30), Tooltip("Kein Arbeitsbereich näher an Lift oder Werkbank")] private float protectedRadius = 11;
        [SerializeField, Range(2, 12)] private float unloadRange = 7;

        public int Price => price;
        public int UnlockAfterContracts => unlockAfterContracts;
        public int Width => width;
        public int Length => length;
        public int Depth => depth;
        public int HopperCubicMetres => hopperCubicMetres;
        public float StrokeSeconds => strokeSeconds;
        /// <summary>Cells one stroke removes at most (the robot's quota per <see cref="StrokeSeconds"/>).</summary>
        public int StrokeCubicMetres => strokeCubicMetres;
        /// <summary>Raw rate in m³ per minute (stroke volume / stroke time).</summary>
        public float CubicMetresPerMinute => strokeCubicMetres / strokeSeconds * 60f;
        /// <summary>Scale of the former disc stroke; the precision robot now cuts its work-area cells directly (kept for the asset).</summary>
        public float CutScale => cutScale;
        public float ProtectedRadius => protectedRadius;
        public float UnloadRange => unloadRange;
    }
}
