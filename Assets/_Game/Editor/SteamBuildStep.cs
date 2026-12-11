using System.IO;
using PlanetHarvest.Net;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Puts steam_appid.txt next to the player executable, so a build started outside Steam still talks to the
    /// Steam client with <see cref="SteamService.AppId"/> (test app 480 for now). The native steam_api64.dll comes
    /// with the Steamworks.NET package as a plugin and lands in the player's Plugins folder by itself.
    /// </summary>
    public sealed class SteamBuildStep : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneWindows
                && target != BuildTarget.StandaloneLinux64 && target != BuildTarget.StandaloneOSX)
                return;
            string output = report.summary.outputPath;
            string folder = Path.GetDirectoryName(output);
            if (string.IsNullOrEmpty(folder)) return;
            string file = Path.Combine(folder, "steam_appid.txt");
            File.WriteAllText(file, SteamService.AppId.ToString());
            Debug.Log($"[Steam] wrote {file} (app {SteamService.AppId})");
        }
    }
}
