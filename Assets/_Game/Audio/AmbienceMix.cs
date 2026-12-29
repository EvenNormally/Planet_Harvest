using System;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>The beds of the ambience, in the order of the weights of <see cref="AmbienceMix"/>.</summary>
    public enum AmbienceBed
    {
        WindOpen, WindHigh, Meadow, Forest, Mushroom, Marsh, Crystal, ShoreSea, ShoreLake, Cave, Deep, Station, Space, Underwater
    }

    /// <summary>
    /// What the ear's place is like, as far as it can be heard. Start from <see cref="Open"/>: the default value would
    /// stand on the shore of every water.
    /// </summary>
    public struct AmbiencePlace
    {
        /// <summary>Metres above the original ground or the current water line, whichever is higher (negative below).</summary>
        public float Height;
        /// <summary>Metres below the original ground (0 above it), and the same as a share of the way down to the heart.</summary>
        public float Depth, DepthShare;
        /// <summary>0 = under the open sky, 1 = rock on all sides above.</summary>
        public float Enclosed;
        /// <summary>Metres along the ground to the current water line of the sea and of a lake (infinite: none near).</summary>
        public float Sea, Lake;
        /// <summary>The place lies over the water of the sea or of a lake.</summary>
        public bool OnSea, OnLake;
        /// <summary>Share of the plants grown here that still stand.</summary>
        public float Plants;
        /// <summary>Shares of the surroundings by what lives there; <see cref="Rock"/> is bare high ground, <see cref="Canopy"/> what keeps the wind out.</summary>
        public float Meadow, Forest, Mushroom, Marsh, Crystal, Rock, Canopy;
        /// <summary>Metres of water over the ear (0 in the air).</summary>
        public float WaterOver;
        /// <summary>Inside the orbital station.</summary>
        public bool Aboard;

        /// <summary>Bare ground under the open sky, far from any water.</summary>
        public static AmbiencePlace Open => new AmbiencePlace { Sea = float.PositiveInfinity, Lake = float.PositiveInfinity, Plants = 1 };

        /// <summary>Adds a share of the surroundings that lies in a biome.</summary>
        public void Add(SurfaceBiome biome, float share)
        {
            switch (biome)
            {
                case SurfaceBiome.Meadow: Meadow += share; break;
                case SurfaceBiome.Highland:
                case SurfaceBiome.RockField: Rock += share; break;
                case SurfaceBiome.MushroomForest: Mushroom += share; Canopy += .7f * share; break;
                case SurfaceBiome.CrystalSteppe: Crystal += share; Rock += share; break;
                case SurfaceBiome.GlowMarsh: Marsh += share; Canopy += .5f * share; break;
                case SurfaceBiome.TentacleJungle: Forest += .65f * share; Marsh += .4f * share; Canopy += share; break;
                case SurfaceBiome.SporeFields: Mushroom += .75f * share; Meadow += .35f * share; Canopy += .4f * share; break;
                case SurfaceBiome.DeepForest: Forest += share; Canopy += share; break;
            }
        }
    }

    /// <summary>
    /// The ambience as a pure function of the place: how loud each bed plays (0…1). Usually one bed leads (life, shore,
    /// cave, station) and the wind lies under it. The beds fade by <see cref="SoundLoop.Fade"/>: slowly while walking from
    /// one place into the next, quickly through the water surface and a teleporter.
    /// </summary>
    public static class AmbienceMix
    {
        public const int Beds = (int)AmbienceBed.Underwater + 1;
        /// <summary>Metres from the water line at which a shore is still at full volume, and at which it is gone.</summary>
        public const float SeaNear = 5, SeaReach = 55, LakeNear = 3, LakeReach = 25;
        /// <summary>Height (m) at which the air begins to thin out, and at which only space is left.</summary>
        public const float ThinAir = 150, NoAir = 400;
        /// <summary>Share of the other beds that is left under water.</summary>
        public const float Drowned = .1f;
        /// <summary>A weight below this is silence: its loop gives the source back.</summary>
        public const float Floor = .05f;
        /// <summary>Wind under a leading bed; open water without a shore near; life where every plant is felled.</summary>
        private const float WindUnder = .4f, OpenSea = .45f, OpenLake = .35f, Bare = .2f;
        /// <summary>Share of the wind the canopy keeps out (#577).</summary>
        private const float Shelter = .6f;

        private static readonly SoundId[] Sounds =
        {
            SoundId.AmbWindOpen, SoundId.AmbWindHigh, SoundId.AmbMeadow, SoundId.AmbForest, SoundId.AmbMushroom, SoundId.AmbMarsh,
            SoundId.AmbCrystal, SoundId.AmbShoreSea, SoundId.AmbShoreLake, SoundId.AmbCave, SoundId.AmbDeep, SoundId.AmbStation,
            SoundId.AmbSpace, SoundId.AmbUnderwater
        };

        public static SoundId SoundOf(AmbienceBed bed) => Sounds[(int)bed];

        /// <summary>Writes the weight of every bed for a place into <paramref name="into"/> (<see cref="Beds"/> long).</summary>
        public static void Weigh(in AmbiencePlace place, float[] into)
        {
            Array.Clear(into, 0, Beds);
            if (place.Aboard)
            {
                into[(int)AmbienceBed.Station] = 1;
                return;
            }
            float sky = 1 - Mathf.Clamp01(place.Enclosed), plants = Mathf.Clamp01(place.Plants);
            // What sounds on the ground carries some way up into the air and down into a pit.
            float carried = sky * (1 - Smooth(12, 70, place.Height)) * (1 - Smooth(3, 25, place.Depth));
            float alive = carried * Mathf.Lerp(Bare, 1, plants), lead = 0;
            Lead(into, AmbienceBed.Meadow, alive * place.Meadow, ref lead);
            Lead(into, AmbienceBed.Forest, alive * place.Forest, ref lead);
            Lead(into, AmbienceBed.Mushroom, alive * place.Mushroom, ref lead);
            Lead(into, AmbienceBed.Marsh, alive * place.Marsh, ref lead);
            Lead(into, AmbienceBed.Crystal, alive * place.Crystal, ref lead);
            Yield(into, lead);
            Lead(into, AmbienceBed.ShoreSea, carried * Mathf.Max(Near(place.Sea, SeaNear, SeaReach), place.OnSea ? OpenSea : 0), ref lead);
            Lead(into, AmbienceBed.ShoreLake, carried * Mathf.Max(Near(place.Lake, LakeNear, LakeReach), place.OnLake ? OpenLake : 0), ref lead);

            float space = Smooth(ThinAir, NoAir, place.Height), high = Mathf.Max(Mathf.Clamp01(place.Rock), Smooth(15, 90, place.Height));
            float shelter = Mathf.Clamp01(place.Canopy) * plants * (1 - Smooth(6, 30, place.Height));
            float wind = sky * (1 - space) * (1 - .65f * Smooth(4, 60, place.Depth)) * Mathf.Lerp(1, WindUnder, lead) * (1 - Shelter * shelter);
            into[(int)AmbienceBed.WindOpen] = wind * (1 - high);
            into[(int)AmbienceBed.WindHigh] = wind * high;
            into[(int)AmbienceBed.Space] = space;

            // The heart is felt even when the whole planet above it is gone.
            float deep = Smooth(.3f, .7f, place.DepthShare);
            into[(int)AmbienceBed.Cave] = (1 - sky) * (1 - .85f * deep);
            into[(int)AmbienceBed.Deep] = deep * Mathf.Lerp(.6f, 1, 1 - sky);

            if (place.WaterOver > 0)
            {
                for (int i = 0; i < Beds; i++) into[i] *= Drowned;
                into[(int)AmbienceBed.Underwater] = Mathf.Lerp(.75f, 1, Smooth(0, 12, place.WaterOver));
            }
            for (int i = 0; i < Beds; i++)
                if (into[i] < Floor) into[i] = 0;
        }

        private static void Lead(float[] into, AmbienceBed bed, float weight, ref float lead)
        {
            weight = Mathf.Clamp01(weight);
            into[(int)bed] = weight;
            if (weight > lead) lead = weight;
        }

        /// <summary>
        /// Where several kinds of life meet, the strongest keeps its weight and the others step back by their distance to
        /// it, so their events do not pile up into noise (#577). Equal ones stay equal: a border is crossed without a jump.
        /// </summary>
        private static void Yield(float[] into, float lead)
        {
            if (lead <= 0) return;
            for (int i = (int)AmbienceBed.Meadow; i <= (int)AmbienceBed.Crystal; i++) into[i] *= into[i] / lead;
        }

        /// <summary>
        /// Seconds until the next gust: 24 to 50 on open ground (#578), 8 to 16 where the high wind blows
        /// (<paramref name="high"/> 0…1). <paramref name="chance"/> is a random number 0…1.
        /// </summary>
        public static float GustWait(float high, float chance)
        {
            high = Mathf.Clamp01(high);
            return Mathf.Lerp(Mathf.Lerp(24, 8, high), Mathf.Lerp(50, 16, high), chance);
        }

        /// <summary>1 up to <paramref name="full"/> metres, then falling to 0 at <paramref name="reach"/>.</summary>
        private static float Near(float metres, float full, float reach)
        {
            float rest = 1 - Mathf.Clamp01((metres - full) / (reach - full));
            return rest * rest;
        }

        /// <summary>0 below <paramref name="from"/>, 1 above <paramref name="to"/>, a soft step between.</summary>
        internal static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3 - 2 * t);
        }
    }
}
