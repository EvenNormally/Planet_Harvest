using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// What the HUD says about the rock in front of the player: a new material introduces itself once on the card at the
    /// crosshair, a known one stands only in the look line bottom left. Also the short row of status chips.
    /// </summary>
    public class HudLookPlayTests
    {
        private const float Sky = -60, Ground = 70;

        [TearDown] public void Clean() => GameDriver.DisposeCurrent();

        /// <summary>A spot on the landing meadow with the view in the sky, so no material was looked at yet.</summary>
        private static IEnumerator MeadowLookingUp(GameDriver game)
        {
            game.Look(Sky);
            var planet = game.Miner.Planet;
            Vector3 spawn = planet.Earth.SpawnDirection;
            Vector3 n = Quaternion.AngleAxis(31, spawn) * (Quaternion.AngleAxis(12, Vector3.right) * spawn);
            Vector3 up = planet.transform.TransformDirection(n);
            game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(n * (planet.Earth.SurfaceRadius(n) + 1.2f)),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
            game.Look(Sky);
            yield return new WaitForSeconds(.6f);
        }

        private static bool Says(LookLine line, string text)
        {
            foreach (var label in line.GetComponentsInChildren<TMP_Text>())
                if (label.text.Contains(text)) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator ANewMaterialShowsItsCardOnceAndThenOnlyTheLookLine()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return MeadowLookingUp(game);
            var miner = game.Miner;
            var hud = miner.GetComponent<EarthHud>();
            Assert.IsFalse(hud.Aim.Shown, "nothing is aimed at");
            Assert.IsFalse(hud.Look.Shown, "nothing is aimed at");

            game.Look(Ground);
            yield return new WaitForSeconds(.5f);
            var material = miner.Target;
            Assert.AreNotEqual(MaterialId.None, material, "the player looks at the ground");
            Assert.AreEqual(0, miner.Inventory.AmountOf(material), "the material is new");
            Assert.AreEqual(0, miner.Elevator.Freight.Delivered(material), "the material is new");
            Assert.IsTrue(hud.Aim.Shown, "a new material introduces itself at the crosshair");
            Assert.IsFalse(hud.Look.Shown, "one place at a time");

            // Looking on: the card goes by itself and the material moves to the corner.
            for (float end = Time.unscaledTime + FirstLook.Seconds + 1; Time.unscaledTime < end && hud.Aim.Shown;) yield return null;
            Assert.AreEqual(material, miner.Target, "still the same rock");
            Assert.IsFalse(hud.Aim.Shown, "the card does not stay");
            Assert.IsTrue(hud.Look.Shown, "the material stands in the corner");
            Assert.AreEqual(material, hud.Look.Material);
            Assert.IsTrue(Says(hud.Look, material.Name()), "name");
            Assert.IsTrue(Says(hud.Look, Localization.Format("guide.hardness", miner.TargetHardness)), "hardness");
            Assert.AreEqual(miner.TargetLocked, hud.Look.Locked);
            yield return GameDriver.Evidence("hud_blickzeile");

            game.Look(Sky);
            yield return new WaitForSeconds(.5f);
            Assert.IsFalse(hud.Look.Shown, "the line goes with the target");
            Assert.IsFalse(hud.Look.gameObject.activeSelf, "and has faded out");

            game.Look(Ground);
            for (float end = Time.unscaledTime + 1; Time.unscaledTime < end;)
            {
                yield return null;
                if (miner.Target == material) Assert.IsFalse(hud.Aim.Shown, "the second look brings no card");
            }
            Assert.AreEqual(material, miner.Target);
            Assert.IsTrue(hud.Look.Shown);
        }

        [UnityTest]
        public IEnumerator AKnownMaterialShowsOnlyTheLookLineAboveTheFinds()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return MeadowLookingUp(game);
            var miner = game.Miner;
            var hud = miner.GetComponent<EarthHud>();
            foreach (var material in new[] { MaterialId.Soil, MaterialId.Stone, MaterialId.Regolith })
                miner.Inventory.TryAdd(material, GameDriver.Unit);

            game.Look(Ground);
            for (float end = Time.unscaledTime + .6f; Time.unscaledTime < end;)
            {
                yield return null;
                Assert.IsFalse(hud.Aim.Shown, "what lies in the backpack needs no card");
            }
            Assert.Greater(miner.Inventory.AmountOf(miner.Target), 0, "the ground is one of the carried materials");
            Assert.IsTrue(hud.Look.Shown);
            var finds = hud.GetComponentInChildren<OreList>(true);
            Assert.Greater(finds.Visible, 0, "the finds show below");
            Assert.GreaterOrEqual(hud.Look.Rect.anchoredPosition.y,
                ((RectTransform)finds.transform).anchoredPosition.y + finds.Visible * (OreList.RowHeight + OreList.Spacing) - .5f,
                "the line stands on the finds, not on them");

            miner.OpenMenu(FieldMenu.Inventory);
            yield return null;
            yield return null;
            Assert.IsFalse(hud.Look.gameObject.activeInHierarchy, "no look line in menus");
            miner.CloseMenu();
        }

        [UnityTest]
        public IEnumerator TheChipsNameNoProblemsAndNoUplink()
        {
            Assert.IsFalse(System.Enum.IsDefined(typeof(HudChip), "Problems"));
            Assert.IsFalse(System.Enum.IsDefined(typeof(HudChip), "Uplink"));
            using var game = new GameDriver();
            yield return game.Load();
            var chips = game.Miner.GetComponent<EarthHud>().Chips;
            foreach (HudChip id in System.Enum.GetValues(typeof(HudChip)))
                Assert.IsNotNull(chips.transform.Find("Chip " + id), id + " exists");
            Assert.AreEqual(System.Enum.GetValues(typeof(HudChip)).Length, chips.transform.childCount, "no other chips");

            // The first row holds the permanent chips, whichever chip on demand comes first opens the second.
            chips.Set(HudChip.Crew, "Crew", UiKit.Paper);
            yield return null;
            Assert.AreEqual(0, ((RectTransform)chips.transform.Find("Chip " + HudChip.Planet)).anchoredPosition.y, .01f);
            Assert.Less(((RectTransform)chips.transform.Find("Chip " + HudChip.Crew)).anchoredPosition.y, -StatusChips.ChipHeight + .01f);
        }
    }
}
