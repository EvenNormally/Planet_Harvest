using System;
using System.IO;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// The player's own look and saved faces, kept per machine and independent of any expedition: one small JSON file next
    /// to the save slots (<see cref="SaveSlots.Folder"/>, so tests with <see cref="SaveSlots.FolderOverride"/> stay
    /// isolated). Works in every world and as a guest; world saves are not touched. A missing, older or damaged file
    /// yields the defaults (Orange with its reference face, empty presets); damaged entries are dropped one by one.
    /// Written atomically (temporary file, then replace, previous version kept as .bak).
    /// </summary>
    public sealed class CharacterProfile
    {
        public const string FileName = "character-profile.json";
        public const int PresetCount = 8;
        public const int MaxPresetName = 24;
        public const int Version = 1;

        [Serializable]
        private sealed class Data
        {
            public int version = Version;
            public string look;
            public string[] presets;
            public string[] presetNames;
            public int activePreset = -1;
        }

        private static CharacterProfile current;

        /// <summary>The profile of this machine, loaded on first use.</summary>
        public static CharacterProfile Current => current ??= Load();

        /// <summary>Raised after <see cref="Apply"/> changed the look (avatars, preview, network follow it).</summary>
        public static event Action<CharacterLook> LookChanged;

        public static string FilePath => Path.Combine(SaveSlots.Folder, FileName);

        public CharacterLook Look { get; private set; } = CharacterLook.Default();
        private readonly string[] presets = new string[PresetCount];
        private readonly string[] presetNames = new string[PresetCount];
        /// <summary>Preset the current face was last loaded from or saved to (-1 none).</summary>
        public int ActivePreset { get; private set; } = -1;

        /// <summary>Forgets the cached profile (tests, folder change); the next <see cref="Current"/> reads the file again.</summary>
        public static void Reset() => current = null;

        public bool HasPreset(int slot) => slot >= 0 && slot < PresetCount && presets[slot] != null;

        public string PresetName(int slot) => slot >= 0 && slot < PresetCount ? presetNames[slot] : null;

        /// <summary>The face saved in a preset slot (a copy), or null.</summary>
        public PixelFace Preset(int slot) =>
            HasPreset(slot) && PixelFace.TryDecode(presets[slot], out var face) ? face : null;

        public void SavePreset(int slot, PixelFace face, string name)
        {
            if (slot < 0 || slot >= PresetCount || face == null) return;
            presets[slot] = face.Encode();
            name = (name ?? string.Empty).Trim();
            presetNames[slot] = name.Length > MaxPresetName ? name.Substring(0, MaxPresetName) : name;
            ActivePreset = slot;
        }

        public void DeletePreset(int slot)
        {
            if (slot < 0 || slot >= PresetCount) return;
            presets[slot] = null;
            presetNames[slot] = null;
            if (ActivePreset == slot) ActivePreset = -1;
        }

        public void MarkPreset(int slot) => ActivePreset = HasPreset(slot) ? slot : -1;

        /// <summary>Takes a new look, saves the profile and tells every listener.</summary>
        public void Apply(CharacterLook look, bool save = true)
        {
            if (look == null) return;
            bool changed = !look.Equals(Look);
            Look = look.Clone();
            if (save) Save();
            if (changed) LookChanged?.Invoke(Look);
        }

        public static CharacterProfile Load()
        {
            var profile = new CharacterProfile();
            try
            {
                string path = FilePath;
                if (!File.Exists(path)) path += ".bak";
                if (!File.Exists(path)) return profile;
                profile.Read(JsonUtility.FromJson<Data>(File.ReadAllText(path)));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Charakter] Profil nicht lesbar, Standard wird genutzt: {e.Message}");
            }
            return profile;
        }

        private void Read(Data data)
        {
            if (data == null) return;
            if (CharacterLook.TryDecode(data.look, out var look)) Look = look;
            for (int i = 0; i < PresetCount; i++)
            {
                string preset = data.presets != null && i < data.presets.Length ? data.presets[i] : null;
                if (preset != null && PixelFace.TryDecode(preset, out _))
                {
                    presets[i] = preset;
                    string name = data.presetNames != null && i < data.presetNames.Length ? data.presetNames[i] : null;
                    presetNames[i] = name != null && name.Length > MaxPresetName ? name.Substring(0, MaxPresetName) : name;
                }
            }
            ActivePreset = data.activePreset >= 0 && data.activePreset < PresetCount && presets[data.activePreset] != null
                ? data.activePreset : -1;
        }

        public bool Save()
        {
            try
            {
                var data = new Data
                {
                    look = Look.Encode(),
                    presets = (string[])presets.Clone(),
                    presetNames = (string[])presetNames.Clone(),
                    activePreset = ActivePreset
                };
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
                Debug.LogWarning($"[Charakter] Profil nicht gespeichert: {e.Message}");
                return false;
            }
        }
    }
}
