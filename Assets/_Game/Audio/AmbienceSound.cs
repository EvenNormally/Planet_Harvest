using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The air of the place: beds mixed from biome, height and depth, shore, plants, station and water, with single gusts
    /// over the wind. It follows the listener, so in the title and in a cutscene the place of their camera. What the place
    /// is like comes from <see cref="AmbienceScan"/>, how loud each bed plays from <see cref="AmbienceMix"/>.
    /// Added to the player by <see cref="ExpeditionAudio"/>, which calls <see cref="Initialize"/> once.
    /// </summary>
    public sealed class AmbienceSound : MonoBehaviour
    {
        /// <summary>Seconds a bed takes from silence to full while walking, and through the water surface or a teleporter.</summary>
        public const float SlowFade = 2.2f, QuickFade = .3f;
        /// <summary>How long the quick fade holds after such a change (s).</summary>
        private const float QuickFor = 1;
        /// <summary>An ear that moved this far (m) in one frame did not walk there.</summary>
        private const float Jump = 30;
        /// <summary>Farther than this (m) from the station's middle the ear is a camera outside of it.</summary>
        private const float StationReach = 70;
        /// <summary>A sector that grew fewer plants than this is bare by nature, not felled.</summary>
        private const int Barren = 8;
        /// <summary>Wind weaker than this has no gusts.</summary>
        private const float GustWind = .15f;

        private EarthMining miner;
        private readonly AmbienceScan scan = new AmbienceScan();
        private readonly SoundLoop[] beds = new SoundLoop[AmbienceMix.Beds];
        private readonly float[] weights = new float[AmbienceMix.Beds];
        private AmbiencePlace place = AmbiencePlace.Open;
        private Vector3 lastEar;
        private bool known;
        private float quickUntil, gustAt = -1;
        private uint seed = 0x2F6E2B1;

        /// <summary>What the ear's place is like (tests, diagnostics).</summary>
        public AmbiencePlace Place => place;
        /// <summary>The weight a bed is fading to (0…1).</summary>
        public float Weight(AmbienceBed bed) => weights[(int)bed];

        public void Initialize(EarthMining owner)
        {
            miner = owner;
            for (int i = 0; i < beds.Length; i++) beds[i] = new SoundLoop(AmbienceMix.SoundOf((AmbienceBed)i), SlowFade);
        }

        private void Update()
        {
            var planet = miner ? miner.Planet : null;
            if (!planet || planet.Earth == null) return;
            // The beds run on while the game stands still (pause, title): real time.
            float now = Time.unscaledTime;
            Look(planet, now);
            AmbienceMix.Weigh(place, weights);
            float fade = now < quickUntil ? QuickFade : SlowFade;
            for (int i = 0; i < beds.Length; i++)
            {
                beds[i].Fade = fade;
                beds[i].Set(weights[i]);
            }
            Gust(now);
        }

        private void Look(Voxel.VoxelPlanet planet, float now)
        {
            Vector3 ear = SoundBoard.EarPosition(transform.position);
            var landscape = miner.Landscape;
            var hub = miner.Hub;
            bool aboard = miner.Location == CrewLocation.Station && hub &&
                (hub.transform.position - ear).sqrMagnitude < StationReach * StationReach;
            float over = 0;
            bool under = !aboard && landscape && landscape.TryWaterDepth(ear, out over) && over > 0;
            bool jumped = !known || (ear - lastEar).sqrMagnitude > Jump * Jump;
            bool left = place.Aboard && !aboard;
            if (jumped || aboard != place.Aboard || under != (place.WaterOver > 0)) quickUntil = now + QuickFor;
            known = true;
            lastEar = ear;
            if (!aboard)
            {
                Vector3 local = planet.transform.InverseTransformPoint(ear);
                var water = landscape ? landscape.Water : null;
                bool fresh = jumped || left;
                if (fresh) scan.Survey(planet.Earth, water, planet.Data, local);
                else fresh = scan.Step(planet.Earth, water, planet.Data, local);
                if (fresh)
                {
                    place = scan.Place;
                    place.Plants = Standing(landscape, local);
                }
            }
            place.Aboard = aboard;
            place.WaterOver = under ? over : 0;
        }

        /// <summary>Share of the plants grown in the sector under a planet-local point that still stand (1 while it is not in memory).</summary>
        private static float Standing(EarthLandscape landscape, Vector3 local)
        {
            var flora = landscape ? landscape.Flora : null;
            if (!flora || flora.Map == null || !flora.TryLoaded(flora.Map.SectorOf(local), out var sector)) return 1;
            int grown = sector.Plants.Count, standing = 0;
            if (grown < Barren) return 1;
            for (int i = 0; i < grown; i++)
                if (sector.Standing[i]) standing++;
            return standing / (float)grown;
        }

        private void Gust(float now)
        {
            float high = weights[(int)AmbienceBed.WindHigh], wind = Mathf.Max(high, weights[(int)AmbienceBed.WindOpen]);
            if (gustAt >= 0)
            {
                if (now < gustAt) return;
                if (wind >= GustWind) SoundBoard.Play(SoundId.AmbGust, wind * Mathf.Lerp(.6f, 1, Chance()), Mathf.Lerp(.95f, 1.05f, high));
            }
            gustAt = now + AmbienceMix.GustWait(high, Chance());
        }

        private float Chance() => SoundRules.Spread(ref seed) * .5f + .5f;

        private void OnDisable()
        {
            for (int i = 0; i < beds.Length; i++) beds[i]?.Stop();
            known = false;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < beds.Length; i++) beds[i]?.Cut();
        }
    }
}
