namespace PlanetHarvest.UI
{
    /// <summary>Names and descriptions of the landmarks of the sea floor in the current language.</summary>
    public static class FindText
    {
        public const string NamePrefix = "find.model.", AboutPrefix = "find.about.";

        public static string Name(string model) => Localization.Text(NamePrefix + model);
        public static string About(string model) => Localization.Text(AboutPrefix + model);
    }
}
