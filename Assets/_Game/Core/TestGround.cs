using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.TestWorld;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Bootstrap of the test world scene (<c>PlanetHarvest_Testgelaende</c>, editor only, not in the build list): loads
    /// the real planet scene without the title and with the small test planet, so the test world never drifts from the
    /// game, then lets the <see cref="TestWorldDirector"/> build its stations and adds the <see cref="TestGroundPanel"/> (F8). While it lives,
    /// <see cref="Active"/> is set: the expedition then saves and loads only in <see cref="SaveFolder"/> and never by itself,
    /// so the player's saves are never touched. A reload of the planet scene (panel) builds everything afresh.
    /// </summary>
    public sealed class TestGround : MonoBehaviour
    {
        /// <summary>True while a test world runs: <see cref="ExpeditionCrew"/> saves and loads only in <see cref="SaveFolder"/>.</summary>
        public static bool Active { get; private set; }

        /// <summary>Own folder of the test world's saves, beside the player's.</summary>
        public static string SaveFolder => System.IO.Path.Combine(SaveSlots.Folder, "Testwelt");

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
        public TestWorldDirector Director { get; private set; }

        /// <summary>True once the stations of the current planet scene stand.</summary>
        public bool Ready => Director != null && Director.Built && miner && Director.Miner == miner;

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
                Director = null;
                frames = 0;
                miner = FindFirstObjectByType<EarthMining>();
                return;
            }
            if (Director != null && miner.Crew && Director.Guest != miner.Crew.IsGuest)
            {
                // Joined a host: his stations are shown instead of the own ones. Back alone: everything is built afresh.
                if (Director.Guest && loadPlanet)
                {
                    Reload();
                    return;
                }
                Director.Dispose();
                Director = new TestWorldDirector(miner);
            }
            if (Director != null)
            {
                Director.Tick(Time.deltaTime);
                return;
            }
            if (miner.Crew == null || !miner.GetComponent<DeveloperMode>()) return;
            if (++frames < SettleFrames) return;
            Director = new TestWorldDirector(miner);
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
            Director = null;
            SceneManager.LoadScene(GameBoot.PlanetScene);
        }

        /// <summary>A save of the test world was applied: the stations take up its state.</summary>
        internal void Loaded() => Director?.Loaded();

        private void OnDestroy()
        {
            if (Current != this) return;
            Current = null;
            Active = false;
            Director?.Dispose();
            if (loadPlanet) UseWorld(null);
        }
    }
}
