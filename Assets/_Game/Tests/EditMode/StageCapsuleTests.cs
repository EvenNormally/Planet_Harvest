using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using System.Collections.Generic;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>Size of the stage containers, their kinds and the number of chamber places the shipped contracts need.</summary>
    public class StageCapsuleTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const string ContractAsset = "Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset";

        private static FreightProgram ShippedProgram()
        {
            var set = AssetDatabase.LoadAssetAtPath<ElevatorContractSet>(ContractAsset);
            Assert.NotNull(set, ContractAsset);
            return set.CreateProgram();
        }

        [Test]
        public void CapsulesGrowWithTheRequirementBetweenOneAndTheLargestScale()
        {
            foreach (long small in new[] { 0, 1, Unit, 5 * Unit })
                Assert.AreEqual(1f, StageCapsule.ScaleFor(small), 1e-4f, $"{small} cm³");
            foreach (long large in new[] { 500000 * Unit, 5000000 * Unit })
                Assert.AreEqual(StageCapsule.LargestScale, StageCapsule.ScaleFor(large), 1e-4f, $"{large} cm³");
            Assert.Greater(StageCapsule.LargestScale, 1);
            float before = 0;
            for (long cubicMetres = 1; cubicMetres < 2000000; cubicMetres += 1 + cubicMetres / 4)
            {
                float scale = StageCapsule.ScaleFor(cubicMetres * Unit);
                Assert.GreaterOrEqual(scale, before, $"{cubicMetres} m³");
                Assert.That(scale, Is.InRange(1f, StageCapsule.LargestScale));
                if (cubicMetres > 6 && cubicMetres < 400000) Assert.Greater(scale, before, $"{cubicMetres} m³: visibly larger");
                before = scale;
            }
        }

        [Test]
        public void EveryMaterialHasAContainerOfItsOwnKind()
        {
            var program = ShippedProgram();
            Assert.AreEqual(12, program.Materials.Count, "one pedestal of the ring per material");
            var kinds = new HashSet<ContainerKind>();
            foreach (var spec in program.Materials) Assert.IsTrue(kinds.Add(spec.Container), $"{spec.Id} shares its container {spec.Container}");
            Assert.AreEqual(System.Enum.GetValues(typeof(ContainerKind)).Length, kinds.Count);
        }

        [Test]
        public void EveryShippedContractFitsTheChamber()
        {
            var program = ShippedProgram();
            Assert.Greater(program.Contracts.Count, 0);
            foreach (var contract in program.Contracts)
            {
                Assert.That(contract.Requirements.Count, Is.InRange(1, ContractSpec.MaxRequirements), contract.Id);
                foreach (var requirement in contract.Requirements)
                    Assert.That(StageCapsule.ScaleFor(requirement.Volume), Is.InRange(1f, StageCapsule.LargestScale), $"{contract.Id}: {requirement.Material}");
            }
        }

        [Test]
        public void AContractWithMoreRequirementsThanChamberPlacesIsRejected()
        {
            var materials = new[] { MaterialId.Soil, MaterialId.Stone, MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Quartz };
            MaterialRequirement[] First(int count)
            {
                var requirements = new MaterialRequirement[count];
                for (int i = 0; i < count; i++) requirements[i] = new MaterialRequirement(materials[i], 1);
                return requirements;
            }
            Assert.DoesNotThrow(() => new ContractSpec("voll", "Voll", "", 0, First(ContractSpec.MaxRequirements)));
            Assert.Throws<System.ArgumentException>(() => new ContractSpec("zuviel", "Zu viel", "", 0, First(ContractSpec.MaxRequirements + 1)));
        }
    }
}
