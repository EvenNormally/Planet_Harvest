using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Core;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Excavation sites (pure rules): which cells belong to a dig, counting, threshold, cells put back, lazy listing,
    /// finished sites and cities, rewards, timeline of the animation, names in both languages.
    /// </summary>
    public class ExcavationSitesTests
    {
        private const string House = "Harbor_House_A", Quay = "Harbor_Quay";
        /// <summary>Earth reaches up to this height over the ground line in the test world.</summary>
        private const int EarthTop = 4;

        /// <summary>Flat test world: every cell below <see cref="EarthTop"/> is solid; counts the questions to the ground.</summary>
        private sealed class Ground
        {
            public readonly HashSet<Vector3Int> Gone = new HashSet<Vector3Int>();
            public int Questions;
            public bool Solid(Vector3Int cell) { Questions++; return cell.y < EarthTop; }
            public bool Removed(Vector3Int cell) => Gone.Contains(cell);

            public void Mine(ExcavationSites sites, Vector3Int cell)
            {
                if (cell.y < EarthTop && Gone.Add(cell)) sites.OnCell(cell, true);
            }

            public void PutBack(ExcavationSites sites, Vector3Int cell)
            {
                if (Gone.Remove(cell)) sites.OnCell(cell, false);
            }
        }

        private static BakedWorld.Structure At(string model, float x, string group = "Hafenstadt") => new BakedWorld.Structure
        {
            Model = model, Position = new Vector3(x, 0, 0), Rotation = Quaternion.identity, Scale = 1, Group = group
        };

        private static MasonryBox[] NoWalls(string model) => new[] { new MasonryBox(new Vector3(0, -500, 0), Vector3.one) };

        /// <summary>The dig of an unturned structure at the origin, worked out the plain way.</summary>
        private static List<Vector3Int> Dig(string model, Predicate<Vector3Int> wall = null)
        {
            Assert.IsTrue(StructureSpecs.TryGet(model, out var spec));
            var cells = new List<Vector3Int>();
            for (int x = -30; x < 30; x++)
            for (int y = -5; y < EarthTop; y++)
            for (int z = -30; z < 30; z++)
            {
                float cx = Mathf.Abs(x + .5f), cz = Mathf.Abs(z + .5f), cy = y + .5f;
                if (cx > spec.HalfX + 1 || cz > spec.HalfZ + 1 || cy < -1 || cy > spec.Height + 1) continue;
                bool foundation = y < 0 && cx + .5f <= spec.HalfX && cz + .5f <= spec.HalfZ;
                var cell = new Vector3Int(x, y, z);
                if (!foundation && (wall == null || !wall(cell))) cells.Add(cell);
            }
            return cells;
        }

        private static ExcavationSites One(Ground ground, Func<string, MasonryBox[]> masonry = null)
        {
            var sites = new ExcavationSites(new[] { At(House, 0) }, ground.Solid, ground.Removed, masonry ?? NoWalls);
            sites.Approach(Vector3.zero);
            sites.Complete();
            return sites;
        }

        [Test]
        public void TheDigIsTheEarthInTheHullWithoutTheFoundation()
        {
            var sites = One(new Ground());
            Assert.IsTrue(sites.IsKnown(0));
            Assert.AreEqual(Dig(House).Count, sites.Volume(0));
            Assert.AreEqual(0, sites.Progress(0));
        }

        [Test]
        public void CellsInsideTheMasonryDoNotCount()
        {
            // A wall two cells thick over the whole height: cells x −3 and −2, z −2 … 1.
            var wall = new MasonryBox(new Vector3(-2, 4, 0), new Vector3(1, 4, 2));
            bool InWall(Vector3Int c) => c.x >= -3 && c.x < -1 && c.y >= 0 && c.z >= -2 && c.z < 2;
            var ground = new Ground();
            var sites = One(ground, _ => new[] { wall });
            Assert.AreEqual(Dig(House, InWall).Count, sites.Volume(0));
            Assert.Less(sites.Volume(0), Dig(House).Count, "precondition: the wall takes cells away");
            ground.Mine(sites, new Vector3Int(-2, 1, 0));
            Assert.AreEqual(0, sites.Progress(0), "a cell in the wall is no progress");
        }

        [Test]
        public void WithoutBodiesTheRoomsAreTheOnlyEarthInTheFootprint()
        {
            Assert.IsTrue(StructureSpecs.TryGet(House, out var spec));
            Assert.Greater(spec.Interior.Length, 0, "precondition: a house with a room");
            var sites = One(new Ground(), _ => null);
            Assert.Less(sites.Volume(0), Dig(House).Count);
            Assert.Greater(sites.Volume(0), 0);
        }

        [Test]
        public void FreeAtTheThresholdAndNotBefore()
        {
            var ground = new Ground();
            var sites = One(ground);
            var dig = Dig(House);
            int needed = Mathf.CeilToInt(ExcavationSites.ClearedShare * dig.Count);
            for (int i = 0; i < needed - 1; i++) ground.Mine(sites, dig[i]);
            Assert.IsFalse(sites.TryNextCleared(out _), $"{needed - 1} of {dig.Count} cells");
            ground.Mine(sites, dig[needed - 1]);
            Assert.IsTrue(sites.TryNextCleared(out int id));
            Assert.AreEqual(0, id);
            Assert.IsTrue(sites.MarkDone(id));
            Assert.IsFalse(sites.MarkDone(id), "only once");
            Assert.IsFalse(sites.TryNextCleared(out _));
            Assert.AreEqual(1, sites.Progress(0));
            CollectionAssert.AreEqual(new[] { 0 }, sites.Capture());
        }

        [Test]
        public void EarthPutBackCountsAgain()
        {
            var ground = new Ground();
            var sites = One(ground);
            var dig = Dig(House);
            foreach (var cell in dig) ground.Mine(sites, cell);
            Assert.AreEqual(1, sites.Progress(0));
            for (int i = 0; i < dig.Count / 2; i++) ground.PutBack(sites, dig[i]);
            Assert.AreEqual((float)(dig.Count - dig.Count / 2) / dig.Count, sites.Progress(0), 1e-5f);
            Assert.IsFalse(sites.TryNextCleared(out _), "covered again before anybody finished it");
        }

        [Test]
        public void CellsAreListedOnlyWhenSomebodyComesNear()
        {
            var ground = new Ground();
            var sites = new ExcavationSites(new[] { At(House, 0), At(House, 1000) }, ground.Solid, ground.Removed, NoWalls);
            sites.Complete();
            Assert.AreEqual(0, ground.Questions, "nobody near: the ground is not asked");
            Assert.IsFalse(sites.IsKnown(0));
            sites.Approach(new Vector3(20, 0, 0));
            Assert.IsTrue(sites.Step(100, 10), "a slice per call");
            Assert.LessOrEqual(ground.Questions, 10);
            sites.Complete();
            Assert.IsTrue(sites.IsKnown(0));
            Assert.IsFalse(sites.IsKnown(1), "the far one is left alone");
            // A cell that falls there (a robot, a blast) lists it and is counted once.
            ground.Mine(sites, new Vector3Int(1000, 1, 0));
            sites.Complete();
            Assert.IsTrue(sites.IsKnown(1));
            Assert.AreEqual(1f / sites.Volume(1), sites.Progress(1), 1e-6f);
        }

        [Test]
        public void CellsMinedWhileListingAreCountedOnce()
        {
            var ground = new Ground();
            var sites = new ExcavationSites(new[] { At(House, 0) }, ground.Solid, ground.Removed, NoWalls);
            sites.Approach(Vector3.zero);
            var dig = Dig(House);
            for (int i = 0; i < dig.Count; i += 3)
            {
                sites.Step(7, 7);
                ground.Mine(sites, dig[i]);
                ground.Mine(sites, dig[dig.Count - 1 - i]);
            }
            sites.Complete();
            int gone = 0;
            foreach (var cell in dig) if (ground.Gone.Contains(cell)) gone++;
            Assert.AreEqual((float)gone / dig.Count, sites.Progress(0), 1e-5f);
        }

        [Test]
        public void ALoadCountsTheGroundAgain()
        {
            var ground = new Ground();
            var sites = One(ground);
            var dig = Dig(House);
            for (int i = 0; i < dig.Count / 4; i++) ground.Gone.Add(dig[i]);   // a loaded state without events
            sites.Restore(null);
            sites.Recount();
            sites.Complete();
            Assert.AreEqual((float)(dig.Count / 4) / dig.Count, sites.Progress(0), 1e-5f);

            sites.Restore(new[] { 0 });
            sites.Recount();
            Assert.IsTrue(sites.IsDone(0));
            Assert.IsFalse(sites.TryNextCleared(out _), "a saved site is never finished again");
        }

        [Test]
        public void TheRevisionChangesOnlyWithTheList()
        {
            var ground = new Ground();
            var sites = One(ground);
            int revision = sites.Revision;
            ground.Mine(sites, Dig(House)[0]);
            sites.Restore(Array.Empty<int>());
            Assert.AreEqual(revision, sites.Revision);
            sites.Restore(new[] { 0 });
            Assert.AreNotEqual(revision, sites.Revision);
            revision = sites.Revision;
            sites.Restore(new[] { 0 });
            Assert.AreEqual(revision, sites.Revision, "the same list again");
        }

        [Test]
        public void WallsAreNoSitesAndTheCityIsCompleteWithItsLastSite()
        {
            var ground = new Ground();
            var structures = new[]
            {
                At(Quay, -200), At(House, 0), At(House, 200), At(House, 400), At(House, 600),
                At("Wild_Waystone", 800, "Wildnis"), At("Wild_Shrine", 1000, "Wildnis"), At("Wild_Cistern", 1200, "Wildnis"),
                At("Wild_Watchtower", 1400, "Wildnis")
            };
            var sites = new ExcavationSites(structures, ground.Solid, ground.Removed, NoWalls);
            Assert.IsFalse(sites.IsSite(0), "a quay is no site");
            Assert.AreEqual(structures.Length - 1, sites.Count);
            for (int id = 1; id <= 3; id++)
            {
                sites.MarkDone(id);
                Assert.AreEqual(-1, sites.CityCompletedBy(id));
            }
            sites.MarkDone(4);
            Assert.AreEqual("Hafenstadt", sites.GroupName(sites.CityCompletedBy(4)));
            for (int id = 5; id <= 8; id++) sites.MarkDone(id);
            Assert.AreEqual(-1, sites.CityCompletedBy(8), "ruins in the wild are no city");
            sites.GroupState("Hafenstadt", out int done, out int all);
            Assert.AreEqual(4, done);
            Assert.AreEqual(4, all);
        }

        [Test]
        public void ThePointUnderTheCrosshairFindsItsSite()
        {
            var sites = new ExcavationSites(new[] { At(House, 0), At(House, 60) }, _ => true, _ => false, NoWalls);
            Assert.AreEqual(0, sites.SiteAt(new Vector3(1, 2, 1)));
            Assert.AreEqual(1, sites.SiteAt(new Vector3(61, 2, 1)));
            Assert.AreEqual(-1, sites.SiteAt(new Vector3(30, 2, 1)));
        }

        [Test]
        public void AWorldWithoutRuinsHasNoSites()
        {
            var sites = new ExcavationSites(null, _ => true, _ => false);
            Assert.AreEqual(0, sites.Count);
            sites.Approach(Vector3.zero);
            sites.OnCell(Vector3Int.zero, true);
            Assert.IsFalse(sites.Step());
            Assert.IsFalse(sites.TryNextCleared(out _));
            Assert.AreEqual(-1, sites.SiteAt(Vector3.zero));
        }

        [Test]
        public void RewardsGrowWithTheDigWithinTheirLimits()
        {
            var rewards = ExcavationRewards.Defaults;
            int small = rewards.ForSite(1), house = rewards.ForSite(400), huge = rewards.ForSite(1000000);
            Assert.Greater(small, 0);
            Assert.GreaterOrEqual(house, small);
            Assert.Greater(huge, house);
            Assert.Greater(rewards.CityCredits, huge, "a whole city is worth more than its largest ruin");
        }

        [Test]
        public void TheAnimationEndsExactlyInTheEndState()
        {
            Assert.AreEqual(0, RevealTimeline.LineLevel(0));
            Assert.AreEqual(0, RevealTimeline.Part(RevealTimeline.PartStart));
            Assert.AreEqual(1, RevealTimeline.LineLevel(RevealTimeline.Seconds));
            Assert.AreEqual(1, RevealTimeline.Part(RevealTimeline.Seconds));
            float level = 0;
            for (float t = 0; t <= RevealTimeline.Seconds; t += .05f)
            {
                Assert.GreaterOrEqual(RevealTimeline.LineLevel(t), level, "the lines only rise");
                level = RevealTimeline.LineLevel(t);
                Assert.That(RevealTimeline.Part(t), Is.InRange(0f, 1.2f));
                Assert.That(RevealTimeline.Part(t, true), Is.InRange(0f, 1f), "no swing with reduced motion");
                Assert.That(RevealTimeline.Light(t), Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void TheSoundIsAudibleAndNeverClips()
        {
            var samples = SiteChime.Samples();
            float peak = 0;
            int clipped = 0;
            foreach (float s in samples)
            {
                Assert.IsFalse(float.IsNaN(s));
                peak = Mathf.Max(peak, Mathf.Abs(s));
                if (Mathf.Abs(s) >= .999f) clipped++;
            }
            Assert.Greater(peak, .1f);
            Assert.AreEqual(0, clipped);
        }

        [Test]
        public void TheCardShowsASiteUnlessSomethingElseIsInFront()
        {
            var context = new GuideContext { OnPlanet = true, SiteName = "Leuchtturm", SitePercent = 43, AimsRock = true };
            Assert.IsTrue(ActionGuide.ShowsSite(context));
            context.AimsPlant = true;
            Assert.IsFalse(ActionGuide.ShowsSite(context), "the plant in front");
            context.AimsPlant = false;
            context.SiteDone = true;
            Assert.IsFalse(ActionGuide.ShowsSite(context), "a finished site leaves the rock its card");
            context.AimsRock = false;
            Assert.IsTrue(ActionGuide.ShowsSite(context), "looking at the ruin itself");
            context.SiteName = null;
            Assert.IsFalse(ActionGuide.ShowsSite(context));
        }

        [Test]
        public void EverySiteHasANameInBothLanguages()
        {
            var previous = Localization.Language;
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    foreach (var spec in StructureSpecs.All)
                        if (spec.IsSite) Assert.AreNotEqual(spec.Model, SiteText.Model(spec.Model), $"{spec.Model} ({language})");
                    foreach (string group in new[] { CoastWorldGenerator.HarbourCity, CoastWorldGenerator.LockCity, CoastWorldGenerator.HighTown, CoastWorldGenerator.Wilds })
                        Assert.IsTrue(Localization.Text(SiteText.GroupPrefix + group) != SiteText.GroupPrefix + group, group);
                }
            }
            finally { Localization.Language = previous; }
        }
    }
}
