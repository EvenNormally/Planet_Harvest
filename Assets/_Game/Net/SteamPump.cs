#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX
using UnityEngine;

namespace PlanetHarvest.Net
{
    /// <summary>Runs the Steam callbacks once per frame and shuts Steam down with the game (created by <see cref="SteamService"/>).</summary>
    internal sealed class SteamPump : MonoBehaviour
    {
        private void Update() => SteamService.RunCallbacks();
        private void OnApplicationQuit() => SteamService.Shutdown();
        private void OnDestroy() => SteamService.Shutdown();
    }
}
#endif
