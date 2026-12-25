using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Audio;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The sounds as files: the catalogue of the sound kit, the generated enum, the installed manifest and the imported
    /// bank must tell the same story, and every recording that is not our own must come from a CC0 pack on record.
    /// </summary>
    public sealed class SoundBankTests
    {
        private const string Catalogue = "Tools/Audio/katalog.json", Manifest = "Tools/Audio/manifest.json",
            Sources = "Tools/Audio/quellen.json", Credits = "Assets/_Game/Art/Audio/Quellen_CC0.txt",
            BankPath = "Assets/_Game/ScriptableObjects/SoundBank.asset", LibraryPath = "Assets/_Game/ScriptableObjects/ModelLibrary.asset";

        private static SoundBank Bank()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            Assert.NotNull(bank, BankPath + ": Planet Harvest → Klänge → Klänge importieren");
            return bank;
        }

        [Test]
        public void TheEnumIsTheCatalogue()
        {
            string text = File.ReadAllText(Catalogue);
            var listed = new Dictionary<string, int>();
            foreach (Match match in Regex.Matches(text, "\\{\"id\": \"(\\w+)\", \"nr\": (\\d+),"))
                listed[match.Groups[1].Value] = int.Parse(match.Groups[2].Value);
            Assert.Greater(listed.Count, 300, "entries read from " + Catalogue);
            var numbers = new HashSet<int>();
            foreach (var pair in listed)
            {
                Assert.IsTrue(numbers.Add(pair.Value), "number used twice: " + pair.Value);
                Assert.IsTrue(Enum.TryParse(pair.Key, out SoundId id), pair.Key + " is missing in SoundId: run Tools/Audio/katalog_to_cs.py");
                Assert.AreEqual(pair.Value, (int)id, pair.Key);
            }
            Assert.AreEqual(listed.Count, Enum.GetValues(typeof(SoundId)).Length - 1, "SoundId has entries the catalogue does not know");
            int last = 0;
            foreach (int number in numbers) last = Math.Max(last, number);
            Assert.AreEqual(last, SoundIds.Last);
        }

        [Test]
        public void EverySoundHasItsTakesInTheBank()
        {
            var bank = Bank();
            var missing = new List<string>();
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                if (id == SoundId.None) continue;
                var entry = bank.Find(id);
                if (entry == null || entry.Clips.Length == 0)
                {
                    missing.Add(id.ToString());
                    continue;
                }
                Assert.AreEqual(entry.Clips.Length, entry.Gains.Length, id + ": a volume per take");
                for (int i = 0; i < entry.Clips.Length; i++)
                {
                    Assert.NotNull(entry.Clips[i], id + " take " + (i + 1));
                    Assert.That(entry.Gains[i], Is.GreaterThan(.01f).And.LessThanOrEqualTo(1), id + " take " + (i + 1));
                    Assert.AreEqual(44100, entry.Clips[i].frequency, id + " take " + (i + 1));
                }
                Assert.GreaterOrEqual(entry.Reach, 0, id.ToString());
                Assert.That(entry.Pitch, Is.InRange(0, .1f), id.ToString());
                if (entry.Loop) Assert.Greater(entry.Clips[0].length, 1.5f, id + ": a loop this short would be heard as a rhythm");
            }
            Assert.IsEmpty(missing, "sounds without files (build and install them with Tools/Audio/build_klaenge.py): " + string.Join(", ", missing));
        }

        [Test]
        public void TheModelLibraryCarriesTheBank()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(LibraryPath);
            Assert.NotNull(library);
            Assert.AreSame(Bank(), library.Sounds);
        }

        [Test]
        public void EveryForeignRecordingComesFromACc0PackOnRecord()
        {
            string sources = File.ReadAllText(Sources), credits = File.ReadAllText(Credits);
            // Pack name → licence, as fetch_quellen.py wrote them.
            var licences = new Dictionary<string, string>();
            foreach (Match match in Regex.Matches(sources, "\"(\\w+)\": \\{\\s*\"titel\": \"((?:[^\"\\\\]|\\\\.)*)\",[^{}\\[\\]]*?\"lizenz\": \"([^\"]*)\""))
                licences[match.Groups[1].Value] = match.Groups[3].Value;
            Assert.Greater(licences.Count, 10, "packs read from " + Sources);
            int recordings = 0;
            foreach (Match record in Regex.Matches(File.ReadAllText(Manifest), "\"id\": \"(\\w+)\".*?\"quellen\": \\[(.*?)\\]"))
            {
                foreach (Match path in Regex.Matches(record.Groups[2].Value, "\"([^\"/]+)/[^\"]*\""))
                {
                    string pack = path.Groups[1].Value;
                    recordings++;
                    Assert.IsTrue(licences.TryGetValue(pack, out string licence), $"{record.Groups[1].Value}: pack {pack} is not in {Sources}");
                    Assert.AreEqual("CC0", licence, $"{record.Groups[1].Value}: pack {pack}");
                }
            }
            Assert.Greater(recordings, 0);
            foreach (Match used in Regex.Matches(credits, "Seite: (\\S+)")) StringAssert.Contains(used.Groups[1].Value, sources);
            StringAssert.Contains("CC0", credits);
        }

        [Test]
        public void NoSoundFileLiesAroundUnused()
        {
            var known = new HashSet<string>();
            foreach (Match file in Regex.Matches(File.ReadAllText(Manifest), "\"(\\w+_\\d+\\.wav)\"")) known.Add(file.Groups[1].Value);
            var strays = new List<string>();
            foreach (string path in Directory.GetFiles("Assets/_Game/Art/Audio", "*.wav", SearchOption.AllDirectories))
                if (!known.Contains(Path.GetFileName(path))) strays.Add(path);
            Assert.IsEmpty(strays, "files the manifest does not know (delete them in Unity): " + string.Join(", ", strays));
        }
    }
}
