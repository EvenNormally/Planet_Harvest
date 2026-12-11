using System;
using System.Linq;
using PlanetHarvest.Art;
using PlanetHarvest.Core;
using PlanetHarvest.Net;
using PlanetHarvest.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Creates the lobby scene once: the player (as in the planet scene, with flat gravity from the room), light and
    /// the <see cref="LobbyRoom"/>, which builds the room itself at runtime. Adds the scene to the build list behind
    /// the boot scene. An existing lobby scene is never overwritten.
    /// </summary>
    public static class LobbySceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/" + CrewSession.LobbyScene + ".unity";

        [MenuItem("Planet Harvest/Create Lobby Scene")]
        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException("The lobby scene already exists.");
            var previous = SceneManager.GetActiveScene();
            var mode = Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
            SceneManager.SetActiveScene(scene);

            var room = new GameObject("Lobbyraum").AddComponent<LobbyRoom>();
            var player = new GameObject("Spieler");
            player.transform.SetPositionAndRotation(LobbyRoom.Spawns[0], Quaternion.identity);
            var camera = new GameObject("Augen").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = Vector3.up * 0.8f;
            camera.nearClipPlane = 0.04f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.07f, 0.2f);
            camera.gameObject.AddComponent<AudioListener>();
            var movement = player.AddComponent<RadialPlayer>();
            EarthSceneBuilder.Set(movement, "settings", Load<HarvestSettings>("Assets/_Game/ScriptableObjects/MvpSettings.asset"));
            EarthSceneBuilder.Set(movement, "moon", room.transform);
            EarthSceneBuilder.Set(movement, "eyes", camera.transform);
            EarthSceneBuilder.Set(movement, "input", Load<InputActionAsset>("Assets/InputSystem_Actions.inputactions"));
            EarthSceneBuilder.Set(room, "player", movement);
            EarthSceneBuilder.Set(room, "models", Load<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset"));

            var sun = new GameObject("Sonne").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(52, -30, 0);
            sun.intensity = .6f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.7f);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save the lobby scene.");
            // Boot stays first; the lobby joins the list once.
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath)
                .Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) }).ToArray();
            if (previous.IsValid() && previous.isLoaded)
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException(path);
    }
}
