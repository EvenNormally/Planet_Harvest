using PlanetHarvest.Art;
using UnityEngine;
using R = PlanetHarvest.Buildings.BuildingRig;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Movement tables of the buildings (ENTSCHEIDUNGEN.md #248): which model part answers which signal of
    /// <see cref="BuildingRig"/>. Part names and directions come from the manifests in Tools/Blender/gebaeude/manifest.
    /// </summary>
    public static class BuildingMotions
    {
        private static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        private static readonly MoveSpec[] Workshop =
        {
            // Roll gate: five chained slats telescope upwards one after the other; beacons turn while it moves.
            new MoveSpec("Tor*", Move.Slide, Y, .72f, R.Gate, 3, delay: .2f), new MoveSpec("Warnleuchte*", Move.Spin, Y, 180, R.Gate, 3),
            new MoveSpec("Tuer_L", Move.Slide, X, -.67f, R.Door, 6), new MoveSpec("Tuer_R", Move.Slide, X, .67f, R.Door, 6),
            new MoveSpec("Schirm", Move.Turn, X, 10, R.Door, 3),
            // Running while switched on.
            new MoveSpec("Zahnrad0", Move.Spin, Z, 12, R.Power, 1), new MoveSpec("Zahnrad1", Move.Spin, Z, -24, R.Power, 1),
            new MoveSpec("Luefter0", Move.Spin, Y, 360, R.Power, 1), new MoveSpec("Luefter1", Move.Spin, Y, 300, R.Power, 1),
            new MoveSpec("Drehring", Move.Spin, Y, -30, R.Power, 1), new MoveSpec("Schwungrad0", Move.Spin, X, 400, R.Power, 1),
            new MoveSpec("Hologrammring", Move.Spin, Y, -40, R.Power, 2), new MoveSpec("Hologramm", Move.Spin, Y, 25, R.Power, 2),
            new MoveSpec("Radar", Move.Spin, Y, 60, R.Always),
            // Building a vehicle: crane over the bay, welding arms, turntable, tools.
            new MoveSpec("Kranbruecke", Move.Slide, X, -5.9f, R.Progress, 1.5f), new MoveSpec("Krankatze", Move.Slide, Z, 1.2f, R.Reach, 2),
            new MoveSpec("Kranhub", Move.Slide, Y, -1, R.Work, 1.5f), new MoveSpec("Kranhaken", Move.Slide, Y, -1, R.Work, 1.5f),
            new MoveSpec("Schweissarm0", Move.Turn, Y, 50, R.Work, 2), new MoveSpec("Schweissarm1", Move.Turn, Y, 60, R.Work, 2),
            new MoveSpec("Oberarm*", Move.Turn, Z, -40, R.Work, 2, mirror: true),
            new MoveSpec("Unterarm*", Move.Turn, Z, 22, R.Reach, 3, mirror: true),
            new MoveSpec("Werkzeugkopf*", Move.Turn, Z, 34, R.Work, 2, mirror: true),
            new MoveSpec("Drehteller", Move.Spin, Y, 15, R.Work, 1), new MoveSpec("Luefter2", Move.Spin, X, 240, R.Work, 1),
            new MoveSpec("Schleifscheibe", Move.Spin, X, 720, R.Work, 2), new MoveSpec("Werkzeugkarussell", Move.Spin, Y, 20, R.Work, 1),
            new MoveSpec("Schlauchtrommel", Move.Turn, X, 200, R.Reach, 1),
            // Flaps stay below the building's height limit (5.5 m) when open.
            new MoveSpec("Abgasklappe0", Move.Turn, Z, -12, R.Work, 2), new MoveSpec("Abgasklappe1", Move.Turn, Z, -12, R.Work, 2),
            new MoveSpec("Antenne", Move.Turn, Y, 70, R.Reach, 1), new MoveSpec("Antennenschuessel", Move.Turn, X, 14, R.Reach, 1)
        };

        /// <summary>Table of a kind, or null while its model has no movements of its own.</summary>
        public static MoveSpec[] Of(BuildingKind kind) => kind == BuildingKind.Workshop ? Workshop : null;
    }
}
