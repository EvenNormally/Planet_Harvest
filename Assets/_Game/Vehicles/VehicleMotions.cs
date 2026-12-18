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
            public Table(MoveSpec[] moves, params Upgrade[] upgrades) { Moves = moves; Upgrades = upgrades; }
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

        /// <summary>Table of a type, or null while its model has no movements of its own.</summary>
        public static Table Of(VehicleKind kind) => kind == VehicleKind.HoverBike ? HoverBike : null;
    }
}
