using System;
using PlanetHarvest.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Creates the test ground scene once: a <see cref="TestGround"/> bootstrap that loads the real planet scene and
    /// builds the stations, plus a camera and a light for the frame before the planet loads. The scene stays out of the
    /// build list (editor tool: open it and press Play). An existing scene is never overwritten.
    /// </summary>
    public static class TestGroundSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/PlanetHarvest_Testgelaende.unity";

        [MenuItem("Planet Harvest/Testgelände-Szene anlegen")]
        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException("The test ground scene already exists.");
            var previous = SceneManager.GetActiveScene();
            var mode = Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
            SceneManager.SetActiveScene(scene);

            new GameObject("Testgelände").AddComponent<TestGround>();
            var camera = new GameObject("Kamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.04f, .05f, .09f);
            var sun = new GameObject("Sonne").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save the test ground scene.");
            if (previous.IsValid() && previous.isLoaded && previous != scene)
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
