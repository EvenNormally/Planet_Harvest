using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PlanetHarvest.Audio;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Listening window for every sound of the game (Planet Harvest/Klänge/Abhören): by group, each take with a play
    /// button, loops running on, at the loudness of the game or at full level, with what the sound is meant to be and
    /// where it comes from. Each sound takes a verdict ("gut" / "neu machen") and a note; they are written to
    /// Logs/klang-urteile.json, the list the sound kit is reworked from.
    /// </summary>
    public sealed class SoundAudition : EditorWindow
    {
        public const string VerdictPath = "Logs/klang-urteile.json";

        [Serializable]
        private sealed class Verdicts
        {
            public List<Verdict> urteile = new List<Verdict>();
        }

        [Serializable]
        private sealed class Verdict
        {
            public string id, urteil, notiz;
        }

        private SoundImport.Manifest manifest;
        private readonly Dictionary<string, Verdict> verdicts = new Dictionary<string, Verdict>();
        private readonly Dictionary<string, bool> open = new Dictionary<string, bool>();
        private readonly List<string> groups = new List<string>();
        private Vector2 scroll;
        private string search = string.Empty;
        private bool gameLevel = true, onlyOpen;
        private float pitch = 1;
        private AudioClip playing;
        private string playingName = string.Empty;

        [MenuItem("Planet Harvest/Klänge/Abhören")]
        public static void Open() => GetWindow<SoundAudition>("Klänge abhören").Show();

        private void OnEnable() => Reload();

        private void OnDisable() => Silence();

        private void Reload()
        {
            manifest = SoundImport.ReadManifest();
            groups.Clear();
            foreach (var record in manifest.klaenge)
                if (!groups.Contains(record.gruppe)) groups.Add(record.gruppe);
            verdicts.Clear();
            string file = Path.GetFullPath(VerdictPath);
            if (!File.Exists(file)) return;
            var stored = JsonUtility.FromJson<Verdicts>(File.ReadAllText(file));
            if (stored == null) return;
            foreach (var verdict in stored.urteile) verdicts[verdict.id] = verdict;
        }

        private void Save()
        {
            var stored = new Verdicts();
            foreach (var record in manifest.klaenge)
                if (verdicts.TryGetValue(record.id, out var verdict) &&
                    (!string.IsNullOrEmpty(verdict.urteil) || !string.IsNullOrEmpty(verdict.notiz))) stored.urteile.Add(verdict);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(VerdictPath)));
            File.WriteAllText(Path.GetFullPath(VerdictPath), JsonUtility.ToJson(stored, true));
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(120));
                gameLevel = GUILayout.Toggle(gameLevel, new GUIContent("Spielpegel", "An: so laut wie im Spiel gemischt. Aus: jede Datei mit vollem Pegel."),
                    EditorStyles.toolbarButton, GUILayout.Width(80));
                onlyOpen = GUILayout.Toggle(onlyOpen, new GUIContent("Nur offene", "Nur Klänge ohne Urteil oder mit „neu machen“."),
                    EditorStyles.toolbarButton, GUILayout.Width(80));
                GUILayout.Label("Tonhöhe", GUILayout.Width(52));
                pitch = GUILayout.HorizontalSlider(pitch, .5f, 2, GUILayout.Width(90));
                GUILayout.Label(pitch.ToString("0.00"), GUILayout.Width(34));
                if (GUILayout.Button("1,0", EditorStyles.toolbarButton, GUILayout.Width(30))) pitch = 1;
                if (GUILayout.Button("Stopp", EditorStyles.toolbarButton, GUILayout.Width(50))) Silence();
                if (GUILayout.Button("Neu laden", EditorStyles.toolbarButton, GUILayout.Width(70))) Reload();
            }
            if (manifest == null || manifest.klaenge.Count == 0)
            {
                EditorGUILayout.HelpBox("Kein Manifest: erst den Klangbausatz bauen und mit --install installieren (Tools/Audio/KIT_READY.md).", MessageType.Info);
                return;
            }
            int good = 0, redo = 0;
            foreach (var record in manifest.klaenge)
            {
                string verdict = verdicts.TryGetValue(record.id, out var known) ? known.urteil : null;
                if (verdict == "gut") good++;
                else if (verdict == "neu") redo++;
            }
            EditorGUILayout.LabelField($"{manifest.klaenge.Count} Klänge · {good} gut · {redo} neu machen · {manifest.klaenge.Count - good - redo} offen" +
                                       (playingName.Length > 0 ? "   ▶ " + playingName : string.Empty), EditorStyles.miniLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (string group in groups)
            {
                int shown = 0;
                foreach (var record in manifest.klaenge)
                    if (record.gruppe == group && Shown(record)) shown++;
                if (shown == 0) continue;
                open.TryGetValue(group, out bool unfolded);
                bool now = EditorGUILayout.Foldout(unfolded || search.Length > 0, $"{group}  ({shown})", true, EditorStyles.foldoutHeader);
                if (search.Length == 0) open[group] = now;
                if (!now) continue;
                foreach (var record in manifest.klaenge)
                    if (record.gruppe == group && Shown(record)) Row(record);
            }
            EditorGUILayout.EndScrollView();
        }

        private bool Shown(SoundImport.Record record)
        {
            if (search.Length > 0 && record.id.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                record.text.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) return false;
            if (!onlyOpen) return true;
            return !verdicts.TryGetValue(record.id, out var verdict) || verdict.urteil != "gut";
        }

        private void Row(SoundImport.Record record)
        {
            if (!verdicts.TryGetValue(record.id, out var verdict))
            {
                verdict = new Verdict { id = record.id, urteil = string.Empty, notiz = string.Empty };
                verdicts[record.id] = verdict;
            }
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(record.id + (record.schleife ? "  ↻" : string.Empty), EditorStyles.boldLabel, GUILayout.Width(190));
                    for (int i = 0; i < record.dateien.Length; i++)
                    {
                        string tip = $"{record.dateien[i]} · {(i < record.sekunden.Length ? record.sekunden[i] : 0):0.00} s · laut {(i < record.laut.Length ? record.laut[i] : 0):0.0} dB";
                        if (GUILayout.Button(new GUIContent("▶ " + (i + 1), tip), GUILayout.Width(44))) Play(record, i);
                    }
                    GUILayout.FlexibleSpace();
                    bool good = GUILayout.Toggle(verdict.urteil == "gut", "gut", EditorStyles.miniButtonLeft, GUILayout.Width(44));
                    bool redo = GUILayout.Toggle(verdict.urteil == "neu", "neu machen", EditorStyles.miniButtonRight, GUILayout.Width(84));
                    string wanted = redo && verdict.urteil != "neu" ? "neu" : good && verdict.urteil != "gut" ? "gut"
                        : !good && !redo ? string.Empty : verdict.urteil;
                    if (wanted != verdict.urteil)
                    {
                        verdict.urteil = wanted;
                        Save();
                    }
                }
                EditorGUILayout.LabelField(record.text, EditorStyles.wordWrappedMiniLabel);
                string origin = record.quellen.Length == 0 ? "erzeugt (Synthese)" : "erzeugt + CC0-Aufnahmen: " + string.Join(", ", record.quellen);
                EditorGUILayout.LabelField($"{record.bus} · Ziel {record.ziel:0} dB · {(record.reichweite > 0 ? record.reichweite.ToString("0") + " m" : "2D")} · {origin}",
                    EditorStyles.wordWrappedMiniLabel);
                if (verdict.urteil == "neu" || !string.IsNullOrEmpty(verdict.notiz))
                {
                    EditorGUI.BeginChangeCheck();
                    string note = EditorGUILayout.DelayedTextField("Was stört?", verdict.notiz ?? string.Empty);
                    if (EditorGUI.EndChangeCheck())
                    {
                        verdict.notiz = note;
                        Save();
                    }
                }
            }
        }

        // ------------------------------------------------------------------ playing (from the WAV file, so level and pitch can be set)

        private void Play(SoundImport.Record record, int take)
        {
            Silence();
            string path = Path.GetFullPath(SoundImport.PathOf(record, take));
            if (!File.Exists(path))
            {
                ShowNotification(new GUIContent("Datei fehlt: " + record.dateien[take]));
                return;
            }
            float gain = gameLevel
                ? SoundRules.Gain(record.ziel, take < record.laut.Length ? record.laut[take] : record.ziel) *
                  (Enum.TryParse(record.bus, out SoundBus bus) ? SoundRules.BusLevels[(int)bus] : 1)
                : 1;
            playing = Wav(path, gain, pitch, record.id);
            if (!playing) return;
            playingName = record.dateien[take];
            Preview("PlayPreviewClip", playing, 0, record.schleife);
        }

        private void Silence()
        {
            Preview("StopAllPreviewClips");
            if (playing) DestroyImmediate(playing);
            playing = null;
            playingName = string.Empty;
        }

        /// <summary>UnityEditor.AudioUtil is internal; the preview player has no public face.</summary>
        private static void Preview(string method, params object[] arguments)
        {
            var type = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
            var types = new Type[arguments.Length];
            for (int i = 0; i < arguments.Length; i++) types[i] = arguments[i].GetType();
            var call = type?.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, types, null);
            if (call == null) Debug.LogWarning("SoundAudition: UnityEditor.AudioUtil." + method + " fehlt in dieser Unity-Version.");
            else call.Invoke(null, arguments);
        }

        /// <summary>A 16-bit PCM WAV as a clip, scaled; the pitch is done through the sample rate.</summary>
        private static AudioClip Wav(string path, float gain, float pitch, string name)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length < 44 || bytes[0] != 'R' || bytes[8] != 'W') return null;
            int channels = 1, rate = 44100, bits = 16, at = 12, start = -1, length = 0;
            while (at + 8 <= bytes.Length)
            {
                string tag = System.Text.Encoding.ASCII.GetString(bytes, at, 4);
                int size = BitConverter.ToInt32(bytes, at + 4);
                if (tag == "fmt ")
                {
                    channels = BitConverter.ToInt16(bytes, at + 10);
                    rate = BitConverter.ToInt32(bytes, at + 12);
                    bits = BitConverter.ToInt16(bytes, at + 22);
                }
                else if (tag == "data")
                {
                    start = at + 8;
                    length = Mathf.Min(size, bytes.Length - start);
                    break;
                }
                at += 8 + size + (size & 1);
            }
            if (start < 0 || bits != 16 || channels < 1) return null;
            var data = new float[length / 2];
            for (int i = 0; i < data.Length; i++) data[i] = BitConverter.ToInt16(bytes, start + i * 2) / 32768f * gain;
            var clip = AudioClip.Create(name, data.Length / channels, channels, Mathf.RoundToInt(rate * pitch), false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.HideAndDontSave;
            return clip;
        }
    }
}
