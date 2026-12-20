using System;
using System.IO;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Shots through the real player camera for the acceptance of the stylised look (Docs/Art/ShaderLook/Prompt.md).
    /// Unlike <see cref="VisualCompareRunner"/>, whose comparison camera hides everything under the main camera, these
    /// pictures show the first-person hand and tool, so they prove that tools stay free of contours.
    /// Play mode only. Files go to <c>Docs/Art/ShaderLook/Aufnahmen</c>.
    /// </summary>
    public static class ShaderLookShots
    {
        public const string Folder = "Docs/Art/ShaderLook/Aufnahmen";

        /// <summary>
        /// Puts the player's eye at a point of a frame ("pit": the developer pit of <see cref="ShowcaseScenario"/>,
        /// "dig": the small test pit of <see cref="Dig"/>, origin on the ground at its centre, +x along the tunnel;
        /// "elevator": the foot of the space elevator; otherwise the name of a baked site), looking at a target; both in
        /// metres in that frame. The feet go to the
        /// ground under the eye. Returns the eye in world space, or a message.
        /// </summary>
        public static string Pose(string frame, Vector3 eye, Vector3 target)
        {
            if (!Application.isPlaying) return "nur im Play Mode";
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            if (!mining) return "kein Spiel";
            var planet = mining.Planet;
            Vector3 origin;
            Quaternion rotation;
            if (frame == "dig")
            {
                if (!TryDigFrame(mining, out origin, out rotation)) return "kein Grubenort";
            }
            else if (frame == "elevator")
            {
                if (!mining.Elevator) return "kein Elevator";
                origin = planet.transform.InverseTransformPoint(mining.Elevator.transform.position);
                rotation = Quaternion.Inverse(planet.transform.rotation) * mining.Elevator.transform.rotation;
            }
            else if (frame == "pit")
            {
                if (!ShowcaseScenario.TryPitFrame(mining, out origin, out rotation)) return "kein Grubenort";
            }
            else
            {
                if (!planet.Earth.Baked.TryGetSite(frame, out var site)) return "Ort fehlt: " + frame;
                origin = site.Position;
                rotation = site.Rotation;
            }
            Vector3 eyeWorld = planet.transform.TransformPoint(origin + rotation * eye);
            Vector3 targetWorld = planet.transform.TransformPoint(origin + rotation * target);
            Vector3 up = (eyeWorld - planet.transform.position).normalized;
            planet.EnsureLoadedAround(eyeWorld, 104);
            planet.FlushAllNow();
            Physics.SyncTransforms();
            Vector3 feet = Physics.Raycast(eyeWorld, -up, out var hit, 40, ~0, QueryTriggerInteraction.Ignore) ? hit.point : eyeWorld - up * 1.75f;
            Vector3 look = Vector3.ProjectOnPlane(targetWorld - eyeWorld, up);
            mining.Place(Station.CrewLocation.Planet, feet, Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look.normalized : Vector3.Cross(up, Vector3.right), up));
            var landscape = UnityEngine.Object.FindFirstObjectByType<EarthLandscape>();
            if (landscape)
            {
                if (landscape.Settlements) landscape.Settlements.Refresh();
                if (landscape.Decoration) landscape.Decoration.RefreshNow();
                landscape.RefreshView(eyeWorld);
            }
            // Moving the player re-ranks the chunks; without this the shot may show coarse stand-in meshes.
            planet.FlushAllNow();
            posedTarget = targetWorld;
            posed = true;
            return "ok";
        }

        /// <summary>One acceptance view: frame, eye and target as <see cref="Pose"/> takes them.</summary>
        public readonly struct View
        {
            public readonly string Name, Frame;
            public readonly Vector3 Eye, Target;
            public View(string name, string frame, Vector3 eye, Vector3 target) { Name = name; Frame = frame; Eye = eye; Target = target; }
        }

        /// <summary>The fixed views of the acceptance (same camera for every stage).</summary>
        public static readonly View[] Views =
        {
            new View("grube", "dig", new Vector3(-9, 1.8f, 4), new Vector3(6, -5, -1)),
            new View("grube_kante", "dig", new Vector3(-3, 1.8f, -9.5f), new Vector3(1, -7, 0)),
            new View("grube_wand", "dig", new Vector3(1, -4.2f, 0), new Vector3(-9, -4.5f, 1)),
            new View("himmel", "dig", new Vector3(-14, 1.8f, 0), new Vector3(-10, 14, 0)),
            new View("tunnel", "dig", new Vector3(-2, -4.2f, 0), new Vector3(9, -4.6f, 0)),
            new View("tunnel_innen", "dig", new Vector3(8, -4.6f, 0), new Vector3(30, -4.4f, 0)),
            new View("grossgrube", "pit", new Vector3(25, 1.9f, -43), new Vector3(33, -13, 2)),
            new View("space_elevator", "elevator", new Vector3(26, 1.9f, -30), new Vector3(0, 16, 0)),
            new View("schleuse", "locks.view", new Vector3(0, 1.9f, 0), new Vector3(0, -2, 20)),
            new View("schleuse_fels", "locks.view", new Vector3(0, 1.9f, 0), new Vector3(20, -2, 0)),
            new View("hafen", "harbour.towers", new Vector3(14, -1.3f, 25), new Vector3(-6, -3, 18)),
            new View("wasserlinie", "harbour.lowerQuay", new Vector3(0, 3.4f, -1), new Vector3(2, -2, 40)),
            new View("unterwasser", "harbour.lowerQuay", new Vector3(0, 1.5f, 10), new Vector3(0, 1.5f, 40)),
        };

        /// <summary>
        /// Sets the look for a stage without storing it: "vorher" (the look before this work: Variante A without contours
        /// and dot raster, every other value was the fixed code value), "nachher" (Variante A), "ohne_konturen",
        /// "ohne_raster".
        /// </summary>
        public static void Stage(string stage)
        {
            var look = Art.ShaderLook.Current;
            look.CopyFrom(Art.ShaderLook.Factory);
            if (stage == "vorher" || stage == "ohne_konturen") look.contours = false;
            if (stage == "vorher" || stage == "ohne_raster") look.dots = false;
            Art.ShaderLook.Push();
        }

        /// <summary>Shoots one view in the given stages with the same camera; files are <c>name_stage.png</c>.</summary>
        public static string ShootView(string view, params string[] stages)
        {
            int index = Array.FindIndex(Views, v => v.Name == view);
            if (index < 0) return "Ansicht fehlt: " + view;
            string posedAs = Pose(Views[index].Frame, Views[index].Eye, Views[index].Target);
            if (posedAs != "ok") return posedAs;
            foreach (string stage in stages)
            {
                Stage(stage);
                Shoot(view + "_" + stage);
            }
            Stage("nachher");
            return "ok";
        }

        /// <summary>Centre of the hand-sized test pit in the pit frame (metres): outside the big showcase pit.</summary>
        public static readonly Vector3 SmallPit = new Vector3(0, 0, -125);

        /// <summary>Planet-local frame of the small test pit: origin on the original ground at its centre, up radial.</summary>
        public static bool TryDigFrame(EarthMining mining, out Vector3 centre, out Quaternion turn)
        {
            centre = default;
            turn = Quaternion.identity;
            if (!ShowcaseScenario.TryPitFrame(mining, out var origin, out var frame)) return false;
            Vector3 dir = (origin + frame * SmallPit).normalized;
            centre = dir * mining.Planet.Earth.SurfaceRadius(dir);
            turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(frame * Vector3.forward, dir).normalized, dir);
            return true;
        }

        /// <summary>
        /// Digs a small pit like a player would (about 14 m wide, 6 m deep, uneven rim) next to the showcase pit, with an
        /// undercut ledge on one side and a tunnel of 26 m that crosses several 16-m chunk borders. Developer session; the
        /// material is dropped. Returns a summary.
        /// </summary>
        public static string Dig()
        {
            if (!Application.isPlaying) return "nur im Play Mode";
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            if (!mining) return "kein Spiel";
            var planet = mining.Planet;
            TryDigFrame(mining, out var centre, out var turn);
            Quaternion back = Quaternion.Inverse(turn);
            planet.EnsureLoadedAround(planet.transform.TransformPoint(centre), 60);
            // The showcase marks the session as a developer session (the balance check then skips this save).
            if (!DeveloperMode.Tainted) ShowcaseScenario.Prepare(mining);
            var pack = new HarvestInventory(1000000L * HarvestInventory.CubicMetre);
            int mined = 0;
            float reference = centre.magnitude;
            using (planet.Batch())
                for (int x = Mathf.FloorToInt(centre.x - 34); x <= centre.x + 34; x++)
                for (int y = Mathf.FloorToInt(centre.y - 34); y <= centre.y + 34; y++)
                for (int z = Mathf.FloorToInt(centre.z - 34); z <= centre.z + 34; z++)
                {
                    var cell = new Vector3Int(x, y, z);
                    Vector3 p = (Vector3)cell + Vector3.one * .5f;
                    Vector3 q = back * (p - centre);
                    float depth = reference - p.magnitude;
                    float rho = new Vector2(q.x, q.z).magnitude;
                    float angle = Mathf.Atan2(q.z, q.x);
                    float rim = 7 + 1.2f * Mathf.Sin(3 * angle) + .6f * Mathf.Sin(7 * angle + 1);
                    bool pit = depth < 6 && rho < rim - .2f * Mathf.Max(0, depth);
                    bool undercut = depth > 3 && depth < 6 && q.x < -2 && rho < rim + 3.5f;
                    bool tunnel = q.x > 4 && q.x < 32 && q.z * q.z + (depth - 4.3f) * (depth - 4.3f) < 1.8f * 1.8f;
                    if (!pit && !undercut && !tunnel) continue;
                    if (mining.IsFoundation(cell) || !planet.Data.IsSolid(cell)) continue;
                    if (planet.TryMine(pack, cell, out _)) mined++;
                }
            planet.FlushAllNow();
            return $"Testgrube: {mined} Zellen";
        }

        private static Vector3 posedTarget;
        private static bool posed;

        /// <summary>Renders the player camera (hand and tool included, no HUD) to a PNG; returns the path.</summary>
        public static string Shoot(string name, int width = 1920, int height = 1080)
        {
            if (!Application.isPlaying) return "nur im Play Mode";
            var camera = Camera.main;
            if (!camera) return "keine Kamera";
            Quaternion before = camera.transform.rotation;
            if (posed)
            {
                Vector3 up = camera.transform.parent ? camera.transform.parent.up : camera.transform.up;
                camera.transform.rotation = Quaternion.LookRotation(posedTarget - camera.transform.position, up);
            }
            var landscape = UnityEngine.Object.FindFirstObjectByType<EarthLandscape>();
            if (landscape && landscape.Grass) landscape.Grass.DrawFor(camera.transform.position);
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = Mathf.Max(1, QualitySettings.antiAliasing) };
            var previous = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = previous;
            camera.ResetAspect();
            camera.transform.rotation = before;
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, name + ".png");
            File.WriteAllBytes(file, picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(picture);
            return file;
        }

        /// <summary>Forgets the posed look direction: later shots use the camera as the player holds it.</summary>
        public static void Release() => posed = false;
    }
}
