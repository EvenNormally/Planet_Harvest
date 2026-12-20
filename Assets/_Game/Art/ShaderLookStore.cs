using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The player's own shader look: the applied values and named presets, kept per user in one small JSON file next to
    /// the settings and save slots (<see cref="SaveSlots.Folder"/>, so tests with <see cref="SaveSlots.FolderOverride"/>
    /// stay isolated). It is not part of an expedition, a save game or the repository and is never sent to the crew.
    /// A missing or damaged file yields the factory look and no presets; values out of range are clamped and damaged
    /// presets dropped one by one. Written atomically (temporary file, then replace, previous version kept as .bak).
    /// <para>Version 2 (Variante B): an applied look of version 1 is dropped, so the new factory look shows; presets of
    /// version 1 keep their meaning (one dot raster, the old fixed contour step, no ink lines) and get the new groups at
    /// their factory values.</para>
    /// </summary>
    public sealed class ShaderLookStore
    {
        public const string FileName = "shader-look.json";
        public const int Version = 2;
        public const int MaxPresets = 12;
        public const int MaxPresetName = 24;

        [Serializable]
        private sealed class Preset
        {
            public string name;
            public ShaderLookSettings values;
        }

        [Serializable]
        private sealed class Data
        {
            public int version = Version;
            public bool hasApplied;
            public ShaderLookSettings applied;
            public List<Preset> presets = new List<Preset>();
        }

        private readonly List<Preset> presets = new List<Preset>();
        private ShaderLookSettings applied;

        public static string FilePath => Path.Combine(SaveSlots.Folder, FileName);

        /// <summary>The values the player applied (a copy), or null while the factory look is in use.</summary>
        public ShaderLookSettings Applied => applied?.Clone();

        public int PresetCount => presets.Count;
        public string PresetName(int index) => index >= 0 && index < presets.Count ? presets[index].name : null;
        public ShaderLookSettings PresetValues(int index) => index >= 0 && index < presets.Count ? presets[index].values.Clone() : null;

        public int Find(string name)
        {
            name = CleanName(name);
            for (int i = 0; i < presets.Count; i++)
                if (string.Equals(presets[i].name, name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public static string CleanName(string name)
        {
            name = (name ?? string.Empty).Trim();
            return name.Length > MaxPresetName ? name.Substring(0, MaxPresetName).Trim() : name;
        }

        public void SetApplied(ShaderLookSettings values) => applied = values?.Clone().Sanitize();

        /// <summary>
        /// Stores a preset under a name (same name: replaced). Returns its index, or -1 when the name is empty or the
        /// list is full.
        /// </summary>
        public int SavePreset(string name, ShaderLookSettings values)
        {
            name = CleanName(name);
            if (name.Length == 0 || values == null) return -1;
            int index = Find(name);
            if (index < 0)
            {
                if (presets.Count >= MaxPresets) return -1;
                presets.Add(new Preset { name = name });
                index = presets.Count - 1;
            }
            presets[index].values = values.Clone().Sanitize();
            return index;
        }

        public bool DeletePreset(int index)
        {
            if (index < 0 || index >= presets.Count) return false;
            presets.RemoveAt(index);
            return true;
        }

        public static ShaderLookStore Load(ShaderLookSettings factory = null)
        {
            var store = new ShaderLookStore();
            try
            {
                string path = FilePath;
                if (!File.Exists(path)) path += ".bak";
                if (!File.Exists(path)) return store;
                store.Read(JsonUtility.FromJson<Data>(File.ReadAllText(path)), factory);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Shader-Look] Einstellungen nicht lesbar, Werkseinstellung wird genutzt: {e.Message}");
                store.presets.Clear();
                store.applied = null;
            }
            return store;
        }

        private void Read(Data data, ShaderLookSettings factory)
        {
            if (data == null) return;
            bool old = data.version < 2;
            if (data.hasApplied && data.applied != null && !old) applied = data.applied.Sanitize(factory);
            if (data.presets == null) return;
            foreach (var preset in data.presets)
            {
                if (preset?.values == null || presets.Count >= MaxPresets) continue;
                string name = CleanName(preset.name);
                if (name.Length == 0 || Find(name) >= 0) continue;
                if (old) FromVersion1(preset.values);
                presets.Add(new Preset { name = name, values = preset.values.Sanitize(factory) });
            }
        }

        /// <summary>
        /// A preset of version 1 as it looked then: one dot raster without contact shadows and the fixed contour step of
        /// 0.8 m. Ink lines and worn metal did not exist; the preset gets them at their factory values.
        /// </summary>
        public static void FromVersion1(ShaderLookSettings values)
        {
            values.dotDensity = 0;
            values.dotContact = 0;
            values.contourMinStep = .8f;
        }

        public bool Save()
        {
            try
            {
                var data = new Data { hasApplied = applied != null, applied = applied ?? new ShaderLookSettings() };
                foreach (var preset in presets) data.presets.Add(new Preset { name = preset.name, values = preset.values });
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Shader-Look] Einstellungen nicht gespeichert: {e.Message}");
                return false;
            }
        }
    }
}
