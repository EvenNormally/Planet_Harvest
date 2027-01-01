using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The baked maps of the planet in the station's windows. The read-back tests need a graphics device and are skipped
    /// without one; they must run once on every platform the game ships for, because the layout of a cube map is theirs.
    /// </summary>
    public class PlanetSurfaceMapsTests
    {
        private static EarthPlanetField Field() => new EarthPlanetField(7219, 90);

        private static void NeedsGraphics()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("no graphics device");
        }

        /// <summary>Directions all over the ball, none on an edge of the cube.</summary>
        private static Vector3[] Directions()
        {
            var list = new List<Vector3>();
            for (int i = 0; list.Count < PlanetSurfaceMaps.MaxLamps; i++)
            {
                float y = 1 - 2 * (i + .5f) / 90f, turn = i * 2.399963f, flat = Mathf.Sqrt(1 - y * y);
                var n = new Vector3(Mathf.Cos(turn) * flat, y, Mathf.Sin(turn) * flat);
                Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                float most = Mathf.Max(a.x, Mathf.Max(a.y, a.z)), least = Mathf.Min(a.x, Mathf.Min(a.y, a.z)), middle = a.x + a.y + a.z - most - least;
                if (most - middle > .05f) list.Add(n);
                if (i > 88) break;
            }
            return list.ToArray();
        }

        [Test]
        public void TheShadersAreThere()
        {
            foreach (string name in new[] { PlanetSurfaceMaps.ShaderName, "WindowPlanet", "WindowPlanetClouds", "WindowPlanetHalo" })
                Assert.NotNull(Resources.Load<Shader>(name), name);
            NeedsGraphics();
            foreach (string name in new[] { PlanetSurfaceMaps.ShaderName, "WindowPlanet", "WindowPlanetClouds", "WindowPlanetHalo", "EarthSky" })
                Assert.IsTrue(Resources.Load<Shader>(name).isSupported, name + " runs on this graphics card");
        }

        [Test]
        public void TheSizeFollowsTheQualityLevelAndTheMemory()
        {
            Assert.AreEqual(512, PlanetSurfaceMaps.FaceSize(0, 2, 12000), "Mobile");
            Assert.AreEqual(1536, PlanetSurfaceMaps.FaceSize(1, 2, 8000), "PC");
            Assert.AreEqual(1024, PlanetSurfaceMaps.FaceSize(1, 2, 4000), "PC with a small card");
            Assert.AreEqual(1024, PlanetSurfaceMaps.FaceSize(1, 3, 12000), "a level in between");
        }

        [Test]
        public void ACubeMapReturnsWhatWasBakedForADirection()
        {
            NeedsGraphics();
            using var maps = new PlanetSurfaceMaps(Field());
            Assert.IsTrue(maps.Supported);
            var asked = Directions();
            var found = maps.Probe(asked);
            Assert.Greater(found.Length, 40);
            for (int i = 0; i < found.Length; i++)
                Assert.Less(Vector3.Angle(asked[i], found[i]), 1.5f, $"asked for {asked[i]:F2}, the map holds {(Vector3)found[i]:F2} there: a face is flipped or swapped");
        }

        [Test]
        public void TheShaderReadsTheGroundTheGameStandsOn()
        {
            NeedsGraphics();
            var field = Field();
            using var maps = new PlanetSurfaceMaps(field);
            var asked = Directions();
            var found = maps.Probe(asked);
            for (int i = 0; i < found.Length; i++)
                Assert.AreEqual(field.SurfaceRadius(asked[i]) - field.Radius, found[i].w, 1.2f, $"height at {asked[i]:F2}");
        }

        [Test]
        public void ItBakesOneFaceAFrameAndAgainWhenTheMapsAreGone()
        {
            NeedsGraphics();
            using var maps = new PlanetSurfaceMaps(Field());
            Assert.IsFalse(maps.Ready, "nothing to show yet");
            maps.Begin(null, 64);
            int steps = 1;
            while (!maps.Step()) Assert.Less(++steps, 100);
            Assert.AreEqual(4 * 6, steps, "four maps of six faces");
            Assert.IsTrue(maps.Ready);
            Assert.IsFalse(maps.Working);
            Assert.IsFalse(maps.Lost(64));
            Assert.IsTrue(maps.Lost(128), "another quality level");

            maps.Begin(null, 64);
            Assert.IsTrue(maps.Ready, "the old picture stays while the new one is baked");
            for (steps = 1; !maps.Step(); steps++) Assert.Less(steps, 100);
            Assert.AreEqual(3 * 6, steps, "the clouds do not change");
            maps.BeginNight();
            for (steps = 1; !maps.Step(); steps++) Assert.Less(steps, 100);
            Assert.AreEqual(6, steps, "only the lights");

            maps.Texture(PlanetSurfaceMaps.Map.Albedo).Release();
            Assert.IsTrue(maps.Lost(64), "a lost device");
            Assert.IsFalse(maps.Ready);
            maps.Release();
            Assert.IsNull(maps.Texture(PlanetSurfaceMaps.Map.Albedo));
        }
    }
}
