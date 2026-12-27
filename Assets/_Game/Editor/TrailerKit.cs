using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Camera and frame capture for the game trailer (play mode only). Freezes the player, borrows the player camera and
    /// writes every rendered frame of a shot as a numbered JPG on a fixed clock, so slow rendering never shows in the film.
    /// Never on a session worth keeping: call <see cref="Protect"/> before entering play mode, it keeps the real saves away.
    /// </summary>
    public static class TrailerKit
    {
        public static EarthMining Miner;
        public static Camera View;
        public static Vector3 Eye, Target;
        public static float Fov = 60, Roll;
        /// <summary>Up of the picture; zero = away from the planet centre (orbit shots give their own).</summary>
        public static Vector3 UpHint;
        /// <summary>False: the game moves the camera itself (first person, cutscene); the kit only records.</summary>
        public static bool OwnCamera = true;
        /// <summary>The frozen player travels with the camera (loading, sun); off while the player sits in a vehicle.</summary>
        public static bool MoveBody = true;
        /// <summary>0 = the planet's sky, 1 = open space with stars and clear air.</summary>
        public static float Space = -1;
        public static float Haze = -1;
        public static bool Busy { get; private set; }
        public static string Log = string.Empty;
        private static bool hooked;

        public static void Protect(string saveFolder)
        {
            Directory.CreateDirectory(saveFolder);
            ExpeditionCrew.AutosaveSuspended = true;
            SaveSlots.FolderOverride = saveFolder;
        }

        public static void Begin(int width = 1920, int height = 1080)
        {
            Application.runInBackground = true;
            UiScreenshotRunner.SetGameViewSize(width, height);
            Miner = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            View = Miner.GetComponentInChildren<Camera>();
            Hud(false);
            Freeze(true);
            Eye = View.transform.position;
            Target = Eye + View.transform.forward * 10;
            Log = string.Empty;
            Busy = false;
            if (!hooked) { Application.onBeforeRender += Apply; hooked = true; }
        }

        public static void Hud(bool on)
        {
            var hud = Miner.GetComponent<UI.EarthHud>();
            if (hud && hud.CanvasRoot)
            {
                var group = hud.CanvasRoot.GetComponent<CanvasGroup>();
                if (!group) group = hud.CanvasRoot.gameObject.AddComponent<CanvasGroup>();
                group.alpha = on ? 1 : 0;
            }
        }

        /// <summary>Frozen: no controller, no gravity, no tool in the picture.</summary>
        public static void Freeze(bool on)
        {
            var body = Miner.GetComponent<Rigidbody>();
            body.interpolation = on ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            body.isKinematic = on;
            Miner.GetComponent<Player.RadialPlayer>().enabled = !on;
            foreach (var r in Miner.Equipment.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = on;
            OwnCamera = on;
        }

        public static Vector3 Centre => Miner.Planet.transform.position;
        public static Vector3 Up(Vector3 world) => (world - Centre).normalized;
        public static Vector3 Flat(Vector3 direction, Vector3 at) => Vector3.ProjectOnPlane(direction, Up(at)).normalized;

        /// <summary>Terrain surface (as it is now) under a world point.</summary>
        public static Vector3 Ground(Vector3 world, float from = 60)
        {
            Vector3 up = Up(world);
            return Miner.Placement.Ground.Cast(world + up * from, -up, from * 3, out float d, out _) ? world + up * (from - d) : world;
        }

        public static Vector3 Site(string name, Vector3 offset)
        {
            Miner.Planet.Earth.Baked.TryGetSite(name, out var s);
            return Miner.Planet.transform.TransformPoint(s.Position + s.Rotation * offset);
        }

        public static void Look(Vector3 eye, Vector3 target, float fov = 60) { Eye = eye; Target = target; Fov = fov; }

        /// <summary>Loads terrain, towns and plants round a point at once (before a shot).</summary>
        public static void Load(Vector3 world, float radius = 104)
        {
            Apply();
            var landscape = UnityEngine.Object.FindFirstObjectByType<EarthLandscape>();
            if (landscape)
            {
                if (landscape.Settlements) landscape.Settlements.Refresh();
                if (landscape.Decoration) landscape.Decoration.RefreshNow();
            }
            Miner.Planet.EnsureLoadedAround(world, radius);
            Miner.Planet.FlushAllNow();
            if (landscape) landscape.RefreshView(Eye);
        }

        internal static void Apply()
        {
            if (!Application.isPlaying || !View || !Miner) return;
            if (Space >= 0) { PlanetAtmosphere.SetSpace(Space); View.farClipPlane = 6500; }
            if (Haze >= 0) PlanetAtmosphere.SetHazeThinning(Haze);
            if (!OwnCamera) return;
            Vector3 up = UpHint.sqrMagnitude > .01f ? UpHint.normalized : Up(Eye);
            Vector3 forward = Target - Eye;
            if (forward.sqrMagnitude < 1e-6f) return;
            if (Vector3.Cross(forward.normalized, up).sqrMagnitude < 1e-3f) up = View.transform.up;
            var body = Miner.GetComponent<Rigidbody>();
            Vector3 feet = Eye - Up(Eye) * 1.6f;
            Vector3 flat = Vector3.ProjectOnPlane(forward, Up(Eye));
            var turn = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat, Up(Eye)) : Miner.transform.rotation;
            if (MoveBody)
            {
                body.position = feet; body.rotation = turn;
                Miner.transform.SetPositionAndRotation(feet, turn);
            }
            View.transform.SetPositionAndRotation(Eye, Quaternion.LookRotation(forward, up) * Quaternion.Euler(0, 0, Roll));
            View.fieldOfView = Fov;
        }

        /// <summary>
        /// Records a shot: <paramref name="step"/> gets the seconds since its start every frame (after Update, before
        /// LateUpdate). <paramref name="settle"/> seconds run before the first frame is kept, with step(0).
        /// </summary>
        public static void Shoot(string folder, float seconds, Action<float> step, float settle = .5f, int fps = 60, int every = 1, Action done = null) =>
            Miner.StartCoroutine(Record(folder, seconds, step, settle, fps, every, done));

        private static IEnumerator Record(string folder, float seconds, Action<float> step, float settle, int fps, int every, Action done)
        {
            while (Busy) yield return null;
            Busy = true;
            if (Directory.Exists(folder)) foreach (var old in Directory.GetFiles(folder, "*.jpg")) File.Delete(old);
            Directory.CreateDirectory(folder);
            Time.captureFramerate = fps;
            bool failed = false;
            void Do(float t)
            {
                if (failed) return;
                try { step?.Invoke(t); }
                catch (Exception e) { failed = true; Log += folder + ": " + e + "\n"; }
                Apply();
            }
            for (int i = 0; i < settle * fps; i++) { yield return null; Do(0); }
            var end = new WaitForEndOfFrame();
            int frames = Mathf.RoundToInt(seconds * fps), kept = 0;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                Do(i / (float)fps);
                yield return end;
                if (i % every != 0) continue;
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, (kept++).ToString("D5") + ".jpg"), shot.EncodeToJPG(95));
                UnityEngine.Object.Destroy(shot);
            }
            Time.captureFramerate = 0;
            Log += $"{Path.GetFileName(folder)}: {kept} Bilder\n";
            Busy = false;
            done?.Invoke();
        }

        // ------------------------------------------------------------------ digging

        /// <summary>Cells of a hole in the order they go; <see cref="Advance"/> digs up to a share of them.</summary>
        public sealed class Hole
        {
            private readonly List<Vector3Int> cells = new List<Vector3Int>();
            private int next;
            public Vector3 Centre;
            public int Count => cells.Count;

            /// <summary>
            /// Terraced crater round a world point: the rim grows from <paramref name="start"/> to <paramref name="radius"/>
            /// metres while the floor goes down in benches of <paramref name="bench"/> metres; <paramref name="slope"/> = metres in per metre down.
            /// </summary>
            public Hole(Vector3 world, float radius, float depth, float bench = 8, float slope = 1.1f, float ragged = 5)
            {
                Centre = world;
                var planet = Miner.Planet;
                Vector3 local = planet.transform.InverseTransformPoint(world), axis = local.normalized;
                float top = planet.Earth.SurfaceRadius(axis);
                float angle = radius / top;
                Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right).normalized, other = Vector3.Cross(axis, side);
                var keyed = new List<KeyValuePair<float, Vector3Int>>();
                Vector3 low = local - Vector3.one * (radius + depth + 30), high = local + Vector3.one * (radius + depth + 30);
                for (int x = Mathf.FloorToInt(low.x); x <= high.x; x++)
                for (int y = Mathf.FloorToInt(low.y); y <= high.y; y++)
                for (int z = Mathf.FloorToInt(low.z); z <= high.z; z++)
                {
                    Vector3 p = new Vector3(x + .5f, y + .5f, z + .5f);
                    float r = p.magnitude;
                    if (r < top - depth || r > top + 45) continue;
                    float dot = Vector3.Dot(p, axis) / r;
                    if (dot <= 0) continue;
                    float rho = Mathf.Acos(Mathf.Min(1, dot)) * top;
                    float turn = Mathf.Atan2(Vector3.Dot(p, other), Vector3.Dot(p, side));
                    rho += Mathf.Sin(turn * 3 + 1) * ragged + Mathf.Sin(turn * 7 + 4) * ragged * .4f;
                    float down = Mathf.Max(0, top - r);
                    int level = Mathf.FloorToInt(down / bench);
                    float limit = radius - level * bench * slope;
                    if (rho > limit) continue;
                    // Time a cell goes: outer cells of a level late, deeper levels follow the ones above.
                    float when = rho + level * bench * slope;
                    keyed.Add(new KeyValuePair<float, Vector3Int>(when, new Vector3Int(x, y, z)));
                }
                keyed.Sort((a, b) => a.Key.CompareTo(b.Key));
                foreach (var k in keyed) cells.Add(k.Value);
                Radius = radius;
            }

            public readonly float Radius;

            /// <summary>Digs up to this share of the final radius (0..1) and meshes it at once. Trees go with their ground.</summary>
            public void Advance(float share, bool flush = true)
            {
                DeveloperModeTaint();
                int until = Mathf.Min(cells.Count, Mathf.RoundToInt(cells.Count * Mathf.Clamp01(share)));
                if (until <= next) return;
                var pack = new HarvestInventory(10000000L * HarvestInventory.CubicMetre);
                var planet = Miner.Planet;
                using (planet.Batch())
                    for (; next < until; next++) planet.TryMine(pack, cells[next], out _);
                if (flush) planet.FlushAllNow();
            }
        }

        private static void DeveloperModeTaint() => Miner.GetComponent<DeveloperMode>().SetCredits(Miner.Elevator.Freight.Credits);

        public static int ClearPlants(Vector3 world, float radius) => (int)Call(Miner, "ClearPlants", world, radius, false);

        /// <summary>Digs a ball with the picture of a tool (lumps fly by <paramref name="style"/>); returns the cells dug.</summary>
        public static int Ball(Vector3 world, float radius, BreakStyle style, Vector3 focusWorld)
        {
            var planet = Miner.Planet;
            Vector3 centre = planet.transform.InverseTransformPoint(world), focus = planet.transform.InverseTransformPoint(focusWorld);
            var pack = new HarvestInventory(10000000L * HarvestInventory.CubicMetre);
            int dug = 0, reach = Mathf.CeilToInt(radius);
            var source = new BreakSource(style, focus, (centre - focus).normalized, radius, Mathf.RoundToInt(4.2f * radius * radius * radius));
            var scope = (IDisposable)Call(planet, "Breaking", source);
            using (planet.Batch())
            {
                var middle = Vector3Int.FloorToInt(centre);
                for (int x = -reach; x <= reach; x++)
                for (int y = -reach; y <= reach; y++)
                for (int z = -reach; z <= reach; z++)
                {
                    var cell = middle + new Vector3Int(x, y, z);
                    if (((Vector3)cell + Vector3.one * .5f - centre).sqrMagnitude > radius * radius) continue;
                    if (planet.TryMine(pack, cell, out _)) dug++;
                }
            }
            scope.Dispose();
            return dug;
        }

        // ------------------------------------------------------------------ crew

        public static Characters.CharacterAvatar Crew(int who, Vector3 ground, Vector3 facing, int tool = -1)
        {
            var avatar = Characters.CharacterAvatar.Create("Trailer-Crew " + who, Miner.Elevator.Models, Characters.CharacterLook.Default(who),
                Finish(), null, false);
            Stand(avatar, ground, facing);
            if (tool >= 0) avatar.HoldTool(tool);
            avatar.Rig.PlantFeet(true, true);
            foreach (var animator in avatar.GetComponentsInChildren<Animator>(true)) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return avatar;
        }

        private static Material Finish()
        {
            var method = typeof(Art.ModelLibrary).Assembly.GetType("PlanetHarvest.Art.FieldProps").GetMethod("Finish",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            var parameters = method.GetParameters();
            var values = new object[parameters.Length];
            for (int i = 0; i < values.Length; i++) values[i] = parameters[i].DefaultValue;
            return (Material)method.Invoke(null, values);
        }

        public static void Stand(Characters.CharacterAvatar avatar, Vector3 near, Vector3 facing)
        {
            Vector3 at = Ground(near, 12);
            avatar.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Flat(facing, at), Up(at)));
        }

        // ------------------------------------------------------------------ vehicles (rider 1: a crew mate, the camera stays free)

        public static Transform Ride(Vehicles.VehicleKind kind, Vector3 ground, Vector3 facing, int level = -1)
        {
            var bay = Miner.Vehicles;
            Call(bay, "SetOwned", kind, true);
            Call(bay, "SetLevel", kind, level < 0 ? Vehicles.VehicleBay.MaxLevelOf(kind) : level);
            Vector3 at = Ground(ground) + Up(ground) * .5f;
            var turn = Quaternion.LookRotation(Flat(facing, at), Up(at));
            Call(bay, "SetPose", kind, at, turn);
            bay.Body(kind).SetPositionAndRotation(at, turn);
            bay.TryMount(kind, 1, at);
            return bay.Body(kind);
        }

        public static void Drive(Vehicles.VehicleKind kind, float turn, float forward, float lift, bool dig)
        {
            var driver = Miner.Vehicles.Driver(kind);
            if (dig && driver.Control.Modes && driver.Mode != Vehicles.HeavyMode.Work) Call(Miner.Vehicles, "SetMode", kind, Vehicles.HeavyMode.Work);
            Call(driver, "Remote", new Vector2(turn, forward), lift, dig ? 1 : 0);
        }

        // ------------------------------------------------------------------ first person

        private static UnityEngine.InputSystem.Keyboard keys;
        private static UnityEngine.InputSystem.Mouse mouse;

        /// <summary>Simulated input of the local player: keys held and the left button.</summary>
        public static void Input(bool fire, params UnityEngine.InputSystem.Key[] held)
        {
            if (keys == null)
            {
                UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode =
                    UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keys = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
                mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            }
            mouse.MakeCurrent();
            keys.MakeCurrent();
            var state = new UnityEngine.InputSystem.LowLevel.MouseState();
            if (fire) state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, state);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState(held));
        }

        public static void DropInput()
        {
            if (keys != null) UnityEngine.InputSystem.InputSystem.RemoveDevice(keys);
            if (mouse != null) UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
            keys = null; mouse = null;
        }

        /// <summary>Puts the living player somewhere, eyes on a target, a tool in the hand.</summary>
        public static void FirstPerson(Vector3 ground, Vector3 target, Player.MiningTool tool)
        {
            Freeze(false);
            Vector3 at = Ground(ground, 12) + Up(ground) * 1.15f;
            Miner.Place(Station.CrewLocation.Planet, at, Quaternion.LookRotation(Flat(target - at, at), Up(at)));
            Aim(target);
            var equipment = Miner.Equipment;
            equipment.Compose(false);
            equipment.Select(Mathf.Max(0, equipment.IndexOf(Player.HotbarEntry.ForTool(tool))), Miner.Inventory);
        }

        /// <summary>Turns body and eyes of the living player towards a world point.</summary>
        public static void Aim(Vector3 target)
        {
            // As the mouse would: the body takes the yaw with its next physics step, the eyes show the whole turn at once.
            // Setting the body's rotation directly fights the controller and turns the view in jolts.
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var player = Miner.GetComponent<Player.RadialPlayer>();
            Vector3 eye = View.transform.position, up = Up(eye);
            var body = Miner.GetComponent<Rigidbody>();
            Vector3 way = (target - eye).normalized, flat = Vector3.ProjectOnPlane(way, up).normalized;
            float pitch = -Mathf.Asin(Mathf.Clamp(Vector3.Dot(way, up), -1, 1)) * Mathf.Rad2Deg;
            float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(body.rotation * Vector3.forward, up), flat, up);
            typeof(Player.RadialPlayer).GetField("pendingYaw", hidden).SetValue(player, yaw);
            typeof(Player.RadialPlayer).GetField("pitch", hidden).SetValue(player, pitch);
            var eyes = (Transform)typeof(Player.RadialPlayer).GetField("eyes", hidden).GetValue(player);
            if (eyes) eyes.rotation = Quaternion.LookRotation(flat, up) * Quaternion.Euler(pitch, 0, 0);
        }

        public static void Focus(params Vector3[] points)
        {
            foreach (var p in points) { var go = new GameObject("Trailer-Fokus"); go.transform.position = p; Voxel.VoxelPlanet.AddFocus(go.transform); }
        }

        /// <summary>Smooth start and stop, 0..1.</summary>
        public static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        public static object Get(object target, string field)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var f = type.GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (f != null) return f.GetValue(target);
                var p = type.GetProperty(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (p != null) return p.GetValue(target);
            }
            throw new MissingFieldException(field);
        }

        public static object Call(object target, string method, params object[] arguments)
        {
            foreach (var m in target.GetType().GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
                if (m.Name == method && m.GetParameters().Length == arguments.Length) return m.Invoke(target, arguments);
            throw new MissingMethodException(method);
        }
    }
}
