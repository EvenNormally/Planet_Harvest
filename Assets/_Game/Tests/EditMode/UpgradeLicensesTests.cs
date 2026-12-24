using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Licences for the stages of buildings, sold aboard the station: order, price and gate, their effect on the upgrade
    /// of a standing building, the text id encoding and what a save from before version 33 gets.
    /// </summary>
    public class UpgradeLicensesTests
    {
        private const string ContractAsset = "Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset";

        private static BuildingEntry Buffer => BuildingCatalog.Get(BuildingKind.Buffer);

        private static BuildingEntry Entry(string line)
        {
            Assert.IsTrue(BuildingCatalog.TryGet(line, out var entry), line);
            return entry;
        }

        [Test]
        public void EveryLineHasLicencesAtFourTimesTheDevicePriceBehindTheGateOfItsStage()
        {
            foreach (var line in BuildingCatalog.UpgradeLines)
            {
                Assert.GreaterOrEqual(UpgradeLicenses.Highest(line), 1, line);
                for (int level = 1; level <= UpgradeLicenses.Highest(line); level++)
                {
                    bool beam = line == UpgradeLicenses.BeamLine;
                    int price = beam ? BeamTiers.LicensePrice(level) : 4 * Entry(line).Price(level);
                    int gate = beam ? BeamTiers.LicenseContracts(level) : Entry(line).UnlockContracts(level);
                    Assert.AreEqual(price, UpgradeLicenses.LicensePrice(line, level), $"{line} {level}");
                    Assert.Greater(price, 0, $"{line} {level}");
                    Assert.AreEqual(gate, UpgradeLicenses.LicenseContracts(line, level), $"{line} {level}");
                }
                Assert.AreEqual(0, UpgradeLicenses.LicensePrice(line, 0), "stage 0 is the device itself");
                Assert.AreEqual(0, UpgradeLicenses.LicensePrice(line, UpgradeLicenses.Highest(line) + 1), line);
            }
            Assert.IsFalse(UpgradeLicenses.IsLine("workshop"), "one stage only");
            Assert.IsFalse(UpgradeLicenses.IsLine(null));
        }

        [Test]
        public void LicencesAreBoughtInOrderAndBookedOnce()
        {
            var licenses = new UpgradeLicenses();
            int first = UpgradeLicenses.LicensePrice("buffer", 1), second = UpgradeLicenses.LicensePrice("buffer", 2);

            var early = BuildingFixture.Wallet(Buffer.UnlockContracts(1) - 1, 1000000);
            Assert.IsFalse(licenses.TryBuy("buffer", early, out string problem, out object argument));
            Assert.AreEqual("bank.lockedAfter", problem);
            Assert.AreEqual(Buffer.UnlockContracts(1), argument);

            var poor = BuildingFixture.Wallet(Buffer.UnlockContracts(1), first - 1);
            Assert.IsFalse(licenses.TryBuy("buffer", poor, out problem, out argument));
            Assert.AreEqual("place.credits", problem);
            Assert.AreEqual(first, argument);
            Assert.AreEqual(first - 1, poor.Credits);
            Assert.AreEqual(0, licenses.Level("buffer"));

            var wallet = BuildingFixture.Wallet(Buffer.UnlockContracts(2), first + second);
            int revision = licenses.Revision;
            Assert.IsTrue(licenses.TryBuy("buffer", wallet, out problem, out _), problem);
            Assert.AreEqual(1, licenses.Level("buffer"));
            Assert.AreEqual(second, wallet.Credits);
            Assert.AreNotEqual(revision, licenses.Revision);
            Assert.IsTrue(licenses.Covers("buffer", 1));
            Assert.IsFalse(licenses.Covers("buffer", 2));
            Assert.IsFalse(licenses.Covers("silo", 1), "each line has its own");

            Assert.IsTrue(licenses.TryBuy("buffer", wallet, out problem, out _), problem);
            Assert.AreEqual(0, wallet.Credits);
            Assert.IsFalse(licenses.TryBuy("buffer", BuildingFixture.Wallet(16, 1000000), out problem, out _));
            Assert.AreEqual("building.maxLevel", problem);
            Assert.IsFalse(licenses.TryBuy("noSuchLine", BuildingFixture.Wallet(16, 1000000), out problem, out _));
            Assert.AreEqual("place.invalid", problem);
        }

        [Test]
        public void ABuildingNeedsGateThenLicenceThenThePriceOfItsStage()
        {
            var ground = new SphereGround();
            var sites = BuildingFixture.Sites();
            var ledger = new BuildingLedger();
            int id = BuildRules.Place(BuildingFixture.At(sites, BuildingKind.Buffer, 0, new Vector2Int(4, 4), 0), ledger, sites,
                BuildingFixture.Wallet(16, 1000000), BuildingFixture.World(ground), BuildingFixture.Evaluator(ground), ground, out var check);
            Assert.Greater(id, 0, check.Reason);
            var building = ledger.Find(id);
            var licenses = new UpgradeLicenses();
            int gate = Buffer.UnlockContracts(1), price = Buffer.Price(1);

            Assert.AreEqual("place.lockedAfter", BuildRules.UpgradeProblem(building, licenses, gate - 1, 1000000, out object argument));
            Assert.AreEqual(gate, argument);
            var wallet = BuildingFixture.Wallet(gate, price);
            Assert.IsFalse(BuildRules.Upgrade(id, ledger, licenses, wallet, out string reason, out _));
            Assert.AreEqual(UpgradeLicenses.NeededKey, reason);
            Assert.AreEqual(price, wallet.Credits);
            Assert.AreEqual(UpgradeLicenses.NeededKey, BuildRules.UpgradeProblem(building, null, gate, price, out _), "no licences at all");

            licenses.GrantAll(gate);
            Assert.AreEqual("place.credits", BuildRules.UpgradeProblem(building, licenses, gate, price - 1, out argument));
            Assert.AreEqual(price, argument);
            Assert.IsTrue(BuildRules.Upgrade(id, ledger, licenses, wallet, out reason, out _), reason);
            Assert.AreEqual(1, building.Level);
            Assert.AreEqual(0, wallet.Credits, "the device costs what it did before");
            Assert.AreEqual(Buffer.Price(0) + price, building.Entry.Invested(building.Level), "the licence is no part of the refund");
        }

        [Test]
        public void TheBeamLineReadsItsNetworkAndIsNeverKeptTwice()
        {
            int tier = 0;
            var licenses = new UpgradeLicenses { BeamLicence = () => tier };
            Assert.IsFalse(licenses.Covers("beam", 1));
            tier = BeamTiers.MkIII;
            Assert.AreEqual(BeamTiers.MkIII, licenses.Level("beam"));
            Assert.IsTrue(licenses.Covers("beam", BeamTiers.MkIII));
            var wallet = BuildingFixture.Wallet(16, 10000000);
            Assert.IsFalse(licenses.TryBuy("beam", wallet, out _, out _), "sold by BeamNetwork.TryBuyLicense");
            Assert.AreEqual(10000000, wallet.Credits);
            licenses.GrantAll();
            Assert.IsFalse(licenses.Capture().Any(l => l.line == "beam"));
            Assert.Throws<InvalidDataException>(() => UpgradeLicenses.Validate(new[] { new LicenseSnapshot { line = "beam", level = 1 } }));
        }

        [Test]
        public void TheSavedFormNamesTheLineAndSurvivesTheRoundTrip()
        {
            var licenses = new UpgradeLicenses();
            CollectionAssert.IsEmpty(licenses.Capture());
            licenses.GrantAll(StageGate.OpenPit);
            Assert.AreEqual(1, licenses.Level("buffer"));
            Assert.AreEqual(0, licenses.Level("greatstore"));
            var state = new ExpeditionSnapshot { licenses = licenses.Capture() };
            string json = JsonUtility.ToJson(state);
            StringAssert.Contains("{\"line\":\"buffer\",\"level\":1}", json);
            var read = JsonUtility.FromJson<ExpeditionSnapshot>(json).licenses;
            Assert.DoesNotThrow(() => UpgradeLicenses.Validate(read));

            var loaded = new UpgradeLicenses();
            loaded.GrantAll();
            loaded.Restore(read);
            foreach (var line in BuildingCatalog.UpgradeLines) Assert.AreEqual(licenses.Level(line), loaded.Level(line), line);
            int revision = loaded.Revision;
            loaded.Restore(JsonUtility.FromJson<ExpeditionSnapshot>(json).licenses);
            Assert.AreEqual(revision, loaded.Revision, "the same state again changes nothing");
            loaded.Restore(null);
            Assert.AreEqual(0, loaded.Level("buffer"));
        }

        [Test]
        public void BrokenStatesAreRefused()
        {
            void Refused(params LicenseSnapshot[] state) => Assert.Throws<InvalidDataException>(() => UpgradeLicenses.Validate(state));
            Refused((LicenseSnapshot)null);
            Refused(new LicenseSnapshot { line = "noSuchLine", level = 1 });
            Refused(new LicenseSnapshot { line = "buffer", level = 0 });
            Refused(new LicenseSnapshot { line = "buffer", level = 3 });
            Refused(new LicenseSnapshot { line = "buffer", level = 1 }, new LicenseSnapshot { line = "buffer", level = 2 });
            Assert.DoesNotThrow(() => UpgradeLicenses.Validate(null));
        }

        [Test]
        public void AnOldSaveKeepsEveryStageItsBuildingsHaveReached()
        {
            var program = AssetDatabase.LoadAssetAtPath<ElevatorContractSet>(ContractAsset).CreateProgram();
            var freight = new EarthFreight(LegacyProgram.V32(program)).Capture();
            freight.credits = 1234;
            var state = new ExpeditionSnapshot
            {
                version = 32, host = new MinerSnapshot(), freight = freight,
                buildings = new BuildingsSnapshot
                {
                    buildings = new[]
                    {
                        new BuildingSnapshot { id = 1, kind = (int)BuildingKind.Buffer, level = 0 },
                        new BuildingSnapshot { id = 2, kind = (int)BuildingKind.Buffer, level = 2 },
                        new BuildingSnapshot { id = 3, kind = (int)BuildingKind.Silo, level = 1 },
                        new BuildingSnapshot { id = 4, kind = (int)BuildingKind.Survey, level = 0 },
                        new BuildingSnapshot { id = 5, kind = (int)BuildingKind.Workshop, level = 0 }
                    }
                }
            };
            state.Upgrade(program);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            var licenses = new UpgradeLicenses();
            UpgradeLicenses.Validate(state.licenses);
            licenses.Restore(state.licenses);
            Assert.AreEqual(2, licenses.Level("buffer"), "the highest standing one, with every stage below");
            Assert.AreEqual(1, licenses.Level("silo"));
            Assert.AreEqual(0, licenses.Level("survey"));
            Assert.AreEqual(2, state.licenses.Length);
            Assert.AreEqual(1234, state.freight.credits, "no credits move");
            CollectionAssert.IsEmpty(UpgradeLicenses.FromStanding(null));
        }

        [Test]
        public void TheReasonsAreTranslated()
        {
            foreach (var key in new[] { UpgradeLicenses.NeededKey, "license.bought", "station.deskFar", "vehicle.buyAtWorkshop", "vehicle.stagesAboard" })
                Assert.IsTrue(Localization.All.Any(e => e.Key == key), key);
        }
    }
}
