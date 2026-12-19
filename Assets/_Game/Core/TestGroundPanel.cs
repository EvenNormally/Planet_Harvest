using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Panel of the test ground (F8, IMGUI like the developer panel): every station with a line on what to try there and
    /// a teleport, the backpack filled with every material, the stores topped up, the planet scene reloaded. A small
    /// corner hint names the key while the panel is closed. Teleports work for a guest too; the rest is host only.
    /// </summary>
    public sealed class TestGroundPanel : MonoBehaviour
    {
        private EarthMining miner;
        private RadialPlayer player;
        private TestGround ground;
        private bool open;
        private Rect window;
        private Texture2D backdrop;
        private Vector2 scroll;
        private string hint;
        private GameLanguage hintLanguage = (GameLanguage)(-1);
        private GUIStyle hintStyle;

        public bool Open => open;

        public void Initialize(EarthMining owner, TestGround testGround)
        {
            miner = owner;
            ground = testGround;
            player = owner.GetComponent<RadialPlayer>();
            owner.Notify(Localization.Text("testground.ready"));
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

        private bool Host => miner.Crew == null || !miner.Crew.IsGuest;

        private void OnGUI()
        {
            if (miner == null) return;
            // Closed, only the corner hint (no layout pass; the text is rebuilt on a language change only).
            useGUILayout = open;
            float scale = Mathf.Max(1, Screen.height / 1080f * 1.4f);
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            if (!open)
            {
                if (hintLanguage != Localization.Language || hint == null)
                {
                    hintLanguage = Localization.Language;
                    hint = Localization.Text("testground.hint");
                }
                hintStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 13 };
                GUI.Label(new Rect(12, Screen.height / scale - 30, 420, 24), hint, hintStyle);
                GUI.matrix = matrix;
                return;
            }
            GUI.skin.label.wordWrap = true;
            if (window.width <= 0) window = new Rect(24, 70, 420, Mathf.Min(680, Screen.height / scale - 90));
            if (!backdrop)
            {
                backdrop = new Texture2D(1, 1);
                backdrop.SetPixel(0, 0, new Color(.05f, .09f, .1f, .96f));
                backdrop.Apply();
            }
            GUI.DrawTexture(window, backdrop);
            window = GUI.Window(0x5047, window, Draw, Localization.Text("testground.title"));
            GUI.matrix = matrix;
        }

        private void Draw(int id)
        {
            var scenario = ground ? ground.Scenario : null;
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(Localization.Text("testground.intro"));
            if (scenario == null || (!scenario.Built && Host)) GUILayout.Label(Localization.Text("testground.building"));
            if (!Host) GUILayout.Label(Localization.Text("testground.guest"));
            if (scenario != null)
            {
                foreach (var site in scenario.Sites)
                {
                    GUILayout.Space(4);
                    string key = "testground.station." + site.Station.ToString().ToLowerInvariant();
                    GUILayout.Label("<b>" + Localization.Text(key) + "</b>");
                    GUILayout.Label(Localization.Text(key + ".tip"));
                    GUI.enabled = site.Placed;
                    if (GUILayout.Button(Localization.Text(site.Placed ? "testground.teleport" : "testground.missing")) && scenario.Teleport(site.Station))
                        SetOpen(false);
                    GUI.enabled = true;
                }
                if (scenario.Notes.Count > 0) GUILayout.Label(Localization.Format("testground.refused", scenario.Notes.Count));
            }
            GUILayout.Space(6);
            GUI.enabled = Host && scenario != null && scenario.Built;
            if (GUILayout.Button(Localization.Text("testground.fillPack")))
                miner.Notify(Localization.Format("testground.filled", scenario.FillBackpack()));
            if (GUILayout.Button(Localization.Text("testground.refill")))
            {
                scenario.Refill();
                miner.Notify(Localization.Text("testground.refilled"));
            }
            GUI.enabled = Host;
            if (GUILayout.Button(Localization.Text("testground.reload")))
            {
                SetOpen(false);
                ground.Reload();
            }
            GUI.enabled = true;
            GUILayout.Label(Localization.Text("testground.keys"));
            GUILayout.EndScrollView();
            if (GUILayout.Button(Localization.Text("testground.close"))) SetOpen(false);
            GUI.DragWindow();
        }

        private void OnDestroy()
        {
            if (backdrop) Destroy(backdrop);
        }
    }
}
