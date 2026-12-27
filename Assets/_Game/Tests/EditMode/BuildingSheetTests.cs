using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>The one window of every building (ENTSCHEIDUNGEN.md #246): its status sentences, its actions and its texts.</summary>
    public class BuildingSheetTests
    {
        private GameLanguage previous;

        [SetUp] public void Remember() => previous = Localization.Language;
        [TearDown] public void Restore() => Localization.Language = previous;

        private static readonly BuildingKind[] Kinds = (BuildingKind[])Enum.GetValues(typeof(BuildingKind));

        private static IEnumerable<SheetStatus> EveryStatus()
        {
            foreach (var kind in Kinds)
            foreach (PumpStatus pump in Enum.GetValues(typeof(PumpStatus)))
            for (int bits = 0; bits < 512; bits++)
            {
                bool Bit(int n) => (bits & 1 << n) != 0;
                yield return BuildingSheet.Status(new BuildingFacts
                {
                    Kind = kind, Pump = pump, Moving = Bit(0) && Bit(1) && Bit(2), SupportLost = Bit(0) && Bit(1), SupportShare = .4f,
                    SwitchedOff = Bit(0) && Bit(2), In = Bit(3) ? 1 : 0, Out = Bit(4) ? 1 : 0, OutWorks = Bit(5), Capacity = 100,
                    Stored = Bit(6) ? Bit(7) ? 100 : 40 : 0, Count = Bit(7) ? 2 : 0, Working = 1, Rate = 100, BodyRemaining = 5000,
                    StuckOutlet = Bit(8) ? 1 : -1, StuckMaterial = "Eisenerz", Splits = Bit(5), Line = Bit(8) ? "2 Drohnen" : null
                });
            }
            for (int bits = 0; bits < 1024; bits++)
            {
                bool Bit(int n) => (bits & 1 << n) != 0;
                yield return BuildingSheet.Status(new ChainFacts
                {
                    Masts = Bit(0) ? 2 : 0, HasTarget = Bit(1), Broken = Bit(2), BreakDistance = Bit(3) ? float.PositiveInfinity : 30, BreakRange = 20,
                    TargetFull = Bit(4), Sources = Bit(5) ? 1 : 0, HealthySources = Bit(6) ? 1 : 0, Replica = Bit(7), Hopper = Bit(8) ? 3 : 0,
                    HopperCapacity = 12, Rate = Bit(9) ? 60 : 0
                });
                yield return BuildingSheet.Status(new RobotFacts
                {
                    Stopped = Bit(0), Working = Bit(1), Full = Bit(2), Finished = Bit(3), Out = Bit(4) ? 1 : 0, Progress = .5f, Phase = "fertig"
                });
            }
        }

        [Test]
        public void EveryStatusIsAReadableSentenceInBothLanguages()
        {
            var seen = new HashSet<string>();
            foreach (var status in EveryStatus())
            {
                if (!seen.Add(status.Key)) continue;
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    string text = DeviceText.Status(status);
                    Assert.AreNotEqual(status.Key, text, $"{status.Key} has no {language} text");
                    Assert.IsNotEmpty(text, status.Key);
                    StringAssert.DoesNotContain("{", text, status.Key);
                }
            }
            Assert.Greater(seen.Count, 35, "the sweep reached the sentences");
        }

        [Test]
        public void EverythingThatStandsStillOffersAWayOut()
        {
            foreach (var status in EveryStatus())
                if (status.Tone == SheetTone.Stopped) Assert.AreNotEqual(SheetFix.None, status.Fix, status.Key + " leaves the player alone");
            foreach (SheetFix fix in Enum.GetValues(typeof(SheetFix)))
                if (fix != SheetFix.None) Assert.AreNotEqual("fix." + fix, Localization.Text("fix." + fix), $"{fix} has a button text");
        }

        [Test]
        public void TheFirstThingToFixIsNamedFirst()
        {
            var pump = new BuildingFacts { Kind = BuildingKind.ShorePump, Pump = PumpStatus.Full, SwitchedOff = true, SupportLost = true, Capacity = 10, Stored = 10 };
            Assert.AreEqual(SheetFix.Lower, BuildingSheet.Status(pump).Fix, "no ground comes before the switch");
            pump.SupportLost = false;
            Assert.AreEqual(SheetFix.SwitchOn, BuildingSheet.Status(pump).Fix);
            pump.SwitchedOff = false;
            Assert.AreEqual(SheetFix.LinkOut, BuildingSheet.Status(pump).Fix, "a full pump without a beam needs one");
            pump.Out = 1;
            Assert.AreEqual(SheetFix.Links, BuildingSheet.Status(pump).Fix);

            var chain = new ChainFacts();
            Assert.AreEqual(SheetFix.Build, BuildingSheet.Status(chain).Fix, "masts first");
            chain.Masts = 2;
            Assert.AreEqual(SheetFix.LinkOut, BuildingSheet.Status(chain).Fix, "then a target");
            chain.HasTarget = true;
            Assert.AreEqual(SheetFix.LinkIn, BuildingSheet.Status(chain).Fix, "then a source");
        }

        [Test]
        public void EveryDeviceHasAGuideAPurposeAndItsPorts()
        {
            var ids = new List<string> { "hopper", "waterbeam", "mast", "robot", "sweeper", "giant" };
            ids.Add("hovernode");
            foreach (var kind in Kinds) if (BuildingCatalog.IsGridKind(kind) && !Fun.Furnishings.Is(kind)) ids.Add(BuildingCatalog.Get(kind).Id);
            foreach (string id in ids)
            foreach (string key in new[] { "help." + id, BuildingSheet.PurposeKey(id), BuildingSheet.PortsKey(id) })
                Assert.AreNotEqual(key, Localization.Text(key), key + " is missing");
            // Furniture opens no window (#545), so it has no guide; the build plan still names its purpose and connections.
            foreach (var kind in Kinds)
            {
                if (!Fun.Furnishings.Is(kind)) continue;
                string id = BuildingCatalog.Get(kind).Id;
                foreach (string key in new[] { BuildingSheet.PurposeKey(id), BuildingSheet.PortsKey(id) })
                    Assert.AreNotEqual(key, Localization.Text(key), key + " is missing");
            }
        }

        [Test]
        public void EveryKindHasAFace()
        {
            foreach (var kind in Kinds) Assert.AreNotEqual(SheetPart.None, BuildingSheet.Part(kind), kind.ToString());
            Assert.AreEqual(SheetPart.Tank, BuildingSheet.Part(BuildingKind.BallTank));
            foreach (var pump in new[] { BuildingKind.ShorePump, BuildingKind.FloatPump, BuildingKind.SuctionTower })
                Assert.AreEqual(SheetPart.Pump, BuildingSheet.Part(pump), pump.ToString());
            Assert.AreEqual(SheetPart.Hub, BuildingSheet.Part(BuildingKind.PumpHub));
            Assert.AreEqual(SheetPart.Receiver, BuildingSheet.Part(BuildingKind.DroneReceiver));
            Assert.AreEqual(SheetPart.Hangar, BuildingSheet.Part(BuildingKind.Hangar));
            Assert.AreEqual(SheetPart.Survey, BuildingSheet.Part(BuildingKind.Survey));
            // Furniture opens no window (#545): it is the only grid building without a face of its own.
            foreach (var kind in Kinds)
                if (BuildingCatalog.IsGridKind(kind))
                    Assert.AreEqual(Fun.Furnishings.Is(kind), BuildingSheet.Part(kind) == SheetPart.Plain, kind + " has a face of its own");
        }

        [Test]
        public void ABallTankShowsItsLevelByVolume()
        {
            Assert.AreEqual(0, UiFaces.BallLevel(0));
            Assert.AreEqual(1, UiFaces.BallLevel(1));
            Assert.AreEqual(.5f, UiFaces.BallLevel(.5f), .001f);
            Assert.AreEqual(.196f, UiFaces.BallLevel(.1f), .002f, "a tenth of the volume stands a fifth high");
            Assert.AreEqual(1 - UiFaces.BallLevel(.1f), UiFaces.BallLevel(.9f), .001f);
        }

        [Test]
        public void ActionsFollowTheKind()
        {
            foreach (var kind in Kinds)
            {
                if (BuildingSheet.Stores(kind))
                {
                    Assert.AreEqual(SheetAction.Store, BuildingSheet.Main(kind), kind.ToString());
                    Assert.AreEqual(SheetAction.Take, BuildingSheet.Second(kind), kind.ToString());
                }
                if (PumpRules.IsPump(kind)) Assert.AreEqual(SheetAction.Take, BuildingSheet.Main(kind), kind.ToString());
                foreach (var action in new[] { BuildingSheet.Main(kind), BuildingSheet.Second(kind) })
                    if (action != SheetAction.None && action != SheetAction.StartStop)
                        Assert.AreNotEqual("action." + action, Localization.Text("action." + action));
            }
            var program = BuildingFixture.Program();
            var pack = new HarvestInventory(10 * HarvestInventory.CubicMetre);
            Assert.IsFalse(BuildingSheet.Wants(BuildingKind.Buffer, program, pack), "nothing to store: E takes out");
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, HarvestInventory.CubicMetre));
            Assert.IsTrue(BuildingSheet.Wants(BuildingKind.Buffer, program, pack));
            Assert.IsFalse(BuildingSheet.Wants(BuildingKind.BallTank, program, pack), "a ball tank takes water only");
            Assert.IsFalse(BuildingSheet.Wants(BuildingKind.ShorePump, program, pack));
        }
    }
}
