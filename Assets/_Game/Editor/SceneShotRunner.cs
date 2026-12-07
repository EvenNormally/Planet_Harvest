using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Editor play-mode helper for the acceptance images of the elevator and the placement system. Freezes the player
    /// (kinematic body, controller off), poses the player camera and captures the game view at 1920×1080. Changes the
    /// running game (unlocks the beam, builds masts, places the robot, buys a vehicle) – never run on a session you
    /// want to keep. Start in play mode: <c>SceneShotRunner.Run("Docs/Reports/Screenshots/Elevator")</c>.
    /// </summary>
    public static class SceneShotRunner
    {
        private static readonly Queue<(float seconds, Action action)> Steps = new Queue<(float, Action)>();
        private static double due;
        private static string folder;
        private static EarthMining mining;
        private static Camera view;
        private static Rigidbody body;
        private static Behaviour controller;

        public static bool Busy => Steps.Count > 0;
        public static string Report { get; private set; } = string.Empty;

        public static void Run(string outputFolder)
        {
            if (Busy || !Application.isPlaying) return;
            folder = outputFolder;
            Report = string.Empty;
            Directory.CreateDirectory(folder);
            mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            view = mining.GetComponentInChildren<Camera>();
            body = mining.GetComponent<Rigidbody>();
            controller = mining.GetComponent<Player.RadialPlayer>();
            var hud = mining.GetComponent<UI.EarthHud>();
            var elevator = mining.Elevator.transform;
            Vector3 centre = mining.Planet.transform.position;
            Vector3 deck = elevator.position + elevator.up * 1.6f;
            Add(.2f, () =>
            {
                UiScreenshotRunner.SetGameViewSize(1920, 1080);
                UnlockAndFund();
                hud.CanvasRoot.gameObject.SetActive(false);
                controller.enabled = false;
                body.isKinematic = true;
                mining.Equipment.gameObject.SetActive(false);
            });
            // Base from four sides, flat from the ground, top view.
            string[] sides = { "vorn", "rechts", "hinten", "links" };
            for (int i = 0; i < 4; i++)
            {
                int side = i;
                Shot($"basis_{sides[i]}", () =>
                {
                    Vector3 dir = Quaternion.AngleAxis(side * 90, elevator.up) * elevator.forward;
                    Look(deck + dir * 34 + elevator.up * 13, deck + elevator.up * 9);
                });
            }
            Shot("basis_flach", () =>
            {
                Vector3 dir = Quaternion.AngleAxis(35, elevator.up) * elevator.forward;
                Vector3 eye = Ground(deck + dir * 24) + Up(deck + dir * 24) * 1.4f;
                Look(eye, deck + elevator.up * 6);
            });
            Shot("basis_oben", () => Look(deck + elevator.up * 60 + elevator.forward * 14, deck));
            Shot("basis_aus_station", () =>
            {
                // Just below the orbiting station, looking down the tower at the base.
                mining.Hub.SetPhase(0); // phase 0: the orbit passes right above the base
                var hub = mining.Hub.transform;
                Look(hub.position + (centre - hub.position).normalized * 22, deck);
            });
            // Build a mast chain on the slope beside the resource dock (+x), then preview, robot and vehicle.
            Add(.3f, BuildChain);
            Shot("mastkette_hang", () =>
            {
                var beams = mining.Beams;
                Vector3 last = beams.LastFoot;
                Vector3 side = Vector3.Cross(Up(last), (deck - last)).normalized;
                Look(last + side * 14 + Up(last) * 6, Vector3.Lerp(last, deck, .4f));
            });
            Add(.3f, () =>
            {
                hud.CanvasRoot.gameObject.SetActive(true);
                mining.Planner.Toggle(BuildChoice.Beam);
            });
            Add(.1f, () => mining.Equipment.gameObject.SetActive(false));
            Shot("vorschau_gruen", () => { AimAt(mining.Beams.LastFoot, 4.5f, true); mining.Planner.Refresh(); }, 1.2f);
            Shot("vorschau_rot", () => { AimBesideRamp(); mining.Planner.Refresh(); }, 1.2f);
            Add(.3f, () => { mining.Planner.Cancel(); hud.CanvasRoot.gameObject.SetActive(false); PlaceRobot(); });
            Shot("roboter_kraterrand", () =>
            {
                if (mining.Precision.Count == 0) return;
                var robot = mining.Precision.Body(0);
                Vector3 up = Up(robot.position);
                Vector3 side = Vector3.Cross(up, robot.forward).normalized;
                Look(robot.position + side * 9 + robot.forward * 5 + up * 6, robot.position);
            });
            Add(.3f, () =>
            {
                mining.Vehicles.TryBuy(Vehicles.VehicleKind.HoverBike, mining.Elevator.Freight, true);
            });
            Shot("fahrzeug_geparkt", () =>
            {
                var bike = mining.Vehicles.Body(Vehicles.VehicleKind.HoverBike);
                Vector3 up = Up(bike.position);
                Vector3 side = Vector3.Cross(up, bike.forward).normalized;
                Look(bike.position + side * 4 + bike.forward * 3 + up * 2.5f, bike.position);
            });
            Add(.2f, () =>
            {
                hud.CanvasRoot.gameObject.SetActive(true);
                body.isKinematic = false;
                controller.enabled = true;
                view.transform.localPosition = new Vector3(0, view.transform.localPosition.y, 0);
            });
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static Vector3 Up(Vector3 world) => (world - mining.Planet.transform.position).normalized;

        private static Vector3 Ground(Vector3 world)
        {
            Vector3 up = Up(world);
            return mining.Placement.Ground.Cast(world + up * 20, -up, 60, out float d, out _) ? world + up * 20 - up * d : world;
        }

        /// <summary>Moves the frozen player and its eyes so the camera looks from <paramref name="eye"/> at a target.</summary>
        private static void Look(Vector3 eye, Vector3 target)
        {
            Vector3 up = Up(eye);
            body.position = eye - up * 1.6f;
            mining.transform.position = body.position;
            mining.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(target - eye, up), up);
            view.transform.position = eye;
            view.transform.rotation = Quaternion.LookRotation(target - eye, up);
        }

        /// <summary>First-person aim at a ground point a few metres away (build preview).</summary>
        private static void AimAt(Vector3 anchor, float distance, bool valid)
        {
            Vector3 up = Up(anchor);
            Vector3 away = Vector3.ProjectOnPlane(anchor - mining.Elevator.transform.position, up).normalized;
            Vector3 target = Ground(anchor + away * (valid ? 3.5f : 0));
            Vector3 eye = Ground(target + away * distance) + Up(target + away * distance) * 1.7f;
            Look(eye, target);
        }

        /// <summary>Aims at the ground right beside the bridge ramp: kept free for the base, so the preview turns red.</summary>
        private static void AimBesideRamp()
        {
            var rig = mining.Elevator.Rig;
            Vector3 foot = rig.BridgeFoot;
            Vector3 up = Up(foot);
            Vector3 along = Vector3.ProjectOnPlane(foot - mining.Elevator.transform.position, up).normalized;
            Vector3 side = Vector3.Cross(up, along);
            Vector3 target = Ground(foot - along * 2 + side * 2.6f);
            Vector3 eye = Ground(target + side * 4.5f + along * 1.5f) + Up(target + side * 4.5f) * 1.7f;
            Look(eye, target);
        }

        /// <summary>Aims at the inner wall of the cave funnel next to the landing site: too steep for a mast.</summary>
        private static void AimAtSlope()
        {
            Vector3 pole = mining.Planet.transform.position + mining.Planet.transform.up * mining.Planet.Earth.Radius;
            Vector3 up = Up(pole);
            // Away from the elevator (+x of the pole), so the camera stands in the open.
            Vector3 side = -Vector3.ProjectOnPlane(mining.Planet.transform.right, up).normalized;
            Vector3 rim = Ground(pole + side * 5.5f);
            Vector3 eye = Ground(pole + side * 10) + Up(pole + side * 10) * 1.7f;
            Look(eye, Vector3.Lerp(rim, Ground(pole + side * 2.5f), .5f));
        }

        private static void UnlockAndFund()
        {
            var freight = mining.Elevator.Freight;
            var state = freight.Capture();
            long unit = HarvestInventory.CubicMetre;
            state.deliveredByMaterial[(int)MaterialId.Soil] = 20 * unit;
            state.deliveredByMaterial[(int)MaterialId.Stone] = 42 * unit;
            state.deliveredByMaterial[(int)MaterialId.IronOre] = 8 * unit;
            state.rewardedContracts = 2;
            state.credits = 2000;
            freight.Restore(state);
        }

        private static void BuildChain()
        {
            var beams = mining.Beams;
            var dock = mining.Elevator.transform;
            // Hopper on the hill beside the dock, then masts towards the intake.
            foreach (var offset in new[] { new Vector3(20, 0, 3), new Vector3(15, 0, 2), new Vector3(11, 0, 1) })
            {
                for (float ring = 0; ring <= 3; ring += .75f)
                {
                    bool built = false;
                    for (int i = 0; i < 8 && !built; i++)
                    {
                        Vector3 probe = dock.position + dock.TransformDirection(offset + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * ring);
                        Vector3 ground = Ground(probe);
                        built = beams.TryBuild(ground, mining.Elevator.Freight, out _, i * 15);
                    }
                    if (built) break;
                }
            }
            Report += $"Mastkette: Trichter {(beams.HasHopper ? "ja" : "nein")}, {beams.MastCount} Masten, verbunden {beams.Connected}\n";
        }

        private static void PlaceRobot()
        {
            // Rim of the cave-mouth crater beside the landing site first, then the open hills around the base.
            var fleet = mining.Precision;
            Vector3 pole = mining.Planet.transform.position + mining.Planet.transform.up * mining.Planet.Earth.Radius;
            Vector3 up = Up(pole);
            Vector3 forward = Vector3.ProjectOnPlane(mining.Planet.transform.right, up).normalized;
            for (int i = 0; i < 96; i++)
            {
                Vector3 probe = pole + Quaternion.AngleAxis(i * 15, up) * forward * (6 + i / 24 * 4f);
                Vector3 ground = Ground(probe);
                var zone = Machines.ZoneSnap.Under(fleet.Grid, fleet.Spec, mining.Planet.transform.InverseTransformPoint(ground), fleet.PlannedSide);
                if (fleet.TryPlace(fleet.Planned(in zone), ground, out _)) { Report += $"Roboter platziert ({i})\n"; return; }
            }
            Report += "Roboter: kein gültiger Platz gefunden\n";
        }

        private static void Shot(string name, Action pose, float settle = .9f)
        {
            Add(.2f, pose);
            string png = Path.Combine("Temp", "Szene-" + name + ".png");
            Add(settle, () =>
            {
                pose();
                if (File.Exists(png)) File.Delete(png);
                ScreenCapture.CaptureScreenshot(png);
            });
            Add(.6f, () =>
            {
                if (!File.Exists(png)) { Report += "fehlt: " + name + "\n"; return; }
                var image = new Texture2D(2, 2, TextureFormat.RGB24, false);
                image.LoadImage(File.ReadAllBytes(png));
                string path = Path.Combine(folder, name + ".jpg");
                File.WriteAllBytes(path, image.EncodeToJPG(86));
                Report += $"{path}\n";
                UnityEngine.Object.Destroy(image);
            });
        }

        private static void Add(float seconds, Action action) => Steps.Enqueue((seconds, action));

        private static void Tick()
        {
            if (!Application.isPlaying) { Steps.Clear(); EditorApplication.update -= Tick; return; }
            if (Steps.Count == 0) { EditorApplication.update -= Tick; return; }
            double now = EditorApplication.timeSinceStartup;
            if (due <= 0) due = now + Steps.Peek().seconds;
            if (now < due) return;
            due = 0;
            var (_, action) = Steps.Dequeue();
            try { action(); }
            catch (Exception e) { Report += "Fehler: " + e + "\n"; Steps.Clear(); }
        }
    }
}
