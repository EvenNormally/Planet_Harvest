using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>B-19: failures show localized reasons, never the German exception text.</summary>
    public class LoadErrorTextTests
    {
        [TearDown]
        public void Restore() => Localization.Language = GameLanguage.German;

        [Test]
        public void EveryFailureMapsToAKeyAndNeverToTheExceptionText()
        {
            Assert.AreEqual("save.newer", LoadErrorText.KeyFor(new LocalizedException("save.newer", "Version 99"), LoadErrorText.Context.Load));
            Assert.AreEqual("save.invalid", LoadErrorText.KeyFor(new InvalidDataException("Ungültige Ladung."), LoadErrorText.Context.Load));
            Assert.AreEqual("net.invalid", LoadErrorText.KeyFor(new InvalidDataException("Leeres Paket."), LoadErrorText.Context.Network));
            Assert.AreEqual("save.missing", LoadErrorText.KeyFor(new FileNotFoundException("weg"), LoadErrorText.Context.Load));
            Assert.AreEqual("save.unreadable", LoadErrorText.KeyFor(new IOException("gesperrt"), LoadErrorText.Context.Load));
            Assert.AreEqual("save.writeFailed", LoadErrorText.KeyFor(new UnauthorizedAccessException("nein"), LoadErrorText.Context.Save));
            Assert.AreEqual("net.failed", LoadErrorText.KeyFor(new System.Net.Sockets.SocketException(10061), LoadErrorText.Context.Network));
            Assert.AreEqual("save.unknown", LoadErrorText.KeyFor(new NullReferenceException(), LoadErrorText.Context.Save));
            Assert.AreEqual("save.unknown", LoadErrorText.KeyFor(null, LoadErrorText.Context.Load));
            Assert.Contains("save.unknown", LoadErrorText.Keys);
        }

        [Test]
        public void EveryReasonHasGermanAndEnglishTextAndTheEnglishOneIsNotGerman()
        {
            foreach (string key in LoadErrorText.Keys)
            {
                Localization.Language = GameLanguage.German;
                string german = Localization.Text(key);
                Localization.Language = GameLanguage.English;
                string english = Localization.Text(key);
                Assert.AreNotEqual(key, german, key);
                Assert.AreNotEqual(key, english, key);
                Assert.AreNotEqual(german, english, $"{key}: English text missing");
                StringAssert.DoesNotContain("Ungültig", english, key);
            }
        }

        [Test]
        public void TheFailureLineCombinesTheLocalizedPrefixAndReason()
        {
            Localization.Language = GameLanguage.English;
            string line = Localization.Format("crew.loadFailed", Localization.Text("save.invalid"));
            StringAssert.StartsWith("Loading failed", line);
            StringAssert.Contains("damaged", line);
        }
    }
}
