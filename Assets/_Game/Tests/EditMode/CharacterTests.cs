using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Pixel faces, looks, the character profile and the pack display (ENTSCHEIDUNGEN.md #261).</summary>
    public class CharacterTests
    {
        private string folder;

        [SetUp]
        public void UseTemporaryFolder()
        {
            folder = Path.Combine(Application.temporaryCachePath, "profile-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
            CharacterProfile.Reset();
        }

        [TearDown]
        public void RemoveFolder()
        {
            CharacterProfile.Reset();
            SaveSlots.FolderOverride = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        // ------------------------------------------------------------------ pixel face

        [Test]
        public void FaceRoundTripsThroughItsCompactText()
        {
            var face = FaceTemplates.Find("love").Create();
            face.Set(0, 0, new Color32(10, 200, 30, 255));
            face.Set(15, 9, FaceTemplates.Cyan);
            string text = face.Encode();
            StringAssert.StartsWith(PixelFace.Format + ".16.10.", text);
            Assert.LessOrEqual(text.Length, PixelFace.MaxEncodedLength);
            Assert.IsTrue(PixelFace.TryDecode(text, out var back));
            Assert.IsTrue(back.Equals(face));
            Assert.IsTrue(back.IsOn(15, 9));
            Assert.IsFalse(back.IsOn(1, 0));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("F1.16.10.ffffff")]
        [TestCase("F2.16.10.ffffff.0000")]
        [TestCase("F1.17.10.ffffff.0000")]
        [TestCase("F1.16.10.zzzzzz.0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000")]
        public void BrokenFacesAreRefused(string text)
        {
            Assert.IsFalse(PixelFace.TryDecode(text, out var face));
            Assert.IsNull(face);
        }

        [Test]
        public void FaceRefusesAnIndexBeyondItsPalette()
        {
            var digits = new string('0', PixelFace.PixelCount - 1) + "2";
            Assert.IsFalse(PixelFace.TryDecode("F1.16.10.ffffff." + digits, out _), "index 2 with one palette colour");
            Assert.IsTrue(PixelFace.TryDecode("F1.16.10.ffffff." + new string('0', PixelFace.PixelCount - 1) + "1", out var ok));
            Assert.IsTrue(ok.IsOn(PixelFace.Width - 1, PixelFace.Height - 1));
        }

        [Test]
        public void PaletteIsLimitedToFifteenColours()
        {
            var face = new PixelFace();
            for (int i = 0; i < PixelFace.MaxColors; i++) Assert.IsTrue(face.Set(i, 0, new Color32((byte)(i * 10), 50, 50, 255)));
            Assert.AreEqual(PixelFace.MaxColors, face.ColorCount);
            Assert.IsFalse(face.Set(0, 1, new Color32(1, 2, 3, 255)), "a sixteenth colour is refused");
            Assert.IsTrue(face.Set(0, 1, new Color32(0, 50, 50, 255)), "a colour already used is fine");
        }

        [Test]
        public void MirrorAndCenterMoveTheDrawing()
        {
            var face = new PixelFace();
            face.Set(0, 0, FaceTemplates.Red);
            face.MirrorHorizontal();
            Assert.IsTrue(face.IsOn(PixelFace.Width - 1, 0));
            Assert.IsFalse(face.IsOn(0, 0));
            Assert.IsTrue(face.Center());
            Assert.IsTrue(face.Bounds(out int x0, out int y0, out int x1, out int y1));
            Assert.AreEqual(x0, x1);
            Assert.AreEqual((PixelFace.Width - 1) / 2, x0);
            Assert.AreEqual((PixelFace.Height - 1) / 2, y0);
            face.Clear();
            Assert.IsTrue(face.IsEmpty);
        }

        [Test]
        public void TextureRowsAreFlippedForUnity()
        {
            var face = new PixelFace();
            face.Set(3, 0, FaceTemplates.White);
            var buffer = new Color32[PixelFace.PixelCount];
            face.WriteTexture(buffer);
            Assert.AreEqual(255, buffer[(PixelFace.Height - 1) * PixelFace.Width + 3].a, "row 0 (top) is the texture's last row");
            Assert.AreEqual(0, buffer[3].a);
        }

        [Test]
        public void AllTwelveTemplatesExistAndDiffer()
        {
            string[] keys = { "friendly", "happy", "wink", "angry", "sad", "tired", "surprised", "neutral", "love", "laughing", "confused", "off" };
            Assert.AreEqual(keys.Length, FaceTemplates.All.Length);
            for (int i = 0; i < keys.Length; i++)
            {
                var template = FaceTemplates.Find(keys[i]);
                Assert.IsNotNull(template, keys[i]);
                Assert.IsFalse(template.Create().IsEmpty, keys[i]);
                Assert.AreNotEqual(Localization.Text(template.NameKey), template.NameKey, "translated: " + keys[i]);
                for (int j = 0; j < i; j++)
                    Assert.IsFalse(template.Create().Equals(FaceTemplates.Find(keys[j]).Create()), keys[i] + " = " + keys[j]);
            }
            Assert.GreaterOrEqual(FaceTemplates.Palette.Length, 9);
            foreach (var key in FaceTemplates.PaletteKeys) Assert.AreNotEqual(Localization.Text(key), key);
        }

        [Test]
        public void EveryCharacterHasItsReferenceFace()
        {
            Assert.IsTrue(FaceTemplates.Default(0).Equals(FaceTemplates.Find("friendly").Create()), "orange");
            Assert.IsTrue(FaceTemplates.Default(1).Equals(FaceTemplates.Find("wink").Create()), "blue");
            Assert.IsTrue(FaceTemplates.Default(2).Equals(FaceTemplates.Find("angry").Create()), "yellow");
            Assert.IsTrue(FaceTemplates.Default(3).Equals(FaceTemplates.Find("happy").Create()), "green");
            Assert.IsTrue(FaceTemplates.Default(4).Equals(FaceTemplates.Find("laughing").Create()), "red");
        }

        // ------------------------------------------------------------------ look

        [Test]
        public void LookRoundTripsAndRejectsForeignData()
        {
            var look = new CharacterLook(2, FaceTemplates.Find("tired").Create());
            Assert.IsTrue(CharacterLook.TryDecode(look.Encode(), out var back));
            Assert.IsTrue(back.Equals(look));
            Assert.IsTrue(CharacterLook.TryDecode("L1|4|" + look.Face.Encode(), out _), "red came fifth");
            Assert.IsFalse(CharacterLook.TryDecode("L1|5|" + look.Face.Encode(), out _), "character 5 does not exist");
            Assert.IsFalse(CharacterLook.TryDecode("L1|-1|" + look.Face.Encode(), out _));
            Assert.IsFalse(CharacterLook.TryDecode("L2|0|" + look.Face.Encode(), out _), "unknown format");
            Assert.IsFalse(CharacterLook.TryDecode("L1|0|" + look.Face.Encode() + "|x", out _));
            Assert.IsFalse(CharacterLook.TryDecode(new string('a', CharacterLook.MaxEncodedLength + 1), out _), "too long");
        }

        [Test]
        public void SameCharacterWithDifferentFacesIsADifferentLook()
        {
            var a = new CharacterLook(0, FaceTemplates.Find("happy").Create());
            var b = new CharacterLook(0, FaceTemplates.Find("sad").Create());
            Assert.IsFalse(a.Equals(b));
            Assert.AreNotEqual(a.Encode(), b.Encode());
        }

        // ------------------------------------------------------------------ profile

        [Test]
        public void ProfileStartsWithTheMascotAndSavesLookAndPresets()
        {
            var profile = CharacterProfile.Current;
            Assert.IsTrue(profile.Look.Equals(CharacterLook.Default(0)), "orange with its own face");
            var look = new CharacterLook(3, FaceTemplates.Find("confused").Create());
            profile.SavePreset(5, look.Face, "Grübler");
            profile.Apply(look);
            Assert.IsTrue(File.Exists(CharacterProfile.FilePath));
            StringAssert.StartsWith(folder, CharacterProfile.FilePath, "beside the save games, not inside a world save");
            CharacterProfile.Reset();
            var loaded = CharacterProfile.Current;
            Assert.IsTrue(loaded.Look.Equals(look));
            Assert.IsTrue(loaded.HasPreset(5));
            Assert.AreEqual("Grübler", loaded.PresetName(5));
            Assert.IsTrue(loaded.Preset(5).Equals(look.Face));
            Assert.AreEqual(5, loaded.ActivePreset);
            Assert.AreEqual(CharacterProfile.PresetCount, 8);
            loaded.DeletePreset(5);
            Assert.IsFalse(loaded.HasPreset(5));
        }

        [Test]
        public void BrokenProfileFallsBackToDefaultsAndKeepsGoodEntries()
        {
            File.WriteAllText(CharacterProfile.FilePath, "{ not json");
            Assert.IsTrue(CharacterProfile.Load().Look.Equals(CharacterLook.Default(0)), "unreadable file → default look");

            var good = FaceTemplates.Find("love").Create().Encode();
            File.WriteAllText(CharacterProfile.FilePath,
                "{\"version\":1,\"look\":\"L1|7|garbage\",\"presets\":[\"broken\",\"" + good + "\"],\"presetNames\":[\"a\",\"b\"],\"activePreset\":0}");
            var profile = CharacterProfile.Load();
            Assert.IsTrue(profile.Look.Equals(CharacterLook.Default(0)), "invalid look → default");
            Assert.IsFalse(profile.HasPreset(0), "broken preset dropped");
            Assert.IsTrue(profile.HasPreset(1), "good preset kept");
            Assert.AreEqual(-1, profile.ActivePreset, "the active preset pointed at a dropped entry");
        }

        [Test]
        public void ProfileFallsBackToItsBackup()
        {
            var first = new CharacterLook(1, FaceTemplates.Find("neutral").Create());
            CharacterProfile.Current.Apply(first);
            CharacterProfile.Current.Apply(new CharacterLook(2, FaceTemplates.Find("off").Create()));
            Assert.IsTrue(File.Exists(CharacterProfile.FilePath + ".bak"));
            File.Delete(CharacterProfile.FilePath);
            Assert.IsTrue(CharacterProfile.Load().Look.Equals(first), "the backup holds the look before");
        }

        // ------------------------------------------------------------------ pack display

        [Test]
        public void PackDisplayFollowsFillAndMaterials()
        {
            var display = new PackDisplay();
            var amounts = new long[HarvestInventory.MaterialSlots];
            display.Update(amounts, 1000);
            Assert.AreEqual(0, display.Shown, "empty pack, no lumps");
            Assert.AreEqual(0, display.Fill);

            amounts[(int)MaterialId.Stone] = 10;
            display.Update(amounts, 1000);
            Assert.AreEqual(1, display.Shown, "any material shows at least one lump");

            amounts[(int)MaterialId.Stone] = 600;
            amounts[(int)MaterialId.IronOre] = 400;
            Assert.IsTrue(display.Update(amounts, 1000));
            Assert.AreEqual(PackDisplay.Lumps, display.Shown, "full pack, all lumps");
            Assert.AreEqual(1, display.Fill, 1e-5f);
            var stone = IconKit.MaterialColor(MaterialId.Stone);
            var iron = IconKit.MaterialColor(MaterialId.IronOre);
            int stones = 0, irons = 0;
            for (int i = 0; i < PackDisplay.Lumps; i++)
            {
                if (PixelFace.Same(display.Colors[i], stone)) stones++;
                if (PixelFace.Same(display.Colors[i], iron)) irons++;
            }
            Assert.AreEqual(7, stones, "600 of 1000 → 7 of 12 lumps (largest remainder)");
            Assert.AreEqual(5, irons);
            Assert.IsTrue(PixelFace.Same(display.Colors[0], stone), "the larger amount sits at the bottom");
            Assert.IsFalse(display.Update(amounts, 1000), "nothing changed, nothing to upload");

            amounts[(int)MaterialId.Stone] = 50;
            amounts[(int)MaterialId.IronOre] = 0;
            display.Update(amounts, 2000);
            Assert.AreEqual(1, display.Shown);
            Assert.AreEqual(.025f, display.Fill, 1e-5f);
        }

        [Test]
        public void PackDisplayReadsTheRealInventory()
        {
            var pack = new HarvestInventory(1000);
            var display = new PackDisplay();
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, 500));
            display.Update(pack);
            Assert.AreEqual(.5f, display.Fill, 1e-5f);
            Assert.AreEqual(6, display.Shown);
            Assert.IsTrue(PixelFace.Same(display.Colors[0], IconKit.MaterialColor(MaterialId.Stone)));
        }
    }
}
