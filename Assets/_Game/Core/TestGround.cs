using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Bootstrap of the test ground scene (<c>PlanetHarvest_Testgelaende</c>, editor only, not in the build list): loads
    /// the real planet scene without the title, so the test ground never drifts from the game, then builds the stations
    /// of <see cref="TestGroundScenario"/> on the host and adds the <see cref="TestGroundPanel"/> (F8). While it lives,
    /// <see cref="Active"/> is set: the expedition then neither saves (autosave, F5, pause menu) nor loads, so the
    /// player's saves are never touched. A reload of the planet scene (panel) builds everything afresh.
    /// </summary>
    public sealed class TestGround : MonoBehaviour
    {
        /// <summary>True while a test ground runs: <see cref="ExpeditionCrew"/> refuses every save and load.</summary>
        public static bool Active { get; private set; }

        /// <summary>The running test ground (null without one).</summary>
        public static TestGround Current { get; private set; }

        /// <summary>Frames the planet scene runs before the stations are built (its systems start in their Start calls).</summary>
        private const int SettleFrames = 3;

        [SerializeField, Tooltip("Lädt beim Start die Planetenszene (aus der Testgelände-Szene); Tests hängen sich an eine geladene an.")]
        private bool loadPlanet = true;
        [SerializeField, Tooltip("Planet der Testwelt (TestWorld.asset); leer = der Planet der Spielszene.")]
        private EarthPlanetSettings world;

        private EarthMining miner;
        private int frames;

        /// <summary>Stations of the current planet scene (null until built, also for a guest).</summary>
        public TestGroundScenario Scenario { get; private set; }

        /// <summary>True once the stations of the current planet scene stand.</summary>
        public bool Ready => Scenario != null && Scenario.Built && miner && Scenario.Miner == miner;

        // Without a domain reload on entering play mode the static state would outlive the session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = false;
            Current = null;
        }

        /// <summary>
        /// The next planet scene loads this planet instead of its own (null = its own again). The scene file itself is
        /// never changed. Tests call it before they load the scene and with null when they are done.
        /// </summary>
        public static void UseWorld(EarthPlanetSettings settings) => VoxelPlanet.SettingsOverride = settings;

        /// <summary>
        /// Starts a test ground on an already loaded planet scene (tests): no scene load, the stations are built once
        /// the scene has settled. Destroy the returned object to end it.
        /// </summary>
        public static TestGround Attach()
        {
            var ground = new GameObject("Testgelände").AddComponent<TestGround>();
            ground.loadPlanet = false;
            return ground;
        }

        private void Awake()
        {
            if (Current && Current != this)
            {
                Destroy(gameObject);
                return;
            }
            Current = this;
            Active = true;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            if (Current != this || !loadPlanet) return;
            if (world) UseWorld(world);
            GameBoot.ShowTitle = false;
            SceneManager.LoadScene(GameBoot.PlanetScene);
        }

        private void Update()
        {
            if (!miner)
            {
                Scenario = null;
                frames = 0;
                miner = FindFirstObjectByType<EarthMining>();
                return;
            }
            if (Scenario != null || miner.Crew == null || !miner.GetComponent<DeveloperMode>()) return;
            if (++frames < SettleFrames) return;
            if (miner.Crew.IsGuest)
            {
                // A guest sees the host's world; only the panel's teleports and hints.
                Scenario = TestGroundScenario.Build(miner);
                AddPanel();
                return;
            }
            Scenario = TestGroundScenario.Build(miner);
            Debug.Log("[Testgelände] " + Scenario.Summary());
            AddPanel();
        }

        private void AddPanel()
        {
            var panel = miner.GetComponent<TestGroundPanel>();
            if (!panel) panel = miner.gameObject.AddComponent<TestGroundPanel>();
            panel.Initialize(miner, this);
        }

        /// <summary>Loads the planet scene again; the stations are built afresh (nothing was saved).</summary>
        public void Reload()
        {
            GameBoot.ShowTitle = false;
            miner = null;
            Scenario = null;
            SceneManager.LoadScene(GameBoot.PlanetScene);
        }

        private void OnDestroy()
        {
            if (Current != this) return;
            Current = null;
            Active = false;
            if (loadPlanet) UseWorld(null);
        }
    }
}
