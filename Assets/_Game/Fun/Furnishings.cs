using PlanetHarvest.Buildings;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// Furniture of a base (#545, pure): grid buildings without a window, a store or ports. The one place that says
    /// which kinds are furniture and what the interact key does there; the names of seats, sides and moving parts are the
    /// contract with the models (Tools/Blender/gebaeude g20–g29).
    /// </summary>
    public static class Furnishings
    {
        /// <summary>Most pieces of one kind of furniture, and most game tables of one kind.</summary>
        public const int Limit = 24, TableLimit = 2;
        /// <summary>Height of a seat above the floor of the model (metres): the seat anchors lie there.</summary>
        public const float SeatHeight = .45f;
        /// <summary>Anchors and moving parts the code looks up in the models.</summary>
        public const string SideA = "Seite_A", SideB = "Seite_B", Field = "Feld", Board = "Anzeige", Cloth = "Sprungtuch",
            Puck = "Puck", MalletA = "Schlaeger_A", MalletB = "Schlaeger_B", Ball = "Ball";

        public static bool Is(BuildingKind kind) => kind >= BuildingKind.Bench && kind <= BuildingKind.Foosball;

        /// <summary>Places to sit (0 for furniture nobody sits on).</summary>
        public static int Seats(BuildingKind kind) => kind == BuildingKind.Bench ? 2 : kind == BuildingKind.Armchair ? 1 : 0;

        /// <summary>
        /// How far in front of its anchor a body sits (metres): the sitting clip wants the front edge of the seat a hand's
        /// breadth before the hips and room for the backpack behind them.
        /// </summary>
        public static float SeatForward(BuildingKind kind) => kind == BuildingKind.Armchair ? .2f : .12f;

        /// <summary>Name of a seat anchor (first seat = 0).</summary>
        public static string SeatName(int seat) => seat == 0 ? "Sitz1" : "Sitz2";

        public static bool IsTable(BuildingKind kind) => kind == BuildingKind.AirHockey || kind == BuildingKind.Foosball;

        public static bool IsTrampoline(BuildingKind kind) => kind == BuildingKind.Trampoline;

        /// <summary>Name of the rod of a side (0 = A, 1 = B) of the football table, <paramref name="row"/> 0 = keeper … 3 = attack.</summary>
        public static string RodName(int side, int row) => (side == 0 ? "Stange_A" : "Stange_B") + (row + 1);

        /// <summary>The rules of a game table (a fresh game); null for every other kind.</summary>
        public static ITableGame NewGame(BuildingKind kind) =>
            kind == BuildingKind.AirHockey ? new AirHockeyRules() : kind == BuildingKind.Foosball ? new FoosballRules() : (ITableGame)null;

        /// <summary>Most of an entry that may stand; -1 for entries that are no furniture.</summary>
        public static int LimitOf(BuildingKind kind) => !Is(kind) ? -1 : IsTable(kind) ? TableLimit : Limit;
    }
}
