using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Logistics
{
    /// <summary>What leaves the barrel.</summary>
    public enum ShotKind
    {
        /// <summary>A shell of rock and ore.</summary>
        Solid,
        /// <summary>A stage that is mostly water: a jet instead of a shell.</summary>
        Water,
        /// <summary>The planet's heart (finale only).</summary>
        Core
    }

    /// <summary>
    /// How big the show of a shot is: a pure function of the freight program and the stage's volume, so host, guests and a
    /// loaded save see the same without a word on the network. <see cref="Power"/> runs logarithmically from the smallest
    /// (0) to the largest stage (1) of the program; <see cref="Grade"/> (1 … 5) switches whole effects on. Everything that
    /// scales with the shot is a property here, so picture, sound, shake and HUD grow together.
    /// </summary>
    public readonly struct ShotProfile
    {
        public const int Grades = 5;
        /// <summary>Grade from which an effect joins in: second ring, camera cut and hole in the clouds, lightning, dust storm and cheering, sky ring, ember rain and banner.</summary>
        public const int SecondRing = 2, CameraCut = 3, Storm = 4, Spectacle = 5;
        /// <summary>A water jet of this grade or higher leaves a rainbow behind.</summary>
        public const int Rainbow = 4;

        public readonly ShotKind Kind;
        /// <summary>0 = smallest stage of the program, 1 = largest.</summary>
        public readonly float Power;
        /// <summary>Volume of the shot (cm³).</summary>
        public readonly long Volume;

        public ShotProfile(ShotKind kind, float power, long volume)
        {
            Kind = kind;
            Power = !(power > 0) ? 0 : power > 1 ? 1 : power;
            Volume = Math.Max(0, volume);
        }

        /// <summary>The shot of the finale: the heart of the planet, above every stage.</summary>
        public static ShotProfile Heart => new ShotProfile(ShotKind.Core, 1, 0);

        /// <summary>1 (small) … <see cref="Grades"/>.</summary>
        public int Grade => Math.Min(Grades, 1 + (int)(Power * Grades));

        private float Boost => Kind == ShotKind.Core ? 1.45f : 1;

        /// <summary>Size of fire, flash, shell and rings (1 = the shot of a small stage before there were grades).</summary>
        public float Size => Mix(.75f, 2.5f, Power) * Boost;
        /// <summary>Factor on the number of sparks, embers and clouds of smoke.</summary>
        public float Amount => Mix(.6f, 4.4f, Power * Power) * Boost;
        /// <summary>Rings of pressure at the muzzle.</summary>
        public int Rings => Grade < SecondRing ? 1 : Grade < Storm ? 2 : Grade < Spectacle ? 3 : 4;
        /// <summary>Reach (m from the tower, along the ground) and speed (m/s) of the dust wave.</summary>
        public float WaveReach => Mix(80, 420, Power * Power) * Boost;
        public float WaveSpeed => Mix(58, 105, Power);
        /// <summary>Reach (m) of the light on deck and landscape.</summary>
        public float LightReach => Mix(190, 700, Power) * Boost;
        /// <summary>Camera shake: peak (m), length (s) and reach (m from the muzzle; the largest is felt on the whole planet).</summary>
        public float ShakePeak => Mix(.32f, 1.25f, Power) * Boost;
        public float ShakeSeconds => Mix(2.2f, 7.5f, Power);
        public float ShakeReach => Grade >= Spectacle ? PlanetWide : Mix(260, 760, Power);
        /// <summary>A reach that covers every place on the planet with hardly any loss.</summary>
        public const float PlanetWide = 6000;
        /// <summary>The bang is heard this far (m).</summary>
        public float SoundReach => Grade >= Spectacle ? PlanetWide : Mix(800, 2200, Power);

        /// <summary>Water jet: how long it stands (s), its radius in bores and its height (m).</summary>
        public float JetSeconds => Mix(4, 10, Power);
        public float JetRadius => Mix(.6f, 2.6f, Power);
        public float JetHeight => Mix(230, 820, Power);
        /// <summary>Rain after a jet: distance from the cannon (m) and length (s, from the first drops).</summary>
        public float RainReach => Mix(45, 240, Power);
        public float RainSeconds => Mix(5, 14, Power);

        /// <summary>Seconds the camera cut shows after the shot left the barrel (0 = no cut).</summary>
        public float CutSeconds => Grade < CameraCut ? 0 : Grade == CameraCut ? 2.4f : Grade == Storm ? 3.6f : 5.2f;

        /// <summary>Rounds of cheering of the station crew beyond the one every stage gets.</summary>
        public int ExtraCheers => Grade < Storm ? 0 : Grade == Storm ? 1 : 3;

        private static float Mix(float small, float large, float share) => small + (large - small) * share;

        /// <summary>Place of a volume between the smallest and the largest stage on a logarithmic scale (0 … 1).</summary>
        public static float PowerOf(long volume, long smallest, long largest)
        {
            if (volume <= 0 || smallest <= 0 || largest <= smallest) return 0;
            double share = Math.Log(volume / (double)smallest) / Math.Log(largest / (double)smallest);
            return share <= 0 ? 0 : share >= 1 ? 1 : (float)share;
        }

        /// <summary>A profile in the middle of a grade (developer mode, tests).</summary>
        public static ShotProfile OfGrade(ShotKind kind, int grade)
        {
            grade = Math.Max(1, Math.Min(Grades, grade));
            return new ShotProfile(kind, grade == Grades ? 1 : (grade - .5f) / Grades, 0);
        }

        /// <summary>A stage of the program with the volume that was really loaded (0 = what the stage asks for).</summary>
        public static ShotProfile Of(FreightProgram program, int stage, long volume)
        {
            if (program == null || (uint)stage >= (uint)program.Contracts.Count) return default;
            long smallest = long.MaxValue, largest = 0;
            for (int i = 0; i < program.Contracts.Count; i++)
            {
                long asked = program.Contracts[i].RequiredVolume;
                smallest = Math.Min(smallest, asked);
                largest = Math.Max(largest, asked);
            }
            var contract = program.Contracts[stage];
            if (volume <= 0) volume = contract.RequiredVolume;
            return new ShotProfile(KindOf(contract), PowerOf(volume, smallest, largest), volume);
        }

        /// <summary>Water, if no other material of the stage takes more room.</summary>
        public static ShotKind KindOf(ContractSpec contract)
        {
            long water = 0, most = 0;
            for (int i = 0; i < contract.Requirements.Count; i++)
            {
                var requirement = contract.Requirements[i];
                if (requirement.Material == MaterialId.Water) water = requirement.Volume;
                else most = Math.Max(most, requirement.Volume);
            }
            return water > 0 && water >= most ? ShotKind.Water : ShotKind.Solid;
        }

        /// <summary>
        /// The shot the freight is about: up to the arrival what lies in the barrel, afterwards the stage that arrived last.
        /// Both sides of the arrival give the same profile. Nothing is allocated.
        /// </summary>
        public static ShotProfile Of(EarthFreight freight)
        {
            if (freight == null) return default;
            int done = freight.CompletedContracts;
            if (!freight.ShotFlying && done > 0) return Of(freight.Program, done - 1, freight.LastArrival.volume);
            var contract = freight.Contracts.Current;
            if (contract == null) return default;
            long loaded = 0;
            for (int i = 0; i < contract.Requirements.Count; i++) loaded += freight.Chambered(contract.Requirements[i].Material);
            return Of(freight.Program, done, loaded);
        }
    }
}
