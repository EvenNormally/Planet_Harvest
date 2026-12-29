using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using PlanetHarvest.Vehicles;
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
        /// <summary>Endless backpack of the local player: its capacity stays at <see cref="EndlessCapacity"/>.</summary>
        public static bool EndlessPack { get; private set; }
        /// <summary>The local player's hand tools cut every layer regardless of hardness (heart and protection stay).</summary>
        public static bool IgnoreHardness { get; private set; }
        /// <summary>Capacity of the endless backpack: the save limit of developer sessions, more than the whole planet.</summary>
        public const long EndlessCapacity = MinerSnapshot.DeveloperPackLimit;
        private const long BigDrillPack = 5000 * HarvestInventory.CubicMetre;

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
            EndlessPack = false;
            IgnoreHardness = false;
            // A picture switch of an earlier scene, never a setting: every scene starts with the station as it is meant.
            if (!Art.StationTextures.Detail) Art.StationTextures.Detail = true;
        }

        private void Update()
        {
            if (!Allowed || miner == null) return;
            StepFittings();
            // Upgrades, presets and loading resize the pack to the upgrade capacity; the endless pack reopens at once.
            if (EndlessPack && miner.Inventory.Capacity < EndlessCapacity) miner.Inventory.Resize(EndlessCapacity);
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.f12Key.wasPressedThisFrame)
            {
                Show(!open);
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

        /// <summary>
        /// Receives OnGUI for the panel. A component of its own that is only enabled while the panel is open: Unity prepares
        /// IMGUI events for every enabled OnGUI (and allocates for them) even if it returns at once.
        /// </summary>
        private sealed class Panel : MonoBehaviour
        {
            public DeveloperMode Owner;
            private void OnGUI() { if (Owner) Owner.DrawPanel(); }
        }

        private Panel panel;

        private void Show(bool visible)
        {
            open = visible;
            if (visible && !panel)
            {
                panel = gameObject.AddComponent<Panel>();
                panel.Owner = this;
            }
            if (panel) panel.enabled = visible;
        }

        private void DrawPanel()
        {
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
            var baked = miner.Planet.Earth.Baked;
            if (baked != null)
            {
                // Coast planet: the named places of the bake.
                foreach (var site in DevSites)
                    if (baked.TryGetSite(site, out var place) && GUILayout.Button(Localization.Format("dev.toSite", site)))
                        TeleportToSite(place);
            }
            var lakes = miner.Planet.Earth.Lakes;
            if (GUILayout.Button(Localization.Format("dev.toLake", lakeIndex + 1, lakes.Count)))
            {
                var lake = lakes[lakeIndex];
                Vector3 side = Vector3.Cross(lake.Direction, Vector3.right).normalized;
                TeleportToDirection((lake.Direction * miner.Planet.Earth.Radius + side * (lake.Radius + 4)).normalized, 2);
                lakeIndex = (lakeIndex + 1) % lakes.Count;
            }
            // Fill of every water body (host only): sets the drawn volume directly, so the save is marked.
            if (host && miner.Water != null)
                for (int body = 0; body < miner.Water.Count && body < lakes.Count; body++)
                {
                    float fill = (float)miner.Water.Fill(body);
                    GUILayout.Label(Localization.Format("dev.waterFill", lakes[body].Name ?? (body + 1).ToString(), fill * 100));
                    float chosen = GUILayout.HorizontalSlider(fill, 0, 1);
                    if (Mathf.Abs(chosen - fill) < .002f) continue;
                    miner.Water.DeveloperSetFill(body, chosen);
                    Tainted = true;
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
                if (boost) Tainted = true;
                FitPack();
            }
            bool endless = GUILayout.Toggle(EndlessPack, Localization.Text("dev.endlessPack"));
            if (endless != EndlessPack) SetEndlessPack(endless);
            bool soft = GUILayout.Toggle(IgnoreHardness, Localization.Text("dev.ignoreHardness"));
            if (soft != IgnoreHardness) SetIgnoreHardness(soft);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Format("dev.time", Time.timeScale), GUILayout.Width(110));
            foreach (float scale in new[] { 1f, 2f, 4f, 8f })
                if (GUILayout.Button("×" + scale)) Time.timeScale = scale;
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Localization.Text("dev.digPlatform"))) DigUnderPlatform(4);
            if (GUILayout.Button(Localization.Text("finale.devPlay"))) PlayFinale();
            DrawShots("dev.testShot", Logistics.ShotKind.Solid);
            DrawShots("dev.testWaterShot", Logistics.ShotKind.Water);
            DrawStation(host);
            DrawCatalog();
            GUI.enabled = true;

            GUILayout.Space(6);
            var info = miner.Planet.transform.InverseTransformPoint(miner.transform.position);
            GUILayout.Label(Localization.Format("dev.where", Localization.Text("biome." + miner.Planet.Earth.BiomeAt(info)),
                miner.Planet.Earth.Depth(info), 1f / Mathf.Max(1e-4f, Time.smoothDeltaTime)));
            foreach (var line in log) GUILayout.Label("· " + line);
            GUILayout.EndScrollView();
            if (GUILayout.Button(Localization.Text("dev.close"))) { Show(false); player.SetMenuOpen(false); }
            GUI.DragWindow();
        }

        private void Place(Vector3 world, Vector3 localUp)
        {
            Vector3 up = miner.Planet.transform.TransformDirection(localUp);
            Vector3 forward = Vector3.ProjectOnPlane(miner.Planet.transform.forward, up);
            if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(miner.Planet.transform.right, up);
            miner.Place(Station.CrewLocation.Planet, world, Quaternion.LookRotation(forward, up));
        }

        private static readonly string[] DevSites =
            { "harbour.quay", "harbour.lowerQuay", "locks.third", "workshop.front", "hightown.lookout", "observatory.front", "lake.mountain", "lake.spore", "cave.first" };

        private void TeleportToSite(PlanetHarvest.Planets.BakedWorld.Site site)
        {
            Vector3 up = site.Position.normalized;
            Vector3 world = miner.Planet.transform.TransformPoint(site.Position + up * 1.3f);
            Vector3 forward = miner.Planet.transform.TransformDirection(site.Rotation * Vector3.forward);
            miner.Place(Station.CrewLocation.Planet, world, Quaternion.LookRotation(forward, miner.Planet.transform.TransformDirection(up)));
        }

        private void TeleportToDirection(Vector3 direction, float above)
        {
            var field = miner.Planet.Earth;
            Vector3 n = direction.normalized;
            int basin = field.WaterBodyAt(n);
            float surface = Mathf.Max(field.SurfaceRadius(n), basin >= 0 ? field.LevelOf(basin) : field.WaterLevel);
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

        /// <summary>Cheats run on the host or solo only (a guest mirrors the host's state).</summary>
        private bool CanCheat => Allowed && miner != null && (miner.Crew == null || !miner.Crew.IsGuest);

        private bool Cheated(string text)
        {
            Tainted = true;
            miner.Equipment.Refresh(miner.Inventory);
            Report(text);
            return true;
        }

        /// <summary>Puts a catalogued material into the backpack; the pack grows beyond its upgrades if needed.</summary>
        public bool GiveMaterial(MaterialId material, long volume)
        {
            var pack = miner != null ? miner.Inventory : null;
            if (!CanCheat || !miner.Elevator.Freight.Program.Contains(material) || volume <= 0 ||
                volume > MinerSnapshot.DeveloperPackLimit - pack.Amount) return false;
            if (volume > pack.Free) pack.Resize(pack.Amount + volume);
            if (!pack.TryAdd(material, volume)) return false;
            return Cheated(Localization.Format("dev.gave", volume / HarvestInventory.CubicMetre, material.Name()));
        }

        /// <summary>
        /// Switches the endless backpack of the local player. Off, the pack returns to the giant drill's or the upgrade
        /// capacity, but never below what it holds (collected material is never dropped).
        /// </summary>
        public bool SetEndlessPack(bool endless)
        {
            if (!CanCheat) return false;
            if (endless == EndlessPack) return true;
            EndlessPack = endless;
            FitPack();
            return Cheated(Localization.Text(endless ? "dev.endlessOn" : "dev.endlessOff"));
        }

        /// <summary>
        /// Switches "ignore hardness" for the local player's hand tools (layers only; the heart and the foundation
        /// of a ground pad stay protected). Marks the session like every other cheat.
        /// </summary>
        public bool SetIgnoreHardness(bool on)
        {
            if (!CanCheat) return false;
            if (on == IgnoreHardness) return true;
            IgnoreHardness = on;
            return Cheated(Localization.Text(on ? "dev.ignoreHardnessOn" : "dev.ignoreHardnessOff"));
        }

        /// <summary>Pack size of the active developer switches: endless, giant drill or the upgrades.</summary>
        private void FitPack()
        {
            long wanted = EndlessPack ? EndlessCapacity : CutBoost > 1 ? BigDrillPack : miner.Equipment.Upgrades.Capacity;
            // Never below the contents; ore in the compartment does not inflate the base capacity.
            miner.Inventory.Fit(wanted, miner.Inventory.OreShare);
        }

        /// <summary>Adds or removes one hand tool. The starter drill can never be removed.</summary>
        public bool SetToolOwned(MiningTool tool, bool owned)
        {
            if (!CanCheat || (uint)tool >= MiningTools.Count || (tool == MiningTool.Pick && !owned)) return false;
            var tools = miner.Equipment.Tools;
            int mask = owned ? tools.Ownership | 1 << (int)tool : tools.Ownership & ~(1 << (int)tool);
            tools.Restore(mask, !owned && tools.Active == tool ? MiningTool.Pick : tools.Active);
            return Cheated(Localization.Format(owned ? "dev.toolOn" : "dev.toolOff", MiningTools.Spec(tool).Name));
        }

        public bool SetUpgradeLevel(UpgradeAxis axis, int level)
        {
            if (!CanCheat || (uint)axis >= UpgradeCatalog.AxisCount ||
                level < 0 || level > miner.Equipment.UpgradeCatalog.MaxLevel(axis)) return false;
            var upgrades = miner.Equipment.Upgrades;
            var levels = upgrades.Capture();
            levels[(int)axis] = level;
            upgrades.Restore(levels, null);
            // Never drop collected material: an overfull pack keeps its size until it is emptied.
            miner.Inventory.Fit(upgrades.Capacity, miner.Inventory.OreShare);
            return Cheated(Localization.Format("dev.level", miner.Equipment.UpgradeCatalog.Name(axis), level));
        }

        /// <summary>Every skill at its highest level.</summary>
        public bool GrantAllSkills()
        {
            if (!CanCheat) return false;
            miner.Equipment.Upgrades.Skills.SetAll(true);
            miner.Inventory.Expand(miner.Equipment.Upgrades.Capacity);
            return Cheated(Localization.Text("dev.skills"));
        }

        public bool SetCredits(long credits)
        {
            if (!CanCheat || credits < 0 || credits > 1000000000L) return false;
            miner.Elevator.Freight.SetCredits(credits);
            return Cheated(Localization.Format("dev.creditsSet", credits));
        }

        /// <summary>Fulfils contracts up to the given number of completed ones. Only forwards (see presets for a reset).</summary>
        public bool SetCampaignStage(int completed)
        {
            if (!CanCheat) return false;
            var freight = miner.Elevator.Freight;
            if (completed < freight.CompletedContracts || completed > freight.Program.Contracts.Count) return false;
            // Fills what the stage misses, skips the loader and lets the shot arrive at once.
            while (freight.CompletedContracts < completed && freight.ForceStage()) { }
            return Cheated(Localization.Format("dev.stage", freight.CompletedContracts, freight.Program.Contracts.Count));
        }

        public bool UnlockVehicle(VehicleKind kind)
        {
            if (!CanCheat || (uint)kind >= VehicleBay.Count) return false;
            miner.Vehicles.SetOwned(kind, true);
            return Cheated(Localization.Format("dev.vehicle", VehicleBay.Spec(kind).Name));
        }

        /// <summary>
        /// Blueprints unlock with contracts, so the campaign advances as far as the last building needs: every level of
        /// every catalogue entry (<see cref="Buildings.BuildingCatalog"/>), the beam licences (<see cref="Logistics.BeamTiers"/>)
        /// and the systems' own settings, capped at the campaign's contract count. The licences of the building stages come
        /// along free of charge (<see cref="Progression.UpgradeLicenses"/>).
        /// </summary>
        public bool UnlockBuildings()
        {
            if (!CanCheat) return false;
            int needed = Mathf.Max(miner.Beams.Settings.UnlockAfterContracts,
                Mathf.Max(miner.Precision.Spec.UnlockAfterContracts, Buildings.BuildingCatalog.Get(Buildings.BuildingKind.ShorePump).UnlockContracts(0)));
            needed = Mathf.Max(needed, HighestBuildingUnlock());
            needed = Mathf.Min(needed, miner.Elevator.Freight.Program.Contracts.Count);
            miner.Licenses.GrantAll();
            return SetCampaignStage(Mathf.Max(needed, miner.Elevator.Freight.CompletedContracts));
        }

        /// <summary>Most completed contracts any building level or beam licence asks for.</summary>
        public static int HighestBuildingUnlock()
        {
            int needed = 0;
            foreach (var entry in Buildings.BuildingCatalog.Entries)
                for (int level = 0; level < entry.Tiers; level++) needed = Mathf.Max(needed, entry.UnlockContracts(level));
            for (int tier = 0; tier <= Logistics.BeamTiers.Highest; tier++) needed = Mathf.Max(needed, Logistics.BeamTiers.LicenseContracts(tier));
            return needed;
        }

        /// <summary>
        /// Test states "start", "mid" and "end". The terrain stays; grid buildings, build sites (back to site 0 at the
        /// elevator), further precision robots, area sweepers and salvage capsules are cleared (developer sessions are
        /// tainted, so the material balance is not checked).
        /// </summary>
        public bool ApplyPreset(string id)
        {
            if (!CanCheat || (id != "start" && id != "mid" && id != "end")) return false;
            int stage = id == "start" ? 0 : id == "mid" ? miner.Elevator.Freight.Program.Contracts.Count / 2
                : miner.Elevator.Freight.Program.Contracts.Count - 1;
            ClearPlacedObjects();
            miner.Elevator.Freight.ResetCampaign();
            miner.Elevator.SnapContainers();
            miner.Inventory.Empty();
            var equipment = miner.Equipment;
            int owned = id == "start" ? 1 : id == "mid" ? 0b111 : MiningTools.AllOwned;
            equipment.Tools.Restore(owned, MiningTool.Pick);
            var levels = new int[UpgradeCatalog.AxisCount];
            for (int a = 0; a < levels.Length; a++)
            {
                int max = equipment.UpgradeCatalog.MaxLevel((UpgradeAxis)a);
                levels[a] = id == "start" ? 0 : id == "mid" ? max / 2 : max;
            }
            equipment.Upgrades.Skills.SetAll(id == "end");
            equipment.Upgrades.Restore(levels, miner.Inventory);
            for (int v = 0; v < VehicleBay.Count; v++) miner.Vehicles.SetOwned((VehicleKind)v, id == "end");
            miner.Licenses.Restore(null);
            SetCampaignStage(stage);
            if (id != "start") miner.Licenses.GrantAll(miner.Elevator.Freight.CompletedContracts);
            SetCredits(id == "start" ? 0 : id == "mid" ? 1000 : 20000);
            return Cheated(Localization.Format("dev.preset", Localization.Text("dev.preset." + id)));
        }

        /// <summary>
        /// Presets start from an empty build state: no grid buildings, site 0 only, no precision robots or area
        /// sweepers, no salvage capsules (capsule ids keep counting up). Giant robots and beam chains stay as before (their own cheats and removals).
        /// </summary>
        private void ClearPlacedObjects()
        {
            if (miner.Planner) miner.Planner.Cancel();
            if (miner.Buildings) miner.Buildings.Restore(null);
            miner.ResetSites();
            if (miner.Precision) miner.Precision.Restore(null);
            if (miner.Sweepers) miner.Sweepers.Restore(null);
            var capsules = miner.Capsules.Capture();
            capsules.capsules = null;
            miner.Capsules.Restore(capsules);
        }

        private void DrawCatalog()
        {
            var freight = miner.Elevator.Freight;
            GUILayout.Space(6);
            GUILayout.Label(Localization.Text("dev.presets"));
            GUILayout.BeginHorizontal();
            foreach (var id in PresetIds)
                if (GUILayout.Button(Localization.Text("dev.preset." + id))) ApplyPreset(id);
            GUILayout.EndHorizontal();

            var materials = freight.Program.Materials;
            var spec = materials[materialIndex % materials.Count];
            if (GUILayout.Button(Localization.Format("dev.material", spec.Id.Name(),
                    miner.Inventory.AmountOf(spec.Id) / HarvestInventory.CubicMetre))) materialIndex++;
            GUILayout.BeginHorizontal();
            foreach (int amount in GiveAmounts)
                if (GUILayout.Button("+" + amount)) GiveMaterial(spec.Id, amount * HarvestInventory.CubicMetre);
            GUILayout.EndHorizontal();

            var tools = miner.Equipment.Tools;
            for (int i = 1; i < MiningTools.Count; i++)
            {
                bool has = tools.Owns((MiningTool)i);
                bool wanted = GUILayout.Toggle(has, MiningTools.Spec((MiningTool)i).Name);
                if (wanted != has) SetToolOwned((MiningTool)i, wanted);
            }
            for (int a = 0; a < UpgradeCatalog.AxisCount; a++)
            {
                var axis = (UpgradeAxis)a;
                int level = miner.Equipment.Upgrades.Level(axis);
                GUILayout.BeginHorizontal();
                GUILayout.Label(Localization.Format("dev.level", miner.Equipment.UpgradeCatalog.Name(axis), level), GUILayout.Width(220));
                if (GUILayout.Button("-")) SetUpgradeLevel(axis, level - 1);
                if (GUILayout.Button("+")) SetUpgradeLevel(axis, level + 1);
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.Format("dev.creditsSet", 0))) SetCredits(0);
            if (GUILayout.Button("+100")) SetCredits(freight.Credits + 100);
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Localization.Format("dev.stageUp", freight.CompletedContracts, freight.Program.Contracts.Count)))
                SetCampaignStage(freight.CompletedContracts + 1);
            for (int v = 0; v < VehicleBay.Count; v++)
                if (GUILayout.Button(Localization.Format("dev.vehicle", VehicleBay.Spec((VehicleKind)v).Name))) UnlockVehicle((VehicleKind)v);
            if (GUILayout.Button(Localization.Text("dev.buildings"))) UnlockBuildings();
            if (GUILayout.Button(Localization.Text("dev.skills"))) GrantAllSkills();
        }

        private static readonly string[] PresetIds = { "start", "mid", "end" };
        private static readonly int[] GiveAmounts = { 1, 10, 100, 1000 };
        private int materialIndex;

        /// <summary>
        /// Plays the finale cutscene as a rehearsal (the expedition is not finished, no empty heart chamber stays).
        /// Marks the session like every other cheat. Host or solo only; the guest does not see it.
        /// </summary>
        public bool PlayFinale()
        {
            if (!CanCheat || miner.Finale == null || miner.Finale.Playing) return false;
            Show(false);
            Tainted = true;
            Report(Localization.Text("finale.devPlay"));
            miner.RehearseFinale();
            return true;
        }

        private void DrawShots(string label, Logistics.ShotKind kind)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Text(label), GUILayout.Width(110));
            for (int grade = 1; grade <= Logistics.ShotProfile.Grades; grade++)
                if (GUILayout.Button(grade.ToString())) TestShot(kind, grade);
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Shows a shot of any grade without touching the freight (pictures, measuring): only picture, sound and shake on
        /// this machine, so the session is not marked. False while a real shot or the finale is under way.
        /// </summary>
        public bool TestShot(Logistics.ShotKind kind, int grade)
        {
            if (!miner.Elevator || (miner.Finale && miner.Finale.Playing) ||
                !miner.Elevator.StageShot(Logistics.ShotProfile.OfGrade(kind, grade))) return false;
            Show(false);
            return true;
        }

        // ------------------------------------------------------------------ orbital station (#496–#501)

        /// <summary>Phases of the panel's orbit row: over the landing ground, a quarter on (the sea at the limb), opposite, three quarters.</summary>
        private static readonly float[] OrbitPhases = { 0, .25f, .5f, .75f };
        /// <summary>States of <see cref="PreviewTools"/> and their texts, in the order of the panel's row.</summary>
        private static readonly string[] PreviewKeys = { "dev.station.wallOff", "dev.station.wallLocked", "dev.station.wallOffered", "dev.station.wallOwned" };
        private Station.StationDesk stationDesk = Station.StationDesk.ToolStages;
        private int stationLevel, stationSubject, toolPreview = -1;
        /// <summary>Row of fittings under way: desk, thing (-1 = the next one with every stage) and next stage (-1 = none).</summary>
        private Station.StationDesk fittingDesk;
        private int fittingSubject, fittingLevel = -1;

        /// <summary>Pictures aboard change nothing that is saved or sent: a guest may look at them too.</summary>
        private bool CanShow => Allowed && miner != null && miner.Hub;

        /// <summary>True while <see cref="PlayFittings"/> still has stages to show.</summary>
        public bool PlayingFittings => fittingLevel >= 0;

        /// <summary>
        /// Rooms, fittings, teleporter show, orbit, tool wall and textures of the station. Only the orbit phase is part of
        /// the save and marks the session; everything else is a picture on this machine.
        /// </summary>
        private void DrawStation(bool host)
        {
            var hub = miner.Hub;
            if (!hub) return;
            GUILayout.Space(6);
            GUILayout.Label(Localization.Text("dev.station.title"));
            GUI.enabled = host;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.Text("dev.station.aboard"))) BoardStation();
            if (GUILayout.Button(Localization.Text("dev.station.leave"))) LeaveStation();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.Format("dev.station.mount", 1))) StandAtDesk(Station.StationDesk.Tools, 0);
            if (GUILayout.Button(Localization.Format("dev.station.mount", 8))) StandAtDesk(Station.StationDesk.Tools, 7);
            if (GUILayout.Button(Localization.Text("dev.station.pad"))) StandAtPad();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.Text("dev.station.cupola"))) StandAtWindow();
            if (GUILayout.Button(Localization.Text("dev.station.arcades"))) StandAtArcades();
            if (GUILayout.Button(Localization.Text("dev.station.wardrobe"))) StandAtWardrobe();
            if (GUILayout.Button(Localization.Text("dev.station.status"))) StandAtStatus();
            GUILayout.EndHorizontal();

            // Fitting: the number of a desk chooses it and (host) leads there; the look goes to the turntable.
            GUI.enabled = true;
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Text(Station.StationDesks.NameKey(stationDesk)), GUILayout.Width(110));
            for (int i = 1; i < Station.StationDesks.Count; i++)
            {
                bool chosen = (int)stationDesk == i;
                if (GUILayout.Toggle(chosen, i.ToString(), GUI.skin.button) == chosen) continue;
                stationDesk = (Station.StationDesk)i;
                stationSubject = 0;
                if (host) StandAtFitting(stationDesk);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Text("dev.station.level"), GUILayout.Width(110));
            for (int level = 0; level <= Station.UpgradeBayRules.HighestLevel; level++)
                if (GUILayout.Toggle(stationLevel == level, level.ToString(), GUI.skin.button)) stationLevel = level;
            GUILayout.EndHorizontal();
            int subjects = Station.UpgradeBay.Subjects(stationDesk);
            if (subjects > 0)
            {
                stationSubject %= subjects;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("<", GUILayout.Width(30))) stationSubject = (stationSubject + subjects - 1) % subjects;
                GUILayout.Label(SubjectOf(stationDesk, stationSubject));
                if (GUILayout.Button(">", GUILayout.Width(30))) stationSubject = (stationSubject + 1) % subjects;
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.Text("dev.station.play"))) Watch(PlayFitting(stationDesk, stationLevel, stationSubject));
            if (GUILayout.Button(Localization.Text("dev.station.playAll"))) Watch(PlayFittings(stationDesk, stationSubject));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Text("dev.station.jump"), GUILayout.Width(110));
            if (GUILayout.Button(Localization.Text("dev.station.jumpStation"))) Watch(ShowTeleporter(Station.CrewLocation.Station));
            if (GUILayout.Button(Localization.Text("dev.station.jumpBase"))) Watch(ShowTeleporter(Station.CrewLocation.Planet));
            GUILayout.EndHorizontal();

            GUI.enabled = host && !hub.Replica;
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Format("dev.station.phase", hub.Phase), GUILayout.Width(110));
            foreach (float phase in OrbitPhases)
                if (GUILayout.Button(phase.ToString("0.##"))) SetOrbitPhase(phase);
            GUILayout.EndHorizontal();
            GUI.enabled = true;

            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Text("dev.station.wall"), GUILayout.Width(90));
            for (int i = 0; i < PreviewKeys.Length; i++)
            {
                bool chosen = toolPreview == i - 1;
                if (GUILayout.Toggle(chosen, Localization.Text(PreviewKeys[i]), GUI.skin.button) != chosen) PreviewTools(i - 1);
            }
            GUILayout.EndHorizontal();
            bool detail = GUILayout.Toggle(Art.StationTextures.Detail, Localization.Text("dev.station.textures"));
            if (detail != Art.StationTextures.Detail) SetStationTextures(detail);
            if (GUILayout.Button(Localization.Text("dev.station.cheer"))) CheerStation();
            GUI.enabled = host;
        }

        /// <summary>Closes the panel and gives the view back once a picture runs: it would be hidden behind the panel.</summary>
        private void Watch(bool started)
        {
            if (!started) return;
            Show(false);
            player.SetMenuOpen(false);
        }

        private static string SubjectOf(Station.StationDesk desk, int subject) =>
            subject >= 0 && subject < Station.UpgradeBay.Subjects(desk) ? Station.UpgradeBay.SubjectName(desk, subject) : "–";

        /// <summary>Moving about aboard: host or solo, on foot and not during the finale. Does not mark the session.</summary>
        private bool CanVisit()
        {
            if (!CanCheat || !miner.Hub || (miner.Finale && miner.Finale.Playing)) return false;
            if (miner.Riding == null) return true;
            Report(Localization.Text("msg.dismountFirst"));
            return false;
        }

        /// <summary>Arrives on the station's teleporter pad, from wherever the player is.</summary>
        public bool BoardStation() => Travel(Station.CrewLocation.Station);

        /// <summary>Arrives on the teleporter pad of the landing base.</summary>
        public bool LeaveStation() => Travel(Station.CrewLocation.Planet);

        private bool Travel(Station.CrewLocation target)
        {
            if (!CanVisit()) return false;
            miner.ArriveAt(target);
            return true;
        }

        /// <summary>Stands in front of a desk of the upgrade room and looks at it; the tool wall: at the mount <paramref name="place"/> (from 0).</summary>
        public bool StandAtDesk(Station.StationDesk desk, int place)
        {
            if ((uint)desk >= Station.StationDesks.Count || !CanVisit()) return false;
            var pose = miner.Hub.StandPose(desk, place);
            miner.Place(Station.CrewLocation.Station, pose.position, pose.rotation);
            return true;
        }

        /// <summary>
        /// Stands inside the door of the upgrade room and looks at the turntable: from a desk an arm in its working pose
        /// would hang right before the eyes.
        /// </summary>
        public bool StandAtFitting(Station.StationDesk desk)
        {
            if (desk == Station.StationDesk.Tools || (uint)desk >= Station.StationDesks.Count || !CanVisit()) return false;
            var layout = miner.Hub.Layout;
            Vector3 table = layout.Turntable.position, door = layout.Pad.position - table;
            door.y = 0;
            if (door.sqrMagnitude < 1e-4f) door = Vector3.right;
            return StandAboard(table + door.normalized * FittingDistance, -door);
        }

        /// <summary>Metres from the turntable to the place the fitting is watched from (just inside the room's door).</summary>
        private const float FittingDistance = 5f;

        /// <summary>Stands beside the station's teleporter pad and looks across it.</summary>
        public bool StandAtPad()
        {
            if (!CanVisit()) return false;
            var pad = miner.Hub.Layout.Pad;
            Vector3 ahead = pad.rotation * Vector3.forward;
            return StandAboard(pad.position - ahead * 1.9f, ahead);
        }

        /// <summary>Stands in the cupola close to the big window; the planet lies straight ahead.</summary>
        public bool StandAtWindow()
        {
            if (!CanVisit()) return false;
            var layout = miner.Hub.Layout;
            // Outward is the way from the hologram in the middle of the cupola to the window.
            Vector3 window = layout.Windows[0].position, outward = window - layout.Holo.position;
            outward.y = 0;
            outward.Normalize();
            return StandAboard(window - outward * 1.07f, outward);
        }

        /// <summary>Stands in the quarters before the two arcade machines.</summary>
        public bool StandAtArcades()
        {
            if (!CanVisit()) return false;
            var machines = miner.Hub.Layout.Arcades;
            Vector3 middle = (machines[0].position + machines[1].position) * .5f, room = machines[0].rotation * Vector3.forward;
            return StandAboard(middle + room * 1.8f, -room);
        }

        /// <summary>Stands in the quarters before the wardrobe.</summary>
        public bool StandAtWardrobe()
        {
            if (!CanVisit()) return false;
            var wardrobe = miner.Hub.Layout.Wardrobe;
            Vector3 room = wardrobe.rotation * Vector3.forward;
            return StandAboard(wardrobe.position + room * 1.4f, -room);
        }

        /// <summary>Stands in the quarters before the status wall.</summary>
        public bool StandAtStatus()
        {
            if (!CanVisit()) return false;
            var wall = miner.Hub.Layout.Status;
            Vector3 room = wall.rotation * Vector3.forward;
            return StandAboard(wall.position + room * 2.2f, -room);
        }

        /// <summary>Puts the player on the deck at a station-local place (its height does not count) with a level look.</summary>
        private bool StandAboard(Vector3 local, Vector3 look)
        {
            var hub = miner.Hub;
            local.y = hub.Layout.Arrival.y;
            look.y = 0;
            if (look.sqrMagnitude < 1e-6f) look = Vector3.back;
            miner.Place(Station.CrewLocation.Station, hub.ToWorld(local), hub.ToWorld(Quaternion.LookRotation(look.normalized, Vector3.up)));
            return true;
        }

        /// <summary>
        /// Shows the fitting of one stage at a desk of the upgrade room; <paramref name="subject"/> = the thing on the
        /// turntable (-1 = the plain fitting). Nothing is bought.
        /// </summary>
        public bool PlayFitting(Station.StationDesk desk, int level, int subject)
        {
            if (!CanFit(desk) || level < 0 || level > Station.UpgradeBayRules.HighestLevel) return false;
            fittingLevel = -1;
            Fit(desk, level, subject);
            return true;
        }

        /// <summary>
        /// Shows every stage of a desk one after the other, each when the one before is done; <paramref name="subject"/> -1
        /// takes the next thing with every stage.
        /// </summary>
        public bool PlayFittings(Station.StationDesk desk, int subject)
        {
            if (!CanFit(desk)) return false;
            fittingDesk = desk;
            fittingSubject = subject;
            Fit(desk, 0, Mathf.Max(0, subject));
            fittingLevel = 1;
            return true;
        }

        /// <summary>Ends a row of fittings; the one that is shown runs out.</summary>
        public void StopFittings() => fittingLevel = -1;

        private bool CanFit(Station.StationDesk desk) =>
            CanShow && miner.Hub.Bay && desk != Station.StationDesk.Tools && (uint)desk < Station.StationDesks.Count;

        private void Fit(Station.StationDesk desk, int level, int subject)
        {
            int count = Station.UpgradeBay.Subjects(desk);
            subject = subject < 0 || count <= 0 ? -1 : subject % count;
            miner.Hub.PlayUpgrade(desk, level, subject);
            Report(Localization.Format("dev.station.fitting", Localization.Text(Station.StationDesks.NameKey(desk)), Station.UpgradeBay.StageOf(desk, level), SubjectOf(desk, subject)));
        }

        /// <summary>The next stage of a row of fittings, once the one before is done.</summary>
        private void StepFittings()
        {
            if (fittingLevel < 0) return;
            if (!CanFit(fittingDesk) || (!miner.Hub.Bay.Running && fittingLevel > Station.UpgradeBayRules.HighestLevel))
            {
                fittingLevel = -1;
                return;
            }
            if (miner.Hub.Bay.Running) return;
            Fit(fittingDesk, fittingLevel, fittingSubject < 0 ? fittingLevel : fittingSubject);
            fittingLevel++;
        }

        /// <summary>Plays the jump show of the pad aboard or at the landing base; nobody travels.</summary>
        public bool ShowTeleporter(Station.CrewLocation at)
        {
            if (!CanShow) return false;
            var pad = at == Station.CrewLocation.Station ? miner.Hub.Pad : miner.BasePad;
            if (!pad) return false;
            pad.Flash();
            return true;
        }

        /// <summary>
        /// Moves the station along its orbit (0 … 1). A player aboard keeps their place: the station snaps to the phase and
        /// would leave them behind in space. The phase is saved, so this marks the session.
        /// </summary>
        public bool SetOrbitPhase(float phase)
        {
            if (!CanCheat || !miner.Hub || miner.Hub.Replica) return false;
            bool aboard = miner.Location == Station.CrewLocation.Station;
            Vector3 place = miner.CrewPosition;
            Quaternion facing = miner.CrewRotation;
            miner.Hub.SetPhase(phase);
            if (aboard) miner.Place(Station.CrewLocation.Station, miner.Hub.ToWorld(place), miner.Hub.ToWorld(facing));
            return Cheated(Localization.Format("dev.station.phaseSet", miner.Hub.Phase));
        }

        /// <summary>Shows every mount of the tool wall locked (0), on sale (1) or owned (2); -1 = as it really is. Display only.</summary>
        public bool PreviewTools(int state)
        {
            if (!CanShow || !miner.Hub.Tools || state < -1 || state > 2) return false;
            toolPreview = state;
            miner.Hub.Tools.Preview(state);
            return true;
        }

        /// <summary>Detail textures of the station on or off (to compare); on again with the next scene.</summary>
        public bool SetStationTextures(bool on)
        {
            if (!CanShow) return false;
            Art.StationTextures.Detail = on;
            return true;
        }

        /// <summary>The station's crew throws its arms up.</summary>
        public bool CheerStation()
        {
            if (!CanShow) return false;
            miner.Hub.Cheer();
            return true;
        }

        private void CompleteContract()
        {
            var freight = miner.Elevator.Freight;
            var contract = freight.Contracts.Current;
            if (contract == null) { Report(Localization.Text("hud.contractsDone")); return; }
            freight.ForceStage();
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
            // Deck, balcony and both ramps (#255): everything the platform needs free before it may sink.
            float radius = elevator.PlatformRadius + 26, below = depth;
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
                    if (local.y < -below || !elevator.MustBeClear(local, 1.5f)) continue;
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
            EndlessPack = false;
            IgnoreHardness = false;
            if (player) player.Flying = false;
        }
    }
}
