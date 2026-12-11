namespace PlanetHarvest.Net
{
    /// <summary>
    /// Who this machine is in a crew: the Steam id (as text) and the Steam name when Steam runs, otherwise an empty id
    /// (LAN) and an empty name (the crew shows "Crew n" then). The id picks a member's own seat again on rejoin.
    /// </summary>
    public static class CrewIdentity
    {
        private static string id = string.Empty, name = string.Empty;

        public static string Id
        {
            get => id;
            set => id = value ?? string.Empty;
        }

        public static string Name
        {
            get => name;
            set => name = value ?? string.Empty;
        }
    }
}
