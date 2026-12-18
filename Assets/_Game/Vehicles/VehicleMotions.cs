using PlanetHarvest.Art;
using UnityEngine;
using R = PlanetHarvest.Vehicles.VehicleRig;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Movement tables of the vehicles (ENTSCHEIDUNGEN.md #248): which model part answers which signal of
    /// <see cref="VehicleRig"/>. Part names and directions come from the manifests in Tools/Blender/fahrzeuge/manifest.
    /// </summary>
    public static class VehicleMotions
    {
        /// <summary>A part that is shown from an upgrade stage on.</summary>
        public readonly struct Upgrade
        {
            public readonly string Part;
            public readonly int Stage;
            public Upgrade(string part, int stage) { Part = part; Stage = stage; }
        }

        public sealed class Table
        {
            public readonly MoveSpec[] Moves;
            public readonly Upgrade[] Upgrades;
            /// <summary>The whole model leans into curves and pitches with throttle (hover machines).</summary>
            public readonly bool Leans;
            public Table(MoveSpec[] moves, params Upgrade[] upgrades) : this(true, moves, upgrades) { }
            public Table(bool leans, MoveSpec[] moves, params Upgrade[] upgrades) { Leans = leans; Moves = moves; Upgrades = upgrades; }
        }

        private static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        /// <summary>Axis of the speedometer needle (normal of the tilted dial).</summary>
        private static readonly Vector3 Dial = new Vector3(0, .7379f, -.6749f);

        private static MoveSpec[] Petals()
        {
            // Six thrust petals around the nozzle, each hinged on its own tangent.
            var axes = new[]
            {
                new Vector3(1, 0, 0), new Vector3(.5f, -.866f, 0), new Vector3(-.5f, -.866f, 0),
                new Vector3(-1, 0, 0), new Vector3(-.5f, .866f, 0), new Vector3(.5f, .866f, 0)
            };
            var moves = new MoveSpec[axes.Length * 3];
            for (int k = 0; k < axes.Length; k++)
            {
                moves[k * 3] = new MoveSpec("Schubklappe" + k, Move.Turn, axes[k], 3, R.Ridden);
                moves[k * 3 + 1] = new MoveSpec("Schubklappe" + k, Move.Turn, axes[k], 7, R.Throttle, 9);
                moves[k * 3 + 2] = new MoveSpec("Schubklappe" + k, Move.Turn, axes[k], 14, R.Boost, 6);
            }
            return moves;
        }

        private static MoveSpec[] Join(MoveSpec[] a, MoveSpec[] b)
        {
            var all = new MoveSpec[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        private static readonly Table HoverBike = new Table(Join(new[]
        {
            // Steering: the bar leads, the fork follows.
            new MoveSpec("Lenker", Move.Turn, Y, 22, R.Steer, 9), new MoveSpec("Lenkgabel", Move.Turn, Y, 22, R.Steer, 5),
            // Fork dives under braking, stretches under throttle and breathes while ridden.
            new MoveSpec("Tauchgabel", Move.Slide, Y, .025f, R.Brake, 9), new MoveSpec("Tauchgabel", Move.Slide, Y, -.012f, R.Throttle, 9),
            new MoveSpec("Tauchgabel", Move.Bob, Y, .006f, R.Ridden, rate: 1.3f),
            // Hover pods tilt into the thrust; fans and light rings turn.
            new MoveSpec("Gondel0", Move.Turn, X, 12, R.Throttle, 7), new MoveSpec("Gondel0", Move.Turn, X, -12, R.Brake, 7),
            new MoveSpec("Gondel0", Move.Sway, X, 1.5f, R.Always, rate: .4f),
            new MoveSpec("Gondel1", Move.Turn, X, 9, R.Throttle, 7), new MoveSpec("Gondel1", Move.Turn, X, -9, R.Brake, 7),
            new MoveSpec("Gondel1", Move.Sway, X, 1.5f, R.Always, rate: .33f),
            new MoveSpec("Schweber*", Move.Spin, Y, 90, R.Always, mirror: true), new MoveSpec("Schweber*", Move.Spin, Y, 420, R.Ridden, 2, mirror: true),
            new MoveSpec("Schweber*", Move.Spin, Y, 900, R.Speed, 3, mirror: true),
            new MoveSpec("Ring*", Move.Spin, Y, -25, R.Always), new MoveSpec("Ring*", Move.Spin, Y, -50, R.Speed),
            new MoveSpec("Schwinge", Move.Turn, X, 3.5f, R.Throttle, 7), new MoveSpec("Schwinge", Move.Turn, X, -3, R.Brake, 7),
            new MoveSpec("Schwinge", Move.Sway, X, .6f, R.Ridden, rate: 1.1f),
            // Controls.
            new MoveSpec("Gasgriff", Move.Turn, X, -40, R.Throttle, 10), new MoveSpec("Hebel_R", Move.Turn, Y, 14, R.Brake, 12),
            new MoveSpec("Hebel_L", Move.Turn, Y, -14, R.Brake, 12),
            new MoveSpec("Zeiger", Move.Turn, Dial, -120, R.Always, 50), new MoveSpec("Zeiger", Move.Turn, Dial, 200, R.Speed, 6),
            new MoveSpec("Zeiger", Move.Turn, Dial, 40, R.Boost, 6),
            // Headlight lids droop while parked and open wide at full speed.
            new MoveSpec("Lid_L", Move.Turn, X, 40, R.Parked, 3), new MoveSpec("Lid_L", Move.Turn, X, -15, R.Boost),
            new MoveSpec("Lid_R", Move.Turn, X, 40, R.Parked, 3), new MoveSpec("Lid_R", Move.Turn, X, -15, R.Boost),
            // Cooling gills open with the speed and flutter at sprint.
            new MoveSpec("Kieme_R", Move.Turn, Y, -26, R.Speed), new MoveSpec("Kieme_R", Move.Sway, Y, 4, R.Boost, rate: 6),
            new MoveSpec("Kieme_L", Move.Turn, Y, 26, R.Speed), new MoveSpec("Kieme_L", Move.Sway, Y, 4, R.Boost, rate: 6),
            // Parked: stand down, foot pegs folded.
            new MoveSpec("Staender_L", Move.Turn, X, -90, R.Parked, 5), new MoveSpec("Staender_R", Move.Turn, X, -90, R.Parked, 5),
            new MoveSpec("Fussraste_R", Move.Turn, Z, 50, R.Parked, 5), new MoveSpec("Fussraste_L", Move.Turn, Z, -50, R.Parked, 5),
            // Air brakes: both up when braking, one each way in a curve.
            new MoveSpec("Bremsklappe_R", Move.Turn, X, 45, R.Brake, 10), new MoveSpec("Bremsklappe_R", Move.Turn, X, 12, R.Steer, 6),
            new MoveSpec("Bremsklappe_L", Move.Turn, X, 45, R.Brake, 10), new MoveSpec("Bremsklappe_L", Move.Turn, X, -12, R.Steer, 6),
            // Thruster.
            new MoveSpec("Schubrad", Move.Spin, Z, 200, R.Ridden, 2), new MoveSpec("Schubrad", Move.Spin, Z, 1400, R.Throttle, 3),
            new MoveSpec("Schubkern", Move.Slide, Z, .03f, R.Parked), new MoveSpec("Schubkern", Move.Slide, Z, -.035f, R.Throttle, 8),
            new MoveSpec("Schubkern", Move.Slide, Z, -.04f, R.Boost), new MoveSpec("Schubkern", Move.Swell, Z, .25f, R.Boost),
            new MoveSpec("Antenne0", Move.Turn, X, -14, R.Speed, 5), new MoveSpec("Antenne0", Move.Sway, X, 3, R.Always, rate: .9f),
            // Stage 1.
            new MoveSpec("Turborad_L", Move.Spin, Z, 250, R.Ridden, 2), new MoveSpec("Turborad_L", Move.Spin, Z, 1300, R.Speed, 3),
            new MoveSpec("Turborad_R", Move.Spin, Z, -250, R.Ridden, 2), new MoveSpec("Turborad_R", Move.Spin, Z, -1300, R.Speed, 3)
        }, Petals()),
            new Upgrade("Turbo", 1), new Upgrade("Satteltasche_L", 2), new Upgrade("Satteltasche_R", 2), new Upgrade("Sprintmodul", 3));

        // Generated from Tools/Blender/fahrzeuge/manifest/HoverHauler.json (manifest_to_cs.py); rotors turn in pairs.
        private static readonly Table HoverHauler = new Table(new[]
        {
            new MoveSpec("Gondel0", Move.Turn, X, 12, R.Throttle),
            new MoveSpec("Gondel0", Move.Turn, X, -12, R.Brake),
            new MoveSpec("Gondel0", Move.Sway, X, 1.5f, R.Always),
            new MoveSpec("Gondel1", Move.Turn, X, 12, R.Throttle),
            new MoveSpec("Gondel1", Move.Turn, X, -12, R.Brake),
            new MoveSpec("Gondel1", Move.Sway, X, 1.5f, R.Always),
            new MoveSpec("Gondel2", Move.Turn, X, 9, R.Throttle),
            new MoveSpec("Gondel2", Move.Turn, X, -9, R.Brake),
            new MoveSpec("Gondel2", Move.Sway, X, 1.5f, R.Always),
            new MoveSpec("Gondel3", Move.Turn, X, 9, R.Throttle),
            new MoveSpec("Gondel3", Move.Turn, X, -9, R.Brake),
            new MoveSpec("Gondel3", Move.Sway, X, 1.5f, R.Always),
            new MoveSpec("Schweber*", Move.Spin, Y, 90, R.Always, mirror: true),
            new MoveSpec("Schweber*", Move.Spin, Y, 380, R.Ridden, mirror: true),
            new MoveSpec("Schweber*", Move.Spin, Y, 800, R.Speed, mirror: true),
            new MoveSpec("Ring*", Move.Spin, Y, -25, R.Always),
            new MoveSpec("Ring*", Move.Spin, Y, -50, R.Speed),
            new MoveSpec("Stuetze0", Move.Turn, X, -90, R.Parked),
            new MoveSpec("Stuetze1", Move.Turn, X, -90, R.Parked),
            new MoveSpec("Stuetze2", Move.Turn, X, 90, R.Parked),
            new MoveSpec("Stuetze3", Move.Turn, X, 90, R.Parked),
            new MoveSpec("Trittstufe_R", Move.Turn, Z, 90, R.Parked),
            new MoveSpec("Trittstufe_L", Move.Turn, Z, -90, R.Parked),
            new MoveSpec("Steuerhorn", Move.Turn, new Vector3(0, 0.4472f, -0.8944f), 60, R.Steer),
            new MoveSpec("Hebel_R", Move.Turn, X, 28, R.Throttle),
            new MoveSpec("Hebel_R", Move.Turn, X, 8, R.Boost),
            new MoveSpec("Hebel_L", Move.Turn, X, -26, R.Brake),
            new MoveSpec("Pedal_R", Move.Turn, X, 16, R.Throttle),
            new MoveSpec("Pedal_L", Move.Turn, X, 16, R.Brake),
            new MoveSpec("Zeiger", Move.Turn, new Vector3(0, 0.6586f, -0.7525f), -120, R.Always),
            new MoveSpec("Zeiger", Move.Turn, new Vector3(0, 0.6586f, -0.7525f), 200, R.Speed),
            new MoveSpec("Zeiger", Move.Turn, new Vector3(0, 0.6586f, -0.7525f), 40, R.Boost),
            new MoveSpec("Drehzahl", Move.Turn, new Vector3(0, 0.6586f, -0.7525f), -120, R.Always),
            new MoveSpec("Drehzahl", Move.Turn, new Vector3(0, 0.6586f, -0.7525f), 70, R.Ridden),
            new MoveSpec("Drehzahl", Move.Turn, new Vector3(0, 0.6586f, -0.7525f), 160, R.Throttle),
            new MoveSpec("Drehzahl", Move.Sway, new Vector3(0, 0.6586f, -0.7525f), 3, R.Ridden),
            new MoveSpec("Lid_L", Move.Turn, X, 40, R.Parked),
            new MoveSpec("Lid_L", Move.Turn, X, -15, R.Boost),
            new MoveSpec("Lid_R", Move.Turn, X, 40, R.Parked),
            new MoveSpec("Lid_R", Move.Turn, X, -15, R.Boost),
            new MoveSpec("Kieme_R", Move.Turn, Y, -28, R.Speed),
            new MoveSpec("Kieme_R", Move.Sway, Y, 4, R.Boost),
            new MoveSpec("Kieme_L", Move.Turn, Y, 28, R.Speed),
            new MoveSpec("Kieme_L", Move.Sway, Y, 4, R.Boost),
            new MoveSpec("Bremsklappe_R", Move.Turn, Y, -50, R.Brake),
            new MoveSpec("Bremsklappe_L", Move.Turn, Y, 50, R.Brake),
            new MoveSpec("Schubklappe_L0", Move.Turn, X, 3, R.Ridden),
            new MoveSpec("Schubklappe_L0", Move.Turn, X, 8, R.Throttle),
            new MoveSpec("Schubklappe_L0", Move.Turn, X, 14, R.Boost),
            new MoveSpec("Schubklappe_L1", Move.Turn, -Y, 3, R.Ridden),
            new MoveSpec("Schubklappe_L1", Move.Turn, -Y, 8, R.Throttle),
            new MoveSpec("Schubklappe_L1", Move.Turn, -Y, 14, R.Boost),
            new MoveSpec("Schubklappe_L2", Move.Turn, -X, 3, R.Ridden),
            new MoveSpec("Schubklappe_L2", Move.Turn, -X, 8, R.Throttle),
            new MoveSpec("Schubklappe_L2", Move.Turn, -X, 14, R.Boost),
            new MoveSpec("Schubklappe_L3", Move.Turn, Y, 3, R.Ridden),
            new MoveSpec("Schubklappe_L3", Move.Turn, Y, 8, R.Throttle),
            new MoveSpec("Schubklappe_L3", Move.Turn, Y, 14, R.Boost),
            new MoveSpec("Schubrad_L", Move.Spin, Z, -200, R.Ridden),
            new MoveSpec("Schubrad_L", Move.Spin, Z, -1200, R.Throttle),
            new MoveSpec("Schubkern_L", Move.Slide, Z, 0.04f, R.Parked),
            new MoveSpec("Schubkern_L", Move.Slide, Z, -0.04f, R.Throttle),
            new MoveSpec("Schubkern_L", Move.Slide, Z, -0.04f, R.Boost),
            new MoveSpec("Schubkern_L", Move.Swell, Z, 0.25f, R.Boost),
            new MoveSpec("Schubklappe_R0", Move.Turn, X, 3, R.Ridden),
            new MoveSpec("Schubklappe_R0", Move.Turn, X, 8, R.Throttle),
            new MoveSpec("Schubklappe_R0", Move.Turn, X, 14, R.Boost),
            new MoveSpec("Schubklappe_R1", Move.Turn, -Y, 3, R.Ridden),
            new MoveSpec("Schubklappe_R1", Move.Turn, -Y, 8, R.Throttle),
            new MoveSpec("Schubklappe_R1", Move.Turn, -Y, 14, R.Boost),
            new MoveSpec("Schubklappe_R2", Move.Turn, -X, 3, R.Ridden),
            new MoveSpec("Schubklappe_R2", Move.Turn, -X, 8, R.Throttle),
            new MoveSpec("Schubklappe_R2", Move.Turn, -X, 14, R.Boost),
            new MoveSpec("Schubklappe_R3", Move.Turn, Y, 3, R.Ridden),
            new MoveSpec("Schubklappe_R3", Move.Turn, Y, 8, R.Throttle),
            new MoveSpec("Schubklappe_R3", Move.Turn, Y, 14, R.Boost),
            new MoveSpec("Schubrad_R", Move.Spin, Z, 200, R.Ridden),
            new MoveSpec("Schubrad_R", Move.Spin, Z, 1200, R.Throttle),
            new MoveSpec("Schubkern_R", Move.Slide, Z, 0.04f, R.Parked),
            new MoveSpec("Schubkern_R", Move.Slide, Z, -0.04f, R.Throttle),
            new MoveSpec("Schubkern_R", Move.Slide, Z, -0.04f, R.Boost),
            new MoveSpec("Schubkern_R", Move.Swell, Z, 0.25f, R.Boost),
            new MoveSpec("Rundumleuchte", Move.Spin, Y, 300, R.Ridden),
            new MoveSpec("Antenne0", Move.Turn, X, -14, R.Speed),
            new MoveSpec("Antenne0", Move.Sway, X, 3, R.Always),
            new MoveSpec("Strahlmast", Move.Slide, Y, 0.26f, R.Ridden),
            new MoveSpec("Strahlkopf", Move.Sway, Y, 35, R.Ridden),
            new MoveSpec("Strahlkopf", Move.Turn, Y, 20, R.Steer),
            new MoveSpec("Strahler", Move.Turn, X, -30, R.Ridden),
            new MoveSpec("Strahlspule", Move.Spin, Z, 360, R.Ridden),
            new MoveSpec("Boosterrad_R", Move.Spin, Z, 250, R.Ridden),
            new MoveSpec("Boosterrad_R", Move.Spin, Z, 1300, R.Speed),
            new MoveSpec("Boosterrad_L", Move.Spin, Z, -250, R.Ridden),
            new MoveSpec("Boosterrad_L", Move.Spin, Z, -1300, R.Speed),
            new MoveSpec("Fangkrone", Move.Spin, Y, 60, R.Parked),
            new MoveSpec("Fangkrone", Move.Spin, Y, 20, R.Always)
        }, new Upgrade("Seitenbunker_L", 1), new Upgrade("Seitenbunker_R", 1), new Upgrade("Transferstrahl", 2),
            new Upgrade("Booster", 3), new Upgrade("Fangschale", 4));

        // Generated from Tools/Blender/fahrzeuge/manifest/AlienVehicle_DriftCollector.json (manifest_to_cs.py).
        private static readonly Table DriftCollector = new Table(new[]
        {
            new MoveSpec("Lenker", Move.Turn, Y, 20, R.Steer, 9),
            new MoveSpec("Ring", Move.Spin, Y, 30, R.Always),
            new MoveSpec("Ring", Move.Spin, Y, 60, R.Parked, 2),
            new MoveSpec("Wirbel", Move.Spin, Z, 120, R.Always),
            new MoveSpec("Wirbel", Move.Spin, Z, 480, R.Speed, 3),
            new MoveSpec("Kern", Move.Spin, Y, 25, R.Always),
            new MoveSpec("Kern", Move.Bob, Y, 0.01f, R.Always, 4, rate: 0.7f),
            new MoveSpec("Kern", Move.Swell, Y, 0.1f, R.Boost, 3),
            new MoveSpec("Kern", Move.Swell, Y, 0.04f, R.Ridden, 2),
            new MoveSpec("Gondel0", Move.Turn, X, 12, R.Throttle, 7),
            new MoveSpec("Gondel0", Move.Turn, X, -12, R.Brake, 7),
            new MoveSpec("Gondel0", Move.Sway, X, 1.5f, R.Always, 4, rate: 0.4f),
            new MoveSpec("Gondel1", Move.Turn, X, 12, R.Throttle, 7),
            new MoveSpec("Gondel1", Move.Turn, X, -12, R.Brake, 7),
            new MoveSpec("Gondel1", Move.Sway, X, 1.5f, R.Always, 4, rate: 0.4f),
            new MoveSpec("Gondel2", Move.Turn, X, 9, R.Throttle, 7),
            new MoveSpec("Gondel2", Move.Turn, X, -9, R.Brake, 7),
            new MoveSpec("Gondel2", Move.Sway, X, 1.5f, R.Always, 4, rate: 0.33f),
            new MoveSpec("Gondel3", Move.Turn, X, 9, R.Throttle, 7),
            new MoveSpec("Gondel3", Move.Turn, X, -9, R.Brake, 7),
            new MoveSpec("Gondel3", Move.Sway, X, 1.5f, R.Always, 4, rate: 0.33f),
            new MoveSpec("Schwebekissen*", Move.Spin, Y, 90, R.Always, 4, mirror: true),
            new MoveSpec("Schwebekissen*", Move.Spin, Y, 420, R.Ridden, 2, mirror: true),
            new MoveSpec("Schwebekissen*", Move.Spin, Y, 900, R.Speed, 3, mirror: true),
            new MoveSpec("Maulblatt0", Move.Turn, -X, 32, R.Parked, 3),
            new MoveSpec("Maulblatt0", Move.Turn, -X, 8, R.Ridden, 3),
            new MoveSpec("Maulblatt0", Move.Turn, -X, -12, R.Speed),
            new MoveSpec("Maulblatt0", Move.Sway, -X, 4, R.Always, 4, delay: 0.17f),
            new MoveSpec("Maulblatt1", Move.Turn, new Vector3(-0.7232f, 0.6906f, 0), 32, R.Parked, 3),
            new MoveSpec("Maulblatt1", Move.Turn, new Vector3(-0.7232f, 0.6906f, 0), 8, R.Ridden, 3),
            new MoveSpec("Maulblatt1", Move.Turn, new Vector3(-0.7232f, 0.6906f, 0), -12, R.Speed),
            new MoveSpec("Maulblatt1", Move.Sway, new Vector3(-0.7232f, 0.6906f, 0), 4, R.Always, 4, delay: 0.17f),
            new MoveSpec("Maulblatt2", Move.Turn, new Vector3(0.7232f, 0.6906f, 0), 32, R.Parked, 3),
            new MoveSpec("Maulblatt2", Move.Turn, new Vector3(0.7232f, 0.6906f, 0), 8, R.Ridden, 3),
            new MoveSpec("Maulblatt2", Move.Turn, new Vector3(0.7232f, 0.6906f, 0), -12, R.Speed),
            new MoveSpec("Maulblatt2", Move.Sway, new Vector3(0.7232f, 0.6906f, 0), 4, R.Always, 4, delay: 0.17f),
            new MoveSpec("Maulblatt3", Move.Turn, X, 32, R.Parked, 3),
            new MoveSpec("Maulblatt3", Move.Turn, X, 8, R.Ridden, 3),
            new MoveSpec("Maulblatt3", Move.Turn, X, -12, R.Speed),
            new MoveSpec("Maulblatt3", Move.Sway, X, 4, R.Always, 4, delay: 0.17f),
            new MoveSpec("Maulblatt4", Move.Turn, new Vector3(0.7232f, -0.6906f, 0), 32, R.Parked, 3),
            new MoveSpec("Maulblatt4", Move.Turn, new Vector3(0.7232f, -0.6906f, 0), 8, R.Ridden, 3),
            new MoveSpec("Maulblatt4", Move.Turn, new Vector3(0.7232f, -0.6906f, 0), -12, R.Speed),
            new MoveSpec("Maulblatt4", Move.Sway, new Vector3(0.7232f, -0.6906f, 0), 4, R.Always, 4, delay: 0.17f),
            new MoveSpec("Maulblatt5", Move.Turn, new Vector3(-0.7232f, -0.6906f, 0), 32, R.Parked, 3),
            new MoveSpec("Maulblatt5", Move.Turn, new Vector3(-0.7232f, -0.6906f, 0), 8, R.Ridden, 3),
            new MoveSpec("Maulblatt5", Move.Turn, new Vector3(-0.7232f, -0.6906f, 0), -12, R.Speed),
            new MoveSpec("Maulblatt5", Move.Sway, new Vector3(-0.7232f, -0.6906f, 0), 4, R.Always, 4, delay: 0.17f),
            new MoveSpec("Fuehler_L", Move.Turn, Y, -22, R.Parked, 3),
            new MoveSpec("Fuehler_L", Move.Turn, Y, 6, R.Speed),
            new MoveSpec("Fuehler_L", Move.Sway, Y, 3, R.Always, 4, rate: 0.35f),
            new MoveSpec("Fluegelspitze_L", Move.Sway, Z, -5, R.Always, 4, rate: 0.3f),
            new MoveSpec("Fluegelspitze_L", Move.Turn, Z, -10, R.Steer),
            new MoveSpec("Fluegelspitze_L", Move.Turn, Z, -5, R.Speed, 3),
            new MoveSpec("Fluegelspitze_L", Move.Turn, Z, 6, R.Parked, 2),
            new MoveSpec("Ruder_L", Move.Turn, new Vector3(0.8888f, 0, -0.4582f), 30, R.Brake, 10),
            new MoveSpec("Ruder_L", Move.Turn, new Vector3(0.8888f, 0, -0.4582f), -15, R.Steer, 6),
            new MoveSpec("Tentakel_L0", Move.Sway, X, 7, R.Always, 4, rate: 0.45f, delay: 0.22f),
            new MoveSpec("Tentakel_L0", Move.Turn, X, -10, R.Speed, 3),
            new MoveSpec("Tentakel_L0", Move.Turn, X, -6, R.Parked, 2),
            new MoveSpec("Tentakel_L1", Move.Sway, X, 7, R.Always, 4, rate: 0.45f, delay: 0.22f),
            new MoveSpec("Tentakel_L1", Move.Turn, X, -10, R.Speed, 3),
            new MoveSpec("Tentakel_L1", Move.Turn, X, 10, R.Parked, 2),
            new MoveSpec("Tentakel_L2", Move.Sway, X, 7, R.Always, 4, rate: 0.45f, delay: 0.22f),
            new MoveSpec("Tentakel_L2", Move.Turn, X, -10, R.Speed, 3),
            new MoveSpec("Tentakel_L2", Move.Turn, X, 10, R.Parked, 2),
            new MoveSpec("Tentakel_L3", Move.Sway, X, 7, R.Always, 4, rate: 0.45f, delay: 0.22f),
            new MoveSpec("Tentakel_L3", Move.Turn, X, -10, R.Speed, 3),
            new MoveSpec("Tentakel_L3", Move.Turn, X, 10, R.Parked, 2),
            new MoveSpec("Stuetze_VL", Move.Turn, X, 90, R.Parked),
            new MoveSpec("Stuetze_HL", Move.Turn, X, -90, R.Parked),
            new MoveSpec("Fuehler_R", Move.Turn, Y, 22, R.Parked, 3),
            new MoveSpec("Fuehler_R", Move.Turn, Y, -6, R.Speed),
            new MoveSpec("Fuehler_R", Move.Sway, Y, 3, R.Always, 4, rate: 0.35f),
            new MoveSpec("Fluegelspitze_R", Move.Sway, Z, 5, R.Always, 4, rate: 0.3f),
            new MoveSpec("Fluegelspitze_R", Move.Turn, Z, -10, R.Steer),
            new MoveSpec("Fluegelspitze_R", Move.Turn, Z, 5, R.Speed, 3),
            new MoveSpec("Fluegelspitze_R", Move.Turn, Z, -6, R.Parked, 2),
            new MoveSpec("Ruder_R", Move.Turn, new Vector3(0.8888f, 0, 0.4582f), 30, R.Brake, 10),
            new MoveSpec("Ruder_R", Move.Turn, new Vector3(0.8888f, 0, 0.4582f), 15, R.Steer, 6),
            new MoveSpec("Tentakel_R0", Move.Sway, X, 7, R.Always, 4, rate: 0.45f, delay: 0.22f),
            new MoveSpec("Tentakel_R0", Move.Turn, X, -10, R.Speed, 3),
            new MoveSpec("Tentakel_R0", Move.Turn, X, -6, R.Parked, 2),
            new MoveSpec("Tentakel_R1", Move.Sway, X, 7, R.Always, 4, rate: 0.45f, delay: 0.22f),
            new MoveSpec("Tentakel_R1", Move.Turn, X, -10, R.Speed, 3),
            new MoveSpec("Tentakel_R1", Move.Turn, X, 10, R.Parked, 2),
            new MoveSpec("Tentakel_R2", Move.Sway, X, 7, R.Always, 4, rate: 0.45f, delay: 0.22f),
            new MoveSpec("Tentakel_R2", Move.Turn, X, -10, R.Speed, 3),
            new MoveSpec("Tentakel_R2", Move.Turn, X, 10, R.Parked, 2),
            new MoveSpec("Tentakel_R3", Move.Sway, X, 7, R.Always, 4, rate: 0.45f, delay: 0.22f),
            new MoveSpec("Tentakel_R3", Move.Turn, X, -10, R.Speed, 3),
            new MoveSpec("Tentakel_R3", Move.Turn, X, 10, R.Parked, 2),
            new MoveSpec("Stuetze_VR", Move.Turn, X, 90, R.Parked),
            new MoveSpec("Stuetze_HR", Move.Turn, X, -90, R.Parked),
            new MoveSpec("Schwanz*", Move.Sway, Y, 7, R.Always, 4, rate: 0.55f, delay: 0.2f),
            new MoveSpec("Schwanz*", Move.Turn, Y, -8, R.Steer),
            new MoveSpec("Schwanz*", Move.Sway, Y, 6, R.Boost, 4, rate: 1.6f, delay: 0.2f),
            new MoveSpec("Kronenrad", Move.Spin, Z, 45, R.Always),
            new MoveSpec("Kronenrad", Move.Spin, Z, 120, R.Parked, 2)
        }, new Upgrade("Seitenspeicher", 1), new Upgrade("Heckspeicher", 2), new Upgrade("Sammelkrone", 3),
            new Upgrade("Grossspeicher", 4));

        /// <summary>Table of a type, or null while its model has no movements of its own.</summary>
        public static Table Of(VehicleKind kind)
        {
            switch (kind)
            {
                case VehicleKind.HoverBike: return HoverBike;
                case VehicleKind.HoverHauler: return HoverHauler;
                case VehicleKind.DriftCollector: return DriftCollector;
                default: return null;
            }
        }
    }
}
