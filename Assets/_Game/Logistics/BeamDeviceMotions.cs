using PlanetHarvest.Art;
using UnityEngine;
using R = PlanetHarvest.Buildings.BuildingRig;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Movement tables of the beam devices (ENTSCHEIDUNGEN.md #248): mast, hopper, hover node and hover hopper. Rows use
    /// the signals of <see cref="R"/>: Always, Power (chain linked), Work (cargo flowing), Fill (hopper). Ring and
    /// Strahlkern are moved by <see cref="BeamNetwork"/> itself (spin, breathing and cargo flash) and are not listed, nor are the
    /// joints Schwenkgabel, Schwenkring and Strahlkopf, which <see cref="BeamHeadAim"/> turns towards the next node.
    /// Rows come from Tools/Blender/gebaeude/manifest/{TractorMast,BeamHopper,HoverNode,HoverHopper}.json.
    /// </summary>
    public static class BeamDeviceMotions
    {
        private static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        private static readonly MoveSpec[] Mast =
        {
            // TractorMast: complete table for BeamDeviceMotions.cs (replaces all rows of GameModel.TractorMast)
            new MoveSpec("Luefter", Move.Spin, Z, 420f, R.Power),
            new MoveSpec("Signalfluegel", Move.Turn, Z, 82f, R.Power, ease: 3f),
            new MoveSpec("Spulenmantel", Move.Slide, Y, -0.3f, R.Work, ease: 3f),
            new MoveSpec("Fokusring0", Move.Bob, Z, 0.01f, R.Work, ease: 3f, rate: 1.6f, delay: -0.28f),
            new MoveSpec("Fokusring1", Move.Bob, Z, 0.01f, R.Work, ease: 3f, rate: 1.6f, delay: -0.28f),
            new MoveSpec("Fokusring2", Move.Bob, Z, 0.01f, R.Work, ease: 3f, rate: 1.6f, delay: -0.28f),
            new MoveSpec("Fangklaue0", Move.Turn, new Vector3(0.5f, -0.866f, 0f), 34f, R.Work, ease: 5f),
            new MoveSpec("Fangklaue1", Move.Turn, new Vector3(0.5f, 0.866f, 0f), 34f, R.Work, ease: 5f),
            new MoveSpec("Fangklaue2", Move.Turn, -X, 34f, R.Work, ease: 5f)
        };

        private static readonly MoveSpec[] Hopper =
        {
            // BeamHopper: complete table for BeamDeviceMotions.cs (replaces all rows of GameModel.BeamHopper)
            new MoveSpec("Irisblatt0", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt1", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt2", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt3", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt4", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt5", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt6", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt7", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Wirbel", Move.Spin, Y, 300f, R.Work),
            new MoveSpec("Fuellzeiger", Move.Turn, Z, 240f, R.Fill),
            new MoveSpec("Klopfer0", Move.Bob, new Vector3(-0.6412f, -0.7674f, 0f), 0.01f, R.Work, ease: 6f, rate: 5f, delay: 0.5f),
            new MoveSpec("Klopfer1", Move.Bob, new Vector3(0.6412f, -0.7674f, 0f), 0.01f, R.Work, ease: 6f, rate: 5f, delay: 0.5f),
            new MoveSpec("Fokusring0", Move.Bob, Z, 0.008f, R.Work, ease: 3f, rate: 1.6f, delay: -0.28f),
            new MoveSpec("Fangklaue0", Move.Turn, new Vector3(0.5f, -0.866f, 0f), 34f, R.Work, ease: 5f),
            new MoveSpec("Fangklaue1", Move.Turn, new Vector3(0.5f, 0.866f, 0f), 34f, R.Work, ease: 5f),
            new MoveSpec("Fangklaue2", Move.Turn, -X, 34f, R.Work, ease: 5f)
        };

        private static readonly MoveSpec[] Node =
        {
            // HoverNode: complete table for BeamDeviceMotions.cs (replaces all rows of GameModel.HoverNode)
            new MoveSpec("Klappe0", Move.Turn, Z, 38f, R.Power, ease: 2.5f),
            new MoveSpec("Klappe1", Move.Turn, -X, 38f, R.Power, ease: 2.5f),
            new MoveSpec("Klappe2", Move.Turn, -Z, 38f, R.Power, ease: 2.5f),
            new MoveSpec("Klappe3", Move.Turn, X, 38f, R.Power, ease: 2.5f),
            new MoveSpec("Triebwerk0", Move.Sway, new Vector3(0.7071f, 0f, 0.7071f), 5f, R.Always, rate: 0.22f, delay: 0.25f),
            new MoveSpec("Hubrotor0", Move.Spin, Y, 540f, R.Always),
            new MoveSpec("Triebwerk1", Move.Sway, new Vector3(-0.7071f, 0f, 0.7071f), 5f, R.Always, rate: 0.22f, delay: 0.25f),
            new MoveSpec("Hubrotor1", Move.Spin, Y, -540f, R.Always),
            new MoveSpec("Triebwerk2", Move.Sway, new Vector3(-0.7071f, 0f, -0.7071f), 5f, R.Always, rate: 0.22f, delay: 0.25f),
            new MoveSpec("Hubrotor2", Move.Spin, Y, 540f, R.Always),
            new MoveSpec("Triebwerk3", Move.Sway, new Vector3(0.7071f, 0f, -0.7071f), 5f, R.Always, rate: 0.22f, delay: 0.25f),
            new MoveSpec("Hubrotor3", Move.Spin, Y, -540f, R.Always),
            new MoveSpec("Gegenring", Move.Spin, Y, -90f, R.Always),
            new MoveSpec("Gondel", Move.Slide, Y, -0.1f, R.Work, ease: 3f),
            new MoveSpec("Feld", Move.Spin, Y, 40f, R.Always),
            new MoveSpec("Fokusring0", Move.Bob, Z, 0.01f, R.Work, ease: 3f, rate: 1.6f, delay: -0.28f),
            new MoveSpec("Fokusring1", Move.Bob, Z, 0.01f, R.Work, ease: 3f, rate: 1.6f, delay: -0.28f),
            new MoveSpec("Fokusring2", Move.Bob, Z, 0.01f, R.Work, ease: 3f, rate: 1.6f, delay: -0.28f),
            new MoveSpec("Fangklaue0", Move.Turn, new Vector3(0.5f, -0.866f, 0f), 34f, R.Work, ease: 5f),
            new MoveSpec("Fangklaue1", Move.Turn, new Vector3(0.5f, 0.866f, 0f), 34f, R.Work, ease: 5f),
            new MoveSpec("Fangklaue2", Move.Turn, -X, 34f, R.Work, ease: 5f)
        };

        private static readonly MoveSpec[] HoverHopper =
        {
            // HoverHopper: complete table for BeamDeviceMotions.cs (replaces all rows of GameModel.HoverHopper)
            new MoveSpec("Irisblatt0", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt1", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt2", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt3", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt4", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt5", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt6", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Irisblatt7", Move.Turn, Y, 54f, R.Work, ease: 3f),
            new MoveSpec("Wirbel", Move.Spin, Y, 300f, R.Work),
            new MoveSpec("Triebwerk0", Move.Sway, new Vector3(0.7071f, 0f, 0.7071f), 5f, R.Always, rate: 0.22f, delay: 0.25f),
            new MoveSpec("Hubrotor0", Move.Spin, Y, 540f, R.Always),
            new MoveSpec("Triebwerk1", Move.Sway, new Vector3(-0.7071f, 0f, 0.7071f), 5f, R.Always, rate: 0.22f, delay: 0.25f),
            new MoveSpec("Hubrotor1", Move.Spin, Y, -540f, R.Always),
            new MoveSpec("Triebwerk2", Move.Sway, new Vector3(-0.7071f, 0f, -0.7071f), 5f, R.Always, rate: 0.22f, delay: 0.25f),
            new MoveSpec("Hubrotor2", Move.Spin, Y, 540f, R.Always),
            new MoveSpec("Triebwerk3", Move.Sway, new Vector3(0.7071f, 0f, -0.7071f), 5f, R.Always, rate: 0.22f, delay: 0.25f),
            new MoveSpec("Hubrotor3", Move.Spin, Y, -540f, R.Always),
            new MoveSpec("Gegenring", Move.Spin, Y, -90f, R.Always),
            new MoveSpec("Fuellzeiger", Move.Turn, new Vector3(0f, 0.3401f, 0.9404f), 240f, R.Fill),
            new MoveSpec("Feld", Move.Spin, Y, 40f, R.Always),
            new MoveSpec("Fokusring0", Move.Bob, Z, 0.008f, R.Work, ease: 3f, rate: 1.6f, delay: -0.28f),
            new MoveSpec("Fangklaue0", Move.Turn, new Vector3(0.5f, -0.866f, 0f), 34f, R.Work, ease: 5f),
            new MoveSpec("Fangklaue1", Move.Turn, new Vector3(0.5f, 0.866f, 0f), 34f, R.Work, ease: 5f),
            new MoveSpec("Fangklaue2", Move.Turn, -X, 34f, R.Work, ease: 5f)
        };

        /// <summary>Robot box: the lid opens and its latches swing while a chain draws, the fan runs. Its fill column is scaled by the fleet.</summary>
        private static readonly MoveSpec[] Box =
        {
            // RobotBox: complete table for BeamDeviceMotions.cs (replaces all rows of GameModel.RobotBox)
            new MoveSpec("Deckelklappe0", Move.Turn, Z, 80f, R.Work, ease: 3f),
            new MoveSpec("Deckelblatt0", Move.Turn, Z, -150f, R.Work, ease: 3f),
            new MoveSpec("Riegel0", Move.Turn, X, 110f, R.Work, ease: 3f),
            new MoveSpec("Deckelklappe1", Move.Turn, Z, -80f, R.Work, ease: 3f),
            new MoveSpec("Deckelblatt1", Move.Turn, Z, 150f, R.Work, ease: 3f),
            new MoveSpec("Riegel1", Move.Turn, X, 110f, R.Work, ease: 3f),
            new MoveSpec("Hubboden", Move.Slide, Y, 0.19f, R.Work, ease: 2.5f),
            new MoveSpec("Luefter", Move.Spin, X, 380f, R.Power),
            new MoveSpec("Auslassring", Move.Spin, Y, 220f, R.Work),
            new MoveSpec("Auslassklaue0", Move.Turn, new Vector3(0.866f, 0f, -0.5f), 32f, R.Work, ease: 4f),
            new MoveSpec("Auslassklaue1", Move.Turn, Z, 32f, R.Work, ease: 4f),
            new MoveSpec("Auslassklaue2", Move.Turn, new Vector3(-0.866f, 0f, -0.5f), 32f, R.Work, ease: 4f)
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
