using System.Text;
using PlanetHarvest.Buildings;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>Numbers of <see cref="BuildCardFacts"/> as text, the same in the build panel and the building window.</summary>
    public static class FactText
    {
        private static readonly StringBuilder builder = new StringBuilder(160);

        /// <summary>"6100 m³/min", "64 × 64 m", "planet-wide": number(s) put into the unit format of the key.</summary>
        public static string Value(FactKind kind, float value, float value2, string unitKey)
        {
            if (float.IsPositiveInfinity(value)) return Localization.Text("fact.planetWide");
            if (kind == FactKind.Count && value >= BuildingCatalog.Unlimited) return Localization.Text("panel.unlimited");
            string number = (kind == FactKind.Size || kind == FactKind.Area) && value2 > 0 ? Number(value) + " × " + Number(value2) : Number(value);
            return Localization.Format(unitKey, number);
        }

        /// <summary>
        /// Whole numbers from 100 on (in groups of three from five digits on, <see cref="Localization.Number"/>), otherwise one
        /// decimal at most (current culture, like the other panels).
        /// </summary>
        public static string Number(float value)
        {
            if (float.IsNaN(value)) return "–";
            return Mathf.Abs(value) >= 100 ? Localization.Number(Mathf.RoundToInt(value)) : value.ToString("0.#");
        }

        /// <summary>"Kapazität 400 → 1600 m³" for every value an upgrade changes; a planet-wide step names both ends in full.</summary>
        public static string Upgrades(UpgradeFact[] facts, int count, string separator)
        {
            builder.Clear();
            for (int i = 0; i < count; i++)
            {
                var fact = facts[i];
                if (builder.Length > 0) builder.Append(separator);
                builder.Append(Localization.Text(fact.LabelKey)).Append(' ');
                builder.Append(float.IsPositiveInfinity(fact.Next) ? Value(fact.Kind, fact.Now, 0, fact.UnitKey) : Number(fact.Now));
                builder.Append(" → ").Append(Value(fact.Kind, fact.Next, 0, fact.UnitKey));
            }
            return builder.ToString();
        }
    }
}
