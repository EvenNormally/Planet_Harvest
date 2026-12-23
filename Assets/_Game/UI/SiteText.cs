using PlanetHarvest.Progression;

namespace PlanetHarvest.UI
{
    /// <summary>Names of the excavation sites and their cities in the current language.</summary>
    public static class SiteText
    {
        public const string ModelPrefix = "site.model.", GroupPrefix = "site.group.";

        /// <summary>Name of a ruin ("Leuchtturm").</summary>
        public static string Name(ExcavationSites sites, int site) => Model(sites?.ModelOf(site));

        public static string Model(string model) => Known(ModelPrefix + model, model);

        /// <summary>Name of a group of the baked world; an unknown one is shown as it is stored.</summary>
        public static string City(string group) => Known(GroupPrefix + group, group);

        /// <summary>City and how many of its sites are free ("Hafenstadt · 3 von 9 freigelegt").</summary>
        public static string CityState(ExcavationSites sites, int site)
        {
            string group = sites.GroupOf(site);
            sites.GroupState(group, out int done, out int all);
            return Localization.Format("site.cityState", City(group), done, all);
        }

        private static string Known(string key, string fallback)
        {
            if (string.IsNullOrEmpty(fallback)) return string.Empty;
            string text = Localization.Text(key);
            return text == key ? fallback : text;
        }
    }
}
