using NUnit.Framework;
using PlanetHarvest.Core;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// B-11: no PlayMode test writes the real autosave in the editor's save folder. Runs once around every test in this
    /// namespace; the autosave test itself points the autosave at a temporary file.
    /// The premiums of the planet marks (#629) are held back the same way: many tests mine ground and compare the credits
    /// to the last one. <see cref="PlanetMarksPlayTests"/> switches them on for itself.
    /// </summary>
    [SetUpFixture]
    public class AutosaveSuspension
    {
        [OneTimeSetUp]
        public void Suspend()
        {
            ExpeditionCrew.AutosaveSuspended = true;
            Mining.EarthMining.MarkPremiumsSuspended = true;
        }

        [OneTimeTearDown]
        public void Resume()
        {
            ExpeditionCrew.AutosaveSuspended = false;
            Mining.EarthMining.MarkPremiumsSuspended = false;
            ExpeditionCrew.AutosavePathOverride = null;
        }
    }
}
