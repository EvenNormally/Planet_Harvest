namespace PlanetHarvest.Mining
{
    // Values are appended only; Pause and Title were added for the vertical slice menus.
    // Cutscene: the finale (UI/FinaleCutscene) holds input and HUD; Esc skips instead of closing.
    // Build: the build panel (V with the build tool, UI/BuildPanel). Garage: the workshop screen of a workshop building
    // (UI/WorkshopScreen; Workshop stays the station bank). Depot: the robot list of a robot depot (UI/DepotScreen).
    public enum FieldMenu { Closed, Inventory, Workshop, Settings, Ending, Pause, Title, Shipping, Skills, Minigame, Cutscene, Build, Garage, Depot, Teleport, Sorter, Courier }
}
