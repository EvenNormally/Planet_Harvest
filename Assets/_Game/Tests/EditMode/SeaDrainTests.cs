using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The sea of the shipped planet runs dry in about two hours with a medium expansion (ENTSCHEIDUNGEN.md #244). The run
    /// uses the real volume, the real basin curve, what shore pumps really reach on this coast, the pumps' tanks, the feed
    /// steps and one Mk II water line as the only way to the elevator: every bottleneck of the game.
    /// </summary>
    public class SeaDrainTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private sealed class Port : IBeamSink
        {
            public long Taken;
            private readonly HarvestInventory orbit = new HarvestInventory(long.MaxValue / 4);
            public bool Takes(MaterialId material) => material == MaterialId.Water;
            public long Accept(HarvestInventory source, MaterialId material, long volume)
            {
                long moved = source.TransferTo(orbit, material, volume);
                Taken += moved;
                return moved;
            }
        }

        private sealed class Pump
        {
            public HarvestInventory Tank;
            public double Rate, Carry;
            public float Floor;
        }

        /// <summary>Median share of the sea a shore pump on this coast leaves (dry ground up to 2 m above the line, 2–12 m inland).</summary>
        private static float ShoreFloor(EarthPlanetField field, WaterLevels levels)
        {
            int sea = field.SeaIndex;
            var floors = new List<float>();
            for (int i = 0; i < 60000; i++)
            {
                Vector3 up = ShippedWorld.Fibonacci(i, 60000);
                float ground = field.SurfaceRadius(up);
                if (field.WaterBodyAt(up) >= 0 && ground < field.LevelOf(field.WaterBodyAt(up))) continue;
                if (ground < levels.Top(sea) || ground > levels.Top(sea) + 2) continue;
                var spot = WaterIntake.Probe(levels, up * ground, PumpRules.Reach(BuildingKind.ShorePump), PumpRules.Lift(BuildingKind.ShorePump));
                if (spot.Body == sea) floors.Add(spot.FloorFill);
            }
            Assert.Greater(floors.Count, 20, "the sea has a flat coast for shore pumps");
            floors.Sort();
            return floors[floors.Count / 2];
        }

        [Test]
        public void AMediumExpansionEmptiesTheSeaInAboutTwoHours()
        {
            var settings = AssetDatabase.LoadAssetAtPath<WaterSettings>("Assets/_Game/ScriptableObjects/WaterAndPump.asset");
            var beam = AssetDatabase.LoadAssetAtPath<BeamSettings>("Assets/_Game/ScriptableObjects/TractorBeam.asset");
            var field = ShippedWorld.Field;
            var levels = new WaterLevels(field);
            float shoreFloor = ShoreFloor(field, levels);

            var works = new WaterWorks(new[] { settings.SeaCubicMetres * Unit });
            const int hub = 1;
            var pumps = new List<Pump>();
            void Add(BuildingKind kind, int count, float floor)
            {
                for (int i = 0; i < count; i++)
                    pumps.Add(new Pump
                    {
                        Tank = new HarvestInventory(BuildingCatalog.Get(kind).StorageVolume(0), MaterialId.Water),
                        Rate = PumpRules.Rate(kind, 0, hub), Floor = floor
                    });
            }
            Add(BuildingKind.ShorePump, 2, shoreFloor);
            Add(BuildingKind.FloatPump, 3, 0);

            var chain = new BeamChain(beam.HopperCubicMetres, beam.SlotsPerSegment, beam.StepSeconds) { Water = true };
            for (int i = 0; i < 6; i++) chain.AddSegment();
            for (int node = 0; node < chain.NodeCount; node++) Assert.IsTrue(chain.TrySetTier(node, BeamTiers.MkII));
            var port = new Port();
            const float step = BeamNetwork.SupplyInterval;
            double seconds = 0;
            int shoreDone = 0;
            while (works.Remaining(0) > 0 && seconds < 6 * 3600)
            {
                seconds += step;
                foreach (var pump in pumps)
                {
                    PumpRules.Advance(works, 0, pump.Floor, pump.Tank, pump.Rate, step, ref pump.Carry);
                    pump.Tank.TransferTo(chain.Hopper, MaterialId.Water, chain.Hopper.FreeFor(MaterialId.Water));
                }
                chain.Advance(step, port);
                if (shoreDone == 0 && works.Remaining(0) <= PumpRules.FloorVolume(works.Capacity(0), shoreFloor)) shoreDone = (int)seconds;
            }
            double minutes = seconds / 60;
            TestContext.WriteLine($"sea {settings.SeaCubicMetres} m³ dry after {minutes:F0} min; shore pumps stop after {shoreDone / 60} min at {shoreFloor:P0}");
            Assert.AreEqual(0, works.Remaining(0));
            Assert.That(minutes, Is.InRange(110, 130), $"shore floor {shoreFloor:P0}");
            long held = 0;
            foreach (var pump in pumps) held += pump.Tank.Amount;
            Assert.AreEqual(works.Capacity(0), port.Taken + held + chain.Hopper.Amount + chain.Volume, "every cubic metre is in exactly one place");
        }

        [Test]
        public void WaterLinesCarryFiveTimesASolidLineAndSolidsStayAsTheyWere()
        {
            int[] solid = { 1, 4, 16, 40 };
            for (int tier = 0; tier < BeamTiers.Count; tier++)
            {
                Assert.AreEqual(solid[tier] * Unit, BeamTiers.StepVolume(tier));
                Assert.AreEqual(solid[tier] * 5 * Unit, BeamTiers.StepVolume(tier, true));
            }
            Assert.AreEqual(2400, BeamTiers.CubicMetresPerMinute(BeamTiers.MkII, .5f, true), 1e-3f);
            var beam = AssetDatabase.LoadAssetAtPath<BeamSettings>("Assets/_Game/ScriptableObjects/TractorBeam.asset");
            for (int tier = 0; tier < BeamTiers.Count; tier++)
                Assert.GreaterOrEqual(BeamTiers.HopperCubicMetres(beam, tier) * Unit, BeamTiers.StepVolume(tier, true), "a hopper holds a full packet");
        }

        [Test]
        public void AWaterPacketIsAValidSaveAndAnEquallyBigStonePacketIsNot()
        {
            var chain = new BeamChain(6, 4, .5f) { Water = true };
            chain.AddSegment();
            var state = chain.Capture();
            state.slots[0] = MaterialId.Water;
            state.volumes[0] = 200 * Unit;
            Assert.DoesNotThrow(() => BeamChain.Validate(state, 6 * Unit, 4, .5f));
            state.slots[0] = MaterialId.Stone;
            Assert.Throws<System.IO.InvalidDataException>(() => BeamChain.Validate(state, 6 * Unit, 4, .5f));
        }
    }
}
