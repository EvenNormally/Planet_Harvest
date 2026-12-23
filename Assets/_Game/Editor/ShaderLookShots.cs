using System;
using System.IO;
using PlanetHarvest.Art;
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
        public const string DefaultFolder = "Docs/Art/ShaderLook/Aufnahmen";

        /// <summary>Where <see cref="Shoot"/> writes (a later acceptance can point it at its own folder).</summary>
        public static string Folder = DefaultFolder;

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
            new View("hafen", "harbour.towers", new Vector3(24, -2.5f, 35), new Vector3(-6, -4, 26)),
            new View("wasserlinie", "harbour.lowerQuay", new Vector3(0, 1.4f, 1.5f), new Vector3(2, -2, 40)),
            new View("unterwasser", "harbour.lowerQuay", new Vector3(0, -.8f, 10), new Vector3(0, -.8f, 40)),
            // Technik: the exhibit row of Exhibit() beside the elevator.
            new View("technik", "elevator", new Vector3(30, 1.9f, -48), new Vector3(52, 3, -20)),
            new View("technik_nah", "elevator", new Vector3(44, 1.9f, -36), new Vector3(52, 3, -24)),
            new View("roboter", "elevator", new Vector3(76, 1.9f, -16), new Vector3(64, 1.2f, -25)),
            new View("elevator_fuss", "elevator", new Vector3(14, 1.9f, -22), new Vector3(0, 6, 0)),
        };

        /// <summary>Models of the exhibit row and their place in the elevator frame (metres, yaw in degrees).</summary>
        private static readonly (string model, GameModel? game, Vector3 at, float yaw)[] Exhibits =
        {
            ("Building_Workshop", null, new Vector3(48, 0, -18), 200),
            ("Building_Depot", null, new Vector3(58, 0, -30), 230),
            ("Building_BallTank", null, new Vector3(40, 0, -8), 180),
            (null, GameModel.DrillRobot, new Vector3(64, 0, -25), 210),
            (null, GameModel.HoverHauler, new Vector3(70, 0, -32), 250),
            (null, GameModel.TractorMast, new Vector3(54, 0, -40), 0),
            (null, GameModel.CrawlerExcavator, new Vector3(36, 0, -30), 150),
        };

        private static GameObject exhibit;

        /// <summary>
        /// Puts a row of industrial models (buildings, a robot, a vehicle, a mast) on the ground beside the elevator, through
        /// the same <see cref="ModelLibrary.Spawn(GameObject, Transform, Material, bool)"/> path the game uses. Only for the
        /// pictures: no placement, no save data, removed again by <see cref="ClearExhibit"/>.
        /// </summary>
        public static string Exhibit()
        {
            if (!Application.isPlaying) return "nur im Play Mode";
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            if (!mining || !mining.Elevator) return "kein Elevator";
            var models = UnityEditor.AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            if (!models) return "keine Modellbibliothek";
            ClearExhibit();
            var planet = mining.Planet;
            exhibit = new GameObject("Shader-Look Ausstellung");
            var finish = new Material(Shader.Find("Planet Harvest/Field Finish")) { enableInstancing = true };
            Vector3 origin = planet.transform.InverseTransformPoint(mining.Elevator.transform.position);
            Quaternion rotation = Quaternion.Inverse(planet.transform.rotation) * mining.Elevator.transform.rotation;
            int placed = 0;
            foreach (var (model, game, at, yaw) in Exhibits)
            {
                Vector3 world = planet.transform.TransformPoint(origin + rotation * at);
                Vector3 up = (world - planet.transform.position).normalized;
                planet.EnsureLoadedAround(world, 40);
                planet.FlushAllNow();
                Physics.SyncTransforms();
                Vector3 ground = Physics.Raycast(world + up * 40, -up, out var hit, 90, ~0, QueryTriggerInteraction.Ignore) ? hit.point : world;
                var holder = new GameObject(model ?? game.ToString()).transform;
                holder.SetParent(exhibit.transform, false);
                Vector3 forward = Vector3.ProjectOnPlane(planet.transform.rotation * rotation * (Quaternion.Euler(0, yaw, 0) * Vector3.forward), up);
                holder.SetPositionAndRotation(ground, Quaternion.LookRotation(forward.normalized, up));
                Transform spawned = model != null ? (models.Buildings ? models.Buildings.Spawn(model, holder, finish, false) : null)
                    : models.Spawn(game.Value, holder, finish);
                if (spawned) placed++;
            }
            return $"Ausstellung: {placed} Modelle";
        }

        public static void ClearExhibit()
        {
            if (exhibit) UnityEngine.Object.Destroy(exhibit);
            exhibit = null;
        }

        /// <summary>
        /// Sets the look for a stage without storing it: "vorher" (the factory look without contours, dot raster and ink
        /// lines), "nachher" (the factory look, Variante B), "ohne_konturen", "ohne_raster", "ohne_tusche" (no ink lines),
        /// "ohne_verschleiss" (worn metal without wear, rust, scratches, relief).
        /// </summary>
        public static void Stage(string stage)
        {
            var look = Art.ShaderLook.Current;
            look.CopyFrom(Art.ShaderLook.Factory);
            if (stage == "vorher" || stage == "ohne_konturen") look.contours = false;
            if (stage == "vorher" || stage == "ohne_raster") look.dots = false;
            if (stage == "vorher" || stage == "ohne_tusche") look.ink = false;
            if (stage == "ohne_verschleiss") { look.wear = 0; look.rust = 0; look.scratches = 0; look.relief = 0; look.roughness = 0; }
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
            if (landscape && landscape.Flora && landscape.Flora.Renderer) landscape.Flora.Renderer.DrawFor(camera.transform.position);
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
