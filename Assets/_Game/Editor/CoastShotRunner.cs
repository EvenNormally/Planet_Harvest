using System.IO;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Play-mode helper for the Küstenplanet acceptance images (orbit, lower quay, third lock, workshop, observatory):
    /// renders a 1920x1080 view with a temporary camera whose up is the planet radial, after streaming the terrain and
    /// activating the city round the eye. Moves the player there first so the near range, cities and water match what a
    /// player would see. Positions are given in a site's frame (x right, y up, z forward, metres).
    /// </summary>
    public static class CoastShotRunner
    {
        public const string Folder = "Docs/Reports/Screenshots/Kuestenplanet";

        public static string Shot(string site, Vector3 eyeOffset, Vector3 targetOffset, string file, bool movePlayer = true, float fov = 60)
        {
            var mining = Object.FindFirstObjectByType<EarthMining>();
            if (!mining) return "kein Spiel";
            var planet = mining.Planet;
            if (!planet.Earth.Baked.TryGetSite(site, out var s)) return "Ort fehlt: " + site;
            Vector3 Local(Vector3 offset) => s.Position + s.Rotation * offset;
            Vector3 eye = planet.transform.TransformPoint(Local(eyeOffset));
            Vector3 target = planet.transform.TransformPoint(Local(targetOffset));
            Vector3 up = (eye - planet.transform.position).normalized;
            if (movePlayer) Visit(site);
            Refresh();
            planet.EnsureLoadedAround(eye, 90);
            return Render(eye, target, up, file, fov);
        }

        /// <summary>Puts the player at a site (looking along it) so the cities, props and terrain round it activate.</summary>
        public static string Visit(string site)
        {
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var planet = mining.Planet;
            if (!planet.Earth.Baked.TryGetSite(site, out var s)) return "Ort fehlt: " + site;
            Vector3 up = planet.transform.TransformDirection(s.Position.normalized);
            mining.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(s.Position + s.Position.normalized * 1.3f),
                Quaternion.LookRotation(planet.transform.TransformDirection(s.Rotation * Vector3.forward), up));
            Refresh();
            return "ok";
        }

        private static void Refresh()
        {
            var landscape = Object.FindFirstObjectByType<EarthLandscape>();
            if (!landscape) return;
            if (landscape.Settlements) landscape.Settlements.Refresh();
            if (landscape.Decoration) landscape.Decoration.RefreshNow();
        }

        /// <summary>Orbit view of the whole planet from a direction (planet-local), distance in radii.</summary>
        public static string Orbit(Vector3 localDirection, float radii, string file)
        {
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var planet = mining.Planet;
            Vector3 eye = planet.transform.TransformPoint(localDirection.normalized * planet.Earth.Radius * radii);
            Vector3 north = Vector3.ProjectOnPlane(planet.transform.up, eye - planet.transform.position).normalized;
            // In space there is no haze (the station view does the same): render the orbit without the ground fog.
            float density = RenderSettings.fogDensity;
            RenderSettings.fogDensity = 1e-6f;
            try { return Render(eye, planet.transform.position, north.sqrMagnitude > .1f ? north : Vector3.up, file, 40, 6000); }
            finally { RenderSettings.fogDensity = density; }
        }

        private static string Render(Vector3 eye, Vector3 target, Vector3 up, string file, float fov, float far = 2500)
        {
            Directory.CreateDirectory(Folder);
            var main = Camera.main;
            var go = new GameObject("Abnahmekamera");
            var camera = go.AddComponent<Camera>();
            if (main) camera.CopyFrom(main);
            camera.fieldOfView = fov;
            camera.farClipPlane = far;
            camera.nearClipPlane = .1f;
            go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, up));
            var sky = main ? main.GetComponent<Skybox>() : null;
            if (sky) go.AddComponent<Skybox>().material = sky.material;
            // Grass and forest are drawn for the main camera only; this camera asks for its own sectors.
            var landscape = Object.FindFirstObjectByType<EarthLandscape>();
            if (landscape && landscape.Grass) landscape.Grass.DrawFor(eye);
            if (landscape && landscape.Flora && landscape.Flora.Renderer) landscape.Flora.Renderer.DrawFor(eye);
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string path = Path.Combine(Folder, file);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            camera.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
            return path;
        }
    }
}
