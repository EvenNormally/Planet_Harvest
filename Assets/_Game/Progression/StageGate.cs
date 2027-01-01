namespace PlanetHarvest.Progression
{
    /// <summary>
    /// The stages of the orbital cannon by name (ENTSCHEIDUNGEN.md #487): the number of completed stages an unlock asks
    /// for. Every catalog names a gate instead of a bare number, so "what does a stage unlock" has one source
    /// (<see cref="StageUnlocks"/>) and a changed stage list moves every threshold with it. The values follow the order
    /// of the contract asset; <c>StageUnlocksTests</c> compares both.
    /// </summary>
    public static class StageGate
    {
        /// <summary>Open from the landing on.</summary>
        public const int Start = 0;
        /// <summary>1 · Landevertrag: the link to the station, the first beam, the construction kit.</summary>
        public const int Landing = 1;
        /// <summary>2 · Werkzeugschmiede: the first new hand tools and the doors.</summary>
        public const int ToolForge = 2;
        /// <summary>3 · Absaugtechnik: the suction trunk and the first pump.</summary>
        public const int Suction = 3;
        /// <summary>4 · Werkstatthalle: the workshop, the first vehicles and the gate.</summary>
        public const int Workshop = 4;
        /// <summary>5 · Erste Ebbe: the first share of the sea; larger pumps and beam licence Mk II.</summary>
        public const int FirstEbb = 5;
        /// <summary>6 · Roboterwerk: robots and the logistics buildings that feed them.</summary>
        public const int RobotWorks = 6;
        /// <summary>7 · Kristallresonator: the alien hand tools, the giant robot, the window wall and hardness class 3.</summary>
        public const int Resonator = 7;
        /// <summary>8 · Tagebauwerk: the large mining vehicles and hardness class 4.</summary>
        public const int OpenPit = 8;
        /// <summary>9 · Große Ebbe: the second share of the sea; suction tower and beam licence Mk III.</summary>
        public const int GreatEbb = 9;
        /// <summary>10 · Legierungsschmelze: the late alien tools, the drone hangar and hardness class 5.</summary>
        public const int AlloySmelter = 10;
        /// <summary>11 · Trockenes Meer: the sea is empty; beam licence Mk IV and the great store.</summary>
        public const int DrySea = 11;
        /// <summary>12 · Kernbohrung: the Leviathan and the last stages.</summary>
        public const int CoreBore = 12;

        /// <summary>Number of stages of the campaign.</summary>
        public const int Count = CoreBore;

        /// <summary>Contract ids in stage order (index 0 = <see cref="Landing"/>), as the contract asset lists them.</summary>
        public static readonly string[] Ids =
        {
            "landevertrag", "werkzeugschmiede", "absaugtechnik", "werkstatthalle", "erste_ebbe", "roboterwerk",
            "kristallresonator", "tagebauwerk", "grosse_ebbe", "legierungsschmelze", "trockenes_meer", "kernbohrung"
        };

        /// <summary>Completed stages at which each logistics tier (act) begins: acts 1–6.</summary>
        public static readonly int[] ActStarts = { Start, ToolForge, FirstEbb, Resonator, GreatEbb, DrySea };
    }
}
