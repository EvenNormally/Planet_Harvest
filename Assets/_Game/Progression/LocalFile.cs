using System;
using System.IO;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Small files a machine keeps beside its saves (logbook, records, achievements): not part of a save game, never sent,
    /// and losing one costs no progress. Reading never throws; writing replaces the file in one step.
    /// </summary>
    internal static class LocalFile
    {
        /// <summary>
        /// Test runs in the editor must not write into the player's save folder: while the autosave is suspended these
        /// files live in RAM only, unless a test pointed the saves at its own folder (like <see cref="TutorialMemory"/>).
        /// </summary>
        private static bool WritesSuspended => ExpeditionCrew.AutosaveSuspended && string.IsNullOrEmpty(SaveSlots.FolderOverride);

        public static string PathOf(string fileName) => Path.Combine(SaveSlots.Folder, fileName);

        /// <summary>The content of a file; null when it is missing or not readable.</summary>
        public static T Read<T>(string fileName) where T : class
        {
            try
            {
                string path = PathOf(fileName);
                return File.Exists(path) ? JsonUtility.FromJson<T>(File.ReadAllText(path)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Logbuch] {fileName} nicht lesbar, sie beginnt neu: {e.Message}");
                return null;
            }
        }

        public static void Write(string fileName, object data)
        {
            if (WritesSuspended) return;
            try
            {
                string path = PathOf(fileName);
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Logbuch] {fileName} nicht geschrieben: {e.Message}");
            }
        }
    }
}
