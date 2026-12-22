using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Opens the HUD and every main menu once in a mid-game state. While <see cref="GameDriver.EvidenceFlag"/> exists each
    /// one is pictured for the UI report (Docs/Reports/UI); without it the test only proves that the screens open.
    /// </summary>
    public class UiEvidencePlayTests
    {
        private static readonly (FieldMenu menu, string name)[] Screens =
        {
            (FieldMenu.Inventory, "inventar"), (FieldMenu.Build, "bauplan"), (FieldMenu.Shipping, "versand"),
            (FieldMenu.Skills, "skilltree"), (FieldMenu.Logistics, "logistik"), (FieldMenu.Workshop, "bank"),
            (FieldMenu.Teleport, "teleporter"), (FieldMenu.Pause, "pause"), (FieldMenu.Settings, "einstellungen")
        };

        [TearDown]
        public void Clean() => GameDriver.DisposeCurrent();

        [UnityTest, Timeout(300000)]
        public IEnumerator TheHudAndEveryMenuOpenAndArePictured()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var previous = Localization.Language;
            try
            {
                Localization.Language = GameLanguage.German;
                Assert.IsTrue(miner.GetComponent<DeveloperMode>().ApplyPreset("mid"), "mid-game preset");
                int given = 0;
                foreach (var spec in miner.Elevator.Freight.Program.Materials)
                    if (given < 5 && miner.Inventory.TryAdd(spec.Id, (2 + given) * GameDriver.Unit)) given++;
                yield return new WaitForSeconds(1.5f);
                Assert.AreEqual(FieldMenu.Closed, miner.Menu);
                yield return GameDriver.Evidence("hud_ruhe");
                foreach (var (menu, name) in Screens)
                {
                    miner.OpenMenu(menu);
                    yield return null;
                    yield return null;
                    Assert.AreEqual(menu, miner.Menu, name + " opens");
                    yield return GameDriver.Evidence(name);
                    // Sub menus return to their parent first.
                    for (int i = 0; i < 3 && miner.Menu != FieldMenu.Closed; i++) miner.CloseMenu();
                    yield return null;
                    Assert.AreEqual(FieldMenu.Closed, miner.Menu, name + " closes");
                }
            }
            finally { Localization.Language = previous; }
        }
    }
}
