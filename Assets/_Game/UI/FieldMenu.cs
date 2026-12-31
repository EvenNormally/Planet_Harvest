namespace PlanetHarvest.Mining
{
    // Values keep their number (append only; 12, 13, 15 and 16 were the separate workshop, depot, sorter and route screens).
    // Cutscene: the finale (UI/FinaleCutscene) holds input and HUD; Esc skips instead of closing.
    // Build: the build panel (V with the build tool, UI/BuildPanel). Workshop: the desks of the station (UI/BankMenu).
    // Building: the one window of every building, chain and robot (UI/BuildingScreen, ENTSCHEIDUNGEN.md #246).
    // Shader: the live shader panel (UI/ShaderPanel, Einstellungen > Grafik > Shader); the scene stays in view.
    // Character: choice of the playable miner and the pixel face editor (UI/CharacterScreen, #261).
    // Logistics: the logistics overview (UI/LogisticsScreen, #301).
    // Tutorial: the guide page of the pause menu (UI/TutorialScreen), a sheet like the settings.
    // Logbook: what the crew has found and done (UI/LogbookScreen), a sheet like the guide page.
    public enum FieldMenu
    {
        Closed = 0, Inventory, Workshop, Settings, Ending, Pause, Title, Shipping, Skills, Minigame, Cutscene, Build,
        Teleport = 14, Building = 17, Character = 18, Shader = 19, Logistics = 20, Tutorial = 21, Logbook = 22
    }
}
