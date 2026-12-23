using UnityEngine;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// What digging a ruin free pays (data, not code): credits by the dug volume of the site, and once a whole city is
    /// free a bonus of credits and dynamite for every crew member. Never material: that would break the material balance.
    /// Without an asset the shipped values below apply (<see cref="Defaults"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Grabungsbelohnungen")]
    public sealed class ExcavationRewards : ScriptableObject
    {
        [SerializeField, Range(0, 2), Tooltip("Credits je m³ Grabung einer Stätte")] private float creditsPerCubicMetre = .15f;
        [SerializeField, Min(0), Tooltip("Mindestbetrag je Stätte")] private int minimumCredits = 20;
        [SerializeField, Min(0), Tooltip("Höchstbetrag je Stätte")] private int maximumCredits = 160;
        [SerializeField, Min(0), Tooltip("Einmalig je vollständig freigelegter Stadt")] private int cityCredits = 600;
        [SerializeField, Range(0, Player.Consumables.MaxStack), Tooltip("Dynamit je Crewmitglied für eine ganze Stadt")] private int cityDynamite = 5;

        public int CityCredits => Mathf.Max(0, cityCredits);
        public int CityDynamite => Mathf.Clamp(cityDynamite, 0, Player.Consumables.MaxStack);

        /// <summary>Credits for a site with this many m³ of dig.</summary>
        public int ForSite(int cubicMetres)
        {
            int low = Mathf.Max(0, minimumCredits), high = Mathf.Max(low, maximumCredits);
            return Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0, cubicMetres) * creditsPerCubicMetre), low, high);
        }

        private static ExcavationRewards defaults;
        /// <summary>Shipped values for code paths without an asset (tests, a scene without the reference).</summary>
        public static ExcavationRewards Defaults => defaults ? defaults : defaults = CreateInstance<ExcavationRewards>();
    }
}
