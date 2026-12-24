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
                // The tool starts without a chain: it goes on with this one.
                mining.Planner.ContinueChain(mining.Beams.LastBuilt);
            });
            Add(.1f, () => mining.Equipment.gameObject.SetActive(false));
            Shot("vorschau_gruen", () => { AimAt(mining.Beams.LastFoot, 4.5f, true); mining.Planner.Refresh(); }, 1.2f);
            Shot("vorschau_rot", () => { AimBesideRamp(); mining.Planner.Refresh(); }, 1.2f);
            Add(.3f, () => { mining.Planner.Cancel(); BindChain(); hud.CanvasRoot.gameObject.SetActive(false); PlaceRobot(); });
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
                mining.Vehicles.TryOrder(Vehicles.VehicleKind.HoverBike, mining.Elevator.Freight, true, 0, true);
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

        /// <summary>
        /// Images of the mining robots: each type at work (a series, so the movement can be judged) and the placement preview
        /// with the zone grid beside a working robot. Same rules as <see cref="Run"/>.
        /// </summary>
        public static void RunRobots(string outputFolder)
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
            var fleets = new[] { mining.Precision, mining.Sweepers, mining.Fleet };
            string[] names = { "praezision", "raeumer", "grossroboter" };
            float[] distances = { 4.2f, 7, 17 };
            Add(.2f, () =>
            {
                UiScreenshotRunner.SetGameViewSize(1920, 1080);
                var developer = mining.GetComponent<Core.DeveloperMode>();
                developer.ApplyPreset("end");
                developer.SetCredits(100000);
                developer.SetCampaignStage(12);
                hud.CanvasRoot.gameObject.SetActive(false);
                controller.enabled = false;
                body.isKinematic = true;
                // The camera follows a moving robot: interpolation would pull it back to the previous pose.
                body.interpolation = RigidbodyInterpolation.None;
                mining.Equipment.gameObject.SetActive(false);
            });
            Add(.3f, PlaceDepot);
            for (int i = 0; i < fleets.Length; i++)
            {
                int type = i;
                Add(.3f, () => PlaceWorking(fleets[type], 45 + type * 50));
                for (int step = 0; step < 4; step++)
                {
                    float angle = 35 + step * 35;
                    Shot($"{names[i]}_{step + 1}", () => LookAtRobot(fleets[type], distances[type], angle), step == 0 ? 7 : 1.1f);
                }
                Shot(names[i] + "_fern", () => LookAtRobot(fleets[type], distances[type] * 4, 60));
            }
            for (int i = 0; i < fleets.Length; i += 2)
            {
                int type = i;
                Add(.3f, () =>
                {
                    hud.CanvasRoot.gameObject.SetActive(true);
                    mining.Planner.Toggle(type == 0 ? BuildChoice.Robot : BuildChoice.GiantRobot);
                });
                Shot("raster_" + names[i], () => { LookAtZoneEdge(fleets[type]); mining.Planner.Refresh(); }, 1.4f);
                Add(.2f, () => mining.Planner.Cancel());
            }
            Add(.2f, () =>
            {
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.isKinematic = false;
                controller.enabled = true;
                view.transform.localPosition = new Vector3(0, view.transform.localPosition.y, 0);
            });
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        /// <summary>A robot depot near the base (sweepers have a limit of 0 without one).</summary>
        private static void PlaceDepot()
        {
            Vector3 home = mining.Elevator.transform.position;
            var planet = mining.Planet.transform;
            string reason = null;
            for (int i = 0; i < 72; i++)
            {
                Vector3 side = Quaternion.AngleAxis(i * 15, Up(home)) * -mining.Elevator.transform.forward;
                Vector3 ground = Ground(home + side * (40 + i / 24 * 8f));
                Vector3 aim = planet.InverseTransformPoint(ground);
                var query = new Buildings.BuildQuery
                {
                    Kind = Buildings.BuildingKind.Depot, Aim = aim,
                    Direction = Vector3.ProjectOnPlane(planet.InverseTransformDirection(side), aim.normalized).normalized
                };
                // The building rule measures the reach from the player.
                Look(ground + Up(ground) * 1.6f + side * 3, ground);
                if (mining.Buildings.TryPlace(query, out var check)) return;
                reason = check.Reason;
            }
            Report += $"Depot: kein Platz ({reason})\n";
        }

        private static void PlaceWorking(Machines.MiningRobotFleet fleet, float away)
        {
            Vector3 home = mining.Elevator.transform.position;
            Vector3 up = Up(home);
            string reason = null;
            for (int i = 0; i < 72; i++)
            {
                Vector3 side = Quaternion.AngleAxis(i * 15, up) * mining.Elevator.transform.forward;
                Vector3 ground = Ground(home + side * (away + i / 24 * 8f));
                var zone = Machines.ZoneSnap.Under(fleet.Grid, fleet.Spec, mining.Planet.transform.InverseTransformPoint(ground), fleet.PlannedSide);
                if (!fleet.TryPlace(fleet.Planned(in zone), ground, out reason)) continue;
                Report += $"{fleet.Spec.Class} platziert ({i}), Zone {zone}\n";
                return;
            }
            Report += $"{fleet.Spec.Class}: kein Platz ({reason})\n";
        }

        private static void LookAtRobot(Machines.MiningRobotFleet fleet, float distance, float angle)
        {
            if (fleet.Count == 0) return;
            var robot = fleet.Body(0);
            Vector3 up = Up(robot.position);
            Vector3 side = Quaternion.AngleAxis(angle, up) * Vector3.ProjectOnPlane(robot.forward, up).normalized;
            Vector3 eye = robot.position + side * distance + up * (distance * .45f);
            Vector3 ground = Ground(eye);
            if (Vector3.Dot(eye - ground, up) < 1) eye = ground + up;
            Look(eye, robot.position + up * fleet.Spec.BodySize.y * .4f);
        }

        /// <summary>First-person view from beside the first robot's zone onto the ground just inside its edge (the preview snaps beside it).</summary>
        private static void LookAtZoneEdge(Machines.MiningRobotFleet fleet)
        {
            if (fleet.Count == 0) return;
            var zone = fleet.Robot(0).Zone;
            var planet = mining.Planet.transform;
            float radius = mining.Planet.Earth.Radius, share = 1 / fleet.Grid.Width(in zone, radius);
            Vector3 At(float u) => Ground(planet.TransformPoint(fleet.Grid.Direction(in zone, u, .5f) * radius));
            Vector3 target = At(1 - .6f * share), feet = At(1 + 4 * share);
            Look(feet + Up(feet) * 2.2f, target);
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
            state.stage = state.rewardedContracts = 2;
            state.credits = 2000;
            freight.Restore(state);
        }

        private static void BuildChain()
        {
            var beams = mining.Beams;
            var dock = mining.Elevator.transform;
            // Funnel on the hill beside the dock (hands fill it), then masts towards the intake.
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
            // The chain stays open for the mast previews; BindChain links it afterwards.
            var line = beams.LastBuilt;
            Report += $"Mastkette: Trichter {(line != null && line.IsFunnel(0) ? "ja" : "nein")}, {line?.Masts ?? 0} Masten\n";
        }

        /// <summary>Nothing links by itself: the chain gets the first port its last mast reaches.</summary>
        private static void BindChain()
        {
            var beams = mining.Beams;
            var line = beams.LastBuilt;
            for (int port = 1; line != null && !line.HasTarget && port <= beams.PortCount; port++) beams.TrySetTarget(line, port, 0, out _, out _);
            Report += $"Mastkette: verbunden {beams.Connected}\n";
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
