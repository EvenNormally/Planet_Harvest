using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Cargo in the tractor beams (ENTSCHEIDUNGEN.md #247): how many pieces a packet shows, and that every material has its model.</summary>
    public class BeamCargoTests
    {
        [Test]
        public void StrongerBeamsShowMorePiecesUpToALimit()
        {
            Assert.AreEqual(0, BeamCargoRenderer.Pieces(0));
            Assert.AreEqual(1, BeamCargoRenderer.Pieces(1), "a rest is still seen");
            int before = 0;
            for (int tier = 0; tier <= BeamTiers.Highest; tier++)
            {
                int pieces = BeamCargoRenderer.Pieces(BeamTiers.StepVolume(tier));
                Assert.GreaterOrEqual(pieces, before, "tier " + tier);
                Assert.GreaterOrEqual(BeamCargoRenderer.Pieces(BeamTiers.StepVolume(tier, true)), pieces, "water packets are larger");
                before = pieces;
            }
            Assert.Greater(before, 1, "the highest tier looks fuller than the first");
            Assert.LessOrEqual(BeamCargoRenderer.Pieces(long.MaxValue), BeamCargoRenderer.MaxPieces);
        }

        [Test]
        public void EveryMaterialOfTheProgramFliesAsItsOwnModel()
        {
            string[] found = AssetDatabase.FindAssets("t:ModelLibrary");
            Assert.IsNotEmpty(found);
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(AssetDatabase.GUIDToAssetPath(found[0]));
            foreach (var spec in BuildingFixture.Program().Materials)
            {
                var mesh = library.ResourceMesh(spec.Id, out var local, out var slots);
                Assert.IsNotNull(mesh, $"{spec.Id} has a model");
                Assert.AreEqual(mesh.subMeshCount, slots.Length, $"{spec.Id}: one material slot per submesh");
                Assert.LessOrEqual(mesh.subMeshCount, 3, $"{spec.Id}: every submesh is one draw call per batch");
                Vector3 size = Vector3.Scale(mesh.bounds.size, local.lossyScale);
                Assert.That(size.magnitude, Is.InRange(.2f, 2f), $"{spec.Id}: {size}");
            }
            Assert.IsNotNull(Resources.Load<Shader>("TractorBeam"));
        }
    }
}
