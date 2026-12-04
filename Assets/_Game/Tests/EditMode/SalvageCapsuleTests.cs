using System.IO;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Salvage capsules (Plan 3.4, <see cref="SalvageCapsules"/>): drop and take keep every unit, a small backpack
    /// leaves the rest in the capsule, the save round trip and its validation, and the balance line.
    /// </summary>
    public class SalvageCapsuleTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const float Radius = 340;
        private static readonly Vector3 Here = new Vector3(10, 320, -40);

        private static HarvestInventory Load(long stone, long iron, long capacity = 600)
        {
            var pack = new HarvestInventory(capacity * Unit);
            if (stone > 0) Assert.IsTrue(pack.TryAdd(MaterialId.Stone, stone * Unit));
            if (iron > 0) Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, iron * Unit));
            return pack;
        }

        [Test]
        public void DropAndTakeKeepEveryUnit()
        {
            var capsules = new SalvageCapsules();
            var source = Load(276, 24);
            int id = capsules.Drop(Here, source);
            Assert.Greater(id, 0);
            Assert.AreEqual(0, source.Amount, "the whole content left the source");
            Assert.AreEqual(1, capsules.Count);
            Assert.AreEqual(Here, capsules.Position(0));
            Assert.AreEqual(300 * Unit, capsules.Amount(0));
            Assert.AreEqual(276 * Unit, capsules.AmountOf(0, MaterialId.Stone));
            Assert.AreEqual(24 * Unit, capsules.Holding(MaterialId.IronOre));

            var target = new HarvestInventory(1000 * Unit);
            Assert.AreEqual(300 * Unit, capsules.Take(id, target));
            Assert.AreEqual(276 * Unit, target.AmountOf(MaterialId.Stone));
            Assert.AreEqual(24 * Unit, target.AmountOf(MaterialId.IronOre));
            Assert.AreEqual(0, capsules.Count, "an empty capsule disappears");
            Assert.AreEqual(0, capsules.Take(id, target), "gone");
        }

        [Test]
        public void EmptySourcesCreateNoCapsuleAndNearbyDropsMerge()
        {
            var capsules = new SalvageCapsules();
            Assert.AreEqual(-1, capsules.Drop(Here, new HarvestInventory(10 * Unit)), "no empty capsule");
            Assert.AreEqual(-1, capsules.Drop(Here, null));
            Assert.AreEqual(-1, capsules.Drop(new Vector3(float.NaN, 0, 0), Load(1, 0)));
            Assert.AreEqual(0, capsules.Count);

            int first = capsules.Drop(Here, Load(5, 0));
            int merged = capsules.Drop(Here + Vector3.right * .8f, Load(3, 2));
            Assert.AreEqual(first, merged, "within 1 m the same capsule takes it");
            Assert.AreEqual(1, capsules.Count);
            Assert.AreEqual(10 * Unit, capsules.Amount(0));
            int second = capsules.Drop(Here + Vector3.right * 1.5f, Load(1, 0));
            Assert.Greater(second, first, "ids are ascending");
            Assert.AreEqual(2, capsules.Count);

            Assert.AreEqual(capsules.IndexOf(first), capsules.Nearest(Here + Vector3.left * .5f, 2));
            Assert.AreEqual(second, capsules.NearestId(Here + Vector3.right * 1.6f, 2));
            Assert.AreEqual(-1, capsules.Nearest(Here + Vector3.up * 30, 5), "out of reach");
        }

        [Test]
        public void ASmallBackpackTakesWhatFitsAndTheRestStays()
        {
            var capsules = new SalvageCapsules();
            int id = capsules.Drop(Here, Load(276, 24));
            // Plan T03: a 24-m³ backpack that already carries 4 m³.
            var pack = new HarvestInventory(24 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 4 * Unit));
            long moved = capsules.Take(id, pack);
            Assert.AreEqual(20 * Unit, moved);
            Assert.AreEqual(24 * Unit, pack.Amount);
            Assert.AreEqual(1, capsules.Count, "the rest stays in the capsule");
            Assert.AreEqual(280 * Unit, capsules.Amount(0));
            long stone = pack.AmountOf(MaterialId.Stone) + capsules.Holding(MaterialId.Stone);
            long iron = pack.AmountOf(MaterialId.IronOre) + capsules.Holding(MaterialId.IronOre);
            Assert.AreEqual(276 * Unit, stone, "no stone lost or doubled");
            Assert.AreEqual(24 * Unit, iron, "no iron lost or doubled");
            Assert.AreEqual(0, capsules.Take(id, pack), "a full backpack takes nothing");
            Assert.AreEqual(1, capsules.Count);
        }

        [Test]
        public void SnapshotRoundtripKeepsIdsContentAndTheBalance()
        {
            var capsules = new SalvageCapsules();
            int a = capsules.Drop(Here, Load(12, 3));
            int b = capsules.Drop(-Here, Load(0, 7));
            var state = JsonUtility.FromJson<SalvageCapsulesSnapshot>(JsonUtility.ToJson(capsules.Capture()));
            Assert.DoesNotThrow(() => SalvageCapsules.Validate(state, Radius, TestFreight.Act1()));
            Assert.AreEqual(12 * Unit, SalvageCapsules.Holding(state, MaterialId.Stone));
            Assert.AreEqual(10 * Unit, SalvageCapsules.Holding(state, MaterialId.IronOre));
            Assert.AreEqual(0, SalvageCapsules.Holding(state, MaterialId.Soil));
            Assert.AreEqual(0, SalvageCapsules.Holding(null, MaterialId.Stone));

            var copy = new SalvageCapsules();
            copy.Restore(state);
            Assert.AreEqual(2, copy.Count);
            Assert.AreEqual(capsules.Holding(MaterialId.Stone), copy.Holding(MaterialId.Stone));
            Assert.AreEqual(capsules.Holding(MaterialId.IronOre), copy.Holding(MaterialId.IronOre));
            Assert.AreEqual(Here, copy.Position(copy.IndexOf(a)));
            Assert.AreEqual(-Here, copy.Position(copy.IndexOf(b)));
            int c = copy.Drop(Here * .5f, Load(1, 0));
            Assert.Greater(c, b, "ids are never reused after loading");

            copy.Restore(null);
            Assert.AreEqual(0, copy.Count);
        }

        [Test]
        public void ValidationRejectsBrokenCapsules()
        {
            var program = TestFreight.Act1();
            SalvageCapsulesSnapshot With(params SalvageCapsuleSnapshot[] capsules) =>
                new SalvageCapsulesSnapshot { nextId = 100, capsules = capsules };
            SalvageCapsuleSnapshot Capsule(int id, Vector3 position, MaterialId material, long amount)
            {
                var content = new long[HarvestInventory.MaterialSlots];
                content[(int)material] = amount;
                return new SalvageCapsuleSnapshot { id = id, position = position, content = content };
            }

            Assert.DoesNotThrow(() => SalvageCapsules.Validate(null, Radius, program));
            Assert.DoesNotThrow(() => SalvageCapsules.Validate(new SalvageCapsulesSnapshot(), Radius, program), "no capsules");
            Assert.DoesNotThrow(() => SalvageCapsules.Validate(With(Capsule(1, Here, MaterialId.Stone, Unit)), Radius, program));
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(
                With(Capsule(1, new Vector3(float.NaN, 0, 0), MaterialId.Stone, Unit)), Radius, program), "position not finite");
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(
                With(Capsule(1, new Vector3(float.PositiveInfinity, 0, 0), MaterialId.Stone, Unit)), Radius, program));
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(
                With(Capsule(1, Vector3.up * (Radius * 2 + 1), MaterialId.Stone, Unit)), Radius, program), "beyond twice the radius");
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(
                With(Capsule(1, Here, MaterialId.Stone, -Unit)), Radius, program), "negative amount");
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(
                With(Capsule(1, Here, MaterialId.Gold, Unit)), Radius, program), "gold is not in this program");
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(
                With(Capsule(4, Here, MaterialId.Stone, Unit), Capsule(4, -Here, MaterialId.Stone, Unit)), Radius, program), "duplicate id");
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(
                With(Capsule(0, Here, MaterialId.Stone, Unit)), Radius, program), "ids start at 1");
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(
                With(new SalvageCapsuleSnapshot { id = 1, position = Here, content = new long[3] }), Radius, program), "wrong slot count");
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(With((SalvageCapsuleSnapshot)null), Radius, program));

            var many = new SalvageCapsuleSnapshot[SalvageCapsules.Limit + 1];
            for (int i = 0; i < many.Length; i++) many[i] = Capsule(i + 1, Here, MaterialId.Stone, Unit);
            Assert.Throws<InvalidDataException>(() => SalvageCapsules.Validate(With(many), Radius, program), "too many capsules");
        }

        [Test]
        public void TheLimitRefusesNewCapsulesAndTheMaterialStays()
        {
            var capsules = new SalvageCapsules();
            for (int i = 0; i < SalvageCapsules.Limit; i++)
                Assert.Greater(capsules.Drop(Here + Vector3.right * (i * 2), Load(1, 0)), 0);
            var source = Load(5, 0);
            Assert.IsFalse(capsules.CanDrop(-Here), "callers check before they empty a container");
            Assert.IsTrue(capsules.CanDrop(Here + Vector3.up * .5f), "merging is always possible");
            Assert.AreEqual(-1, capsules.Drop(-Here, source), "limit reached");
            Assert.AreEqual(5 * Unit, source.Amount, "the material stays where it was");
            Assert.Greater(capsules.Drop(Here, source), 0, "merging into an existing capsule still works");
            Assert.AreEqual(0, source.Amount);
            Assert.AreEqual((SalvageCapsules.Limit + 5) * Unit, capsules.Holding(MaterialId.Stone));
        }
    }
}
