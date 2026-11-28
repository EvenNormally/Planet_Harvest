using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// First scene of the player build: asks for the title screen and loads the planet. Opening the planet scene
    /// directly (editor, tests) skips the title, so automated tests start in gameplay as before.
    /// </summary>
    public sealed class GameBoot : MonoBehaviour
    {
        public const string PlanetScene = "PlanetHarvest_Earth";

        /// <summary>Consumed once by the planet scene's menus.</summary>
        public static bool ShowTitle { get; set; }

        private void Start()
        {
            ShowTitle = true;
            SceneManager.LoadScene(PlanetScene);
        }
    }
}
