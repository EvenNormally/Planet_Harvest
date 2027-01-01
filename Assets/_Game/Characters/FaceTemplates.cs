using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// The colours of the face editor and the twelve face templates. The four reference faces (Docs/Art/Referenzen/
    /// Referenz_Charaktere.png) and the grin of the red one are the defaults of the miners. Template names are localization keys "face.t.&lt;key&gt;".
    /// </summary>
    public static class FaceTemplates
    {
        public static readonly Color32 Cyan = new Color32(61, 232, 240, 255);
        public static readonly Color32 White = new Color32(242, 246, 248, 255);
        public static readonly Color32 Orange = new Color32(255, 150, 54, 255);
        public static readonly Color32 Yellow = new Color32(255, 214, 30, 255);
        public static readonly Color32 Green = new Color32(92, 240, 138, 255);
        public static readonly Color32 Red = new Color32(255, 77, 77, 255);
        public static readonly Color32 Blue = new Color32(77, 141, 255, 255);
        public static readonly Color32 Pink = new Color32(255, 111, 200, 255);
        public static readonly Color32 Purple = new Color32(167, 123, 255, 255);

        /// <summary>The editor palette, in this order.</summary>
        public static readonly Color32[] Palette = { Cyan, White, Orange, Yellow, Green, Red, Blue, Pink, Purple };
        /// <summary>Localization keys of <see cref="Palette"/>.</summary>
        public static readonly string[] PaletteKeys =
            { "face.c.cyan", "face.c.white", "face.c.orange", "face.c.yellow", "face.c.green", "face.c.red", "face.c.blue", "face.c.pink", "face.c.purple" };

        public sealed class Template
        {
            public readonly string Key;
            private readonly string[] rows;
            private readonly Dictionary<char, Color32> colors;

            public Template(string key, Color32 main, string[] rows, Dictionary<char, Color32> extra = null)
            {
                Key = key;
                this.rows = rows;
                colors = new Dictionary<char, Color32> { ['#'] = main };
                if (extra != null)
                    foreach (var pair in extra) colors[pair.Key] = pair.Value;
            }

            public string NameKey => "face.t." + Key;
            public PixelFace Create() => PixelFace.FromRows(rows, colors);
        }

        public static readonly Template[] All =
        {
            new Template("friendly", Cyan, new[]
            {
                "................",
                "................",
                ".....#....#.....",
                ".....#....#.....",
                ".....#....#.....",
                "................",
                "....#......#....",
                ".....#....#.....",
                "......####......",
                "................",
            }),
            new Template("happy", Green, new[]
            {
                "................",
                "................",
                "....#......#....",
                "...#.#....#.#...",
                "..#...#..#...#..",
                "................",
                ".....#....#.....",
                "......####......",
                "................",
                "................",
            }),
            new Template("wink", Cyan, new[]
            {
                "................",
                "................",
                ".....#..........",
                ".....#...###....",
                ".....#..........",
                "................",
                ".....#....#.....",
                "......####......",
                "................",
                "................",
            }),
            new Template("angry", Yellow, new[]
            {
                "................",
                "................",
                "...#........#...",
                "...##......##...",
                "....##....##....",
                "................",
                "......####......",
                "................",
                "................",
                "................",
            }),
            new Template("sad", Blue, new[]
            {
                "................",
                "................",
                "...##......##...",
                "....##....##....",
                "................",
                "................",
                "......####......",
                ".....#....#.....",
                "....#......#....",
                "................",
            }),
            new Template("tired", White, new[]
            {
                "............ccc.",
                ".............c..",
                "............ccc.",
                "...####..####...",
                "....##....##....",
                "................",
                "......####......",
                "................",
                "................",
                "................",
            }, new Dictionary<char, Color32> { ['c'] = Cyan }),
            new Template("surprised", White, new[]
            {
                "................",
                "...###....###...",
                "...#.#....#.#...",
                "...###....###...",
                "................",
                ".......cc.......",
                "......c..c......",
                ".......cc.......",
                "................",
                "................",
            }, new Dictionary<char, Color32> { ['c'] = Cyan }),
            new Template("neutral", Cyan, new[]
            {
                "................",
                "................",
                "....##....##....",
                "....##....##....",
                "................",
                "................",
                ".....######.....",
                "................",
                "................",
                "................",
            }),
            new Template("love", Pink, new[]
            {
                "................",
                "..##.##..##.##..",
                "..#####..#####..",
                "...###....###...",
                "....#......#....",
                "................",
                ".....wwwwww.....",
                "......wwww......",
                "................",
                "................",
            }, new Dictionary<char, Color32> { ['w'] = White }),
            new Template("laughing", Yellow, new[]
            {
                "................",
                "................",
                "...##......##...",
                "..#..#....#..#..",
                "................",
                "....########....",
                "....#rrrrrr#....",
                ".....######.....",
                "................",
                "................",
            }, new Dictionary<char, Color32> { ['r'] = Red }),
            new Template("confused", Orange, new[]
            {
                "............cc..",
                "...##......c..c.",
                "...##.........c.",
                ".............c..",
                ".........##.....",
                ".........##..c..",
                "................",
                "....###.........",
                ".......####.....",
                "................",
            }, new Dictionary<char, Color32> { ['c'] = Cyan }),
            new Template("off", Red, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "..............#.",
                "................",
            }),
        };

        /// <summary>
        /// Faces for the cities and ruins dug free (Progression/Rewards), locked until then. They only fill the face editor:
        /// a face travels and is stored as pixels like every other one, so its format does not know them.
        /// </summary>
        public static readonly Template[] Earned =
        {
            new Template("lighthouse", White, new[]
            {
                ".......##.......",
                ".yyy..####..yyy.",
                "yyyy..#ww#..yyyy",
                ".yyy..####..yyy.",
                "......#..#......",
                "......####......",
                "......#..#......",
                ".....######.....",
                ".....######.....",
                "................",
            }, new Dictionary<char, Color32> { ['y'] = Yellow, ['w'] = Orange }),
            new Template("crown", Yellow, new[]
            {
                "...#...##...#...",
                "...##.####.##...",
                "...##########...",
                "................",
                ".....c....c.....",
                ".....c....c.....",
                "................",
                "....c......c....",
                ".....cccccc.....",
                "................",
            }, new Dictionary<char, Color32> { ['c'] = Cyan }),
            new Template("mask", Purple, new[]
            {
                "................",
                "...##########...",
                "..#..........#..",
                "..#.ww....ww.#..",
                "..#.ww....ww.#..",
                "..#....##....#..",
                "..#....##....#..",
                "..#..wwwwww..#..",
                "...#........#...",
                "....########....",
            }, new Dictionary<char, Color32> { ['w'] = White }),
        };

        /// <summary>Template index of the default face of each miner (0 Orange, 1 Blue, 2 Yellow, 3 Green, 4 Red).</summary>
        private static readonly int[] Defaults = { 0, 2, 3, 1, 9 };

        public static Template Find(string key)
        {
            foreach (var t in All)
                if (t.Key == key) return t;
            return null;
        }

        /// <summary>The face from the reference sheet for a miner (out-of-range indices get the first miner's).</summary>
        public static PixelFace Default(int character) =>
            All[Defaults[character >= 0 && character < Defaults.Length ? character : 0]].Create();
    }
}
