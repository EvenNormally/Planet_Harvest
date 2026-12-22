using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Tuning of the tractor-beam masts. The values here are Mk I (the single source for it); Mk II and III come from
    /// <see cref="BeamTiers"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Traktorstrahl")]
    public sealed class BeamSettings : ScriptableObject
    {
        [SerializeField, Min(0), Tooltip("Mk I")] private int hopperPrice = 30;
        [SerializeField, Min(0), Tooltip("Mk I")] private int mastPrice = 40;
        [SerializeField, Min(0), Tooltip("Abgeschlossene Aufträge bis zur Freischaltung")] private int unlockAfterContracts = 1;
        [SerializeField, Range(3, 16), Tooltip("Mk I: Reichweite Knoten → Knoten")] private float range = 8;
        [SerializeField, Range(1, 4)] private float minimumSpacing = 2;
        [SerializeField, Range(1, 8)] private int slotsPerSegment = 4;
        [SerializeField, Range(.1f, 2)] private float stepSeconds = .5f;
        [SerializeField, Range(1, 24), Tooltip("Mk I")] private int hopperCubicMetres = 6;
        [SerializeField, Range(2, 1024)] private int maximumMasts = 1024;
        [SerializeField, Range(4, 16), Tooltip("Reichweite vom letzten Mast zum Port am Elevator")] private float portRange = 10;

        public int HopperPrice => hopperPrice;
        public int MastPrice => mastPrice;
        public int UnlockAfterContracts => unlockAfterContracts;
        public float Range => range;
        public float MinimumSpacing => minimumSpacing;
        public int SlotsPerSegment => slotsPerSegment;
        public float StepSeconds => stepSeconds;
        public int HopperCubicMetres => hopperCubicMetres;
        /// <summary>Masts of all chains together.</summary>
        public int MaximumMasts => maximumMasts;
        public float PortRange => portRange;
    }
}
