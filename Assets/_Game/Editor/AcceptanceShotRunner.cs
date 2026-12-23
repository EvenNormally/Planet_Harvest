using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Editor play-mode helper for the acceptance images of the cannon/container ring/inventory order: material stream at
    /// the hopper, loading screen, loader trip, shot, deck from above, four sides and the walkway, stage capsules,
    /// HUD early/late and every inventory tab in German and English at 1080p and 21:9, each next to the reference
    /// image. Changes the running game (unlocks, credits, backpack) – never run on a session you want to keep.
    /// Start in play mode: <c>AcceptanceShotRunner.Run()</c>.
    /// </summary>
    public static class AcceptanceShotRunner
    {
        private const string WorldFolder = "Docs/Reports/Screenshots/Versand";
        private const string UiFolder = "Docs/Reports/UI/Inventar";
        private const string Reference = "Docs/Art/Referenzen/Referenz_Inventar.png";
        private static readonly Queue<(float seconds, Action action)> Steps = new Queue<(float, Action)>();
        private static double due;
        private static EarthMining mining;
        private static Camera view;
        private static Rigidbody body;
        private static Behaviour controller;
        private static EarthHud hud;

        public static bool Busy => Steps.Count > 0;
        public static string Report { get; private set; } = string.Empty;

        /// <summary>Only the hopper stream shot (re-take after tuning).</summary>
        public static void RunStream()
        {
            if (Busy || !Application.isPlaying) return;
            Prepare();
            var elevator = mining.Elevator;
            var root = elevator.transform;
            Vector3 deck = root.position + root.up * 1.6f;
            Add(.2f, () =>
            {
                UiScreenshotRunner.SetGameViewSize(1920, 1080);
                mining.CloseMenu();
                Freeze(true);
            });
            StreamShot(elevator, root, deck);
            Add(.2f, () => Freeze(false));
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Prepare()
        {
            Report = string.Empty;
            Directory.CreateDirectory(WorldFolder);
            Directory.CreateDirectory(UiFolder);
            mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            view = mining.GetComponentInChildren<Camera>();
            body = mining.GetComponent<Rigidbody>();
            controller = mining.GetComponent<Player.RadialPlayer>();
            hud = mining.GetComponent<EarthHud>();
        }

        /// <summary>Above the bridge side of the ring, looking at the hopper while a mixed backpack is sorted.</summary>
        private static void StreamShot(Logistics.EarthElevator elevator, Transform root, Vector3 deck)
        {
            World("versand_abladen_materialstrom", () =>
            {
                long unit = HarvestInventory.CubicMetre;
                foreach (var spec in elevator.Freight.Program.Materials)
                    if (elevator.Freight.Unlocks.IsUnlocked(spec.Id)) mining.Inventory.TryAdd(spec.Id, 2 * unit);
                Vector3 intake = elevator.IntakePoint;
                // Behind and above the hopper, looking over it towards the first container of the stage.
                Vector3 slot = StageBay(elevator).position;
                Vector3 mid = (intake + slot) * .5f;
                Look(intake + (intake - slot).normalized * 6 + Up(intake) * 9, mid);
                mining.UnloadAt(mining.Inventory);
            }, .45f);
        }

        public static void Run()
        {
            if (Busy || !Application.isPlaying) return;
            Prepare();
            var elevator = mining.Elevator;
            var root = elevator.transform;
            var freight = elevator.Freight;
            Vector3 deck = root.position + root.up * 1.6f;
            var previousLanguage = Localization.Language;
            Add(.3f, () =>
            {
                UiScreenshotRunner.SetGameViewSize(1920, 1080);
                Localization.Language = GameLanguage.German;
                mining.CloseMenu();
            });

            // Stage capsules in the container ring (start state of a new game: soil and stone), empty, half full, next stage.
            Add(.2f, () => Freeze(true));
            World("stufe_1_leer", () => LookAtBay(elevator, root));
            Add(.2f, () => FillStage(freight, .5f));
            World("stufe_1_halb", () => LookAtBay(elevator, root), 1.6f);
            Add(.2f, () => { FillStage(freight, 1); LoadAndFire(freight); freight.Advance(Progression.EarthFreight.ShotSeconds); });
            World("stufe_2_leer", () => LookAtBay(elevator, root), 1.6f);
            Add(.2f, () => { foreach (var spec in freight.Program.Materials) freight.Unlocks.Unlock(spec.Id); });

            // Deck: above, four sides, the walkway at eye height.
            World("ring_oben", () => Look(deck + root.up * 58 + root.forward * 12, deck));
            string[] sides = { "vorn", "rechts", "hinten", "links" };
            for (int i = 0; i < 4; i++)
            {
                int side = i;
                World($"ring_{sides[i]}", () =>
                {
                    Vector3 dir = Quaternion.AngleAxis(side * 90 + 20, root.up) * root.forward;
                    Look(deck + dir * 36 + root.up * 15, deck + root.up * 2);
                });
            }
            World("ring_laufweg", () =>
            {
                Vector3 dir = Quaternion.AngleAxis(-70, root.up) * root.forward;
                float r = (elevator.Rig != null ? elevator.Rig.TowerFoot : 6.25f) * .5f + elevator.RingRadius * .5f - .75f;
                Vector3 eye = Ground(root.position + dir * r) + Up(root.position + dir * r) * 1.7f;
                Vector3 ahead = Quaternion.AngleAxis(-35, root.up) * dir;
                Look(eye, Ground(root.position + ahead * r) + Up(root.position) * 1.2f);
            });

            // Loading: unload a mixed backpack (stream), the loading screen, the loader on its way, the shot.
            Add(.2f, () =>
            {
                mining.Inventory.TryAdd(MaterialId.Soil, 9 * HarvestInventory.CubicMetre);
                mining.Inventory.TryAdd(MaterialId.Stone, 6 * HarvestInventory.CubicMetre);
                mining.Inventory.TryAdd(MaterialId.IronOre, 3 * HarvestInventory.CubicMetre);
                mining.Inventory.TryAdd(MaterialId.CopperOre, 2 * HarvestInventory.CubicMetre);
            });
            StreamShot(elevator, root, deck);
            Add(.2f, () => Freeze(false));
            foreach (var lang in new[] { GameLanguage.German, GameLanguage.English })
            {
                string suffix = lang == GameLanguage.German ? "de" : "en";
                Add(.2f, () => { Localization.Language = lang; mining.OpenMenu(FieldMenu.Shipping); });
                Capture(WorldFolder, $"versand_menue_{suffix}", 1.2f);
                Add(.1f, () => mining.CloseMenu());
            }
            Add(.2f, () =>
            {
                Localization.Language = GameLanguage.German;
                Freeze(true);
                FillStage(freight, 1);
            });
            World("versand_lader_faehrt", () =>
            {
                Vector3 dir = Quaternion.AngleAxis(-40, root.up) * root.forward;
                Look(deck + dir * 30 + root.up * 6, deck + root.up * 14);
            }, 4.2f);
            World("versand_schuss", () =>
            {
                LoadAndFire(freight);
                Vector3 dir = Quaternion.AngleAxis(-40, root.up) * root.forward;
                Look(deck + dir * 60 + root.up * 8, elevator.MuzzlePoint);
            }, Progression.EarthFreight.IgnitionSeconds + .35f);
            Add(Progression.EarthFreight.FlightSeconds, () => { });
            Add(.2f, () => Freeze(false));

            // HUD early and late (all materials unlocked, every tool, buildings in the hotbar).
            Add(.2f, () => SetEarly());
            Capture(WorldFolder, "hud_frueh_de", 1.5f);
            Add(.2f, () => SetLate());
            Capture(WorldFolder, "hud_spaet_de", 1.5f);
            Add(.2f, () => Localization.Language = GameLanguage.English);
            Capture(WorldFolder, "hud_spaet_en", 1.2f);

            // Inventory tabs, DE/EN, 1080p and 21:9, each with the reference side by side.
            Add(.2f, () => SetMidGame());
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(2560, 1080) })
            foreach (var lang in new[] { GameLanguage.German, GameLanguage.English })
            foreach (InventoryTab tab in Enum.GetValues(typeof(InventoryTab)))
            {
                string name = $"inventar_{TabName(tab)}_{(lang == GameLanguage.German ? "de" : "en")}_{(size.x == 1920 ? "1080p" : "21x9")}";
                Add(.2f, () =>
                {
                    UiScreenshotRunner.SetGameViewSize(size.x, size.y);
                    Localization.Language = lang;
                    mining.OpenMenu(FieldMenu.Inventory);
                    hud.Inventory.ShowTab(tab);
                });
                Capture(UiFolder, name, 1.3f, true);
            }
            Add(.2f, () =>
            {
                mining.CloseMenu();
                Localization.Language = previousLanguage;
                UiScreenshotRunner.SetGameViewSize(1920, 1080);
            });
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        /// <summary>Pedestal of the first material the running stage asks for (any other one once every stage is delivered).</summary>
        private static Transform StageBay(Logistics.EarthElevator elevator)
        {
            var contract = elevator.Freight.Contracts.Current;
            return elevator.Bay(contract != null ? elevator.Freight.Program.IndexOf(contract.Requirements[0].Material) : 0);
        }

        /// <summary>From the rim in front of the first container of the stage, a little above it.</summary>
        private static void LookAtBay(Logistics.EarthElevator elevator, Transform root)
        {
            Vector3 middle = StageBay(elevator).position;
            Vector3 outward = Vector3.ProjectOnPlane(middle - root.position, root.up).normalized;
            Look(middle + outward * 11 + root.up * 5, middle + root.up * 1.5f);
        }

        /// <summary>Fills the containers of the running stage up to a share of their size (material from nowhere).</summary>
        private static void FillStage(Progression.EarthFreight freight, float share)
        {
            var contract = freight.Contracts.Current;
            if (contract == null) return;
            foreach (var need in contract.Requirements)
            {
                long volume = (long)(freight.StageCapacity(need.Material) * (double)share) - freight.StageLoad(need.Material);
                volume = Math.Min(volume, freight.NeededForContract(need.Material));
                if (volume <= 0) continue;
                var pack = new HarvestInventory(volume);
                if (pack.TryAdd(need.Material, volume)) freight.Load(pack, need.Material);
            }
        }

        /// <summary>Skips the remaining trips of the loader and fires the loaded stage.</summary>
        private static void LoadAndFire(Progression.EarthFreight freight)
        {
            for (int second = 0; second < 120 && freight.CheckFire() != Progression.FireCheck.Ready; second++) freight.Advance(1);
            if (!freight.Fire()) Report += "kein Schuss: " + freight.CheckFire() + "\n";
        }

        private static string TabName(InventoryTab tab) => tab switch
        {
            InventoryTab.Tools => "werkzeuge", InventoryTab.Upgrades => "upgrades", InventoryTab.Blueprints => "bauplaene", _ => "rucksack"
        };

        private static void SetEarly()
        {
            mining.CloseMenu();
            var freight = mining.Elevator.Freight;
            var state = freight.Capture();
            state.unlocked = (1 << (int)MaterialId.Soil) | (1 << (int)MaterialId.Stone);
            freight.Restore(state);
            Empty();
            mining.Inventory.TryAdd(MaterialId.Soil, 5 * HarvestInventory.CubicMetre);
            mining.Inventory.TryAdd(MaterialId.Stone, 3 * HarvestInventory.CubicMetre);
        }

        private static void SetLate()
        {
            var freight = mining.Elevator.Freight;
            // From a resting cannon: containers, loader, barrel and shot of the running stage are dropped.
            var state = new Progression.EarthFreight(freight.Program).Capture();
            long unit = HarvestInventory.CubicMetre;
            state.deliveredByMaterial[(int)MaterialId.Soil] = 20 * unit;
            state.deliveredByMaterial[(int)MaterialId.Stone] = 42 * unit;
            state.deliveredByMaterial[(int)MaterialId.IronOre] = 8 * unit;
            state.stage = state.rewardedContracts = 2;
            state.credits = 2480;
            foreach (var spec in freight.Program.Materials) state.unlocked |= 1 << (int)spec.Id;
            freight.Restore(state);
            mining.Equipment.Tools.Restore(Player.MiningTools.AllOwned, Player.MiningTool.PlasmaDrill);
            Empty();
            int i = 0;
            foreach (var spec in freight.Program.Materials) mining.Inventory.TryAdd(spec.Id, (1 + i++ % 3) * unit);
        }

        private static void SetMidGame()
        {
            SetLate();
            Empty();
            long unit = HarvestInventory.CubicMetre;
            var pack = mining.Inventory;
            pack.TryAdd(MaterialId.Crystal, 3 * unit);
            pack.TryAdd(MaterialId.Stone, 5 * unit);
            pack.TryAdd(MaterialId.CopperOre, 4 * unit);
            pack.TryAdd(MaterialId.Gold, 2 * unit);
            pack.TryAdd(MaterialId.Titanium, 2 * unit);
            pack.TryAdd(MaterialId.IronOre, 3 * unit);
            pack.TryAdd(MaterialId.Soil, 2 * unit);
            pack.TryAdd(MaterialId.Water, 2 * unit);
        }

        private static void Empty()
        {
            var sink = new HarvestInventory(1000 * HarvestInventory.CubicMetre);
            foreach (var spec in mining.Elevator.Freight.Program.Materials) mining.Inventory.TransferTo(sink, spec.Id);
        }

        private static void Freeze(bool frozen)
        {
            hud.CanvasRoot.gameObject.SetActive(!frozen);
            controller.enabled = !frozen;
            body.isKinematic = frozen;
            mining.Equipment.gameObject.SetActive(!frozen);
            if (!frozen) view.transform.localPosition = new Vector3(0, view.transform.localPosition.y, 0);
        }

        private static Vector3 Up(Vector3 world) => (world - mining.Planet.transform.position).normalized;

        private static Vector3 Ground(Vector3 world)
        {
            Vector3 up = Up(world);
            return mining.Placement.Ground.Cast(world + up * 20, -up, 60, out float d, out _) ? world + up * 20 - up * d : world;
        }

        private static void Look(Vector3 eye, Vector3 target)
        {
            Vector3 up = Up(eye);
            body.position = eye - up * 1.6f;
            mining.transform.position = body.position;
            mining.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(target - eye, up), up);
            view.transform.position = eye;
            view.transform.rotation = Quaternion.LookRotation(target - eye, up);
        }

        private static void World(string name, Action pose, float settle = .9f)
        {
            Add(.1f, pose);
            Capture(WorldFolder, name, settle);
        }

        private static void Add(float seconds, Action action) => Steps.Enqueue((seconds, action));

        /// <summary>Screen capture → JPG; with <paramref name="compare"/> also a side-by-side image with the reference.</summary>
        private static void Capture(string folder, string name, float seconds, bool compare = false)
        {
            string png = Path.Combine("Temp", "Abnahme-" + name + ".png");
            Add(seconds, () =>
            {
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
                Report += $"{path} {image.width}×{image.height}\n";
                if (compare && File.Exists(Reference)) SideBySide(image, Path.Combine(folder, name + "_vergleich.jpg"));
                UnityEngine.Object.Destroy(image);
            });
        }

        /// <summary>Reference left, game right, both scaled to 720 px height.</summary>
        private static void SideBySide(Texture2D shot, string path)
        {
            var reference = new Texture2D(2, 2, TextureFormat.RGB24, false);
            reference.LoadImage(File.ReadAllBytes(Reference));
            const int height = 720;
            int leftWidth = Mathf.RoundToInt(reference.width * height / (float)reference.height);
            int rightWidth = Mathf.RoundToInt(shot.width * height / (float)shot.height);
            var target = RenderTexture.GetTemporary(leftWidth + 16 + rightWidth, height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.Clear(true, true, new Color(.08f, .1f, .2f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, target.width, target.height, 0);
            Graphics.DrawTexture(new Rect(0, 0, leftWidth, height), reference);
            Graphics.DrawTexture(new Rect(leftWidth + 16, 0, rightWidth, height), shot);
            GL.PopMatrix();
            var result = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            result.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            result.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            File.WriteAllBytes(path, result.EncodeToJPG(84));
            UnityEngine.Object.Destroy(result);
            UnityEngine.Object.Destroy(reference);
        }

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
