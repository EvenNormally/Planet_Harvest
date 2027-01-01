namespace PlanetHarvest.Net
{
    /// <summary>
    /// Where earned achievements go besides the local file. Nothing implements it yet: Steam achievements follow once they
    /// are set up for the app, with the enum name of <see cref="Progression.AchievementId"/> as their API name.
    /// </summary>
    public interface IAchievementSink
    {
        void Earned(Progression.AchievementId id);
    }
}
