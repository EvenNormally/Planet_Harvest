using PlanetHarvest.Art;
using UnityEngine;
using R = PlanetHarvest.Buildings.BuildingRig;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Movement tables of the beam devices (ENTSCHEIDUNGEN.md #248): mast, hopper, hover node and hover hopper. Rows use
    /// the signals of <see cref="R"/>: Always, Power (chain linked), Work (cargo flowing), Fill (hopper). Ring and
    /// Strahlkern are moved by <see cref="BeamNetwork"/> itself (spin, breathing and cargo flash) and are not listed.
    /// Rows come from Tools/Blender/gebaeude/manifest/{TractorMast,BeamHopper,HoverNode,HoverHopper}.json.
    /// </summary>
    public static class BeamDeviceMotions
    {
        private static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        private static readonly MoveSpec[] Mast =
        {
            new MoveSpec("Luefter", Move.Spin, Z, 420, R.Power), new MoveSpec("Antenne", Move.Sway, Z, 7, R.Always, rate: .45f),
            new MoveSpec("Spule", Move.Spin, Y, 240, R.Work), new MoveSpec("Fokusring", Move.Spin, Y, -150, R.Work),
            // Lens petals on the claw ring open while cargo flows.
            new MoveSpec("Blende0", Move.Turn, new Vector3(.5f, 0, -.866f), 40, R.Work),
            new MoveSpec("Blende1", Move.Turn, new Vector3(.5f, 0, .866f), 40, R.Work),
            new MoveSpec("Blende2", Move.Turn, -X, 40, R.Work)
        };

        private static readonly MoveSpec[] Hopper =
        {
            new MoveSpec("Fuellmarke", Move.Slide, Y, .15f, R.Fill), new MoveSpec("Antenne", Move.Sway, Z, 6, R.Always, rate: .4f),
            new MoveSpec("Einlassblatt0", Move.Turn, -Z, 30, R.Work),
            new MoveSpec("Einlassblatt1", Move.Turn, new Vector3(.866f, 0, -.5f), 30, R.Work),
            new MoveSpec("Einlassblatt2", Move.Turn, new Vector3(.866f, 0, .5f), 30, R.Work),
            new MoveSpec("Einlassblatt3", Move.Turn, Z, 30, R.Work),
            new MoveSpec("Einlassblatt4", Move.Turn, new Vector3(-.866f, 0, .5f), 30, R.Work),
            new MoveSpec("Einlassblatt5", Move.Turn, new Vector3(-.866f, 0, -.5f), 30, R.Work),
            new MoveSpec("Wirbel", Move.Spin, Y, 300, R.Work)
        };

        private static readonly MoveSpec[] Node =
        {
            new MoveSpec("Blende0", Move.Turn, X, 55, R.Work),
            new MoveSpec("Blende1", Move.Turn, new Vector3(-.5f, 0, .866f), 55, R.Work),
            new MoveSpec("Blende2", Move.Turn, new Vector3(-.5f, 0, -.866f), 55, R.Work),
            new MoveSpec("Flosse0", Move.Sway, -Z, 7, R.Always, rate: .25f, delay: .25f),
            new MoveSpec("Flosse1", Move.Sway, X, 7, R.Always, rate: .25f, delay: .25f),
            new MoveSpec("Flosse2", Move.Sway, Z, 7, R.Always, rate: .25f, delay: .25f),
            new MoveSpec("Flosse3", Move.Sway, -X, 7, R.Always, rate: .25f, delay: .25f),
            new MoveSpec("Feldring", Move.Spin, Y, -120, R.Power), new MoveSpec("Feld", Move.Spin, Y, 40, R.Always)
        };

        private static readonly MoveSpec[] HoverHopper =
        {
            new MoveSpec("Fuellmarke", Move.Slide, new Vector3(0, .649f, .7608f), .367f, R.Fill),
            new MoveSpec("Einlassblatt0", Move.Turn, new Vector3(.7071f, 0, -.7071f), 30, R.Work),
            new MoveSpec("Einlassblatt1", Move.Turn, new Vector3(.7071f, 0, .7071f), 30, R.Work),
            new MoveSpec("Einlassblatt2", Move.Turn, new Vector3(-.7071f, 0, .7071f), 30, R.Work),
            new MoveSpec("Einlassblatt3", Move.Turn, new Vector3(-.7071f, 0, -.7071f), 30, R.Work),
            new MoveSpec("Wirbel", Move.Spin, Y, 300, R.Work),
            new MoveSpec("Flosse0", Move.Sway, new Vector3(.5f, 0, -.866f), 7, R.Always, rate: .3f, delay: .33f),
            new MoveSpec("Flosse1", Move.Sway, new Vector3(.5f, 0, .866f), 7, R.Always, rate: .3f, delay: .33f),
            new MoveSpec("Flosse2", Move.Sway, -X, 7, R.Always, rate: .3f, delay: .33f),
            new MoveSpec("Feld", Move.Spin, Y, 40, R.Always)
        };

        /// <summary>Robot box: the lid opens and its latches swing while a chain draws, the fan runs. Its fill column is scaled by the fleet.</summary>
        private static readonly MoveSpec[] Box =
        {
            new MoveSpec("Deckelklappe0", Move.Turn, Z, 72, R.Work, 3), new MoveSpec("Deckelklappe1", Move.Turn, Z, -72, R.Work, 3),
            new MoveSpec("Riegel0", Move.Turn, Z, -80, R.Work, 6), new MoveSpec("Riegel1", Move.Turn, Z, 80, R.Work, 6),
            new MoveSpec("Luefter", Move.Spin, X, 380, R.Power), new MoveSpec("Auslassring", Move.Spin, Y, 220, R.Work),
            new MoveSpec("Antenne", Move.Sway, X, 7, R.Always, rate: .5f)
        };

        /// <summary>Table of a beam device model, or null.</summary>
        public static MoveSpec[] Of(GameModel model)
        {
            switch (model)
            {
                case GameModel.TractorMast: return Mast;
                case GameModel.BeamHopper: return Hopper;
                case GameModel.HoverNode: return Node;
                case GameModel.HoverHopper: return HoverHopper;
                case GameModel.RobotBox: return Box;
                default: return null;
            }
        }
    }
}
