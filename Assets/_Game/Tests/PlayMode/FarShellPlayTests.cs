using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>B-15: the far view of the planet shows craters dug far from the camera.</summary>
    public class FarShellPlayTests
    {
        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        [UnityTest]
        public IEnumerator Far01_ACraterFarAwayLowersTheFarViewAndNothingElse()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var planet = miner.Planet;
            var shell = planet.FarShell;
            Assert.NotNull(shell);
            // A quarter of the way round the planet from the spawn: far outside the meshed near range.
            Vector3 n = (Quaternion.AngleAxis(90, Vector3.right) * planet.Earth.SpawnDirection).normalized;
            Vector3 other = (Quaternion.AngleAxis(-60, Vector3.right) * planet.Earth.SpawnDirection).normalized;
            float before = shell.ShownRadius(n), untouched = shell.ShownRadius(other);
            int refreshes = shell.Refreshes;
            float surface = planet.Earth.SurfaceRadius(n);
            var crater = new ExcavationJob(ExcavationShape.Sphere(n * (surface - 2) / planet.CellSize, 12 / planet.CellSize),
                new HarvestInventory(20000 * GameDriver.Unit), miner.IsFoundation);
            miner.Excavations.RunNow(crater);
            Assert.Greater(crater.Mined, 3000, "a real crater");
            for (int i = 0; i < 600 && shell.PendingTiles > 0; i++) yield return null;
            yield return null;
            float after = shell.ShownRadius(n);
            Debug.Log($"[QA] far shell: {before:0.0} m -> {after:0.0} m over the crater, {shell.Refreshes - refreshes} tiles refreshed");
            Assert.Greater(shell.Refreshes, refreshes, "the touched tiles were rebuilt");
            Assert.Greater(before - after, 6, "the far view sinks into the crater");
            Assert.AreEqual(untouched, shell.ShownRadius(other), 1e-3f, "untouched tiles keep the baked surface");
        }

        /// <summary>
        /// The far view must not stand in front of the real walls of a pit inside the meshed range: from about 80 m its coarse
        /// slope (with smeared turf) used to cover the pit. Compares images of one frame with and without the far view.
        /// </summary>
        [UnityTest]
        public IEnumerator Far02_TheFarViewNeverCoversAPitInsideTheMeshedRange()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("needs a graphics device");
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var field = planet.Earth;
            Vector3 n = MeadowAwayFrom(field, out Vector3 eyeDirection);
            float surface = field.SurfaceRadius(n);
            var pit = new ExcavationJob(ExcavationShape.Box(n * (surface + 6), n * (surface - 16), 15, eyeDirection),
                new HarvestInventory(60000 * GameDriver.Unit), game.Miner.IsFoundation);
            game.Miner.Excavations.RunNow(pit);
            Assert.Greater(pit.Mined, 8000, "a real pit");

            var view = Camera.main;
            game.Player.enabled = false;
            game.Miner.GetComponent<Rigidbody>().isKinematic = true;
            Vector3 eye = planet.transform.TransformPoint(eyeDirection * (field.SurfaceRadius(eyeDirection) + 34));
            Vector3 target = planet.transform.TransformPoint(n * (surface - 6));
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, eyeDirection));
            view.fieldOfView = 32;
            view.aspect = (float)Width / Height;   // the rays below must match the rendered picture, not the window
            yield return new WaitForSeconds(1);
            for (int i = 0; i < 3000 && (planet.PendingChunks > 0 || planet.FarShell.PendingTiles > 0 || planet.ReadyRadius < VoxelPlanet.MeshRadius - 1); i++)
                yield return null;
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(0, planet.PendingChunks, "the near range is meshed");

            var renderers = planet.FarShell.GetComponentsInChildren<MeshRenderer>();
            var shown = System.Array.FindAll(renderers, r => r.enabled);
            var material = renderers[0].sharedMaterial;
            Color32[] with = Render(view, "mit");
            material.DisableKeyword("_PH_FAR_SHELL");
            Color32[] uncut = Render(view, "ohne_ausschnitt");
            material.EnableKeyword("_PH_FAR_SHELL");
            foreach (var r in shown) r.enabled = false;
            Color32[] without = Render(view, "ohne_fernansicht");
            foreach (var r in shown) r.enabled = true;

            // Only pixels that show real ground well inside the meshed range.
            int ground = 0, covered = 0, coveredUncut = 0;
            for (int y = 2; y < Height; y += 4)
            for (int x = 2; x < Width; x += 4)
            {
                Ray ray = view.ViewportPointToRay(new Vector3((x + .5f) / Width, (y + .5f) / Height));
                if (!Physics.Raycast(ray, out var hit, 100) || !hit.collider.transform.IsChildOf(planet.transform)) continue;
                ground++;
                int k = y * Width + x;
                if (Differs(with[k], without[k])) covered++;
                if (Differs(uncut[k], without[k])) coveredUncut++;
            }
            Debug.Log($"[QA] far shell over the pit: {covered} of {ground} ground samples, {coveredUncut} without the cut-out");
            Assert.Greater(ground, 2000, "the picture shows the pit");
            Assert.Greater(coveredUncut, ground / 50, "the view reproduces the error when the cut-out is off");
            Assert.LessOrEqual(covered, ground / 500, "the far view covers real ground");
        }

        private const int Width = 960, Height = 540;

        private static bool Differs(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 36;

        /// <summary>A dry meadow far from the landing site, and the direction of an eye 70 m beside it.</summary>
        private static Vector3 MeadowAwayFrom(EarthPlanetField field, out Vector3 eye)
        {
            for (int turn = 0; turn < 360; turn += 15)
            for (int angle = 50; angle <= 130; angle += 10)
            {
                Vector3 spawn = field.SpawnDirection;
                Vector3 axis = Quaternion.AngleAxis(turn, spawn) * Vector3.Cross(spawn, Mathf.Abs(spawn.y) < .9f ? Vector3.up : Vector3.right).normalized;
                Vector3 n = Quaternion.AngleAxis(angle, axis) * spawn;
                float surface = field.SurfaceRadius(n);
                eye = Quaternion.AngleAxis(70 / surface * Mathf.Rad2Deg, axis) * n;
                bool good = true;
                // Dry, gentle turf from the far rim of the pit to the eye.
                for (int step = -3; step <= 8 && good; step++)
                {
                    Vector3 d = Quaternion.AngleAxis(step * 10 / surface * Mathf.Rad2Deg, axis) * n;
                    var biome = field.BiomeAt(d);
                    good = biome != SurfaceBiome.Shore && biome != SurfaceBiome.RockField && Mathf.Abs(field.SurfaceRadius(d) - surface) < 6;
                    int water = field.WaterBodyAt(d);
                    good &= water < 0 || field.SurfaceRadius(d) > field.LevelOf(water) + 1;
                }
                if (good) return n;
            }
            Assert.Fail("no meadow found");
            eye = Vector3.up;
            return Vector3.up;
        }

        /// <summary>Renders the view into memory; also as an evidence image if those are switched on.</summary>
        private static Color32[] Render(Camera view, string name)
        {
            var target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var previous = view.targetTexture;
            var active = RenderTexture.active;
            view.targetTexture = target;
            view.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            RenderTexture.active = active;
            view.targetTexture = previous;
            RenderTexture.ReleaseTemporary(target);
            if (GameDriver.EvidenceOn)
            {
                string folder = System.IO.File.ReadAllText(GameDriver.EvidenceFlag).Trim();
                if (folder.Length == 0) folder = "Temp/Evidence";
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "fernansicht_" + name + ".jpg"), image.EncodeToJPG(88));
            }
            var pixels = image.GetPixels32();
            Object.Destroy(image);
            return pixels;
        }
    }
}
