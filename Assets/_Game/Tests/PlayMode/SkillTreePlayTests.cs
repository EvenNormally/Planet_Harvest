using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>SKL-01..SKL-07: the skill tree through its UI (key K), bought with the shared credits.</summary>
    public class SkillTreePlayTests
    {
        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        private const string Prefix = "SkillNode:";

        private static List<string> Nodes() => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .Where(b => b.name.StartsWith(Prefix) && b.gameObject.activeInHierarchy).Select(b => b.name).OrderBy(n => n).ToList();

        private static IEnumerator Open(GameDriver game)
        {
            yield return game.Press(Key.K);
            GameDriver.Require("Skilltree");
        }

        /// <summary>Sets the wallet through the developer cheat (only used where the test is about the purchase rule).</summary>
        private static void SetCredits(GameDriver game, long credits) =>
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().SetCredits(credits));

        /// <summary>Chooses the node (a click on its tile) and says whether the yellow key would buy its next level.</summary>
        private static bool CanBuy(string node)
        {
            GameDriver.Click(node);
            return GameDriver.Require(UI.SkillMenu.BuyName).GetComponent<Button>().interactable;
        }

        /// <summary>Chooses the node and presses the yellow key.</summary>
        private static void Buy(string node)
        {
            GameDriver.Click(node);
            GameDriver.Click(UI.SkillMenu.BuyName);
        }

        /// <summary>A text of the chosen node beside the tree ("Wirkung", "Voraussetzung").</summary>
        private static string DetailText(string child) => GameDriver.TextOf(GameDriver.Require(UI.SkillMenu.DetailName), child);

        [UnityTest]
        public IEnumerator Skl01_EveryNodeAndLevelCanBeBoughtWithExactlyTheShownPrice()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var freight = game.Miner.Elevator.Freight;
            // Later levels wait for contracts (purchase rule): advance the campaign far enough for every level.
            int needed = 0;
            foreach (var skill in Progression.SkillCatalog.Nodes) needed = Mathf.Max(needed, skill.ContractsFor(skill.MaxLevel));
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().SetCampaignStage(Mathf.Min(needed, freight.Program.Contracts.Count)));
            yield return Open(game);
            var all = new List<string>();
            var seen = new HashSet<string>();
            int purchases = 0;
            // The character screen shows one tab at a time; every tab is bought out in turn.
            foreach (var tab in UI.SkillMenu.Tabs)
            {
                GameDriver.Click("SkillTab:" + tab);
                yield return null;
                var nodes = Nodes();
                Assert.IsNotEmpty(nodes, tab);
                all.AddRange(nodes);
                // Repeatedly buy whatever is open until the whole tab is owned.
                for (int round = 0; round < 200; round++)
                {
                    bool bought = false;
                    foreach (var name in nodes)
                    {
                        var node = GameDriver.Require(name);
                        SetCredits(game, 1000000);
                        yield return null;
                        if (!CanBuy(name)) continue;
                        foreach (var child in new[] { "Wirkung", "Voraussetzung" }) DetailText(child);
                        GameDriver.TextOf(node, "Stufe");
                        long price = GameDriver.NumberIn(GameDriver.TextOf(node, "Preis"));
                        Assert.Greater(price, 0, name);
                        SetCredits(game, price);
                        yield return null;
                        Assert.IsTrue(CanBuy(name), $"{name}: exact credits suffice");
                        Buy(name);
                        yield return null;
                        Assert.AreEqual(0, freight.Credits, $"{name}: exactly the shown price");
                        yield return new WaitForSecondsRealtime(.35f); // the next level is not a double click
                        seen.Add(name);
                        purchases++;
                        bought = true;
                    }
                    if (!bought) break;
                }
            }
            Assert.GreaterOrEqual(all.Count, 12, "branched paths for movement, carrying and sensing");
            Assert.IsFalse(all.Contains(Prefix + "carry.pack") || all.Contains(Prefix + "tool.speed"), "retired nodes are hidden");
            CollectionAssert.AreEquivalent(all, seen, "every node is reachable in one campaign");
            Assert.Greater(purchases, all.Count, "some nodes have several levels");
        }

        [UnityTest]
        public IEnumerator Skl07_LevelsWaitingForContractsShowTheThresholdAndCannotBeBought()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Open(game);
            SetCredits(game, 1000000);
            GameDriver.Click("SkillTab:carry");
            yield return null;
            var uplink = Prefix + "carry.remote";
            Assert.IsFalse(CanBuy(uplink), "uplink U1 waits for the robot works stage");
            StringAssert.Contains(Progression.StageGate.RobotWorks.ToString(), DetailText("Voraussetzung"));
            Buy(uplink);
            yield return null;
            Assert.AreEqual(1000000, game.Miner.Elevator.Freight.Credits, "nothing charged");
        }

        [UnityTest]
        public IEnumerator Skl02_NoCreditsNoPurchaseLockedPredecessorsAndDoubleClicks()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Open(game);
            var freight = game.Miner.Elevator.Freight;
            SetCredits(game, 0);
            yield return null;
            foreach (var name in Nodes()) { Assert.IsFalse(CanBuy(name), name); Buy(name); }
            Assert.AreEqual(0, freight.Credits);
            SetCredits(game, 1000000);
            yield return null;
            var nodes = Nodes();
            Assert.IsTrue(nodes.Any(n => !CanBuy(n)), "some nodes wait for a predecessor");
            var open = nodes.First(CanBuy);
            long price = GameDriver.NumberIn(GameDriver.TextOf(GameDriver.Require(open), "Preis"));
            SetCredits(game, price);
            yield return null;
            Buy(open);
            Buy(open);
            yield return null;
            Assert.AreEqual(0, freight.Credits, "a double click charges once");
        }

        [UnityTest]
        public IEnumerator Skl03_CreditsFromARealDeliveryBuyASpeedSkillThatWorksAndSurvivesSaveLoad()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var body = game.Player.GetComponent<Rigidbody>();
            float before = 0;
            game.Hold(Key.W);
            for (float end = Time.time + 1.2f; Time.time < end;)
            {
                before = Mathf.Max(before, Vector3.ProjectOnPlane(body.linearVelocity, game.Player.transform.up).magnitude);
                yield return new WaitForFixedUpdate();
            }
            game.Release();
            game.EarnCredits(48);
            Assert.IsFalse(DeveloperMode.Tainted);
            var freight = game.Miner.Elevator.Freight;
            yield return Open(game);
            var node = GameDriver.Require(Prefix + "move.speed");
            long credits = freight.Credits, price = GameDriver.NumberIn(GameDriver.TextOf(node, "Preis"));
            Assert.GreaterOrEqual(credits, price, "first deliveries pay for an early skill");
            Buy(Prefix + "move.speed");
            Assert.AreEqual(credits - price, freight.Credits);
            yield return game.Press(Key.K);
            game.Miner.Place(Station.CrewLocation.Planet, game.Player.transform.position, game.Player.transform.rotation);
            yield return new WaitForSeconds(.4f);
            float after = 0;
            game.Hold(Key.W);
            for (float end = Time.time + 1.2f; Time.time < end;)
            {
                after = Mathf.Max(after, Vector3.ProjectOnPlane(body.linearVelocity, game.Player.transform.up).magnitude);
                yield return new WaitForFixedUpdate();
            }
            game.Release();
            Assert.Greater(after, before * 1.06f, "the bought skill is felt");
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                game.Miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), game.Miner.Crew.Status);
                long saved = freight.Credits;
                yield return game.Load();
                game.Miner.Crew.Load(path);
                yield return Open(game);
                Assert.AreEqual(saved, game.Miner.Elevator.Freight.Credits);
                StringAssert.Contains("1", GameDriver.TextOf(GameDriver.Require(Prefix + "move.speed"), "Stufe"));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        [UnityTest]
        public IEnumerator Skl04_AirJumpSkillAllowsASecondJumpInTheAir()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet.transform;
            float Altitude() => planet.InverseTransformPoint(game.Player.transform.position).magnitude;
            IEnumerator DoubleJump(Action<float> apex)
            {
                yield return new WaitForSeconds(.8f);
                float start = Altitude(), best = start;
                yield return game.Press(Key.Space);
                for (float end = Time.time + .25f; Time.time < end;) { best = Mathf.Max(best, Altitude()); yield return null; }
                yield return game.Press(Key.Space);
                for (float end = Time.time + 1.4f; Time.time < end;) { best = Mathf.Max(best, Altitude()); yield return null; }
                apex(best - start);
            }
            float without = 0, with = 0;
            yield return DoubleJump(h => without = h);
            var developer = game.Miner.GetComponent<DeveloperMode>();
            yield return Open(game);
            SetCredits(game, 1000000);
            for (int i = 0; i < 40 && !GameDriver.TextOf(GameDriver.Require(Prefix + "move.airjump"), "Stufe").Contains("1"); i++)
            {
                foreach (var name in Nodes().Where(n => n.StartsWith(Prefix + "move.")).ToList()) Buy(name);
                yield return null;
            }
            yield return game.Press(Key.K);
            yield return DoubleJump(h => with = h);
            Assert.Greater(with, without * 1.4f, $"second jump: {without:F2} m -> {with:F2} m");
        }

        [UnityTest]
        public IEnumerator Skl06_AnOlderSaveWithoutSkillsLoadsWithNothingBought()
        {
            using var game = new GameDriver();
            yield return game.Load();
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                game.Miner.Crew.Save(path);
                var state = ExpeditionSnapshot.Read(path);
                state.version = 13;
                var skills = typeof(MinerSnapshot).GetField("skills");
                Assert.IsNotNull(skills, "MinerSnapshot.skills fehlt");
                skills.SetValue(state.host, null);
                foreach (var member in state.guests) skills.SetValue(member, null);
                ExpeditionSnapshot.Write(path, state);
                game.Miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), game.Miner.Crew.Status);
                yield return Open(game);
                foreach (var node in Nodes()) StringAssert.Contains("0", GameDriver.TextOf(GameDriver.Require(node), "Stufe"), node);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        [UnityTest]
        public IEnumerator Skl05_TheDeveloperPanelCanGrantSkills()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var method = typeof(DeveloperMode).GetMethod("GrantAllSkills");
            Assert.IsNotNull(method, "DeveloperMode.GrantAllSkills fehlt");
            Assert.IsTrue((bool)method.Invoke(game.Miner.GetComponent<DeveloperMode>(), null));
            yield return Open(game);
            SetCredits(game, 1000000);
            yield return null;
            Assert.IsFalse(Nodes().Any(CanBuy), "everything owned");
        }
    }
}
