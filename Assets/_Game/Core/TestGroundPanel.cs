using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.TestWorld;
using PlanetHarvest.UI;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Window of the test world (F8, IMGUI like the developer panel). Stations: all of them with number and lamp, the
    /// selected one with its explanation, expected against actual values, scenarios, reset and teleport. Spawn: material
    /// and equipment. World: reset, save, balance and limits. A small corner hint names the key while it is closed.
    /// Teleport and measurement work for a guest too; the rest is host only.
    /// </summary>
    public sealed class TestGroundPanel : MonoBehaviour
    {
        private enum Tab { Stations, Spawn, World, Performance }

        private static readonly Tab[] Tabs = (Tab[])System.Enum.GetValues(typeof(Tab));
        private static readonly int[] Amounts = { 1, 10, 100, 1000 };
        private const string NumberField = "testworld.number";

        private EarthMining miner;
        private RadialPlayer player;
        private TestGround ground;
        private bool open;
        private Rect window;
        private Texture2D backdrop;
        private Vector2 scroll, detail;
        private string hint, number = string.Empty;
        private GameLanguage hintLanguage = (GameLanguage)(-1);
        private GUIStyle hintStyle, listStyle;
        private Tab tab;
        private string selected = "11";
        private int amount = 10;
        private List<(MaterialId material, long difference)> balance;

        public bool Open => open;
        /// <summary>Station shown in the window.</summary>
        public string Selected { get => selected; set => selected = value; }

        public void Initialize(EarthMining owner, TestGround testGround)
        {
            miner = owner;
            ground = testGround;
            player = owner.GetComponent<RadialPlayer>();
            owner.Notify(Localization.Text("testworld.ready"));
        }

        private void Update()
        {
            if (miner == null) return;
            var keys = Keyboard.current;
            if (keys != null && keys.f8Key.wasPressedThisFrame) SetOpen(!open);
        }

        public void SetOpen(bool show)
        {
            open = show;
            if (player) player.SetMenuOpen(show);
        }

        private TestWorldDirector Director => ground ? ground.Director : null;

        private void OnGUI()
        {
            if (miner == null) return;
            // Closed, only the corner hint (no layout pass; the text is rebuilt on a language change only).
            useGUILayout = open;
            float scale = Mathf.Max(.75f, Screen.height / 1080f * 1.4f);
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            if (!open)
            {
                if (hintLanguage != Localization.Language || hint == null)
                {
                    hintLanguage = Localization.Language;
                    hint = Localization.Text("testworld.hint");
                }
                hintStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 13 };
                GUI.Label(new Rect(12, Screen.height / scale - 30, 420, 24), hint, hintStyle);
                GUI.matrix = matrix;
                return;
            }
            GUI.skin.label.wordWrap = true;
            if (window.width <= 0) window = new Rect(24, 60, Mathf.Min(760, Screen.width / scale - 48), Mathf.Min(690, Screen.height / scale - 80));
            if (!backdrop)
            {
                backdrop = new Texture2D(1, 1);
                backdrop.SetPixel(0, 0, new Color(.05f, .09f, .1f, .96f));
                backdrop.Apply();
            }
            GUI.DrawTexture(window, backdrop);
            window = GUI.Window(0x5047, window, Draw, Localization.Text("testworld.title"));
            GUI.matrix = matrix;
        }

        private void Draw(int id)
        {
            var director = Director;
            if (director != null)
            {
                if (!director.OnTestWorld) GUILayout.Label(Localization.Text("testworld.wrongPlanet"));
                else if (!director.Built) GUILayout.Label(Localization.Format("testworld.building", director.BuiltCount, director.Stations.Count));
                if (director.Guest) GUILayout.Label(Localization.Text("testworld.guest"));
                GUILayout.BeginHorizontal();
                foreach (var t in Tabs)
                    if (GUILayout.Toggle(tab == t, Localization.Text("testworld.tab." + t.ToString().ToLowerInvariant()), GUI.skin.button)) tab = t;
                GUILayout.EndHorizontal();
                switch (tab)
                {
                    case Tab.Stations: DrawStations(director); break;
                    case Tab.Spawn: DrawSpawn(director); break;
                    case Tab.World: DrawWorld(director); break;
                    case Tab.Performance: DrawPerformance(director); break;
                }
            }
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUILayout.Label(Localization.Text("testworld.keys"));
            if (GUILayout.Button(Localization.Text("testworld.close"))) SetOpen(false);
            GUI.DragWindow(new Rect(0, 0, 10000, 20));
        }

        // ------------------------------------------------------------------ stations

        private void DrawStations(TestWorldDirector director)
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(270));
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Text("testworld.number"), GUILayout.Width(60));
            bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter) &&
                GUI.GetNameOfFocusedControl() == NumberField;
            GUI.SetNextControlName(NumberField);
            number = GUILayout.TextField(number, 4, GUILayout.Width(60));
            bool go = GUILayout.Button(Localization.Text("testworld.go"));
            GUILayout.EndHorizontal();
            if (go || enter)
            {
                var wanted = director.Find(number.Trim().ToUpperInvariant());
                if (wanted != null) { selected = wanted.Id; Go(director, wanted); }
            }
            scroll = GUILayout.BeginScrollView(scroll);
            listStyle ??= new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft };
            var zone = (TestZone)(-1);
            foreach (var station in director.Stations)
            {
                if (station.Zone != zone)
                {
                    zone = station.Zone;
                    GUILayout.Label("<b>" + Localization.Text("testworld.zone." + zone) + "</b>");
                }
                var colour = GUI.color;
                GUI.color = TestSign.Colour(station.Reserved || !station.Built ? StationState.Off : station.Report.State);
                if (GUILayout.Toggle(selected == station.Id, "● " + station.Id + "  " + Localization.Text(station.NameKey), listStyle)) selected = station.Id;
                GUI.color = colour;
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            var shown = director.Find(selected);
            detail = GUILayout.BeginScrollView(detail);
            if (shown != null) DrawStation(director, shown);
            GUILayout.EndScrollView();
            GUILayout.EndHorizontal();
        }

        private void Go(TestWorldDirector director, TestStation station)
        {
            if (director.Teleport(station)) SetOpen(false);
        }

        private void DrawStation(TestWorldDirector director, TestStation station)
        {
            GUILayout.Label("<b>" + station.Id + "  " + Localization.Text(station.NameKey) + "</b>");
            GUILayout.Label(Localization.Text(station.TipKey));
            if (station.Reserved) GUILayout.Label(Localization.Text("testworld.reserved"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.Text("testworld.go"))) Go(director, station);
            GUI.enabled = !director.Guest && director.Built && !station.Reserved;
            if (station.Built)
            {
                if (GUILayout.Button(Localization.Text("testworld.reset"))) director.Reset(station);
                if (GUILayout.Button(Localization.Text("testworld.unload"))) director.Unload(station);
            }
            else if (GUILayout.Button(Localization.Text("testworld.build"))) director.Rebuild(station);
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            if (!station.Built && !station.Reserved) GUILayout.Label(Localization.Text("testworld.notBuilt"));
            if (station.Built && station.Scenarios.Count > 0)
            {
                GUILayout.Label("<b>" + Localization.Text("testworld.scenarios") + "</b>");
                GUI.enabled = !director.Guest && director.Built && !station.Busy;
                foreach (var scenario in station.Scenarios)
                    if (GUILayout.Button(Localization.Text(scenario.Key))) director.Run(station, scenario);
                GUI.enabled = true;
            }
            DrawReport(station.Report);
            if (station.Notes.Count == 0) return;
            GUILayout.Label(Localization.Text("testworld.notes"));
            foreach (var note in station.Notes) GUILayout.Label("· " + note);
        }

        private static void DrawReport(StationReport report)
        {
            if (report.Rows.Count == 0) return;
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("", GUILayout.Width(200));
            GUILayout.Label("<b>" + Localization.Text("testworld.expected") + "</b>", GUILayout.Width(100));
            GUILayout.Label("<b>" + Localization.Text("testworld.actual") + "</b>", GUILayout.Width(100));
            GUILayout.EndHorizontal();
            foreach (var row in report.Rows)
            {
                var colour = GUI.color;
                GUI.color = TestSign.Colour(row.State);
                GUILayout.BeginHorizontal();
                string name = Localization.Text(row.Key);
                GUILayout.Label(row.Material == MaterialId.None ? name : name + " · " + row.Material.Name(), GUILayout.Width(200));
                GUILayout.Label(row.HasExpected ? Value(row.Expected, row.Unit) : "", GUILayout.Width(100));
                GUILayout.Label(Value(row.Actual, row.Unit), GUILayout.Width(100));
                GUILayout.EndHorizontal();
                GUI.color = colour;
            }
        }

        private static string Value(double value, StationUnit unit)
        {
            if (unit == StationUnit.YesNo) return Localization.Text(value > .5 ? "testworld.yes" : "testworld.no");
            string number = value.ToString(System.Math.Abs(value - System.Math.Round(value)) < .005 ? "N0" : "N2",
                Localization.Language == GameLanguage.English ? System.Globalization.CultureInfo.InvariantCulture : German);
            return unit == StationUnit.None ? number : Localization.Format("testworld.unit." + unit, number);
        }

        private static readonly System.Globalization.CultureInfo German = System.Globalization.CultureInfo.GetCultureInfo("de-DE");

        // ------------------------------------------------------------------ spawn

        private void DrawSpawn(TestWorldDirector director)
        {
            GUI.enabled = !director.Guest && director.Built;
            detail = GUILayout.BeginScrollView(detail);
            GUILayout.Label("<b>" + Localization.Text("testworld.material") + "</b>");
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Text("testworld.amount"), GUILayout.Width(70));
            foreach (int a in Amounts)
                if (GUILayout.Toggle(amount == a, a + " m³", GUI.skin.button)) amount = a;
            GUILayout.EndHorizontal();
            int column = 0;
            GUILayout.BeginHorizontal();
            foreach (var spec in miner.Elevator.Freight.Program.Materials)
            {
                if (column++ % 4 == 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
                if (GUILayout.Button(spec.Name)) director.Give(spec.Id, amount);
            }
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Localization.Text("testworld.fillPack")))
            {
                int given = 0;
                foreach (var spec in miner.Elevator.Freight.Program.Materials)
                    if (spec.Id != MaterialId.Water && director.Give(spec.Id, 50)) given++;
                miner.Notify(Localization.Format("testworld.filled", given));
            }
            GUILayout.Space(6);
            GUILayout.Label("<b>" + Localization.Text("testworld.vehicle") + "</b>");
            GUILayout.BeginHorizontal();
            for (int v = 0; v < VehicleBay.Count; v++)
            {
                if (v == 4) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
                string name = VehicleBay.Spec((VehicleKind)v).Name;
                if (GUILayout.Button(name))
                    miner.Notify(Localization.Format(director.Summon((VehicleKind)v) ? "testworld.vehiclePlaced" : "testworld.vehicleBlocked", name));
            }
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Localization.Text("testworld.vehiclesHome"))) director.SendAllHome();
            GUILayout.Space(6);
            GUILayout.Label("<b>" + Localization.Text("testworld.tools") + "</b>");
            GUILayout.BeginHorizontal();
            for (int stage = 0; stage <= MiningTools.MaxStage; stage++)
                if (GUILayout.Button((stage + 1).ToString())) director.SetToolStage(stage);
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Localization.Text("testworld.dynamite"))) director.RefillDynamite();
            GUILayout.EndScrollView();
            GUI.enabled = true;
        }

        // ------------------------------------------------------------------ world

        private void DrawWorld(TestWorldDirector director)
        {
            detail = GUILayout.BeginScrollView(detail);
            GUI.enabled = !director.Guest && director.Built;
            if (GUILayout.Button(Localization.Text("testworld.resetAll"))) director.ResetAll();
            if (GUILayout.Button(Localization.Text("testworld.reload"))) { SetOpen(false); ground.Reload(); return; }
            GUILayout.Space(6);
            GUILayout.Label(Localization.Text("testworld.saveInfo"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.Text("testworld.save"))) miner.Crew.Save();
            if (GUILayout.Button(Localization.Text("testworld.load"))) miner.Crew.Load();
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            if (GUILayout.Button(Localization.Text("testworld.balance"))) balance = director.CheckBalance();
            if (balance != null)
            {
                if (balance.Count == 0) GUILayout.Label(Localization.Text("testworld.balanceOk"));
                foreach (var (material, difference) in balance)
                    GUILayout.Label(Localization.Format("testworld.balanceWrong", material.Name(), (difference / (double)HarvestInventory.CubicMetre).ToString("F3")));
            }
            if (GUILayout.Button(Localization.Text("testworld.rebase"))) { director.Rebase(); balance = null; }
            GUI.enabled = true;
            GUILayout.Space(6);
            GUILayout.Label(Localization.Format("testworld.budget", director.MastCount, StationBudget.MastLimit, miner.Beams.Lines.Count, miner.Buildings.Ledger.Count));
            foreach (var entry in BuildingCatalog.Entries)
                if (entry.Kind != BuildingKind.None && miner.Buildings.LimitOf(entry) < 1000)
                    GUILayout.Label(Localization.Format("testworld.limit", Localization.Text(entry.NameKey), miner.Buildings.CountOf(entry), miner.Buildings.LimitOf(entry)));
            foreach (var note in director.Notes) GUILayout.Label("! " + note);
            GUILayout.EndScrollView();
        }

        // ------------------------------------------------------------------ performance

        private float nextEvaluation;

        private void DrawPerformance(TestWorldDirector director)
        {
            var meter = director.Meter;
            if (Time.unscaledTime >= nextEvaluation)
            {
                nextEvaluation = Time.unscaledTime + .5f;
                meter.Evaluate();
            }
            detail = GUILayout.BeginScrollView(detail);
            Measured("fps", meter.Mean > 0 ? 1000 / meter.Mean : 0, "0");
            Measured("frame", meter.Mean, "0.00");
            Measured("p95", meter.P95, "0.00");
            Measured("p99", meter.P99, "0.00");
            Measured("worst", meter.Worst, "0.0");
            Measured("mesh", meter.MeshMean, "0.00");
            Measured("meshPeak", meter.MeshPeak, "0.0");
            Measured("chains", meter.BeamMean, "0.00");
            Measured("robots", meter.RobotMean, "0.00");
            Measured("buildings", meter.BuildingMean, "0.00");
            Measured("memory", meter.MemoryMegabytes, "0");
            Measured("collections", meter.Collections, "0");
            Measured("network", meter.KilobytesPerSecond, "0.0");
            GUILayout.Label(Localization.Format("testworld.meter.window", meter.Frames, meter.Seconds.ToString("0")));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.Text("testworld.meter.restart"))) meter.Restart();
            if (GUILayout.Button(Localization.Text("testworld.meter.log"))) Debug.Log("[Testwelt] " + meter.Describe());
            GUILayout.EndHorizontal();
            var load = director.Find("111");
            if (load != null)
            {
                GUILayout.Space(6);
                GUILayout.Label("<b>" + Localization.Text(load.NameKey) + "</b>");
                GUI.enabled = !director.Guest && director.Built && load.Built;
                foreach (var scenario in load.Scenarios)
                    if (GUILayout.Button(Localization.Text(scenario.Key))) director.Run(load, scenario);
                GUI.enabled = true;
                DrawReport(load.Report);
                foreach (var note in load.Notes) GUILayout.Label("· " + note);
            }
            GUILayout.EndScrollView();
        }

        private static void Measured(string key, double value, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.Text("testworld.meter." + key), GUILayout.Width(300));
            GUILayout.Label(value.ToString(format, Localization.Language == GameLanguage.English ? System.Globalization.CultureInfo.InvariantCulture : German));
            GUILayout.EndHorizontal();
        }

        private void OnDestroy()
        {
            if (backdrop) Destroy(backdrop);
        }
    }
}
