using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Picture of an unlock: the baked picture of the thing itself (<see cref="GameIcons"/>), for rules and collective cards
    /// a flat symbol. Never null.
    /// </summary>
    public static class UnlockArt
    {
        public static Sprite Of(in UnlockCard card, Color32 ink) =>
            card.Group == UnlockGroup.Upgrades && card.Count > 1 ? IconKit.Get(Icon.ActUpgrade, ink) : Of(card.Unlock, ink);

        /// <param name="ink">Colour of the flat symbols; the pictures bring their own.</param>
        public static Sprite Of(in StageUnlock unlock, Color32 ink)
        {
            switch (unlock.Kind)
            {
                case UnlockKind.Tool:
                case UnlockKind.ToolStage: return GameIcons.Tool((MiningTool)unlock.Index);
                case UnlockKind.Scanner: return GameIcons.Scanner;
                case UnlockKind.Explosive: return GameIcons.Dynamite;
                case UnlockKind.Vehicle:
                case UnlockKind.VehicleStage: return GameIcons.VehiclePicture((VehicleKind)unlock.Index);
                case UnlockKind.Building:
                case UnlockKind.BuildingTier:
                case UnlockKind.Extra:
                case UnlockKind.Module: return GameIcons.Build(unlock.Id);
                case UnlockKind.BeamLicence:
                case UnlockKind.PortLines: return GameIcons.Build("beam");
                case UnlockKind.Junction: return GameIcons.Build("mast");
                case UnlockKind.Skill: return IconKit.Get(SkillMenu.SymbolOf(unlock.Index), ink);
                case UnlockKind.Backpack: return IconKit.Get(Icon.Backpack);
                case UnlockKind.Hardness: return IconKit.Get(Icon.ActMine, ink);
                case UnlockKind.Material: return GameIcons.Material((MaterialId)unlock.Index);
                case UnlockKind.Sea: return GameIcons.Material(MaterialId.Water);
                default: return IconKit.Get(Icon.Star);
            }
        }
    }
}
