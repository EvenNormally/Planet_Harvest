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

        /// <summary>
        /// Starts the test world instead of the title. Only the co-op test build contains its scene
        /// (Planet Harvest → Koop-Testbuild erstellen); every other build ignores the switch.
        /// </summary>
        public const string TestWorldArgument = "-ph-testwelt";
        public const string TestWorldScene = "PlanetHarvest_Testgelaende";

        /// <summary>Consumed once by the planet scene's menus.</summary>
        public static bool ShowTitle { get; set; }

        private void Start()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), TestWorldArgument) >= 0 &&
                Application.CanStreamedLevelBeLoaded(TestWorldScene))
            {
                SceneManager.LoadScene(TestWorldScene);
                return;
            }
            // Steam (invites, lobby, P2P) starts with the game; without a Steam client the game runs solo and on TCP.
            if (Net.SteamService.Start()) Net.CrewSession.EnsurePump();
            // LAN lobby test path (-harvestLobbyHost / -harvestLobbyJoin) or a Steam invite the game was started with.
            if (Net.CrewSession.StartFromArguments(System.Environment.GetCommandLineArgs())) return;
            ShowTitle = true;
            SceneManager.LoadScene(PlanetScene);
        }
    }
}
