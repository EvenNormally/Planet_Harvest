using NUnit.Framework;
using PlanetHarvest.Core;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// B-11: no PlayMode test writes the real autosave in the editor's save folder. Runs once around every test in this
    /// namespace; the autosave test itself points the autosave at a temporary file.
    /// </summary>
    [SetUpFixture]
    public class AutosaveSuspension
    {
        [OneTimeSetUp]
        public void Suspend() => ExpeditionCrew.AutosaveSuspended = true;

        [OneTimeTearDown]
        public void Resume()
        {
            ExpeditionCrew.AutosaveSuspended = false;
            ExpeditionCrew.AutosavePathOverride = null;
        }
    }
}
