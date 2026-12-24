using System;
using System.IO;
using UnityEngine;

namespace PlanetHarvest.Core
{
    public enum GameLanguage
    {
        German = 0,
        English = 1
    }

    /// <summary>Player preferences, stored as JSON next to the save games. Independent from expedition saves.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        public const float MinUiScale = .75f, MaxUiScale = 1.5f;
        public float masterVolume = .8f;
        /// <summary>Index into QualitySettings.names; -1 keeps the project default.</summary>
        public int quality = -1;
        public float uiScale = 1;
        public GameLanguage language = GameLanguage.German;
        /// <summary>Input System binding overrides (SaveBindingOverridesAsJson).</summary>
        public string bindings = string.Empty;
        /// <summary>Bloom on glowing parts (URP post-processing). Missing in older files, which load as on.</summary>
        public bool bloom = true;
        /// <summary>Autosave interval in minutes (0 = off, see <see cref="AutosavePolicy.Choices"/>); older files load 5.</summary>
        public int autosaveMinutes = AutosavePolicy.DefaultMinutes;
        /// <summary>Frame-rate limit (<see cref="FramePacing.Choices"/>: -1 = VSync, 0 = none, else frames per second); older files load VSync.</summary>
        public int frameLimit = FramePacing.Default;
        /// <summary>Calm UI (UI/UiMotion.Reduced): no pulses, values jump to their target. Older files load off.</summary>
        public bool reduceMotion;
        /// <summary>Short camera cut to the cannon when a large stage is fired (UI/ShotShow). Missing in older files, which load as on.</summary>
        public bool shotCamera = true;
        /// <summary>How far plants are drawn (<see cref="Planets.Flora.FloraReach"/>); older files load the middle range.</summary>
        public Planets.Flora.FloraReach floraReach = Planets.Flora.FloraQuality.DefaultReach;
        /// <summary>How much of the vegetation stays in memory (<see cref="Planets.Flora.FloraPreload"/>); older files load "around".</summary>
        public Planets.Flora.FloraPreload floraPreload = Planets.Flora.FloraQuality.DefaultPreload;
        /// <summary>Colour palette of the buildings (<see cref="Art.BuildingPalette"/>), only for this player; older files load the works colours.</summary>
        public Art.BuildingColours buildingColours = Art.BuildingPalette.Default;

        /// <summary>Brings every value into its valid range; returns this for chaining.</summary>
        public GameSettings Sanitize(int qualityLevels)
        {
            masterVolume = float.IsNaN(masterVolume) ? .8f : Mathf.Clamp01(masterVolume);
            uiScale = float.IsNaN(uiScale) ? 1 : Mathf.Clamp(uiScale, MinUiScale, MaxUiScale);
            if (quality < -1 || quality >= qualityLevels) quality = -1;
            if (!Enum.IsDefined(typeof(GameLanguage), language)) language = GameLanguage.German;
            bindings ??= string.Empty;
            autosaveMinutes = AutosavePolicy.Sanitize(autosaveMinutes);
            frameLimit = FramePacing.Sanitize(frameLimit);
            floraReach = Planets.Flora.FloraQuality.Sanitize(floraReach);
            floraPreload = Planets.Flora.FloraQuality.Sanitize(floraPreload);
            buildingColours = Art.BuildingPalette.Sanitize(buildingColours);
            return this;
        }

        public static GameSettings Load(string path, int qualityLevels)
        {
            try
            {
                if (File.Exists(path))
                    return (JsonUtility.FromJson<GameSettings>(File.ReadAllText(path)) ?? new GameSettings()).Sanitize(qualityLevels);
            }
            catch (Exception) { /* A damaged settings file falls back to defaults. */ }
            return new GameSettings().Sanitize(qualityLevels);
        }

        public void Save(string path)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(this, true));
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }
    }
}
