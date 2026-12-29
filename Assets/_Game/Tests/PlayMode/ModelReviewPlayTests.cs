using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Review pictures of the vehicles, tools, the workshop assembly and the breaking ground in the running game. They are
    /// taken only while <see cref="GameDriver.EvidenceFlag"/> exists; otherwise every test is skipped before it loads
    /// anything. The asserts only guard the setup, nothing here judges a picture.
    /// </summary>
    public class ModelReviewPlayTests
    {
        private static readonly VehicleKind[] AllVehicles = (VehicleKind[])Enum.GetValues(typeof(VehicleKind));
        private static readonly MiningTool[] AllTools = (MiningTool[])Enum.GetValues(typeof(MiningTool));

        /// <summary>Game speed around pictures of short moments: writing a picture then takes little game time.</summary>
        private const float Slow = .2f;
        /// <summary>Game speed while a picture of a pose is written: the pose practically stands still.</summary>
        private const float Frozen = .02f;

        /// <summary>The tools whose inner motion is pictured step by step (Rev09).</summary>
        private static readonly MiningTool[] AlienTools =
        {
            MiningTool.ResonanceFork, MiningTool.PlasmaLash, MiningTool.GravityGrapple, MiningTool.PhaseSplitter,
            MiningTool.NaniteSwarm, MiningTool.SingularityLauncher
        };

        private readonly List<Vector3> used = new List<Vector3>();
        private Gamepad pad;
        private Figure figure;
        private bool paced;
        private int oldSync, oldRate;

        private static void OnlyWithPictures()
        {
            if (!GameDriver.EvidenceOn) Assert.Ignore("review pictures are off");
        }

        [SetUp]
        public void Prepare()
        {
            used.Clear();
            pad = null;
            figure = null;
            paced = false;
        }

        /// <summary>Also cleans up after a failure inside a nested coroutine, which never reaches a finally block.</summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var view in Object.FindObjectsByType<FreeView>(FindObjectsSortMode.None)) Object.DestroyImmediate(view.gameObject);
            if (figure) Object.DestroyImmediate(figure.gameObject);
            if (pad != null) InputSystem.RemoveDevice(pad);
            pad = null;
            if (paced)
            {
                QualitySettings.vSyncCount = oldSync;
                Application.targetFrameRate = oldRate;
                paced = false;
            }
            GameDriver.DisposeCurrent();
        }

        // ------------------------------------------------------------------ free camera

        /// <summary>
        /// Shows the game from a free place while the player goes on playing: the player's camera stands there only from its
        /// LateUpdate to the end of the rendering, so aiming, driving and digging see the usual pose.
        /// <see cref="GameDriver.EvidenceFrom"/> switches the player off instead, which ends every held key and tool.
        /// Runs before the grass, the plants and the lumps (order 200), which cull with this camera.
        /// </summary>
        [DefaultExecutionOrder(150)]
        private sealed class FreeView : MonoBehaviour
        {
            private EarthMining miner;
            private Func<(Vector3 eye, Vector3 target)> pose;
            private Camera lens;
            private Canvas hud;
            private bool outdoors, away, focus;
            private Vector3 localPosition;
            private Quaternion localRotation;
            private readonly List<Renderer> hidden = new List<Renderer>();

            public void Begin(EarthMining owner, Func<(Vector3 eye, Vector3 target)> where, bool overGround)
            {
                miner = owner;
                pose = where;
                outdoors = overGround;
                lens = owner.GetComponentInChildren<Camera>();
                var root = owner.GetComponent<UI.EarthHud>().CanvasRoot;
                hud = root ? root.GetComponent<Canvas>() : null;
                if (hud) hud.enabled = false;
                // The tool in front of the lens belongs to the first-person view.
                foreach (var part in owner.Equipment.GetComponentsInChildren<Renderer>(true))
                {
                    if (part.forceRenderingOff) continue;
                    part.forceRenderingOff = true;
                    hidden.Add(part);
                }
                RenderPipelineManager.endContextRendering += Rendered;
            }

            private void LateUpdate()
            {
                if (!lens || pose == null) return;
                Back();
                var (eye, target) = pose();
                Vector3 up = (eye - miner.Planet.transform.position).normalized;
                if (outdoors) eye = Lifted(miner, eye);
                transform.position = eye;
                if (!focus && Vector3.Distance(eye, miner.transform.position) > 40)
                {
                    focus = true;
                    VoxelPlanet.AddFocus(transform);
                }
                var view = lens.transform;
                localPosition = view.localPosition;
                localRotation = view.localRotation;
                away = true;
                view.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, up));
            }

            private void Rendered(ScriptableRenderContext context, List<Camera> cameras)
            {
                if (cameras.Contains(lens)) Back();
            }

            // Only needed when a frame was not rendered.
            private void FixedUpdate() => Back();
            private void Update() => Back();

            private void Back()
            {
                if (!away) return;
                away = false;
                if (!lens) return;
                lens.transform.localPosition = localPosition;
                lens.transform.localRotation = localRotation;
            }

            private void OnDestroy()
            {
                RenderPipelineManager.endContextRendering -= Rendered;
                Back();
                if (focus) VoxelPlanet.RemoveFocus(transform);
                foreach (var part in hidden) if (part) part.forceRenderingOff = false;
                if (hud) hud.enabled = true;
            }
        }

        /// <summary>The camera never stands inside the rock (same rule as GameDriver.EvidenceFrom).</summary>
        private static Vector3 Lifted(EarthMining miner, Vector3 eye)
        {
            Vector3 up = (eye - miner.Planet.transform.position).normalized;
            return miner.Placement.Ground.Cast(eye + up * 40, -up, 80, out float distance, out _) && distance < 41.5f
                ? eye + up * (41.5f - distance) : eye;
        }

        private FreeView Open(GameDriver game, Func<(Vector3 eye, Vector3 target)> pose, bool outdoors = true)
        {
            var view = new GameObject("Freie Kamera").AddComponent<FreeView>();
            view.Begin(game.Miner, pose, outdoors);
            if (figure) figure.Shown = true;
            return view;
        }

        private void Close(FreeView view)
        {
            if (figure) figure.Shown = false;
            if (view) Object.Destroy(view.gameObject);
        }

        private IEnumerator Shot(GameDriver game, string name, Func<(Vector3 eye, Vector3 target)> pose, float settle, bool outdoors = true)
        {
            var view = Open(game, pose, outdoors);
            yield return null;
            yield return GameDriver.Evidence(name, settle);
            Close(view);
            yield return null;
        }

        // ------------------------------------------------------------------ the player's figure

        /// <summary>
        /// The local player has no body of their own in the game. For the pictures from outside this stand-in is put at
        /// their place and driven like the figure of a crew member (ExpeditionCrew.DriveFigure).
        /// </summary>
        [DefaultExecutionOrder(100)]
        private sealed class Figure : MonoBehaviour
        {
            public EarthMining Miner;
            public CharacterAvatar Avatar;
            public MiningTool Tool;
            /// <summary>Seen only by the free camera, never from inside the head.</summary>
            public bool Shown;

            private void LateUpdate()
            {
                transform.SetPositionAndRotation(Miner.transform.position, Miner.transform.rotation);
                var rig = Avatar.Rig;
                if (!rig) return;
                var equipment = Miner.Equipment;
                rig.SetGrounded(true);
                rig.Observe(transform.position, transform.rotation, Time.time);
                rig.SetToolState(equipment.Tools.Level(Tool), equipment.Preparing, equipment.ToolOut);
                Avatar.HoldTool((int)Tool);
                rig.SetUpper(equipment.Working ? UpperAction.Drill : UpperAction.Hold);
                rig.SetMode(BodyMode.Ground);
                foreach (var part in GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = !Shown;
            }
        }

        private void StandIn(GameDriver game, MiningTool tool)
        {
            var avatar = CharacterAvatar.Create("Pruef-Figur", game.Miner.Elevator.Models, CharacterProfile.Current.Look,
                new Material(Resources.Load<Shader>("FieldFinish")));
            avatar.transform.SetPositionAndRotation(game.Miner.transform.position, game.Miner.transform.rotation);
            figure = avatar.gameObject.AddComponent<Figure>();
            figure.Miner = game.Miner;
            figure.Avatar = avatar;
            figure.Tool = tool;
        }

        // ------------------------------------------------------------------ places

        private static Vector3 UpAt(GameDriver game, Vector3 world) => (world - game.Miner.Planet.transform.position).normalized;

        private static Vector3 OnGround(GameDriver game, Vector3 world)
        {
            var planet = game.Miner.Planet;
            Vector3 up = UpAt(game, world);
            planet.EnsureLoadedAround(world, 16);
            if (game.Miner.Placement.Ground.Cast(world + up * 40, -up, 80, out float distance, out _)) return world + up * (40 - distance);
            Vector3 n = planet.transform.InverseTransformPoint(world).normalized;
            return planet.transform.TransformPoint(n * planet.Earth.SurfaceRadius(n));
        }

        private static void Stand(GameDriver game, Vector3 world, Vector3 forward)
        {
            Vector3 up = UpAt(game, world);
            game.Miner.Place(Station.CrewLocation.Planet, OnGround(game, world) + up * 1.2f,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, up).normalized, up));
        }

        /// <summary>No leaf in front of the lens or the tool: a plant would take the press of a tool.</summary>
        private static void ClearPlants(GameDriver game, Vector3 world, float radius)
        {
            if (game.Miner.Flora) game.Miner.Flora.Clear(OnGround(game, world), radius, false);
        }

        /// <summary>A crown reaches this far (m) from the foot of its tree, which is all <see cref="ClearPlants"/> asks for.</summary>
        private const float Crown = 8;

        /// <summary>
        /// No plant between camera and subject: takes away what grows round the subject (<paramref name="room"/> metres) and
        /// in the cone from there to the eye, and the same all along <paramref name="way"/> for a subject that moves on.
        /// Works on the untouched surface, where the plants stand, so it neither casts rays nor meshes far ground.
        /// </summary>
        private static void ClearSight(GameDriver game, Vector3 eye, Vector3 subject, float room, Vector3 way = default)
        {
            var flora = game.Miner.Flora;
            if (!flora) return;
            var planet = game.Miner.Planet;
            int across = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(eye, subject) / Crown)), along = Mathf.CeilToInt(way.magnitude / Crown);
            for (int a = 0; a <= along; a++)
            for (int i = 0; i <= across; i++)
            {
                float t = i / (float)across;
                Vector3 at = Vector3.Lerp(subject, eye, t) + (along > 0 ? way * (a / (float)along) : Vector3.zero);
                Vector3 n = planet.transform.InverseTransformPoint(at).normalized;
                flora.Clear(planet.transform.TransformPoint(n * planet.Earth.SurfaceRadius(n)), Mathf.Lerp(room, 0, t) + Crown, false);
            }
        }

        /// <summary>
        /// Nothing solid (rock, cannon, bridges, buildings) between the place where a camera would really stand and its
        /// subject. Plants and vehicles do not count: the ones are cleared, the others are the subject.
        /// </summary>
        private static bool Sees(GameDriver game, Vector3 eye, Vector3 subject)
        {
            int solid = Planets.Placement.PhysicsLayers.ProjectileMask;
            eye = Lifted(game.Miner, eye);
            Vector3 way = eye - subject;
            float length = way.magnitude, skip = Mathf.Min(1.5f, length * .25f);
            way /= Mathf.Max(1e-3f, length);
            return !Physics.CheckSphere(eye, .6f, solid, QueryTriggerInteraction.Ignore) &&
                !Physics.SphereCast(subject + way * skip, .3f, way, out _, length - skip, solid, QueryTriggerInteraction.Ignore);
        }

        /// <summary>1 (right) or -1 (left): the side of a vehicle from which the camera sees its subject, the right one if both do.</summary>
        private static float OpenSide(GameDriver game, Func<float, (Vector3 eye, Vector3 target)> pose)
        {
            var (eye, target) = pose(1);
            if (Sees(game, eye, target)) return 1;
            (eye, target) = pose(-1);
            return Sees(game, eye, target) ? -1 : 1;
        }

        /// <summary>
        /// Ground point of an unused dry place, on the meadow if there is one, at least <paramref name="tilt"/> degrees from
        /// the landing site and <paramref name="clear"/> metres from the cannon.
        /// </summary>
        private Vector3 Fresh(GameDriver game, float tilt, float clear = 22)
        {
            var planet = game.Miner.Planet;
            var earth = planet.Earth;
            Vector3 spare = Vector3.zero;
            for (int ring = 0; ring < 4; ring++)
            for (int i = 0; i < 24; i++)
            {
                Vector3 n = (Quaternion.AngleAxis(i * 15, earth.SpawnDirection) *
                    (Quaternion.AngleAxis(tilt + ring * 5, Vector3.right) * earth.SpawnDirection)).normalized;
                Vector3 at = planet.transform.TransformPoint(n * earth.SurfaceRadius(n));
                if (earth.InLakeBasin(n, out _) || Vector3.Distance(at, game.Miner.Elevator.transform.position) < clear) continue;
                if (used.Exists(other => Vector3.Distance(other, at) < 11)) continue;
                if (earth.BiomeAt(n) == Planets.SurfaceBiome.Meadow)
                {
                    used.Add(at);
                    return OnGround(game, at);
                }
                if (spare == Vector3.zero) spare = at;
            }
            Assert.AreNotEqual(Vector3.zero, spare, "a dry place for the picture");
            used.Add(spare);
            return OnGround(game, spare);
        }

        /// <summary>Notes the moment the first lumps fly after it was created.</summary>
        private sealed class BreakClock
        {
            private readonly GroundBreakRenderer breaks;
            private readonly long made;
            public float At { get; private set; } = -1;

            public BreakClock(GameDriver game)
            {
                breaks = game.Miner.GroundBreaks;
                made = breaks.Made;
            }

            public bool Broken
            {
                get
                {
                    if (At < 0 && breaks.Made > made) At = Time.time;
                    return At >= 0;
                }
            }
        }

        private static IEnumerator WaitForBreak(BreakClock clock, float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end && !clock.Broken;) yield return null;
        }

        private static IEnumerator WaitUntil(float time)
        {
            while (Time.time < time) yield return null;
        }

        // ------------------------------------------------------------------ 1 vehicles

        private static IEnumerator Board(GameDriver game, VehicleKind kind)
        {
            var miner = game.Miner;
            var body = miner.Vehicles.Body(kind);
            miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            if (miner.Riding != kind)
            {
                // E may belong to the teleport pad when the vehicle is parked beside it.
                for (int i = 0; i < 3 && miner.Menu != FieldMenu.Closed; i++) miner.CloseMenu();
                miner.Vehicles.TryMount(kind, miner.RiderId, miner.transform.position);
                yield return new WaitForSeconds(.2f);
            }
            Assert.AreEqual(kind, miner.Riding, "on board");
        }

        private static IEnumerator Unlock(GameDriver game, VehicleKind kind)
        {
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().UnlockVehicle(kind));
            yield return null;
            var body = game.Miner.Vehicles.Body(kind);
            Assert.NotNull(body);
            // Its ground is meshed only near the player.
            Stand(game, body.position + body.right * (VehicleBay.Spec(kind).Size.x * .5f + 4), -body.right);
            Vector3 last = body.position;
            float still = 0;
            for (float end = Time.time + 8; Time.time < end && still < .6f;)
            {
                yield return null;
                still = Vector3.Distance(last, body.position) < .01f ? still + Time.deltaTime : 0;
                last = body.position;
            }
        }

        private static IEnumerator ToMode(GameDriver game, VehicleKind kind, HeavyMode mode)
        {
            yield return game.Press(Key.R);
            float limit = HeavyControl.Profile(kind).ArmSeconds + 3;
            for (float end = Time.time + limit; Time.time < end && game.Miner.Vehicles.Mode(kind) != mode;) yield return null;
            if (game.Miner.Vehicles.Mode(kind) != mode) Debug.LogWarning($"[Bilder] {kind}: mode {game.Miner.Vehicles.Mode(kind)} instead of {mode}");
        }

        /// <summary>
        /// A picture <paramref name="after"/> seconds (game time) after the next lumps fly, with the ground still coming apart.
        /// The keys stay held.
        /// </summary>
        private IEnumerator LumpShot(GameDriver game, string name, Func<(Vector3 eye, Vector3 target)> pose, float after, params Key[] keys)
        {
            var view = Open(game, pose);
            yield return null;
            var clock = new BreakClock(game);
            game.Hold(keys);
            yield return WaitForBreak(clock, 7);
            if (clock.Broken)
            {
                Time.timeScale = Slow;
                yield return WaitUntil(clock.At + after);
            }
            else Debug.LogWarning($"[Bilder] {name}: no lumps while digging");
            yield return GameDriver.Evidence(name, 0);
            Time.timeScale = 1;
            Close(view);
            yield return null;
        }

        /// <summary>
        /// Digs with held keys: first the tool at the ground with the first lumps in the air (<paramref name="close"/>, may
        /// be null), then the whole vehicle about a second after lumps flew.
        /// </summary>
        private IEnumerator DigShot(GameDriver game, VehicleKind kind, Func<(Vector3 eye, Vector3 target)> pose,
            Func<(Vector3 eye, Vector3 target)> close, float after, params Key[] keys)
        {
            if (close != null) yield return LumpShot(game, $"fahrzeug_{kind}_4c_boden", close, after, keys);
            var clock = new BreakClock(game);
            game.Hold(keys);
            yield return WaitForBreak(clock, 7);
            if (!clock.Broken) Debug.LogWarning($"[Bilder] {kind}: no lumps while digging");
            yield return new WaitForSeconds(1);
            yield return Shot(game, $"fahrzeug_{kind}_4_graebt", pose, .05f);
            game.Release();
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Rev01_Vehicle([ValueSource(nameof(AllVehicles))] VehicleKind kind)
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Unlock(game, kind);
            var body = miner.Vehicles.Body(kind);
            Vector3 size = VehicleBay.Spec(kind).Size;
            float longest = Mathf.Max(size.x, size.y, size.z), far = 1.6f * longest, settle = far > 40 ? 1.5f : .6f;
            Vector3 Middle() => body.position + body.up * (size.y * .45f);
            (Vector3 eye, Vector3 target) From(float right, float up, float forward) =>
                (Middle() + (body.right * right + body.up * up + body.forward * forward).normalized * far, Middle());
            // Clears the whole vehicle and the line to the camera, also over the next metres of its way, and lets the leaves go.
            IEnumerator Clear(float ahead, params (Vector3 eye, Vector3 target)[] views)
            {
                foreach (var view in views)
                {
                    ClearSight(game, view.eye, body.position, longest * .5f, body.forward * ahead);
                    ClearSight(game, view.eye, view.target, 4, body.forward * ahead);
                }
                yield return new WaitForSeconds(1.2f);
            }
            // A named point of the model (its place in the Blender manifest if the model lacks it).
            Func<Vector3> Point(string name, float up, float forward)
            {
                var part = Art.ModelLibrary.Find(body, name);
                return () => part ? part.position : body.position + body.up * up + body.forward * forward;
            }

            yield return Clear(0, From(.6f, .35f, .75f), From(-.6f, .35f, -.75f), From(.9f, .5f, .3f));
            yield return Shot(game, $"fahrzeug_{kind}_1_parkt_vorne", () => From(.6f, .35f, .75f), settle);
            yield return Shot(game, $"fahrzeug_{kind}_2_parkt_hinten", () => From(-.6f, .35f, -.75f), settle);

            if (kind == VehicleKind.DriftCollector)
            {
                // It gathers the nearly full pack of a player on foot nearby.
                Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.Stone, miner.Inventory.Free - 2 * GameDriver.Unit));
                long carried = miner.Inventory.Amount;
                for (float end = Time.time + 3; Time.time < end && miner.Inventory.Amount >= carried;) yield return null;
                if (miner.Inventory.Amount >= carried) Debug.LogWarning($"[Bilder] {kind}: gathered nothing");
                yield return Shot(game, $"fahrzeug_{kind}_4_graebt", () => From(.9f, .5f, .3f), .15f);
            }

            yield return Board(game, kind);
            var driver = miner.Vehicles.Driver(kind);
            Vector3 Nose() => body.position + body.forward * (size.z * .5f);

            if (kind == VehicleKind.BucketWheel)
            {
                // First, on the even parking stand: on uneven ground it does not set its working level.
                yield return ToMode(game, kind, HeavyMode.Work);
                Vector3 Wheel() => driver.HasHub ? driver.HubWorld : Nose() + body.up * 4;
                var hub = Point("Radnabe", 5.4f, 16);
                (Vector3 eye, Vector3 target) Dig(float s) => (Wheel() + body.right * (15 * s) + body.forward * 9 + body.up * 5, Wheel() - body.up * 3);
                (Vector3 eye, Vector3 target) Rim(float s) => (hub() + body.right * (9 * s) + body.forward * 7, hub() - body.up * 3.5f);
                float side = OpenSide(game, Dig), near = OpenSide(game, Rim);
                yield return Clear(8, Dig(side), Rim(near));
                yield return DigShot(game, kind, () => Dig(side), () => Rim(near), .35f, Key.F, Key.W);
                yield return ToMode(game, kind, HeavyMode.Drive);
            }

            yield return Clear(kind == VehicleKind.Leviathan ? 48 : 40, From(1, .2f, .1f));
            game.Hold(Key.W);
            yield return new WaitForSeconds(2);
            yield return Shot(game, $"fahrzeug_{kind}_3_faehrt", () => From(1, .2f, .1f), .05f);
            game.Release();
            yield return new WaitForSeconds(.5f);

            if (kind == VehicleKind.GiantDrill)
            {
                var tip = Point("Bohrpunkt", 2, 6.9f);
                (Vector3 eye, Vector3 target) Dig(float s) => (Nose() + body.right * (9 * s) + body.forward * 4 + body.up * 5, Nose());
                // Beside the 8 m wide cut, high enough to look into it.
                (Vector3 eye, Vector3 target) Bit(float s) => (tip() + body.right * (6.5f * s) + body.forward * 4 + body.up * 5, tip() - body.forward * .5f);
                float side = OpenSide(game, Dig), near = OpenSide(game, Bit);
                yield return Clear(8, Dig(side), Bit(near));
                // No bore mode (#464): the head runs on F, C tips the nose into the ground.
                yield return DigShot(game, kind, () => Dig(side), () => Bit(near), .25f, Key.F, Key.W, Key.C);
            }
            else if (kind == VehicleKind.Leviathan)
            {
                (Vector3 eye, Vector3 target) Dig(float s) => (Nose() + body.right * (32 * s) + body.forward * 22 + body.up * 14, Nose() + body.up * 3);
                // Middle of the bite, as the driver sets it.
                Vector3 Bite() => Nose() + body.up * (size.y * .5f);
                // The mouth from beside the 16 m wide bite and from ahead, both a little above the ground it eats.
                (Vector3 eye, Vector3 target) Ground(float s) => (Bite() + body.right * (17 * s) + body.forward * 12 - body.up * 1.5f, Bite() + body.forward * 3 - body.up * 5);
                (Vector3 eye, Vector3 target) Maw(float s) => (Bite() + body.right * (8 * s) + body.forward * 25, Bite() - body.up * 2);
                var orbit = Point("Orbitpunkt", 15, -28);
                (Vector3 eye, Vector3 target) Cup(float s) => (orbit() + body.right * (9 * s) - body.forward * 8 + body.up * 9, orbit());
                float side = OpenSide(game, Dig);
                yield return Clear(32, Dig(side));
                yield return DigShot(game, kind, () => Dig(side), null, 0, Key.F, Key.W);

                // On its parking level the mouth hangs 9 m over the ground: down until it really sits on it (it eats its way, #579).
                game.Hold(Key.C, Key.F);
                for (float end = Time.time + 6; Time.time < end && driver.SwimDepth < 4;) yield return null;
                game.Release();
                if (driver.SwimDepth < 3.5f) Debug.LogWarning($"[Bilder] {kind}: only {driver.SwimDepth:0.0} m deep");
                float low = OpenSide(game, Ground), front = OpenSide(game, Maw), tail = OpenSide(game, Cup);
                yield return Clear(48, Ground(low), Maw(front), Cup(tail));
                yield return LumpShot(game, $"fahrzeug_{kind}_4c_boden", () => Ground(low), .3f, Key.F, Key.W);
                yield return LumpShot(game, $"fahrzeug_{kind}_4d_schlund", () => Maw(front), .3f, Key.F, Key.W);
                yield return LumpShot(game, $"fahrzeug_{kind}_4e_kelch", () => Cup(tail), .3f, Key.F, Key.W);
                game.Release();
                yield return null;
            }
            else if (kind == VehicleKind.CrystalCrawler)
            {
                for (int i = 0; i < 4 && driver.Pattern != DigPattern.Pulse; i++) yield return game.Press(Key.T);
                if (driver.Pattern != DigPattern.Pulse) Debug.LogWarning($"[Bilder] {kind}: pattern {driver.Pattern} instead of the pulse");
                (Vector3 eye, Vector3 target) Side(float s) => (body.position + body.right * (13 * s) + body.forward * 9 + body.up * 7, body.position + body.forward * 2);
                // The crater is 16 m wide and its middle lies 12 m ahead: crawler and crater side by side.
                (Vector3 eye, Vector3 target) Crater(float s) => (body.position + body.right * (16 * s) + body.forward * 7 + body.up * 9, body.position + body.forward * 7);
                float side = OpenSide(game, Side), across = OpenSide(game, Crater);
                yield return Clear(8, Side(side), Crater(across));
                var clock = new BreakClock(game);
                float start = Time.time;
                game.Hold(Key.F);
                yield return new WaitForSeconds(1.4f);
                yield return Shot(game, $"fahrzeug_{kind}_4_graebt", () => Side(side), .05f);
                yield return WaitUntil(start + HeavyControl.PulseChargeSeconds + .3f);
                // The crater and its lumps come with the release.
                var view = Open(game, () => Crater(across));
                game.Release();
                yield return WaitForBreak(clock, 4);
                if (!clock.Broken) Debug.LogWarning($"[Bilder] {kind}: no lumps after the pulse");
                Time.timeScale = Slow;
                yield return new WaitForSeconds(.3f);
                yield return GameDriver.Evidence($"fahrzeug_{kind}_4b_puls", 0);
                Time.timeScale = 1;
                Close(view);
                yield return null;

                // The swath, dissolved right in front of the mouth: on whole ground beside the crater.
                for (int i = 0; i < 4 && driver.Pattern != DigPattern.Swath; i++) yield return game.Press(Key.T);
                if (driver.Pattern != DigPattern.Swath) Debug.LogWarning($"[Bilder] {kind}: pattern {driver.Pattern} instead of the swath");
                yield return game.HoldFor(5, Key.D);
                (Vector3 eye, Vector3 target) Mouth(float s) => (body.position + body.right * (8 * s) + body.forward * 11 + body.up * 5, body.position + body.forward * 5.5f + body.up);
                float near = OpenSide(game, Mouth);
                yield return Clear(8, Mouth(near));
                yield return LumpShot(game, $"fahrzeug_{kind}_4c_boden", () => Mouth(near), .3f, Key.F, Key.W);
                game.Release();
                yield return null;
            }

            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(kind, miner.Riding, "still on board");
            yield return GameDriver.Evidence($"fahrzeug_{kind}_5_sitz");
        }

        // ------------------------------------------------------------------ 2 tools

        /// <summary>The mine button on a virtual gamepad.</summary>
        private void Attack(bool held) =>
            InputSystem.QueueStateEvent(pad, held ? new GamepadState().WithButton(GamepadButton.West) : new GamepadState());

        private IEnumerator Tap()
        {
            Attack(true);
            yield return null;
            yield return null;
            Attack(false);
            yield return null;
        }

        /// <summary>Stands at a fresh place with the tool in hand, looking at the ground the way the tool needs it.</summary>
        private IEnumerator Ready(GameDriver game, MiningTool tool)
        {
            bool thrown = HandToolCatalog.Input(tool) == ToolInput.Throw;
            Vector3 at = Fresh(game, thrown ? 26 : 12, thrown ? 60 : 22);
            Vector3 up = UpAt(game, at), forward = Vector3.ProjectOnPlane(at - game.Miner.Elevator.transform.position, up).normalized;
            Stand(game, at, forward);
            ClearPlants(game, at, 7);
            if (thrown) ClearPlants(game, at + forward * 22, 14);
            yield return new WaitForSeconds(.8f);
            game.Look(StartPitch(tool));
            yield return null;
            yield return null;
        }

        private static float StartPitch(MiningTool tool)
        {
            switch (HandToolCatalog.Input(tool))
            {
                case ToolInput.Throw: return 0;
                case ToolInput.Plan: return 50;
                case ToolInput.Sweep: return 65;
                default: return 70;
            }
        }

        /// <summary>Uses the tool once up to the moment the ground breaks; <paramref name="active"/> runs while it is in use.</summary>
        private IEnumerator Use(GameDriver game, MiningTool tool, BreakClock clock, Func<IEnumerator> active)
        {
            float charge = HandToolCatalog.Stage(tool, game.Miner.Equipment.Tools.Level(tool)).ChargeSeconds;
            switch (HandToolCatalog.Input(tool))
            {
                case ToolInput.Continuous:
                    Attack(true);   // stays held until the caller lets go
                    yield return WaitForBreak(clock, 4);
                    break;
                case ToolInput.Charge:
                {
                    float start = Time.time;
                    Attack(true);
                    yield return WaitUntil(start + charge * .7f);
                    if (active != null) yield return SlowMoment(active);
                    // Full heat; the plasma drill would overheat .6 s later.
                    yield return WaitUntil(start + charge + .2f);
                    Attack(false);
                    yield return WaitForBreak(clock, 4);
                    break;
                }
                case ToolInput.Sweep:
                {
                    const float from = 65, to = 28, seconds = .8f;
                    Attack(true);
                    yield return null;
                    yield return null;
                    bool pictured = false;
                    for (float t = 0; t < 1; t += Time.deltaTime / seconds)
                    {
                        game.Look(Mathf.Lerp(from, to, t));
                        if (t > .6f && !pictured)
                        {
                            pictured = true;
                            if (active != null) yield return SlowMoment(active);
                        }
                        yield return null;
                    }
                    Attack(false);
                    yield return WaitForBreak(clock, 4);
                    break;
                }
                case ToolInput.Plan:
                    yield return Tap();
                    yield return new WaitForSeconds(.3f);
                    if (active != null) yield return active();
                    yield return Tap();
                    yield return WaitForBreak(clock, 4);
                    break;
                case ToolInput.Throw:
                    yield return Tap();
                    yield return new WaitForSeconds(.15f);
                    if (active != null) yield return SlowMoment(active);
                    yield return WaitForBreak(clock, 10);
                    break;
                default:
                    if (active != null && tool != MiningTool.NaniteSwarm)
                    {
                        // The stroke itself is over in a few frames.
                        Time.timeScale = Slow;
                        Attack(true);
                        yield return null;
                        yield return null;
                        yield return active();
                        Attack(false);
                        yield return null;
                        Time.timeScale = 1;
                    }
                    else yield return Tap();
                    yield return WaitForBreak(clock, 4);
                    break;
            }
        }

        private static IEnumerator SlowMoment(Func<IEnumerator> moment)
        {
            Time.timeScale = Slow;
            yield return moment();
            Time.timeScale = 1;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Rev02_Tool([ValueSource(nameof(AllTools))] MiningTool tool)
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            pad = InputSystem.AddDevice<Gamepad>();
            yield return game.Load();
            var miner = game.Miner;
            miner.Inventory.Resize(50000 * GameDriver.Unit);
            miner.GetComponent<DeveloperMode>().SetToolOwned(tool, true);
            Assert.IsTrue(miner.EquipTool(tool), tool.ToString());
            string name = "werkzeug_" + tool;
            var input = HandToolCatalog.Input(tool);
            // The recharge of these two is long: the picture from outside belongs to the same use.
            bool once = tool == MiningTool.NaniteSwarm || input == ToolInput.Throw;
            (Vector3, Vector3) Outside()
            {
                var self = miner.transform;
                Vector3 chest = self.position + self.up * .25f;
                return (chest + (self.forward * .75f + self.right * .6f + self.up * .28f).normalized * 2.5f, chest);
            }

            yield return Ready(game, tool);
            if (once) StandIn(game, tool);
            yield return GameDriver.Evidence(name + "_1_ruhe");

            IEnumerator Active()
            {
                yield return GameDriver.Evidence(name + "_2_einsatz", 0);
                if (input == ToolInput.Throw) yield return Shot(game, name + "_4_aussen", Outside, 0);
            }
            var clock = new BreakClock(game);
            yield return Use(game, tool, clock, Active);
            if (!clock.Broken) Debug.LogWarning($"[Bilder] {tool}: nothing broke");
            Time.timeScale = Slow;
            if (clock.Broken) yield return WaitUntil(clock.At + .25f);
            yield return GameDriver.Evidence(name + "_3_boden", 0);
            Time.timeScale = 1;
            if (input == ToolInput.Continuous || tool == MiningTool.NaniteSwarm)
            {
                // Still cutting: the button is held, the swarm works on its own.
                yield return new WaitForSeconds(.6f);
                yield return GameDriver.Evidence(name + "_2_einsatz", 0);
                if (tool == MiningTool.NaniteSwarm) yield return Shot(game, name + "_4_aussen", Outside, .05f);
                Attack(false);
                yield return null;
            }
            if (once) yield break;

            // From outside at a fresh place: the first use may have dug the ground away under the player.
            yield return new WaitForSeconds(HandToolCatalog.Stage(tool, miner.Equipment.Tools.Level(tool)).RepeatSeconds + .3f);
            yield return Ready(game, tool);
            StandIn(game, tool);
            yield return new WaitForSeconds(.6f);
            var again = new BreakClock(game);
            var view = Open(game, Outside);
            yield return null;
            yield return Use(game, tool, again, null);
            if (input == ToolInput.Continuous) yield return new WaitForSeconds(.5f);
            Time.timeScale = Slow;
            if (again.Broken) yield return WaitUntil(again.At + .12f);
            yield return GameDriver.Evidence(name + "_4_aussen", 0);
            Time.timeScale = 1;
            Attack(false);
            Close(view);
            yield return null;
        }

        /// <summary>A picture of a pose: the game practically stands still until the file is written.</summary>
        private static IEnumerator Still(string name)
        {
            float speed = Time.timeScale;
            Time.timeScale = Frozen;
            yield return GameDriver.Evidence(name, 0);
            yield return null;   // the long frame that wrote the file still passes slowly
            Time.timeScale = speed;
        }

        private static IEnumerator WaitForPose(string what, Func<bool> reached, float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;)
            {
                if (reached()) yield break;
                yield return null;
            }
            if (!reached()) Debug.LogWarning($"[Bilder] {what}: pose not reached");
        }

        /// <summary>
        /// Five close pictures of an alien tool in the figure's hand over one full use, each taken when the rig of that very
        /// model (CharacterRig.HeldRig, driven like a crew member's) reaches the pose: 1 rest, 2 held ready, 3 the hit at its
        /// peak, 4 falling back, 5 rest again with the charge full. Hive and launcher fire on the press and have no held
        /// pose: their 2 is the hit while it still rises.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Rev09_AlienToolSeries([ValueSource(nameof(AlienTools))] MiningTool tool)
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            pad = InputSystem.AddDevice<Gamepad>();
            yield return game.Load();
            var miner = game.Miner;
            miner.Inventory.Resize(50000 * GameDriver.Unit);
            miner.GetComponent<DeveloperMode>().SetToolOwned(tool, true);
            Assert.IsTrue(miner.EquipTool(tool), tool.ToString());
            string name = $"werkzeug_{tool}_serie_";
            var input = HandToolCatalog.Input(tool);
            var stage = HandToolCatalog.Stage(tool, miner.Equipment.Tools.Level(tool));
            // Up into the air: nothing in reach, so fork and lash rest as well.
            const float idlePitch = -35;

            yield return Ready(game, tool);
            StandIn(game, tool);
            game.Look(idlePitch);
            yield return null;
            yield return null;
            var hand = figure.Avatar.Rig;
            Assert.IsNotNull(hand, "the figure has a rig");
            Assert.IsNotNull(hand.HeldRig, tool + " has a rig in the hand");
            float Weight(RigSource source) => hand.HeldRig.Weight(source);
            // From the right and a little ahead, over the back of the hand; the tool points along the socket.
            (Vector3 eye, Vector3 target) AtTheHand()
            {
                var self = miner.transform;
                Vector3 middle = hand.ToolSocket.position + hand.ToolSocket.forward * .18f;
                return (middle + (self.right * .75f + self.forward * .4f + self.up * .4f).normalized * .7f, middle);
            }

            // Not outdoors: the rule against rock would lift the camera out of the height of the hand.
            var view = Open(game, AtTheHand, false);
            yield return new WaitForSeconds(1);
            yield return WaitForPose(name + 1, () => Weight(RigSource.Mark) < .02f && Weight(RigSource.Shot) < .02f, 3);
            yield return Still(name + 1);

            game.Look(StartPitch(tool));
            yield return new WaitForSeconds(.3f);
            bool held = true;
            switch (input)
            {
                case ToolInput.Charge:
                {
                    float full = Time.time + stage.ChargeSeconds + .2f;
                    Attack(true);
                    yield return WaitUntil(full);
                    break;
                }
                case ToolInput.Sweep:
                    Attack(true);
                    yield return null;
                    yield return null;
                    for (float t = 0; t < 1; t += Time.deltaTime / .8f)
                    {
                        game.Look(Mathf.Lerp(StartPitch(tool), 28, t));
                        yield return null;
                    }
                    break;
                case ToolInput.Plan:
                    yield return Tap();
                    break;
                default:
                    // The fork is ready as soon as rock is in reach; hive and launcher have no such pose.
                    held = tool == MiningTool.ResonanceFork;
                    break;
            }
            if (held)
            {
                yield return WaitForPose(name + 2, () => Weight(RigSource.Mark) > .95f, 3);
                yield return Still(name + 2);
            }

            // The hit rises within a tenth of a second.
            Time.timeScale = Slow;
            if (input == ToolInput.Charge || input == ToolInput.Sweep)
            {
                Attack(false);
                yield return null;
            }
            else yield return Tap();
            if (!held)
            {
                yield return WaitForPose(name + 2, () => Weight(RigSource.Shot) > .4f, 1);
                yield return Still(name + 2);
            }
            float top = 0;
            bool Peak()
            {
                float shot = Weight(RigSource.Shot);
                bool passed = shot > .97f || (top > .3f && shot < top - .02f);
                top = Mathf.Max(top, shot);
                return passed;
            }
            yield return WaitForPose(name + 3, Peak, 1.5f);
            yield return Still(name + 3);
            yield return WaitForPose(name + 4, () => Weight(RigSource.Shot) < .45f, 4);
            yield return Still(name + 4);
            Time.timeScale = 1;

            if (tool == MiningTool.NaniteSwarm) yield return Ready(game, tool);   // the swarm eats the ground under the figure
            game.Look(idlePitch);
            var profile = hand.HeldRig.Spec.Profile;
            yield return WaitForPose(name + 5, () => Weight(RigSource.Shot) < .02f && Weight(RigSource.Drive) < .02f &&
                Weight(RigSource.Mark) < .02f && Weight(RigSource.Charge) > .98f, stage.RepeatSeconds + profile.Hold + profile.SpinDown + 5);
            yield return Still(name + 5);
            Close(view);
            yield return null;
        }

        // ------------------------------------------------------------------ 3, 4 workshop

        /// <summary>Preset "mid", credits, a placed workshop and the vehicle unlocked for ordering (not owned).</summary>
        private static IEnumerator WithWorkshop(GameDriver game, VehicleKind kind)
        {
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            yield return null;
            var freight = miner.Elevator.Freight;
            if (!VehicleBay.Unlocked(kind, freight))
                Assert.IsTrue(developer.SetCampaignStage(Mathf.Max(freight.CompletedContracts, VehicleBay.Spec(kind).RequiredContracts)));
            Assert.IsTrue(developer.SetCredits(100000));
            yield return null;
            Assert.IsTrue(VehicleBay.Unlocked(kind, freight), kind + " can be ordered");
            Assert.IsFalse(miner.Vehicles.Owned(kind), kind + " is not owned yet");

            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            GameDriver.ChooseBuild("workshop");
            yield return null;
            Assert.AreNotEqual(BuildChoice.None, miner.Planner.Active, "preview after Platzieren");
            var planet = miner.Planet.transform;
            Vector3 home = planet.InverseTransformPoint(game.Player.transform.position).normalized;
            bool built = false;
            for (int i = 0; i < 40 && !built; i++)
            {
                Vector3 side = Quaternion.AngleAxis(i * 77, home) * Vector3.Cross(home, Vector3.right).normalized;
                Vector3 n = (home * 150 + side * (4 + i)).normalized;
                Vector3 up = planet.TransformDirection(n);
                miner.Place(Station.CrewLocation.Planet, planet.TransformPoint(n * (miner.Planet.Earth.SurfaceRadius(n) + 1.2f)),
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.forward, up).normalized, up));
                yield return new WaitForSeconds(.2f);
                game.Look(35);
                yield return null;
                miner.Planner.Refresh();
                if (!miner.Planner.HasTarget || !miner.Planner.Preview.Valid) continue;
                yield return game.Press(Key.E);
                yield return null;
                built = true;
            }
            Assert.IsTrue(built, $"no valid site for the workshop: {miner.Planner.Status}");
            GameDriver.Require("Gebäude:workshop");
            Assert.IsTrue(developer.SetCredits(100000));
        }

        private static Transform Hall()
        {
            var model = GameDriver.Require("Gebäude:workshop").transform.Find("Modell");
            Assert.IsNotNull(model, "Gebäude:workshop/Modell fehlt");
            return model;
        }

        /// <summary>Orders at the console like a player and waits until the order has its place.</summary>
        private static IEnumerator Order(GameDriver game, VehicleKind kind)
        {
            var hall = Hall();
            var console = GameDriver.Require("Gebäude:workshop." + BuildingModels.ConsoleName).transform;
            game.Miner.Place(Station.CrewLocation.Planet, console.position + hall.forward * 1.7f + hall.up * 1.25f,
                Quaternion.LookRotation(-hall.forward, hall.up));
            yield return new WaitForSeconds(.5f);
            game.Look(35);
            yield return null;
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(FieldMenu.Building, game.Miner.Menu, $"E at the console opens the workshop: {game.Miner.BuildMessage}");
            GameDriver.Click("Vehicle:" + kind);
            yield return null;
            yield return game.Press(Key.Escape);
            var bay = game.Miner.Vehicles;
            for (float end = Time.time + 4; Time.time < end && !bay.OrderPlace(kind, out _, out _);) yield return null;
            Assert.IsTrue(bay.OrderPlace(kind, out _, out _), $"the order got its place: {bay.OrderStatusKey(kind)}");
        }

        /// <summary>Two pictures at every progress mark. A mark passed during a slow frame is still pictured, a little late.</summary>
        private IEnumerator Marks(GameDriver game, VehicleKind kind, string prefix, float[] marks, bool outdoors,
            Func<(Vector3 eye, Vector3 target)> a, Func<(Vector3 eye, Vector3 target)> b, int extraAfter = -1, Func<IEnumerator> extra = null)
        {
            var bay = game.Miner.Vehicles;
            for (int i = 0; i < marks.Length; i++)
            {
                while (!bay.Owned(kind) && bay.OrderProgress(kind) < marks[i]) yield return null;
                string name = $"{prefix}{i + 1:00}_{Mathf.RoundToInt(marks[i] * 100):00}";
                float atA = bay.OrderProgress(kind);
                yield return Shot(game, name + "_a", a, 0, outdoors);
                float atB = bay.OrderProgress(kind);
                yield return Shot(game, name + "_b", b, 0, outdoors);
                Debug.Log(FormattableString.Invariant($"[Bilder] {name}: a at {atA:0.000}, b at {atB:0.000}, released {bay.Owned(kind)}"));
                if (i == extraAfter && extra != null) yield return extra();
            }
        }

        private static IEnumerator WaitForRelease(GameDriver game, VehicleKind kind)
        {
            var bay = game.Miner.Vehicles;
            for (float end = Time.time + bay.OrderTotal(kind) + 10; Time.time < end && !bay.Owned(kind);) yield return null;
            Assert.IsTrue(bay.Owned(kind), $"released: {bay.OrderStatusKey(kind)}");
            yield return null;   // the body takes its parked pose with the next frame
            yield return null;
        }

        private static (Vector3 eye, Vector3 target) HallView(Transform hall, Vector3 from, Vector3 place) =>
            (hall.TransformPoint(from), place + hall.up);

        /// <summary>Two cameras close to the bay, one from the hall side and one from the gate side (hall frame).</summary>
        private static readonly Vector3 BayEye = new Vector3(.9f, 2.3f, 2.2f), BayEyeAcross = new Vector3(-5.9f, 2.5f, 1.7f);

        private IEnumerator BayPictures(VehicleKind kind, string prefix, float[] marks, bool finished)
        {
            using var game = new GameDriver();
            yield return game.Load();
            Assert.IsTrue(VehicleOrders.BuiltInBay(kind), kind + " is built in the bay");
            yield return WithWorkshop(game, kind);
            yield return Order(game, kind);
            var hall = Hall();
            game.Miner.Vehicles.OrderPlace(kind, out Vector3 place, out _);
            yield return Marks(game, kind, prefix, marks, false, () => HallView(hall, BayEye, place), () => HallView(hall, BayEyeAcross, place));
            if (!finished) yield break;
            yield return WaitForRelease(game, kind);
            yield return Shot(game, prefix + "99_fertig", () => HallView(hall, BayEye, place), .05f, false);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Rev03_BayAssemblyOfTheBike()
        {
            OnlyWithPictures();
            yield return BayPictures(VehicleKind.HoverBike, "montage_bucht_", new[] { .05f, .2f, .35f, .5f, .65f, .8f, .93f }, true);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Rev04_BayAssemblyOfTheHauler()
        {
            OnlyWithPictures();
            yield return BayPictures(VehicleKind.HoverHauler, "montage_bucht_hauler_", new[] { .2f, .5f, .8f }, false);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Rev05_OutsideAssemblyOfTheGiantDrill()
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            yield return game.Load();
            const VehicleKind kind = VehicleKind.GiantDrill;
            yield return WithWorkshop(game, kind);
            yield return Order(game, kind);
            var hall = Hall();
            game.Miner.Vehicles.OrderPlace(kind, out Vector3 place, out _);
            Vector3 zone = hall.InverseTransformPoint(place), centre = place + hall.up * 2;
            // The hall lies on the +x side of the zone; the second camera stands on the other side.
            (Vector3, Vector3) Watch() => (hall.TransformPoint(zone + new Vector3(-9, 8, 17)), centre);
            (Vector3, Vector3) Near() => (hall.TransformPoint(zone + new Vector3(-9.5f, 5, 6)), centre);
            IEnumerator Inside() => Shot(game, "montage_aussen_halle", () => HallView(hall, BayEye, hall.TransformPoint(WorkshopLayout.BaySocket)), 0, false);
            yield return Marks(game, kind, "montage_aussen_", new[] { .03f, .1f, .2f, .3f, .45f, .6f, .75f, .88f, .96f }, true, Watch, Near, 4, Inside);
            yield return WaitForRelease(game, kind);
            yield return Shot(game, "montage_aussen_99_fertig_a", Watch, .05f);
            yield return Shot(game, "montage_aussen_99_fertig_b", Near, .05f);
        }

        // ------------------------------------------------------------------ 5 break styles

        /// <summary>A source that suits the style, in planet-local cell units: where its tool would stand or turn.</summary>
        private static BreakSource Source(BreakStyle style, Vector3 middle, Vector3 up, Vector3 along, float radius, float cell)
        {
            Vector3 above = middle + up * ((radius + 1) / cell);
            float r = radius / cell;
            switch (style)
            {
                case BreakStyle.Shards:
                case BreakStyle.Plasma:
                case BreakStyle.Resonance:
                    return new BreakSource(style, above, -up, r);
                case BreakStyle.Suction:
                case BreakStyle.Lift:
                case BreakStyle.Vortex:
                case BreakStyle.Maw:
                    return new BreakSource(style, above, up, r);
                case BreakStyle.Slabs:
                case BreakStyle.Auger:
                    return new BreakSource(style, middle, along, r);
                case BreakStyle.Dissolve:
                case BreakStyle.Crystal:
                    // The front runs once through the crater.
                    return new BreakSource(style, middle - along * r, along, 2 * r);
                case BreakStyle.Wheel:
                    return new BreakSource(style, middle + up * (2 / cell), Vector3.Cross(up, along).normalized, r);
                default:
                    return new BreakSource(style, middle, up, r);
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Rev06_BreakStyles()
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var planet = miner.Planet;
            const float radius = 3.5f;
            foreach (BreakStyle style in Enum.GetValues(typeof(BreakStyle)))
            {
                Vector3 landing = planet.transform.TransformPoint(planet.Earth.SpawnDirection * planet.Earth.SurfaceRadius(planet.Earth.SpawnDirection));
                Vector3 at = Vector3.zero, up = Vector3.up, side = Vector3.forward;
                // Well away from the cannon, and with nothing of it (bridges, ramps) over the crater or before the camera.
                bool open = false;
                for (int place = 0; place < 4 && !open; place++)
                {
                    at = Fresh(game, 16, 45);
                    up = UpAt(game, at);
                    planet.EnsureLoadedAround(at, 30);
                    // Camera and player stand on the side of the landing site, away from the craters before and after, or as
                    // little further round the crater as it takes.
                    Vector3 home = Vector3.ProjectOnPlane(landing - at, up).normalized;
                    bool sky = !Physics.Raycast(at + up, up, 40, Planets.Placement.PhysicsLayers.ProjectileMask, QueryTriggerInteraction.Ignore);
                    for (int turn = 0; turn < 12 && !open; turn++)
                    {
                        side = Quaternion.AngleAxis((turn + 1) / 2 * (turn % 2 == 0 ? 30 : -30), up) * home;
                        open = sky && Sees(game, at + side * 10 + up * 4, at + up);
                    }
                    if (!open) side = home;
                }
                if (!open) Debug.LogWarning($"[Bilder] {style}: no place with a free view");
                Stand(game, at + side * 13, -side);
                Vector3 eye = at + side * 10 + up * 4;
                ClearSight(game, eye, at, 4);
                var view = Open(game, () => (eye, at));
                yield return new WaitForSeconds(1.2f);   // the leaves of the cleared plants are gone

                Vector3 localUp = planet.transform.InverseTransformDirection(up).normalized;
                Vector3 along = planet.transform.InverseTransformDirection(Vector3.Cross(up, side)).normalized;
                // Centre 2 m below the ground line: an open bowl.
                Vector3 middle = (planet.transform.InverseTransformPoint(at) - localUp * 2) / planet.CellSize;
                var job = new ExcavationJob(ExcavationShape.Sphere(middle, radius / planet.CellSize),
                    new HarvestInventory(20000 * GameDriver.Unit), miner.IsFoundation)
                {
                    Break = Source(style, middle, localUp, along, radius, planet.CellSize)
                };
                var clock = new BreakClock(game);
                miner.Excavations.RunNow(job);
                Assert.Greater(job.Mined, 20, $"{style}: a crater");
                yield return WaitForBreak(clock, 5);
                if (!clock.Broken) Debug.LogWarning($"[Bilder] {style}: no lumps");
                float shown = clock.Broken ? clock.At : Time.time;
                Time.timeScale = Slow;
                yield return WaitUntil(shown + .15f);
                yield return GameDriver.Evidence($"bruch_{style}_1", 0);
                yield return WaitUntil(shown + .5f);
                yield return GameDriver.Evidence($"bruch_{style}_2", 0);
                yield return WaitUntil(shown + 1.1f);
                yield return GameDriver.Evidence($"bruch_{style}_3", 0);
                Time.timeScale = 1;
                Close(view);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ 6 frame time

        private static readonly int MarkCount = Shader.PropertyToID("_PHBreakCount");
        private readonly float[] frames = new float[8192];

        private IEnumerator Bite(GameDriver game, string label, string file)
        {
            var miner = game.Miner;
            // A fresh place: out of the last crater, on without biting and down again, then let the ground settle.
            yield return game.HoldFor(5, Key.W, Key.Space);
            yield return game.HoldFor(5, Key.C);
            yield return new WaitForSeconds(2);
            int count = 0, live = 0, removed = miner.Planet.Data.RemovedCount;
            float marks = 0;
            game.Hold(Key.F, Key.W);
            yield return null;
            for (float end = Time.time + 6; Time.time < end && count < frames.Length;)
            {
                yield return null;
                frames[count++] = Time.unscaledDeltaTime;
                live = Mathf.Max(live, miner.GroundBreaks.Live);
                marks = Mathf.Max(marks, Shader.GetGlobalFloat(MarkCount));
            }
            game.Release();
            yield return null;
            removed = miner.Planet.Data.RemovedCount - removed;
            Assert.Greater(count, 0);
            float sum = 0;
            for (int i = 0; i < count; i++) sum += frames[i];
            Array.Sort(frames, 0, count);
            float middle = sum / count, slow = frames[Mathf.Min(count - 1, Mathf.CeilToInt(count * .95f) - 1)], worst = frames[count - 1];
            string line = string.Format(CultureInfo.InvariantCulture,
                "{0:yyyy-MM-dd HH:mm:ss} | {1} | frames {2} | average {3:0.0} ms | 95 % {4:0.0} ms | worst {5:0.0} ms | peak lumps {6} | peak marks {7:0} | {8} cells",
                DateTime.Now, label, count, middle * 1000, slow * 1000, worst * 1000, live, marks, removed);
            File.AppendAllText(file, line + "\n");
            Debug.Log("[Bilder] " + line);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Rev07_FrameTimeOfALeviathanBite()
        {
            OnlyWithPictures();
            string folder = File.ReadAllText(GameDriver.EvidenceFlag).Trim();
            if (folder.Length == 0) folder = "Temp/Evidence";
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "frametimes.txt");
            using var game = new GameDriver();
            yield return game.Load();
            const VehicleKind kind = VehicleKind.Leviathan;
            yield return Unlock(game, kind);
            yield return Board(game, kind);
            // Without a frame limit; TearDown restores it.
            oldSync = QualitySettings.vSyncCount;
            oldRate = Application.targetFrameRate;
            paced = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            var breaks = game.Miner.GroundBreaks;
            yield return Bite(game, "lumps on", file);
            // GroundBreakMarks.Enabled is fixed at start, so lumps and marks go off together with their renderer.
            breaks.Clear();
            breaks.enabled = false;
            game.Miner.Planet.Breaks.Watch(Vector3.zero, 0);
            try { yield return Bite(game, "lumps and marks off", file); }
            finally { if (breaks) breaks.enabled = true; }
            yield return Bite(game, "lumps on (repeat)", file);
        }

        // ------------------------------------------------------------------ 7 buildings and beam devices

        /// <summary>
        /// Every building model at one place, from two opposite corners, and once more while its table runs (on, working,
        /// somebody at door and gate, store at 60 %). The beam devices and the robot box follow, at rest.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Rev08_BuildingsAndBeamDevices()
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            yield return game.Load();
            Vector3 at = Fresh(game, 14);
            ClearPlants(game, at, 18);
            var planet = game.Miner.Planet.transform;
            Vector3 up = (at - planet.position).normalized;
            Vector3 ahead = Vector3.ProjectOnPlane(planet.forward, up);
            if (ahead.sqrMagnitude < .1f) ahead = Vector3.ProjectOnPlane(planet.right, up);
            var facing = Quaternion.LookRotation(ahead.normalized, up);
            var finish = new Material(Resources.Load<Shader>("FieldFinish"));
            var models = game.Miner.Elevator.Models;
            for (int number = (int)BuildingKind.Workshop; number <= (int)BuildingKind.CollectorStation; number++)
            {
                var kind = (BuildingKind)number;
                var host = new GameObject("Pruef-Gebaeude " + kind).transform;
                host.SetPositionAndRotation(at, facing);
                var model = BuildingModels.Build(kind, 0, host, finish, models, string.Empty, out _);
                Vector2 size = BuildingModels.Size(kind);
                float tall = BuildingModels.BodyHeight(kind), far = Mathf.Max(size.x, size.y, tall) * 1.05f + 2.5f;
                (Vector3, Vector3) From(float x, float z) =>
                    (host.TransformPoint(new Vector3(x * far, tall * .55f + 1.6f, z * far)), host.TransformPoint(new Vector3(0, tall * .45f, 0)));
                yield return null;
                yield return Shot(game, $"gebaeude_{number:00}_{kind}_1", () => From(.62f, .78f), .1f);
                yield return Shot(game, $"gebaeude_{number:00}_{kind}_2", () => From(-.7f, -.7f), .1f);
                var rig = BuildingRig.Create(kind, model);
                if (rig != null)
                {
                    var input = new BuildingRigInput { Powered = true, Working = true, AtDoor = true, AtGate = true, Fill = .6f, Progress = .5f };
                    for (float end = Time.time + 2.5f; Time.time < end;)
                    {
                        rig.Step(Time.deltaTime, input);
                        yield return null;
                    }
                    yield return Shot(game, $"gebaeude_{number:00}_{kind}_3_arbeit", () => From(.62f, .78f), 0);
                }
                Object.Destroy(host.gameObject);
                yield return null;
            }
            foreach (var device in new[] { Art.GameModel.TractorMast, Art.GameModel.BeamHopper, Art.GameModel.HoverNode, Art.GameModel.HoverHopper, Art.GameModel.RobotBox })
            {
                var host = new GameObject("Pruef-Geraet " + device).transform;
                host.SetPositionAndRotation(at, facing);
                models.Spawn(device, host, finish);
                bool high = device == Art.GameModel.TractorMast || device == Art.GameModel.HoverNode;
                float aim = high ? 2.6f : .9f, far = high ? 4.2f : 3.2f;
                yield return null;
                yield return Shot(game, $"geraet_{device}_1", () => (host.TransformPoint(new Vector3(.62f * far, aim + .9f, .78f * far)), host.TransformPoint(new Vector3(0, aim, 0))), .1f);
                yield return Shot(game, $"geraet_{device}_2", () => (host.TransformPoint(new Vector3(-.7f * far, aim + .3f, -.7f * far)), host.TransformPoint(new Vector3(0, aim, 0))), .1f);
                Object.Destroy(host.gameObject);
                yield return null;
            }
            Object.Destroy(finish);
        }

        // ------------------------------------------------------------------ 8 beam heads

        /// <summary>
        /// The heads of the beam devices at their beams (the layout of HoverNodePlayTests.HeadScene, which also checks the
        /// directions): the chain, every device from close by, and the plate of a junction mast below its fork.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Rev10_BeamHeads()
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            yield return game.Load();
            Vector3 at = Fresh(game, 14, 45);
            Stand(game, at, game.Miner.Planet.transform.forward);
            ClearPlants(game, at, 34);
            var scene = new HoverNodePlayTests.HeadScene(game.Miner, at);
            // Away from every lens, near enough that all models and their movements are shown.
            Stand(game, scene.At(-4, 0, -7), game.Miner.Planet.transform.forward);
            yield return scene.Settle(2);
            var beams = scene.Beams;
            var trunk = beams.Lines[HoverNodePlayTests.HeadScene.Trunk];
            var free = beams.Lines[HoverNodePlayTests.HeadScene.Free];

            // From the side and a little ahead of the head, so that its front and the leaving beam are in the picture.
            IEnumerator Head(string name, Vector3 core, Vector3 target)
            {
                Vector3 along = (target - core).normalized, up = UpAt(game, core), side = Vector3.Cross(up, along).normalized;
                (Vector3 eye, Vector3 target) From(float s) => (core + side * (s * 3f) + along * 1.3f + up * .6f, core + along * .6f);
                float open = OpenSide(game, From);
                return Shot(game, name, () => From(open), .3f);
            }

            yield return Shot(game, "strahlkopf_1_kette", () => (scene.At(17, 7, -16), scene.At(3, 4, -6)), .5f);
            yield return Head("strahlkopf_2_mast", beams.Orb(trunk, 2), scene.High);
            yield return Head("strahlkopf_3_schwebeknoten", beams.Orb(trunk, 1), beams.Orb(trunk, 2));
            yield return Head("strahlkopf_4_trichter", beams.Orb(trunk, 0), beams.Orb(trunk, 1));
            yield return Head("strahlkopf_5_schwebetrichter", beams.Orb(free, 0), beams.Orb(free, 1));
            // Between two arms (they stand at 45°), just above the plate, so that the gap between it and the fork shows.
            var junction = scene.Junction;
            yield return Shot(game, "strahlkopf_6_verteiler",
                () => (junction.TransformPoint(new Vector3(0, 2.72f, 2)), junction.TransformPoint(new Vector3(0, 2.72f, 0))), .3f);
        }

        /// <summary>The vehicles that stand on the ground: they have a suspension to show (#526).</summary>
        private static readonly VehicleKind[] SprungVehicles =
        {
            VehicleKind.HoverBike, VehicleKind.HoverHauler, VehicleKind.DriftCollector, VehicleKind.GiantDrill, VehicleKind.BucketWheel,
            VehicleKind.CrystalCrawler
        };

        /// <summary>
        /// The running gear from close by (#526, #527): at rest, and while it takes a trench dug across the way (one cell deep,
        /// three metres long): the front gear in it, then the middle over it.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Rev10_Suspension([ValueSource(nameof(SprungVehicles))] VehicleKind kind)
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Unlock(game, kind);
            var body = miner.Vehicles.Body(kind);
            Vector3 size = VehicleBay.Spec(kind).Size;
            yield return Board(game, kind);
            Vector3 up = UpAt(game, body.position), ahead = Vector3.ProjectOnPlane(body.forward, up).normalized, right = Vector3.Cross(up, ahead);
            float first = size.z * .5f + 2;
            int wide = Mathf.CeilToInt(size.x * .5f) + 3, dug = 0;
            var pack = new HarvestInventory(400000 * GameDriver.Unit);
            int ground = PlanetHarvest.Planets.Placement.GroundLayer.GroundMask;
            for (int along = 0; along < 3; along++)
                for (int across = -wide; across <= wide; across++)
                {
                    Vector3 above = body.position + ahead * (first + along) + right * across + up * 8;
                    if (!Physics.Raycast(above, -up, out var hit, 20, ground)) continue;
                    if (miner.Planet.TryMine(pack, Vector3Int.FloorToInt(miner.Planet.transform.InverseTransformPoint(hit.point - up * .4f)), out _)) dug++;
                }
            if (dug == 0) Debug.LogWarning($"[Bilder] {kind}: no trench");

            // The front running gear from the side, low and close.
            float reach = Mathf.Max(size.x * .5f + 2.4f, size.z * .42f);
            (Vector3 eye, Vector3 target) Gear(float s)
            {
                Vector3 at = body.position + body.forward * (size.z * .2f) + body.up * (size.y * .16f);
                return (at + body.right * (s * reach) + body.forward * (reach * .3f) + body.up * (reach * .1f), at);
            }
            float side = OpenSide(game, Gear);
            ClearSight(game, Gear(side).eye, body.position, Mathf.Max(size.x, size.z) * .5f, body.forward * (first + 8));
            yield return new WaitForSeconds(1.5f);
            yield return Shot(game, $"federung_{kind}_1_ruhe", () => Gear(side), .6f);

            Vector3 start = body.position;
            IEnumerator Until(float metres)
            {
                for (float end = Time.time + 14; Time.time < end && Vector3.Distance(start, body.position) < metres;) yield return null;
            }
            game.Hold(Key.W);
            yield return Until(first + 1.5f - size.z * .32f);
            yield return SlowMoment(() => Shot(game, $"federung_{kind}_2_graben_vorn", () => Gear(side), .05f));
            yield return Until(first + 1.5f);
            yield return SlowMoment(() => Shot(game, $"federung_{kind}_3_graben_mitte", () => Gear(side), .05f));
            game.Release();
            yield return new WaitForSeconds(.3f);
        }

        /// <summary>
        /// The ground under the cannon mined away four metres deep, also round its shaft (#531, #532): what stands under the
        /// tower afterwards is the cannon's own anchor, no rock.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Rev11_UnderTheCannon()
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var planet = miner.Planet;
            float reach = elevator.PlatformRadius + 5, depth = 4, top = rig.SlabBottom + 2, bottom = rig.SlabBottom - depth;
            var low = Vector3Int.one * int.MaxValue;
            var high = Vector3Int.one * int.MinValue;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3((corner & 1) == 0 ? -reach : reach, (corner & 2) == 0 ? bottom : top, (corner & 4) == 0 ? -reach : reach);
                var c = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(elevator.transform.TransformPoint(local)));
                low = Vector3Int.Min(low, c);
                high = Vector3Int.Max(high, c);
            }
            var pack = new HarvestInventory(4000000 * GameDriver.Unit);
            var gate = CellGate.Unrestricted(miner.IsFoundation);
            int refused = 0;
            using (planet.Batch())
                for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                for (int z = low.z; z <= high.z; z++)
                {
                    var c = new Vector3Int(x, y, z);
                    Vector3 local = elevator.transform.InverseTransformPoint(planet.transform.TransformPoint((Vector3)c + Vector3.one * .5f));
                    if (new Vector2(local.x, local.z).magnitude > reach || local.y > top || local.y < bottom) continue;
                    var access = gate.Check(planet.Data, c);
                    if (access == Access.Allowed) planet.TryMine(pack, c, out _);
                    else if (access != Access.Air) refused++;
                }
            Debug.Log($"[Bilder] under the cannon: {refused} cells refused");
            Assert.AreEqual(0, refused, "every cell under the cannon is open to mining");
            yield return new WaitForSeconds(2.5f);

            float floor = bottom + 1.7f;
            Vector3 At(float x, float y, float z) => elevator.transform.TransformPoint(new Vector3(x, y, z));
            Stand(game, At(0, bottom, -(reach - 2)), elevator.transform.forward);
            yield return new WaitForSeconds(1.5f);
            yield return Shot(game, "kanone_unten_1_mitte", () => (At(1.5f, floor, -13), At(0, rig.SlabBottom - 1.5f, 0)), .8f);
            yield return Shot(game, "kanone_unten_2_nah", () => (At(6, floor, -5), At(0, rig.SlabBottom - 2, 0)), .8f);
            yield return Shot(game, "kanone_unten_3_weit", () => (At(-reach - 6, floor + 3, -reach - 6), At(0, rig.SlabBottom - 2, 0)), .8f);
            // #532: the climbing gear in the hub from right below, standing and released.
            yield return Shot(game, "kanone_unten_4_antrieb", () => (At(4.6f, floor - .2f, -3.4f), At(1.6f, rig.SlabBottom + .9f, -1.2f)), .8f);
            string answer = elevator.RequestLower();
            Debug.Log($"[Bilder] lower: {answer}");
            for (float end = Time.time + 20; Time.time < end && elevator.Platform != EarthElevator.PlatformState.Sinking;) yield return null;
            yield return Shot(game, "kanone_unten_5_geloest", () => (At(4.6f, floor - .2f, -3.4f), At(1.6f, rig.SlabBottom + .9f, -1.2f)), .1f);
            for (float end = Time.time + 20; Time.time < end && elevator.Platform != EarthElevator.PlatformState.Standing;) yield return null;
            yield return new WaitForSeconds(2f);
            yield return Shot(game, "kanone_unten_6_gesenkt", () => (At(-reach - 4, floor + 4, -reach - 4), At(0, rig.SlabBottom - 1, 0)), .8f);
        }

        /// <summary>
        /// #532: the shaft in a deep pit. A well 30 m deep and wide enough to stand in is dug round the shaft, the shots show
        /// the stack of pieces with its joints, the cannon hanging on it and the view up from the bottom.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Rev12_TheShaft()
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var planet = miner.Planet;
            Assert.NotNull(elevator.Shaft, "the model has a shaft");
            float reach = 13, depth = 30, top = rig.SlabBottom + 2, bottom = rig.SlabBottom - depth;
            var low = Vector3Int.one * int.MaxValue;
            var high = Vector3Int.one * int.MinValue;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3((corner & 1) == 0 ? -reach : reach, (corner & 2) == 0 ? bottom : top, (corner & 4) == 0 ? -reach : reach);
                var c = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(elevator.transform.TransformPoint(local)));
                low = Vector3Int.Min(low, c);
                high = Vector3Int.Max(high, c);
            }
            var pack = new HarvestInventory(4000000 * GameDriver.Unit);
            var gate = CellGate.Unrestricted(miner.IsFoundation);
            using (planet.Batch())
                for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                for (int z = low.z; z <= high.z; z++)
                {
                    var c = new Vector3Int(x, y, z);
                    Vector3 local = elevator.transform.InverseTransformPoint(planet.transform.TransformPoint((Vector3)c + Vector3.one * .5f));
                    if (new Vector2(local.x, local.z).magnitude > reach || local.y > top || local.y < bottom) continue;
                    if (gate.Check(planet.Data, c) == Access.Allowed) planet.TryMine(pack, c, out _);
                }
            yield return new WaitForSeconds(3f);
            Vector3 At(float x, float y, float z) => elevator.transform.TransformPoint(new Vector3(x, y, z));
            Stand(game, At(0, bottom, -(reach - 2)), elevator.transform.forward);
            yield return new WaitForSeconds(1.5f);
            yield return Shot(game, "schaft_1_von_unten", () => (At(2, bottom + 1.7f, -(reach - 2)), At(0, rig.SlabBottom - 4, 0)), .8f);
            yield return Shot(game, "schaft_2_mitte", () => (At(7, bottom + 14, -8), At(0, bottom + 12, 0)), .8f);
            yield return Shot(game, "schaft_3_fuge", () => (At(4.5f, rig.SlabBottom - 6.4f, -3), At(0, rig.SlabBottom - 6.6f, 0)), .8f);
            yield return Shot(game, "schaft_4_oben", () => (At(8, rig.SlabBottom - 3, -8), At(0, rig.SlabBottom + .5f, 0)), .8f);
            Debug.Log($"[Bilder] shaft: {elevator.Shaft.Count} pieces of {elevator.Shaft.Segment:F1} m, {elevator.Shaft.Standing:F1} m standing");
        }

        /// <summary>
        /// #532: the end of the shaft on the planet heart. The platform is restored 14 m above the heart, the core shell
        /// round the shaft is mined away, and the shots show the anchor gripping the heart and the cannon hanging above it.
        /// Also logs the frame time with and without the shaft drawn, from the same view (editor, a rough figure).
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Rev13_TheShaftOnTheHeart()
        {
            OnlyWithPictures();
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var planet = miner.Planet;
            var shaft = elevator.Shaft;
            Assert.NotNull(shaft, "the model has a shaft");

            // Frame time at the landing: looking at the cannon from the meadow, shaft drawn and hidden.
            Vector3 At(float x, float y, float z) => elevator.transform.TransformPoint(new Vector3(x, y, z));
            Stand(game, At(0, rig.DeckHeight + 3, -(elevator.PlatformRadius + 30)), elevator.transform.forward);
            yield return new WaitForSeconds(2f);
            float[] cost = new float[2];
            for (int pass = 0; pass < 4; pass++)
            {
                bool drawn = pass % 2 == 0;
                shaft.Root.gameObject.SetActive(drawn);
                for (int i = 0; i < 20; i++) yield return null;
                float sum = 0;
                for (int i = 0; i < 120; i++) { yield return null; sum += Time.unscaledDeltaTime; }
                cost[drawn ? 0 : 1] += sum / 120 * 500;
            }
            shaft.Root.gameObject.SetActive(true);
            Debug.Log($"[Bilder] frame time with the shaft {cost[0]:F2} ms, without {cost[1]:F2} ms ({shaft.Count} pieces)");

            elevator.RestorePlatform(elevator.PlatformDrop + elevator.DropToHeart - 14, true);
            yield return new WaitForSeconds(1f);
            float reach = 12, top = rig.SlabBottom + 1, bottom = rig.SlabBottom - 22;
            var low = Vector3Int.one * int.MaxValue;
            var high = Vector3Int.one * int.MinValue;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3((corner & 1) == 0 ? -reach : reach, (corner & 2) == 0 ? bottom : top, (corner & 4) == 0 ? -reach : reach);
                var c = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(elevator.transform.TransformPoint(local)));
                low = Vector3Int.Min(low, c);
                high = Vector3Int.Max(high, c);
            }
            var pack = new HarvestInventory(4000000 * GameDriver.Unit);
            var gate = CellGate.Unrestricted(miner.IsFoundation);
            using (planet.Batch())
                for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                for (int z = low.z; z <= high.z; z++)
                {
                    var c = new Vector3Int(x, y, z);
                    Vector3 local = elevator.transform.InverseTransformPoint(planet.transform.TransformPoint((Vector3)c + Vector3.one * .5f));
                    if (new Vector2(local.x, local.z).magnitude > reach || local.y > top || local.y < bottom) continue;
                    if (gate.Check(planet.Data, c) == Access.Allowed) planet.TryMine(pack, c, out _);
                }
            yield return new WaitForSeconds(3f);
            float heart = rig.SlabBottom - 14;
            Stand(game, At(0, heart + 1.5f, -(reach - 3)), elevator.transform.forward);
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[Bilder] on the heart: {shaft.Showing} of {shaft.Count} pieces shown, {shaft.Standing:F1} m standing");
            yield return Shot(game, "herz_1_anker", () => (At(-4.5f, heart + 3f, -7), At(0, heart + .4f, 0)), .8f);
            yield return Shot(game, "herz_2_anker_nah", () => (At(5.5f, heart + 1.2f, -5.5f), At(0, heart - .2f, 0)), .8f);
            yield return Shot(game, "herz_3_kanone_darueber", () => (At(3, heart + 1.8f, -(reach - 2)), At(0, rig.SlabBottom - 3, 0)), .8f);
        }
    }
}
