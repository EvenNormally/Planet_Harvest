namespace PlanetHarvest.Progression
{
    /// <summary>Snapshot of what a new player has already done; filled by the HUD from live game state.</summary>
    public readonly struct OnboardingState
    {
        public readonly long CarriedCubicMetres, LoadedAtLiftCubicMetres, DeliveredCubicMetres, Credits, CheapestUpgrade;
        public readonly int CompletedContracts, UpgradesBought;
        public readonly bool BeamUnlocked, HasHopper;

        public OnboardingState(long carried, long loadedAtLift, long delivered, int completedContracts, long credits,
            long cheapestUpgrade, int upgradesBought, bool beamUnlocked, bool hasHopper)
        {
            CarriedCubicMetres = carried;
            LoadedAtLiftCubicMetres = loadedAtLift;
            DeliveredCubicMetres = delivered;
            CompletedContracts = completedContracts;
            Credits = credits;
            CheapestUpgrade = cheapestUpgrade;
            UpgradesBought = upgradesBought;
            BeamUnlocked = beamUnlocked;
            HasHopper = hasHopper;
        }
    }

    /// <summary>
    /// Step-by-step guidance through the core loop (mine → load → ship → credits → upgrade → transport) without a
    /// separate tutorial mode: the next step is derived from what the player has already achieved, so it also works
    /// after loading a save or joining a crew. Returns null once the basics are done.
    /// </summary>
    public static class Onboarding
    {
        public static string NextStep(in OnboardingState s)
        {
            if (s.DeliveredCubicMetres == 0 && s.LoadedAtLiftCubicMetres == 0)
                return s.CarriedCubicMetres == 0
                    ? "Halte LMB auf den Boden: Der Bohrer schneidet Erde und Stein in deinen Rucksack."
                    : "Bring das Material zum Space Elevator und lade es mit E in den passenden Container.";
            if (s.CompletedContracts == 0)
                return s.DeliveredCubicMetres == 0
                    ? "Volle Container fliegen automatisch in den Orbit. E mit leerem Fach schickt eine Teilladung."
                    : "Liefere weiter Erde und Stein, bis der Landevertrag erfüllt ist.";
            if (s.UpgradesBought == 0)
                return s.Credits >= s.CheapestUpgrade
                    ? "Genug Credits! Teleportiere zur Station (E auf dem Teleporter), um dein erstes Upgrade zu kaufen."
                    : "Sammle Credits für dein erstes Upgrade an der Upgrade-Bank der Raumstation.";
            if (s.BeamUnlocked && !s.HasHopper)
                return "Neu freigeschaltet: B baut einen Sammeltrichter, Masten tragen das Material schwebend zum Lift.";
            return null;
        }
    }
}
