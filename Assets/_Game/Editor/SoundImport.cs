using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Art;
using PlanetHarvest.Audio;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Import of the sounds (Tools/Audio builds and checks them, <c>--install</c> copies the WAV files to Art/Audio and
    /// writes Tools/Audio/manifest.json): sets the import options by kind of sound, fills
    /// ScriptableObjects/SoundBank.asset and hands it to the ModelLibrary. The loudness in the game comes from here: each
    /// take gets the volume that brings its measured loudness to the target of its class. Sounds without files stay out
    /// (they are then silent in the game).
    /// </summary>
    public static class SoundImport
    {
        public const string AudioRoot = "Assets/_Game/Art/Audio";
        public const string ManifestPath = "Tools/Audio/manifest.json";
        public const string BankPath = "Assets/_Game/ScriptableObjects/SoundBank.asset";
        /// <summary>Single sounds up to this length are unpacked in memory (no delay when played), longer ones stay packed.</summary>
        public const float UnpackedSeconds = 2.5f;

        [Serializable]
        public sealed class Manifest
        {
            public List<Record> klaenge = new List<Record>();
        }

        /// <summary>One sound as the kit installed it (field names are the manifest's).</summary>
        [Serializable]
        public sealed class Record
        {
            public string id, gruppe, ordner, bus, herkunft, text;
            public int nr;
            public bool schleife, stereo, trocken;
            public float ziel, pitch, luecke, reichweite;
            public string[] dateien = new string[0];
            public float[] laut = new float[0], sekunden = new float[0];
            public string[] quellen = new string[0], erlaubt = new string[0];
        }

        public static Manifest ReadManifest()
        {
            string file = Path.GetFullPath(ManifestPath);
            return File.Exists(file) ? JsonUtility.FromJson<Manifest>(File.ReadAllText(file)) ?? new Manifest() : new Manifest();
        }

        [MenuItem("Planet Harvest/Klänge/Klänge importieren")]
        public static void ImportMenu() => Debug.Log(Import());

        /// <summary>Imports every installed sound; returns a report. No dialogs.</summary>
        public static string Import()
        {
            var manifest = ReadManifest();
            var notes = new List<string>();
            if (manifest.klaenge.Count == 0) return "Klänge: kein Manifest (" + ManifestPath + "), erst den Bausatz mit --install laufen lassen.";
            AssetDatabase.Refresh();
            int files = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var record in manifest.klaenge)
                    for (int i = 0; i < record.dateien.Length; i++)
                        if (Configure(PathOf(record, i), record, i < record.sekunden.Length ? record.sekunden[i] : 1)) files++;
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.Refresh();
            var entries = new List<SoundBank.Entry>();
            int clips = 0;
            foreach (var record in manifest.klaenge)
            {
                if (!Enum.TryParse(record.id, out SoundId id) || (int)id != record.nr)
                {
                    notes.Add($"{record.id}: nicht in SoundId (katalog_to_cs.py laufen lassen)");
                    continue;
                }
                if (!Enum.TryParse(record.bus, out SoundBus bus))
                {
                    notes.Add($"{record.id}: unbekannter Bus {record.bus}");
                    continue;
                }
                var takes = new List<AudioClip>();
                var gains = new List<float>();
                for (int i = 0; i < record.dateien.Length; i++)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(PathOf(record, i));
                    if (!clip)
                    {
                        notes.Add("fehlt: " + PathOf(record, i));
                        continue;
                    }
                    takes.Add(clip);
                    gains.Add(SoundRules.Gain(record.ziel, i < record.laut.Length ? record.laut[i] : record.ziel));
                }
                if (takes.Count == 0) continue;
                clips += takes.Count;
                entries.Add(new SoundBank.Entry
                {
                    Id = id, Bus = bus, Loop = record.schleife, Clips = takes.ToArray(), Gains = gains.ToArray(),
                    Pitch = record.pitch, Gap = record.luecke, Reach = record.reichweite, Dry = record.trocken,
                });
            }
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (!bank)
            {
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            bank.Assign(entries.ToArray());
            EditorUtility.SetDirty(bank);
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelImportTool.LibraryPath);
            if (library)
            {
                var so = new SerializedObject(library);
                var field = so.FindProperty("sounds");
                if (field.objectReferenceValue != bank)
                {
                    field.objectReferenceValue = bank;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(library);
                }
            }
            else notes.Add("ModelLibrary fehlt: " + ModelImportTool.LibraryPath);
            AssetDatabase.SaveAssets();
            int all = Enum.GetValues(typeof(SoundId)).Length - 1;
            return $"Klänge: {entries.Count} von {all} Kennungen, {clips} Dateien ({files} neu eingestellt)" +
                   (notes.Count > 0 ? "\n" + string.Join("\n", notes) : "");
        }

        public static string PathOf(Record record, int take) => $"{AudioRoot}/{record.ordner}/{record.dateien[take]}";

        /// <summary>
        /// Import options by kind: short single sounds unpacked in memory, everything else packed in memory; mono stays
        /// mono, stereo stays stereo. Returns whether anything changed.
        /// </summary>
        private static bool Configure(string path, Record record, float seconds)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) return false;
            bool brief = !record.schleife && seconds <= UnpackedSeconds;
            var wanted = importer.defaultSampleSettings;
            wanted.loadType = brief ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
            wanted.compressionFormat = AudioCompressionFormat.Vorbis;
            wanted.quality = record.stereo ? .55f : .7f;
            wanted.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            wanted.preloadAudioData = true;
            var now = importer.defaultSampleSettings;
            bool same = now.loadType == wanted.loadType && now.compressionFormat == wanted.compressionFormat &&
                        Mathf.Approximately(now.quality, wanted.quality) && now.sampleRateSetting == wanted.sampleRateSetting &&
                        now.preloadAudioData == wanted.preloadAudioData && !importer.forceToMono && !importer.loadInBackground &&
                        !importer.ambisonic;
            if (same) return false;
            importer.defaultSampleSettings = wanted;
            importer.forceToMono = false;
            importer.loadInBackground = false;
            importer.ambisonic = false;
            importer.SaveAndReimport();
            return true;
        }
    }
}
