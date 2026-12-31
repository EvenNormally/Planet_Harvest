using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// What is left of the menu kit in the "Feldgerät" look (ENTSCHEIDUNGEN.md #328): the pieces the HUD and the world
    /// map still take from it. Menus and device windows are built from the "Gehäuse" kit (<see cref="CasingKit"/>,
    /// <see cref="CasingFrame"/>, <see cref="CasingControls"/>, #594); nothing new belongs in here.
    /// </summary>
    public static class ScreenKit
    {
        /// <summary>Sunken ground behind the globe of the world map.</summary>
        public static readonly Color32 Well = new Color32(17, 20, 30, 255);

        /// <summary>Level pips: orange = reached, steel = open.</summary>
        public static Image[] Pips(RectTransform parent, float x, float y, int count, float width = 22)
        {
            var pips = new Image[count];
            for (int i = 0; i < count; i++)
            {
                pips[i] = UiKit.Box(parent, x + i * (width + 4), y, width, 10, PipOpen);
                pips[i].name = "Stufe";
                UiKit.Round(pips[i], 5);
            }
            return pips;
        }

        private static readonly Color32 PipOpen = new Color32(74, 82, 104, 255);

        public static void SetPips(Image[] pips, int reached)
        {
            for (int i = 0; i < pips.Length; i++) pips[i].color = i < reached ? (Color)UiKit.Orange : PipOpen;
        }

        /// <summary>Roman level numbers for upgrade names ("Bohrleistung II").</summary>
        public static string Roman(int value) => value switch
        {
            0 => "0", 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", 9 => "IX", 10 => "X",
            _ => value.ToString()
        };
    }
}
