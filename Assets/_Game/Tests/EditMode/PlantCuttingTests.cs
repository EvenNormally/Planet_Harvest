using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Flora;
using PlanetHarvest.Player;

namespace PlanetHarvest.Tests
{
    /// <summary>Clearing plants with a held tool: speed and width of the tools, progress at a plant, yield.</summary>
    public class PlantCuttingTests
    {
        private static readonly PlantId Tree = new PlantId(12, 7), Bush = new PlantId(12, 300);

        [Test]
        public void BetterToolsClearFasterAndNoStageIsSlower()
        {
            Assert.AreEqual(1, PlantCutting.Speed(MiningTool.Pick, 0), 1e-4f, "the bare hand drill is the measure");
            foreach (MiningTool tool in System.Enum.GetValues(typeof(MiningTool)))
            {
                if (!PlantCutting.Cuts(tool)) { Assert.AreEqual(0, PlantCutting.Speed(tool, 0), tool.ToString()); continue; }
                float last = 0;
                for (int level = 0; level < HandToolCatalog.StageCount; level++)
                {
                    float speed = PlantCutting.Speed(tool, level);
                    Assert.That(speed, Is.InRange(1f, PlantCutting.MaxSpeed), $"{tool} {level}");
                    Assert.GreaterOrEqual(speed, last - 1e-3f, $"{tool} {level} is not slower than the stage before");
                    Assert.That(PlantCutting.Width(tool, level), Is.InRange(0f, 2.25f), $"{tool} {level}");
                    last = speed;
                }
            }
            Assert.Greater(PlantCutting.Speed(MiningTool.TwinRotorDrill, 0), PlantCutting.Speed(MiningTool.Pick, 0) * 1.3f);
            Assert.AreEqual(0, PlantCutting.Width(MiningTool.Pick, 0), "one plant at a time in the beginning");
            Assert.IsFalse(PlantCutting.Cuts(MiningTool.SingularityLauncher), "a thrown charge flies past the plants");
        }

        [Test]
        public void APlantFallsAfterItsToughnessWhateverTheFrameRate()
        {
            foreach (float step in new[] { 1 / 20f, 1 / 144f })
            {
                var cuts = new PlantCutting();
                float now = 3;
                int frames = 0;
                while (!cuts.Cut(Tree, 2, step, now) && frames < 5000) { frames++; now += step; }
                Assert.AreEqual(2, frames * step, step * 1.5f + 1e-3f);
                Assert.AreEqual(0, cuts.Done(Tree, now), "forgotten once it is through");
            }
        }

        [Test]
        public void ProgressBelongsToThePlantAndFadesWhenItIsLeftAlone()
        {
            var cuts = new PlantCutting();
            Assert.IsFalse(cuts.Cut(Tree, 2, 1.5f, 10));
            Assert.IsFalse(cuts.Cut(Bush, 2, .5f, 10.2f));
            Assert.AreEqual(1.5f, cuts.Done(Tree, 10.2f), 1e-4f, "looking at the neighbour keeps the cut");
            Assert.AreEqual(.5f, cuts.Done(Bush, 10.2f), 1e-4f);
            Assert.AreEqual(0, cuts.Done(Tree, 10 + PlantCutting.ForgetSeconds + .1f), "the plant is whole again after a while");
            Assert.IsFalse(cuts.Cut(Tree, 2, 1, 10 + PlantCutting.ForgetSeconds + .2f));
            Assert.IsFalse(cuts.Cut(Tree, 2, 0, 30), "no time, no cut");
            // More plants than the table holds: the oldest one is forgotten, nothing breaks.
            for (int i = 0; i < PlantCutting.Slots + 4; i++) Assert.IsFalse(cuts.Cut(new PlantId(1, i), 5, 1, 40 + i * .01f));
            Assert.AreEqual(1, cuts.Done(new PlantId(1, PlantCutting.Slots + 3), 40.2f), 1e-4f);
            Assert.AreEqual(0, cuts.Done(new PlantId(1, 0), 40.2f));
            cuts.Clear();
            Assert.AreEqual(0, cuts.Done(new PlantId(1, PlantCutting.Slots + 3), 40.2f));
        }

        [Test]
        public void AFullBackpackTakesWhatFitsAndLosesTheRest()
        {
            const long unit = HarvestInventory.CubicMetre;
            var pack = new HarvestInventory(2 * unit);
            Assert.AreEqual(unit * 2 / 5, PlantCutting.Volume(.4f), 1);
            Assert.AreEqual(0, PlantCutting.Volume(0));
            Assert.AreEqual(unit / 2, PlantCutting.Credit(pack, unit / 2));
            Assert.IsTrue(pack.TryAdd(MaterialId.Biomass, unit * 7 / 4));
            Assert.AreEqual(unit / 4, PlantCutting.Credit(pack, unit / 2), "the last quarter still fits");
            Assert.IsTrue(pack.TryAdd(MaterialId.Biomass, unit / 4));
            Assert.AreEqual(0, PlantCutting.Credit(pack, unit / 2));
        }
    }
}
