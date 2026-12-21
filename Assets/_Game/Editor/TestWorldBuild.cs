using System;
using System.IO;
using System.Linq;
using PlanetHarvest.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Development build that also contains the test world scene: a second instance for co-op checks (start it with
    /// <see cref="GameBoot.TestWorldArgument"/>). The scene list and target of the project's build settings stay as they are.
    /// </summary>
    public static class TestWorldBuild
    {
        public const string Folder = "Builds/Testwelt";

        [MenuItem("Planet Harvest/Koop-Testbuild erstellen")]
        public static void Build()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            string name = target == BuildTarget.StandaloneWindows64 ? "PlanetHarvest_Testwelt.exe"
                : target == BuildTarget.StandaloneOSX ? "PlanetHarvest_Testwelt.app" : "PlanetHarvest_Testwelt";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes(),
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                locationPathName = Path.Combine(Folder, name),
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Test build failed: " + report.summary.result);
            Debug.Log($"[Testwelt] {report.summary.outputPath} (Start mit {GameBoot.TestWorldArgument})");
        }

        /// <summary>The scenes of the game, then the test world.</summary>
        public static string[] Scenes() => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path)
            .Append(TestGroundSceneBuilder.ScenePath).ToArray();
    }
}
