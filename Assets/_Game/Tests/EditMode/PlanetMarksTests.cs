using System.Text;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Progression.Balancing;
using PlanetHarvest.UI;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>The marks on the way through the planet: their order, what a jump pays, and that they never carry the economy.</summary>
    public sealed class PlanetMarksTests
    {
        private const long Coast = (long)CampaignModel.CoastWorldCubicMetres;
        private const string ContractsPath = "Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset";
        /// <summary>Largest share of the contract credits the marks may add up to at any stage.</summary>
        private const double MostShare = .05;

        [Test]
        public void MarksRiseAndEveryOnePays()
        {
            var marks = new PlanetMarks(Coast);
            Assert.AreEqual(100, marks.At(0).Cells);
            int volumes = 0, percents = 0;
            for (int i = 0; i < marks.Count; i++)
            {
                var mark = marks.At(i);
                Assert.Greater(mark.Credits, 0, $"mark {i}");
                if (i > 0) Assert.Greater(mark.Cells, marks.At(i - 1).Cells, $"mark {i}");
                if (mark.Percent == 0) volumes++;
                else
                {
                    percents++;
                    Assert.Greater(mark.Cells, PlanetMarks.LargestVolume);
                    Assert.AreEqual(mark.Percent / 100.0, mark.Cells / (double)Coast, 1e-6);
                }
            }
            Assert.AreEqual(31, volumes, "marks in cubic metres up to ten million");
            Assert.AreEqual(18, percents, "10 % to 95 % in steps of five");
            Assert.AreEqual(PlanetMarks.LargestVolume, marks.At(volumes - 1).Cells);
        }

        [Test]
        public void ASmallPlanetHasNoMarksItCannotReach()
        {
            var marks = new PlanetMarks(1200);
            Assert.AreEqual(1000, marks.At(marks.Count - 1).Cells);
            Assert.AreEqual(marks.Count, marks.Level(1200));
            Assert.AreEqual(long.MaxValue, marks.NextAt(marks.Count));
        }

        [Test]
        public void TheLevelChangesExactlyAtTheMark()
        {
            var marks = new PlanetMarks(Coast);
            Assert.AreEqual(0, marks.Level(0));
            for (int i = 0; i < marks.Count; i++)
            {
                Assert.AreEqual(i, marks.Level(marks.At(i).Cells - 1));
                Assert.AreEqual(i + 1, marks.Level(marks.At(i).Cells));
                Assert.AreEqual(marks.At(i).Cells, marks.NextAt(i));
            }
        }

        [Test]
        public void AJumpOverSeveralMarksPaysEachOfThemAndIsOneMessage()
        {
            var marks = new PlanetMarks(Coast);
            int from = marks.Level(120), to = marks.Level(800);
            Assert.AreEqual(5, to - from, "150, 200, 300, 500, 750");
            int sum = 0;
            for (int i = from; i < to; i++) sum += marks.At(i).Credits;
            Assert.AreEqual(sum, marks.CreditsBetween(from, to));
            Assert.AreEqual(0, marks.CreditsBetween(to, to));
            var language = Localization.Language;
            try
            {
                foreach (var spoken in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = spoken;
                    string line = ProgressWatch.MarkLine(marks, from, to);
                    StringAssert.Contains("750", line);
                    StringAssert.Contains(Localization.Number(sum), line);
                    StringAssert.Contains(Localization.Number(1000), line, "the next mark");
                    StringAssert.DoesNotContain("mark.", line);
                    StringAssert.DoesNotContain("mark.", ProgressWatch.MarkLine(marks, marks.Count - 1, marks.Count));
                }
            }
            finally { Localization.Language = language; }
        }

        [Test]
        public void TheCannonSpeaksForTheMarksItComments()
        {
            var marks = new PlanetMarks(Coast);
            int commented = 0;
            for (int i = 0; i < marks.Count; i++)
            {
                if (!PlanetMarks.Commented(marks.At(i))) continue;
                commented++;
                CollectionAssert.Contains(new[] { 25, 50, 75, 90, 95 }, marks.At(i).Percent);
            }
            Assert.AreEqual(5, commented);
        }

        [Test]
        public void MarksStaySmallAgainstTheContractsAtEveryStage()
        {
            var program = AssetDatabase.LoadAssetAtPath<ElevatorContractSet>(ContractsPath).CreateProgram();
            var estimate = CampaignModel.CoastWorld(program).Estimate(CampaignModel.CoastWorldRadius, 1, CampaignModel.CoastWorldCubicMetres);
            var marks = new PlanetMarks(Coast);
            var log = new StringBuilder("Stufe | abgebaut m³ | Marken Cr | Vertragsboden Cr | Anteil\n");
            double mined = 0;
            bool small = true;
            for (int stage = 1; stage <= program.Contracts.Count; stage++)
            {
                mined += estimate.Acts[stage - 1].CubicMetres;
                long paid = marks.CreditsBetween(0, marks.Level((long)mined));
                long floor = ProgressionBalance.ContractFloor(program, stage);
                double share = paid / (double)floor;
                log.AppendLine($"{stage} | {mined:0} | {paid} | {floor} | {share:P2}");
                small &= share <= MostShare;
            }
            Assert.IsTrue(small, log.ToString());
            TestContext.WriteLine(log.ToString());
        }
    }
}
