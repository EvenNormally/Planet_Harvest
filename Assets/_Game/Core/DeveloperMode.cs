using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Developer mode for fast in-game testing (ENTSCHEIDUNGEN.md #84): F12 opens a panel, F6 toggles flight (noclip).
    /// Available in the editor, in development builds and with the command line switch <c>-ph-dev</c>; inert otherwise.
    /// Cheats mark the expedition as a developer session, whose saves skip the material balance check (they still
    /// load in every build). Host only: a guest's panel only offers flight and teleports.
    /// </summary>
    public sealed class DeveloperMode : MonoBehaviour
    {
        public const string Switch = "-ph-dev";
        /// <summary>Factor on every cut of the local player (big drill).</summary>
        public static float CutBoost { get; private set; } = 1;
        /// <summary>True once a cheat changed the economy or the world without mining (saves skip the balance check).</summary>
        public static bool Tainted { get; internal set; }

        private EarthMining miner;
        private RadialPlayer player;
        private bool open;
        private Rect window;
        private Texture2D backdrop;
        private Vector2 scroll;
        private int lakeIndex, biomeIndex = (int)SurfaceBiome.CrystalSteppe;
        private readonly List<string> log = new List<string>();

        /// <summary>Editor, development build or <c>-ph-dev</c> (read once: no allocation per frame).</summary>
        public static bool Allowed => allowed ??= Application.isEditor || Debug.isDebugBuild ||
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), Switch) >= 0;
        private static bool? allowed;

        public void Initialize(EarthMining owner)
        {
            miner = owner;
            player = owner.GetComponent<RadialPlayer>();
            CutBoost = 1;
            Tainted = false;
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null || !Allowed || miner == null) return;
            if (keys.f12Key.wasPressedThisFrame)
            {
                open = !open;
                player.SetMenuOpen(open);
            }
            if (keys.f6Key.wasPressedThisFrame) ToggleFlight();
        }

        private void ToggleFlight()
        {
            player.Flying = !player.Flying;
            Report(Localization.Text(player.Flying ? "dev.flyOn" : "dev.flyOff"));
        }

        private void Report(string text)
        {
            miner.Notify(text);
            log.Insert(0, text);
            if (log.Count > 6) log.RemoveAt(log.Count - 1);
        }

        private void OnGUI()
        {
            // useGUILayout is off while closed, so the closed panel costs no IMGUI layout pass.
            useGUILayout = open;
            if (!open || miner == null) return;
            GUI.skin.label.wordWrap = true;
            // Centred between the HUD columns, scaled for 1080p; opaque so the HUD below stays out of the way.
            float scale = Mathf.Max(1, Screen.height / 1080f * 1.4f);
            if (window.width <= 0) window = new Rect((Screen.width / scale - 380) / 2, 70, 380, Mathf.Min(640, Screen.height / scale - 90));
            if (!backdrop)
            {
                backdrop = new Texture2D(1, 1);
                backdrop.SetPixel(0, 0, new Color(.06f, .07f, .12f, .96f));
                backdrop.Apply();
            }
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.DrawTexture(window, backdrop);
            window = GUI.Window(0x5048, window, Draw, Localization.Text("dev.title"));
            GUI.matrix = matrix;
        }

        private void Draw(int id)
        {
            bool host = miner.Crew == null || !miner.Crew.IsGuest;
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(Localization.Text("dev.keys"));
            if (GUILayout.Button(Localization.Text(player.Flying ? "dev.flyOff" : "dev.flyOn") + "  [F6]")) ToggleFlight();
            player.FlySpeed = GUILayout.HorizontalSlider(player.FlySpeed, 6, 60);
            GUILayout.Label(Localization.Format("dev.flySpeed", player.FlySpeed));

            GUILayout.Space(6);
            GUILayout.Label(Localization.Text("dev.teleport"));
            if (GUILayout.Button(Localization.Text("dev.toSpawn"))) TeleportToDirection(miner.Planet.Earth.SpawnDirection, 2);
            if (GUILayout.Button(Localization.Text("dev.toElevator"))) TeleportToElevator();
            var lakes = miner.Planet.Earth.Lakes;
            if (GUILayout.Button(Localization.Format("dev.toLake", lakeIndex + 1, lakes.Count)))
            {
                var lake = lakes[lakeIndex];
                Vector3 side = Vector3.Cross(lake.Direction, Vector3.right).normalized;
                TeleportToDirection((lake.Direction * miner.Planet.Earth.Radius + side * (lake.Radius + 4)).normalized, 2);
                lakeIndex = (lakeIndex + 1) % lakes.Count;
            }
            if (GUILayout.Button(Localization.Format("dev.toBiome", Localization.Text("biome." + (SurfaceBiome)biomeIndex))))
            {
                TeleportToBiome((SurfaceBiome)biomeIndex);
                biomeIndex = (biomeIndex + 1) % System.Enum.GetValues(typeof(SurfaceBiome)).Length;
            }
            if (GUILayout.Button(Localization.Text("dev.toCave")))
            {
                var caverns = miner.Planet.Earth.CrystalCaverns;
                var (centre, size) = caverns[Random.Range(0, caverns.Count)];
                Place(miner.Planet.transform.TransformPoint(centre - centre.normalized * (size - 1.6f)), centre.normalized);
            }

            GUILayout.Space(6);
            GUILayout.Label(Localization.Text(host ? "dev.cheats" : "dev.hostOnly"));
            GUI.enabled = host;
            var freight = miner.Elevator.Freight;
            if (GUILayout.Button(Localization.Text("dev.credits")))
            {
                freight.Refund(1000);
                Tainted = true;
                Report(Localization.Text("dev.credits"));
            }
            if (GUILayout.Button(Localization.Text("dev.contract"))) CompleteContract();
            if (GUILayout.Button(Localization.Text("dev.unlock")))
            {
                foreach (var spec in freight.Program.Materials) freight.Unlocks.Unlock(spec.Id);
                Report(Localization.Text("dev.unlock"));
            }
            if (GUILayout.Button(Localization.Text("dev.tools"))) MaxTools();
            bool boost = GUILayout.Toggle(CutBoost > 1, Localization.Text("dev.bigDrill"));
            if (boost != CutBoost > 1)
            {
                CutBoost = boost ? 3 : 1;
                if (boost)
                {
                    miner.Inventory.Resize(5000 * HarvestInventory.CubicMetre);
                    Tainted = true;
                }
                else miner.Inventory.Resize(System.Math.Max(miner.Inventory.Amount, miner.Equipment.Upgrades.Capacity));
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Format("dev.time", Time.timeScale), GUILayout.Width(110));
            foreach (float scale in new[] { 1f, 2f, 4f, 8f })
                if (GUILayout.Button("×" + scale)) Time.timeScale = scale;
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Localization.Text("dev.digPlatform"))) DigUnderPlatform(4);
            GUI.enabled = true;

            GUILayout.Space(6);
            var info = miner.Planet.transform.InverseTransformPoint(miner.transform.position);
            GUILayout.Label(Localization.Format("dev.where", Localization.Text("biome." + miner.Planet.Earth.BiomeAt(info)),
                miner.Planet.Earth.Depth(info), 1f / Mathf.Max(1e-4f, Time.smoothDeltaTime)));
            foreach (var line in log) GUILayout.Label("· " + line);
            GUILayout.EndScrollView();
            if (GUILayout.Button(Localization.Text("dev.close"))) { open = false; player.SetMenuOpen(false); }
            GUI.DragWindow();
        }

        private void Place(Vector3 world, Vector3 localUp)
        {
            Vector3 up = miner.Planet.transform.TransformDirection(localUp);
            Vector3 forward = Vector3.ProjectOnPlane(miner.Planet.transform.forward, up);
            if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(miner.Planet.transform.right, up);
            miner.Place(Station.CrewLocation.Planet, world, Quaternion.LookRotation(forward, up));
        }

        private void TeleportToDirection(Vector3 direction, float above)
        {
            var field = miner.Planet.Earth;
            Vector3 n = direction.normalized;
            float surface = Mathf.Max(field.SurfaceRadius(n), field.WaterLevel);
            Place(miner.Planet.transform.TransformPoint(n * (surface + 1.2f + above)), n);
        }

        private void TeleportToElevator()
        {
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            float r = rig != null ? rig.TowerFoot + 2.5f : 8;
            Vector3 deck = elevator.transform.TransformPoint(new Vector3(r, (rig != null ? rig.DeckHeight : 3) + 1.3f, 0));
            miner.Place(Station.CrewLocation.Planet, deck, Quaternion.LookRotation(elevator.transform.forward, elevator.transform.up));
        }

        /// <summary>Nearest surface point of a biome (spiral sample of 4000 directions).</summary>
        private void TeleportToBiome(SurfaceBiome biome)
        {
            var field = miner.Planet.Earth;
            Vector3 here = miner.Planet.transform.InverseTransformPoint(miner.transform.position).normalized;
            Vector3 best = Vector3.zero;
            float bestAngle = float.MaxValue;
            const int samples = 4000;
            for (int i = 0; i < samples; i++)
            {
                float y = 1 - 2 * (i + .5f) / samples, ring = Mathf.Sqrt(1 - y * y), angle = i * 2.399963f;
                var n = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle));
                if (field.BiomeAt(n) != biome) continue;
                float a = Vector3.Angle(here, n);
                if (a > 3 && a < bestAngle) { bestAngle = a; best = n; }
            }
            if (best == Vector3.zero) { Report(Localization.Format("dev.noBiome", Localization.Text("biome." + biome))); return; }
            TeleportToDirection(best, 3);
            Report(Localization.Format("dev.atBiome", Localization.Text("biome." + biome)));
        }

        private void CompleteContract()
        {
            var freight = miner.Elevator.Freight;
            var contract = freight.Contracts.Current;
            if (contract == null) { Report(Localization.Text("hud.contractsDone")); return; }
            foreach (var requirement in contract.Requirements)
            {
                long missing = requirement.Volume - freight.Contracts.Progress(requirement.Material);
                if (missing > 0) freight.DeliverDirect(requirement.Material, missing);
            }
            Tainted = true;
            Report(Localization.Format("dev.contractDone", contract.Title));
        }

        private void MaxTools()
        {
            var equipment = miner.Equipment;
            equipment.Tools.Restore(MiningTools.AllOwned, equipment.Tools.Active);
            var catalog = equipment.Upgrades.Catalog;
            var levels = new int[UpgradeCatalog.AxisCount];
            for (int a = 0; a < levels.Length; a++) levels[a] = catalog.MaxLevel((UpgradeAxis)a);
            equipment.Upgrades.Restore(levels, miner.Inventory);
            equipment.Refresh(miner.Inventory);
            Tainted = true;
            Report(Localization.Text("dev.tools"));
        }

        /// <summary>Mines the ground under the elevator platform (tests the sinking platform); the dug material is delivered.</summary>
        private void DigUnderPlatform(float depth)
        {
            var elevator = miner.Elevator;
            var planet = miner.Planet;
            var root = elevator.transform;
            float radius = elevator.PlatformRadius + 1.5f, slab = elevator.Rig != null ? elevator.Rig.SlabBottom : .4f;
            float below = depth;
            Vector3 low = planet.transform.InverseTransformPoint(root.position) - Vector3.one * (radius + below + 2);
            Vector3 high = low + Vector3.one * 2 * (radius + below + 2);
            var pack = new HarvestInventory(1000000L * HarvestInventory.CubicMetre);
            int mined = 0;
            using (planet.Batch())
                for (int x = Mathf.FloorToInt(low.x); x <= high.x; x++)
                for (int y = Mathf.FloorToInt(low.y); y <= high.y; y++)
                for (int z = Mathf.FloorToInt(low.z); z <= high.z; z++)
                {
                    var cell = new Vector3Int(x, y, z);
                    Vector3 local = root.InverseTransformPoint(planet.transform.TransformPoint((Vector3)cell + Vector3.one * .5f));
                    if (local.y > slab || local.y < -below || new Vector2(local.x, local.z).magnitude > radius) continue;
                    if (miner.IsFoundation(cell) || !planet.Data.IsSolid(cell)) continue;
                    if (planet.TryMine(pack, cell, out _)) mined++;
                }
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (pack.AmountOf(material) > 0 && elevator.Freight.Program.Contains(material))
                    elevator.Freight.DeliverDirect(material, pack.AmountOf(material));
            }
            Tainted = true;
            Report(Localization.Format("dev.dug", mined));
        }

        private void OnDestroy()
        {
            if (backdrop) Destroy(backdrop);
            CutBoost = 1;
            if (player) player.Flying = false;
        }
    }
}
