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
            // Building a vehicle in the bay (rig contract in WorkshopLayout): crane, scan frame, print frame of the parts lift and
            // turntable follow the part being fitted (AssemblyView.Drive), nearly without lag; WeldingArm moves the arms.
            new MoveSpec("Kranbruecke", Move.Slide, X, WorkshopLayout.CraneTravelX, R.CraneX, 14),
            new MoveSpec("Krankatze", Move.Slide, Z, WorkshopLayout.CraneTravelZ, R.CraneZ, 14),
            new MoveSpec("Kranhub", Move.Slide, Y, -WorkshopLayout.HoistStage, R.Hoist, 14),
            new MoveSpec("Kranhaken", Move.Slide, Y, -WorkshopLayout.HoistStage, R.Hoist, 14),
            new MoveSpec("Abtastring", Move.Slide, Y, -WorkshopLayout.ScanTravel, R.Scan, 14),
            new MoveSpec("Teilelift", Move.Slide, Y, WorkshopLayout.LiftTravel, R.Lift, 14),
            new MoveSpec("Drehteller", Move.Turn, Y, WorkshopLayout.TurntableRange, R.Turn, 14),
            // What the machines drag along: drive shafts of bridge and trolley, the rope drum, the grab's claws and the scissors
            // under the parts lift (same ease as their machine, or shaft and scissors would lag behind it).
            new MoveSpec("Kranwelle*", Move.Turn, Z, -3558.3695f, R.CraneX, 14), new MoveSpec("Katzwelle*", Move.Turn, X, 1375.0987f, R.CraneZ, 14),
            new MoveSpec("Seiltrommel", Move.Turn, X, 900, R.Hoist, 14),
            new MoveSpec("Greifklaue0", Move.Turn, Z, -32, R.Hoist, 14), new MoveSpec("Greifklaue1", Move.Turn, Z, 32, R.Hoist, 14),
            new MoveSpec("Greifklaue2", Move.Turn, X, 32, R.Hoist, 14), new MoveSpec("Greifklaue3", Move.Turn, X, -32, R.Hoist, 14),
            new MoveSpec("Scherenarm0", Move.Turn, X, 30, R.Lift, 14), new MoveSpec("Scherenarm1", Move.Turn, X, -30, R.Lift, 14),
            new MoveSpec("Scherenarm2", Move.Turn, X, 30, R.Lift, 14), new MoveSpec("Scherenarm3", Move.Turn, X, -30, R.Lift, 14),
            // Roof vents open one after the other, the parts printer and the shelf picker work, a mark shows the progress.
            new MoveSpec("Dachklappe0", Move.Turn, X, -20, R.Work, 1.2f, delay: .35f), new MoveSpec("Dachklappe1", Move.Turn, X, 20, R.Work, 1.2f, delay: .35f),
            new MoveSpec("Dachklappe2", Move.Turn, X, -20, R.Work, 1.2f, delay: .35f), new MoveSpec("Dachklappe3", Move.Turn, X, 20, R.Work, 1.2f, delay: .35f),
            new MoveSpec("Dachklappe4", Move.Turn, X, -20, R.Work, 1.2f, delay: .35f), new MoveSpec("Dachklappe5", Move.Turn, X, 20, R.Work, 1.2f, delay: .35f),
            new MoveSpec("Druckkopf", Move.Slide, X, .32f, R.Reach, 1.6f), new MoveSpec("Regalgreifer", Move.Slide, X, .95f, R.Reach, 1.4f),
            new MoveSpec("Regalkorb", Move.Slide, Y, 1.45f, R.Progress, 2), new MoveSpec("Fortschrittsmarke", Move.Slide, X, 1.4f, R.Progress, 3),
            new MoveSpec("Uhrzeiger", Move.Spin, X, -6, R.Always, 1),
            // The rest of the shop runs while any order is built.
            new MoveSpec("Luefter2", Move.Spin, X, 240, R.Work, 1),
            new MoveSpec("Schleifscheibe", Move.Spin, X, 720, R.Work, 2), new MoveSpec("Werkzeugkarussell", Move.Spin, Y, 20, R.Work, 1),
            new MoveSpec("Schlauchtrommel", Move.Turn, X, 200, R.Reach, 1),
            // Flaps stay below the building's height limit (5.5 m) when open.
            new MoveSpec("Abgasklappe0", Move.Turn, Z, -12, R.Work, 2), new MoveSpec("Abgasklappe1", Move.Turn, Z, -12, R.Work, 2),
            new MoveSpec("Antenne", Move.Turn, Y, 70, R.Reach, 1), new MoveSpec("Antennenschuessel", Move.Turn, X, 14, R.Reach, 1)
        };

        private static readonly MoveSpec[] Hangar =
        {
            new MoveSpec("Tuer_L", Move.Slide, X, -.6f, R.Door, 6), new MoveSpec("Tuer_R", Move.Slide, X, .6f, R.Door, 6),
            new MoveSpec("Ladespule0", Move.Spin, X, -45, R.Power, 1), new MoveSpec("Ladespule1", Move.Spin, X, 45, R.Power, 1),
            new MoveSpec("Luefter0", Move.Spin, Z, 300, R.Power, 1),
            // Drone traffic: the roof leaves slide open first, then the lift raises the pad into the opening.
            new MoveSpec("LukeL*", Move.Slide, X, -.85f, R.Gate, 3), new MoveSpec("LukeR*", Move.Slide, X, .85f, R.Gate, 3),
            new MoveSpec("Hebebuehne", Move.Slide, Y, 1.88f, R.Gate, 1.2f), new MoveSpec("Rundumleuchte", Move.Spin, Y, 200, R.Gate, 3),
            // A docked drone: clamps close, the fuel arms swing over and push their nozzles out.
            new MoveSpec("Klammer0", Move.Turn, new Vector3(.7071f, 0, .7071f), -65, R.Work, 3),
            new MoveSpec("Klammer1", Move.Turn, new Vector3(.7071f, 0, -.7071f), -65, R.Work, 3),
            new MoveSpec("Klammer2", Move.Turn, new Vector3(-.7071f, 0, -.7071f), -65, R.Work, 3),
            new MoveSpec("Klammer3", Move.Turn, new Vector3(-.7071f, 0, .7071f), -65, R.Work, 3),
            new MoveSpec("Tankarm*", Move.Turn, Y, 45, R.Work, 2),
            new MoveSpec("Tankduese0", Move.Slide, X, .34f, R.Work, 2), new MoveSpec("Tankduese1", Move.Slide, X, -.34f, R.Work, 2),
            new MoveSpec("Radar", Move.Spin, Y, 60, R.Always), new MoveSpec("Anemometer", Move.Spin, Y, 240, R.Always),
            new MoveSpec("Windfahne", Move.Sway, Y, 35, R.Always, rate: .07f),
            new MoveSpec("Luefter1", Move.Spin, Z, -420, R.Power, 1),
            new MoveSpec("Hubspindel*", Move.Turn, Y, 3384, R.Gate, 1.2f),
            new MoveSpec("Leitlicht*", Move.Bob, Y, 0.02f, R.Gate, 3, rate: 1.2f, delay: -0.22f)
        };

        private static readonly MoveSpec[] Buffer =
        {
            new MoveSpec("Zeiger", Move.Turn, new Vector3(-0.7071f, 0, 0.7071f), 240, R.Fill, 3),
            new MoveSpec("Lueftungsklappe*", Move.Turn, new Vector3(-0.7071f, 0, -0.7071f), -42, R.Power, 2),
            new MoveSpec("Ruettler", Move.Spin, new Vector3(0.7071f, 0, -0.7071f), 360, R.Work, 1),
            new MoveSpec("Einlassklappe0", Move.Turn, new Vector3(-0.5f, 0, 0.866f), 72, R.Work, 3),
            new MoveSpec("Einlassklappe1", Move.Turn, -X, 72, R.Work, 3),
            new MoveSpec("Einlassklappe2", Move.Turn, new Vector3(-0.5f, 0, -0.866f), 72, R.Work, 3),
            new MoveSpec("Einlassklappe3", Move.Turn, new Vector3(0.5f, 0, -0.866f), 72, R.Work, 3),
            new MoveSpec("Einlassklappe4", Move.Turn, X, 72, R.Work, 3),
            new MoveSpec("Einlassklappe5", Move.Turn, new Vector3(0.5f, 0, 0.866f), 72, R.Work, 3),
            new MoveSpec("Einlassrotor", Move.Spin, Y, -90, R.Work, 1),
            new MoveSpec("Strahlring", Move.Spin, Y, 40, R.Power, 1),
            new MoveSpec("Luefter0", Move.Spin, Y, -280, R.Power, 1),
            new MoveSpec("Luefter1", Move.Spin, Y, 280, R.Power, 1),
            new MoveSpec("Presse*", Move.Slide, Y, -0.2f, R.Work, 2),
            new MoveSpec("Warnleuchte", Move.Spin, Y, 220, R.Work, 2),
            new MoveSpec("Vollmelder", Move.Turn, Z, -150, R.Fill, 3),
            new MoveSpec("Pegel0_*", Move.Slide, Y, 0.5f, R.Fill, 3),
            new MoveSpec("Verteiler", Move.Spin, Y, 45, R.Work, 1),
            new MoveSpec("Pegel1_*", Move.Slide, Y, 0.5f, R.Fill, 3),
            new MoveSpec("Wartungsluke", Move.Turn, Y, -105, R.Door, 3),
            new MoveSpec("Pultklappe", Move.Turn, X, -98, R.Door),
            new MoveSpec("Ausrichtring", Move.Spin, X, 80, R.Work, 1),
            new MoveSpec("Auslassschieber", Move.Slide, Y, 0.5f, R.Work, 3),
            new MoveSpec("Zellenrad", Move.Spin, Z, -120, R.Work, 1)
        };

        /// <summary>Survey station: probe winch and telescope, sample carousel, roof mast with lidar and dish.</summary>
        private static readonly MoveSpec[] Survey =
        {
            new MoveSpec("Stuetzfuss*", Move.Slide, Y, -0.065f, R.Power, 1.5f),
            new MoveSpec("Sonde*", Move.Slide, Y, 0.25f, R.Reach, 3),
            new MoveSpec("Impulsring*", Move.Bob, Y, 0.013f, R.Work, 4, rate: 1.6f, delay: 0.3f),
            new MoveSpec("Sondenkopf", Move.Spin, Y, 200, R.Work),
            new MoveSpec("Sondenwinde", Move.Turn, Z, 174.6823f, R.Reach, 3),
            new MoveSpec("Umlenkrolle", Move.Turn, Z, 174.6823f, R.Reach, 3),
            new MoveSpec("Probenkarussell", Move.Spin, Y, 30, R.Work),
            new MoveSpec("Pruefkopf", Move.Bob, Y, 0.035f, R.Work, 4, rate: 0.6667f),
            new MoveSpec("Luefter0", Move.Spin, -Z, 300, R.Power),
            new MoveSpec("Luefter1", Move.Spin, -Z, 240, R.Power),
            new MoveSpec("Klappe", Move.Turn, Y, 95, R.Door, 3),
            new MoveSpec("Papierwalze", Move.Spin, X, 25, R.Work),
            new MoveSpec("Schreibstift", Move.Slide, X, 0.115f, R.Reach, 6),
            new MoveSpec("Radar", Move.Spin, Y, 60, R.Always),
            new MoveSpec("Satschuessel", Move.Turn, Y, 50, R.Reach, 2),
            new MoveSpec("Windmesser", Move.Spin, Y, 240, R.Always),
            new MoveSpec("Windfahne", Move.Sway, Y, 35, R.Always, 4, rate: 0.07f),
            new MoveSpec("Peilantenne", Move.Spin, Y, 45, R.Work),
            new MoveSpec("Kamera", Move.Turn, Y, 35, R.Reach, 2),
            new MoveSpec("Abtastbalken", Move.Spin, Y, 24, R.Work),
            new MoveSpec("Mastrohr*", Move.Slide, Y, 0.2f, R.Power, 1.2f),
            new MoveSpec("Mastkranz", Move.Spin, Y, 12, R.Power),
            new MoveSpec("Peitschenantenne0", Move.Sway, Z, 4, R.Always, 4, rate: 0.45f),
            new MoveSpec("Peitschenantenne1", Move.Sway, X, 4, R.Always, 4, rate: 0.45f),
            new MoveSpec("Laserkopf", Move.Spin, Y, 150, R.Always),
            new MoveSpec("Schuessel", Move.Turn, X, 12, R.Reach, 2),
            new MoveSpec("Hologrammring", Move.Spin, Y, -40, R.Power),
            new MoveSpec("Hologramm", Move.Spin, Y, 18, R.Power),
            new MoveSpec("Schicht*", Move.Slide, Y, 0.04f, R.Progress, 2, delay: 0.3f),
            new MoveSpec("Scanrahmen", Move.Slide, Z, 0.21f, R.Reach, 3)
        };

        /// <summary>Teleporter: counter-turning floor rings, field mirrors, pylon cores and the gyro halo while somebody travels.</summary>
        private static readonly MoveSpec[] Teleporter =
        {
            new MoveSpec("Leitpfeil*", Move.Bob, Y, 0.009f, R.Always, 4, rate: 0.6f, delay: -0.33f),
            new MoveSpec("Bodenring0", Move.Spin, Y, 8, R.Power),
            new MoveSpec("Bodenring1", Move.Spin, Y, -90, R.Work, 1.5f),
            new MoveSpec("Blendenring", Move.Turn, Y, -22.5f, R.Door, 2),
            new MoveSpec("Leitblech0", Move.Turn, new Vector3(-0.2756f, 0, 0.9613f), 42, R.Work),
            new MoveSpec("Leitblech1", Move.Turn, new Vector3(-0.9135f, 0, -0.4067f), 42, R.Work),
            new MoveSpec("Leitblech2", Move.Turn, new Vector3(-0.6428f, 0, -0.766f), 42, R.Work),
            new MoveSpec("Leitblech3", Move.Turn, new Vector3(-0.2419f, 0, -0.9703f), 42, R.Work),
            new MoveSpec("Leitblech4", Move.Turn, new Vector3(0.7071f, 0, -0.7071f), 42, R.Work),
            new MoveSpec("Leitblech5", Move.Turn, X, 42, R.Work),
            new MoveSpec("Leitblech6", Move.Turn, new Vector3(0.7071f, 0, 0.7071f), 42, R.Work),
            new MoveSpec("Luefter0", Move.Spin, -X, 280, R.Power),
            new MoveSpec("Luefter1", Move.Spin, X, 280, R.Power),
            new MoveSpec("Blende0", Move.Slide, Y, 0.325f, R.Door, 2.5f),
            new MoveSpec("Blende1", Move.Slide, Y, -0.325f, R.Door, 2.5f),
            new MoveSpec("Blende2", Move.Slide, Y, 0.325f, R.Door, 2.5f),
            new MoveSpec("Blende3", Move.Slide, Y, -0.325f, R.Door, 2.5f),
            new MoveSpec("Ladekern*", Move.Swell, Y, 0.15f, R.Work, 6),
            new MoveSpec("Spule0", Move.Spin, Y, -90, R.Work, 1.5f),
            new MoveSpec("Spule1", Move.Spin, Y, 90, R.Work, 1.5f),
            new MoveSpec("LadestandL", Move.Slide, Y, 0.6f, R.Power, 0.45f),
            new MoveSpec("LadestandL", Move.Slide, Y, -0.5f, R.Work, 0.8f),
            new MoveSpec("Kuehlklappe0", Move.Turn, Z, 28, R.Work, 1.1f),
            new MoveSpec("Kuehlklappe1", Move.Turn, Z, 28, R.Work, 1.1f),
            new MoveSpec("Kuehlklappe2", Move.Turn, Z, 28, R.Work, 1.1f),
            new MoveSpec("Kuehlklappe3", Move.Turn, -Z, 28, R.Work, 1.1f),
            new MoveSpec("Kuehlklappe4", Move.Turn, -Z, 28, R.Work, 1.1f),
            new MoveSpec("Kuehlklappe5", Move.Turn, -Z, 28, R.Work, 1.1f),
            new MoveSpec("Bogenemitter0", Move.Turn, -Z, 48, R.Work, 5),
            new MoveSpec("Bogenemitter1", Move.Turn, -Z, 48, R.Work, 5),
            new MoveSpec("Bogenemitter2", Move.Turn, Z, 48, R.Work, 5),
            new MoveSpec("Bogenemitter3", Move.Turn, Z, 48, R.Work, 5),
            new MoveSpec("LadestandR", Move.Slide, Y, 0.6f, R.Power, 0.45f),
            new MoveSpec("LadestandR", Move.Slide, Y, -0.5f, R.Work, 0.8f),
            new MoveSpec("Halokranz*", Move.Slide, Y, -0.2f, R.Work, 3),
            new MoveSpec("Haloring0", Move.Spin, Y, 25, R.Power, 1.2f),
            new MoveSpec("Haloring0", Move.Spin, Y, 60, R.Door, 0.9f),
            new MoveSpec("Haloring0", Move.Spin, Y, 170, R.Work, 2),
            new MoveSpec("Haloring1", Move.Spin, Y, -30, R.Power, 1.2f),
            new MoveSpec("Haloring1", Move.Spin, Y, -80, R.Door, 0.9f),
            new MoveSpec("Haloring1", Move.Spin, Y, -230, R.Work, 2),
            new MoveSpec("Haloring2", Move.Spin, Y, 40, R.Power, 1.2f),
            new MoveSpec("Haloring2", Move.Spin, Y, 110, R.Door, 0.9f),
            new MoveSpec("Haloring2", Move.Spin, Y, 320, R.Work, 2),
            new MoveSpec("Fokus", Move.Swell, Y, 0.25f, R.Work, 6),
            new MoveSpec("Wahlrad", Move.Turn, new Vector3(0, 0.8866f, 0.4626f), 60, R.Reach, 6),
            new MoveSpec("Hebel", Move.Turn, X, -40, R.Door),
            new MoveSpec("Zielkugel", Move.Spin, Y, 30, R.Power),
            new MoveSpec("Zielring", Move.Spin, Y, -70, R.Power),
            new MoveSpec("Ladezeiger", Move.Turn, Z, 240, R.Power, 0.45f),
            new MoveSpec("Ladezeiger", Move.Turn, Z, -200, R.Work, 0.8f)
        };

        /// <summary>Robot depot: three bays with turntables, charging arms and diagnosis bars while robots are in service.</summary>
        private static readonly MoveSpec[] Depot =
        {
            new MoveSpec("Kabeltrommel*", Move.Spin, -X, 90, R.Work, 1),
            new MoveSpec("Dockklammer0", Move.Turn, Z, 42, R.Work, 3),
            new MoveSpec("Dockklammer1", Move.Turn, Z, -42, R.Work, 3),
            new MoveSpec("Dockklammer2", Move.Turn, Z, 42, R.Work, 3),
            new MoveSpec("Dockklammer3", Move.Turn, Z, -42, R.Work, 3),
            new MoveSpec("Dockklammer4", Move.Turn, Z, 42, R.Work, 3),
            new MoveSpec("Dockklammer5", Move.Turn, Z, -42, R.Work, 3),
            new MoveSpec("Dockroboter*", Move.Slide, Y, 0.065f, R.Reach),
            new MoveSpec("Dockauge*", Move.Turn, Y, 28, R.Reach),
            new MoveSpec("Warnleuchte*", Move.Spin, Y, 220, R.Work, 2),
            new MoveSpec("Luefter0", Move.Spin, Y, 200, R.Power, 1),
            new MoveSpec("Luefter1", Move.Spin, Y, 240, R.Power, 1),
            new MoveSpec("Dachklappe0", Move.Turn, X, -62, R.Work, 2),
            new MoveSpec("Dachklappe1", Move.Turn, X, 62, R.Work, 2),
            new MoveSpec("Solarpaneel*", Move.Turn, X, 12, R.Reach),
            new MoveSpec("Antenne", Move.Spin, Y, 50, R.Power, 1),
            new MoveSpec("Drehteller0", Move.Spin, Y, 20, R.Work, 1),
            new MoveSpec("Drehteller1", Move.Spin, Y, -20, R.Work, 1),
            new MoveSpec("Drehteller2", Move.Spin, Y, 20, R.Work, 1),
            new MoveSpec("Scanbalken*", Move.Slide, Z, 0.9f, R.Reach),
            new MoveSpec("Ladearm*", Move.Turn, X, 22, R.Work, 2),
            new MoveSpec("Ladekopf*", Move.Turn, X, -22, R.Work, 2),
            new MoveSpec("Rolltor0_0", Move.Slide, Y, 2.2f, R.Door, 3),
            new MoveSpec("Rolltor0_1", Move.Slide, Y, 0.52f, R.Door, 3),
            new MoveSpec("Rolltor0_2", Move.Slide, Y, 0.52f, R.Door, 3),
            new MoveSpec("Rolltor1_0", Move.Slide, Y, 2.2f, R.Door, 3),
            new MoveSpec("Rolltor1_1", Move.Slide, Y, 0.52f, R.Door, 3),
            new MoveSpec("Rolltor1_2", Move.Slide, Y, 0.52f, R.Door, 3),
            new MoveSpec("Rolltor2_0", Move.Slide, Y, 2.2f, R.Door, 3),
            new MoveSpec("Rolltor2_1", Move.Slide, Y, 0.52f, R.Door, 3),
            new MoveSpec("Rolltor2_2", Move.Slide, Y, 0.52f, R.Door, 3),
            new MoveSpec("Pultklappe", Move.Turn, X, -100, R.Door),
            new MoveSpec("Hologrammring", Move.Spin, Y, -45, R.Power, 1),
            new MoveSpec("Roboterhologramm", Move.Spin, Y, 25, R.Power, 1)
        };

        /// <summary>Sorter (extras on top of LogisticsRig, which turns the selector head and the gates).</summary>
        private static readonly MoveSpec[] Sorter =
        {
            new MoveSpec("Verteilerstern", Move.Spin, Y, 160, R.Work),
            new MoveSpec("Einlasslinse", Move.Spin, Y, 90, R.Work),
            new MoveSpec("Weiche", Move.Turn, Z, 22, R.Work),
            new MoveSpec("Kopfring", Move.Spin, Y, -120, R.Work),
            new MoveSpec("Signalleuchte*", Move.Spin, Y, 240, R.Work),
            new MoveSpec("Linse0", Move.Spin, -X, 140, R.Work),
            new MoveSpec("Linse1", Move.Spin, -Z, 140, R.Work),
            new MoveSpec("Linse2", Move.Spin, X, 140, R.Work),
            new MoveSpec("Scannerring", Move.Spin, Y, 30, R.Power),
            new MoveSpec("Probenkarussell", Move.Spin, Y, 25, R.Work),
            new MoveSpec("Probennadel", Move.Slide, Y, -0.08f, R.Reach),
            new MoveSpec("Luefter0", Move.Spin, Y, 420, R.Power),
            new MoveSpec("Antenne", Move.Turn, Y, 60, R.Reach),
            new MoveSpec("Antennenschuessel", Move.Turn, X, 12, R.Reach),
            new MoveSpec("Hologramm", Move.Spin, Y, 30, R.Power),
            new MoveSpec("Messzeiger0", Move.Turn, Z, -150, R.Power),
            new MoveSpec("Pultklappe", Move.Turn, X, -108, R.Door, 3),
            new MoveSpec("Einlassblatt0", Move.Turn, -X, 78, R.Work, 3),
            new MoveSpec("Einlassblatt1", Move.Turn, -Z, 78, R.Work, 3),
            new MoveSpec("Einlassblatt2", Move.Turn, X, 78, R.Work, 3),
            new MoveSpec("Einlassblatt3", Move.Turn, Z, 78, R.Work, 3)
        };

        /// <summary>Merger (extras on top of LogisticsRig, which turns the drum and the inlet flaps).</summary>
        private static readonly MoveSpec[] Merger =
        {
            new MoveSpec("Durchflussrad0", Move.Spin, new Vector3(-0.7071f, 0, 0.7071f), 300, R.Work),
            new MoveSpec("Durchflussrad1", Move.Spin, new Vector3(-0.7071f, 0, -0.7071f), 300, R.Work),
            new MoveSpec("Durchflussrad2", Move.Spin, new Vector3(0.7071f, 0, -0.7071f), 300, R.Work),
            new MoveSpec("Durchflussrad3", Move.Spin, new Vector3(0.7071f, 0, 0.7071f), 300, R.Work),
            new MoveSpec("Einlasslinse", Move.Spin, Y, 90, R.Work),
            new MoveSpec("Ventilrad0", Move.Turn, Y, 90, R.Power),
            new MoveSpec("Linse0", Move.Spin, X, 140, R.Work),
            new MoveSpec("Leitring", Move.Spin, Y, -45, R.Power),
            new MoveSpec("Luefter1", Move.Spin, Y, 380, R.Power),
            new MoveSpec("Luefter0", Move.Spin, Y, 420, R.Power),
            new MoveSpec("Verdichter0", Move.Slide, Y, 0.09f, R.Reach),
            new MoveSpec("Verdichter1", Move.Slide, Y, -0.09f, R.Reach),
            new MoveSpec("Antenne", Move.Turn, Y, 60, R.Reach),
            new MoveSpec("Antennenschuessel", Move.Turn, X, 12, R.Reach),
            new MoveSpec("Hologramm", Move.Spin, Y, 30, R.Power),
            new MoveSpec("Messzeiger0", Move.Turn, Z, -150, R.Power),
            new MoveSpec("Pultklappe", Move.Turn, X, -108, R.Door, 3)
        };

        /// <summary>Drone sender (extras on top of LogisticsRig, which moves clamps and charging arm).</summary>
        private static readonly MoveSpec[] DroneSender =
        {
            new MoveSpec("Landelichtring", Move.Spin, Y, 45, R.Always),
            new MoveSpec("Hubstrahllinse", Move.Spin, Y, 60, R.Work),
            new MoveSpec("Landelicht*", Move.Slide, Y, 0.12f, R.Power),
            new MoveSpec("Radar", Move.Spin, Y, 50, R.Power),
            new MoveSpec("Windsack", Move.Turn, Y, 70, R.Reach),
            new MoveSpec("Antenne", Move.Turn, Y, 60, R.Reach),
            new MoveSpec("Antennenschuessel", Move.Turn, X, 12, R.Reach),
            new MoveSpec("Einlasslinse", Move.Spin, -X, 90, R.Work),
            new MoveSpec("Luefter0", Move.Spin, X, 360, R.Power),
            new MoveSpec("Luefter1", Move.Spin, X, 420, R.Power),
            new MoveSpec("Hologramm", Move.Spin, Y, 30, R.Power),
            new MoveSpec("Messzeiger0", Move.Turn, Z, -150, R.Power),
            new MoveSpec("Ladehelix", Move.Spin, Y, -70, R.Work),
            new MoveSpec("Zielweiser", Move.Turn, Y, 180, R.Turn, 2)
        };

        /// <summary>Drone receiver (extras on top of LogisticsRig).</summary>
        private static readonly MoveSpec[] DroneReceiver =
        {
            new MoveSpec("Landelichtring", Move.Spin, Y, 45, R.Always),
            new MoveSpec("Hubstrahllinse", Move.Spin, Y, -60, R.Work),
            new MoveSpec("Landelicht*", Move.Slide, Y, 0.12f, R.Power),
            new MoveSpec("Radar", Move.Spin, Y, 50, R.Power),
            new MoveSpec("Windsack", Move.Turn, Y, 70, R.Reach),
            new MoveSpec("Antenne", Move.Turn, Y, 60, R.Reach),
            new MoveSpec("Antennenschuessel", Move.Turn, X, 12, R.Reach),
            new MoveSpec("Linse0", Move.Spin, -X, 140, R.Work),
            new MoveSpec("Luefter0", Move.Spin, X, 360, R.Power),
            new MoveSpec("Luefter1", Move.Spin, X, 420, R.Power),
            new MoveSpec("Hologramm", Move.Spin, Y, 30, R.Power),
            new MoveSpec("Messzeiger0", Move.Turn, Z, -150, R.Power),
            new MoveSpec("Auslassschieber", Move.Slide, Y, 0.68f, R.Work, 3),
            new MoveSpec("Klopfer0", Move.Bob, new Vector3(-0.2147f, -0.9031f, -0.3718f), 0.03f, R.Work, 3, rate: 2.2f, delay: 0.5f),
            new MoveSpec("Klopfer1", Move.Bob, new Vector3(0.2147f, -0.9031f, -0.3718f), 0.03f, R.Work, 3, rate: 2.2f, delay: 0.5f)
        };

        /// <summary>Pump hub (extras on top of PumpRig, which drives pistons, flywheel and governor).</summary>
        private static readonly MoveSpec[] PumpHub =
        {
            new MoveSpec("Manometer0", Move.Turn, Z, 170, R.Work),
            new MoveSpec("Manometer1", Move.Turn, Z, -150, R.Work),
            new MoveSpec("Rueckschlag*", Move.Turn, X, 32, R.Work),
            new MoveSpec("Laufrad0", Move.Spin, Z, 540, R.Work),
            new MoveSpec("Laufrad1", Move.Spin, Z, -540, R.Work),
            new MoveSpec("Generatorluefter", Move.Spin, X, 720, R.Work),
            new MoveSpec("Riemenscheibe", Move.Spin, X, 480, R.Work),
            new MoveSpec("Rundumleuchte", Move.Spin, Y, 200, R.Work),
            new MoveSpec("Antenne", Move.Turn, Y, 70, R.Reach),
            new MoveSpec("Antennenschuessel", Move.Turn, X, 14, R.Reach),
            new MoveSpec("Schieber0", Move.Turn, Y, 300, R.Work),
            new MoveSpec("Schieber1", Move.Turn, Y, -300, R.Work),
            new MoveSpec("Durchfluss0", Move.Spin, Z, 260, R.Work),
            new MoveSpec("Durchfluss1", Move.Spin, Z, 340, R.Work),
            new MoveSpec("Kuehlklappe*", Move.Turn, Z, -55, R.Power),
            new MoveSpec("Ventilator0", Move.Spin, Y, -420, R.Power),
            new MoveSpec("Schalthebel0", Move.Turn, X, 28, R.Work),
            new MoveSpec("Schalthebel1", Move.Turn, X, -22, R.Work),
            new MoveSpec("Radarschirm", Move.Spin, Z, -90, R.Power),
            new MoveSpec("Pultklappe", Move.Turn, X, -108, R.Door, 3)
        };

        /// <summary>Ball tank (extras on top of PumpRig, which drives the water body, float and valve).</summary>
        private static readonly MoveSpec[] BallTank =
        {
            new MoveSpec("Ruehrwerk", Move.Spin, Y, 45, R.Power),
            new MoveSpec("Laufrad", Move.Spin, Z, -600, R.Work),
            new MoveSpec("Pumpenluefter", Move.Spin, Z, 720, R.Work),
            new MoveSpec("Durchfluss0", Move.Spin, Z, 320, R.Work),
            new MoveSpec("Druckzeiger1", Move.Turn, Z, -160, R.Work),
            new MoveSpec("Druckzeiger0", Move.Turn, Z, -150, R.Work),
            new MoveSpec("Auslassklappe", Move.Turn, Z, 70, R.Work),
            new MoveSpec("Leitertor", Move.Turn, Y, -80, R.Door),
            new MoveSpec("Einlasskragen0", Move.Spin, Y, 160, R.Work),
            new MoveSpec("Einlasskragen1", Move.Spin, Y, -160, R.Work),
            new MoveSpec("Einlasskragen2", Move.Spin, Y, 160, R.Work),
            new MoveSpec("Einlasskragen3", Move.Spin, Y, -160, R.Work),
            new MoveSpec("Rundumleuchte0", Move.Spin, Y, 220, R.Work),
            new MoveSpec("Rundumleuchte1", Move.Spin, Y, -220, R.Work),
            new MoveSpec("Ruehrluefter", Move.Spin, Y, -540, R.Power),
            new MoveSpec("Entlueftung", Move.Slide, Y, 0.05f, R.Work),
            new MoveSpec("Antenne", Move.Turn, Y, 80, R.Reach),
            new MoveSpec("Mannlochrad", Move.Turn, Z, 270, R.Door),
            new MoveSpec("Fuellzeiger", Move.Turn, Z, -240, R.Fill),
            // The paddles inside the ball turn with the coupling on the deck (Ruehrwerk).
            new MoveSpec("Ruehrblaetter", Move.Spin, Y, 45, R.Power),
            new MoveSpec("Auslassrad", Move.Turn, Y, 300, R.Work),
            new MoveSpec("Schirm", Move.Turn, X, -14, R.Power)
        };

        /// <summary>Shore pump (extras on top of PumpRig): flow wheel, strainer drum, cooling flaps, fill float and console lever.</summary>
        private static readonly MoveSpec[] ShorePump =
        {
            new MoveSpec("Kipphebel0", Move.Turn, X, 9, R.Reach),
            new MoveSpec("Kipphebel1", Move.Turn, X, -9, R.Reach),
            new MoveSpec("Durchflussrad", Move.Spin, Z, 540, R.Work),
            new MoveSpec("Generatorluefter", Move.Spin, X, 720, R.Work),
            new MoveSpec("Kuehlklappe*", Move.Turn, Z, 35, R.Work),
            new MoveSpec("Siebtrommel", Move.Spin, Y, 90, R.Work),
            new MoveSpec("Wasserwirbel", Move.Spin, Y, -260, R.Work),
            new MoveSpec("Dachluefter", Move.Spin, Y, 160, R.Always),
            new MoveSpec("Pegelschwimmer", Move.Slide, Y, 1.56f, R.Fill),
            new MoveSpec("Laufrad", Move.Spin, Z, -720, R.Work),
            new MoveSpec("Zapfring", Move.Spin, Z, 90, R.Power),
            new MoveSpec("Fahrhebel", Move.Turn, X, 26, R.Work),
            new MoveSpec("Schirm", Move.Turn, X, -14, R.Power),
            new MoveSpec("Antenne", Move.Spin, Y, 50, R.Always),
            new MoveSpec("Schrankluefter", Move.Spin, X, -300, R.Power),
            new MoveSpec("Scheinwerfer", Move.Turn, Y, 28, R.Reach),
            // The suction pipe runs out into the water while the pump works.
            new MoveSpec("Saugteleskop*", Move.Slide, Y, -0.65f, R.Work, ease: 1.2f)
        };

        /// <summary>Float pump (extras on top of PumpRig): propellers, suction basket, louvres, emitter rings, davit and hook.</summary>
        private static readonly MoveSpec[] FloatPump =
        {
            new MoveSpec("Propeller0", Move.Spin, Z, -540, R.Work),
            new MoveSpec("Propeller1", Move.Spin, Z, 540, R.Work),
            new MoveSpec("Saugkorb", Move.Spin, Y, 120, R.Work),
            new MoveSpec("Lamelle*", Move.Turn, Y, 55, R.Work),
            new MoveSpec("Kipphebel0", Move.Turn, X, 9, R.Reach),
            new MoveSpec("Kipphebel1", Move.Turn, X, -9, R.Reach),
            new MoveSpec("Kipphebel2", Move.Turn, X, 9, R.Reach),
            new MoveSpec("Durchflussrad", Move.Spin, Z, 540, R.Work),
            new MoveSpec("Pegelschwimmer", Move.Slide, Y, 0.82f, R.Fill),
            new MoveSpec("Schlauchfuehrung", Move.Slide, X, 0.28f, R.Reach),
            new MoveSpec("Emitterring0", Move.Spin, Y, 90, R.Power),
            new MoveSpec("Emitterring1", Move.Spin, Y, -200, R.Work),
            new MoveSpec("Windmesser", Move.Spin, Y, 300, R.Always),
            new MoveSpec("Radar", Move.Spin, Y, 70, R.Always),
            new MoveSpec("Fahrhebel", Move.Turn, X, 26, R.Work),
            new MoveSpec("Schirm", Move.Turn, X, -14, R.Power),
            new MoveSpec("Wartungsluke", Move.Turn, X, -100, R.Door),
            new MoveSpec("Schrankluefter", Move.Spin, X, -300, R.Power),
            new MoveSpec("Davit", Move.Turn, Y, 25, R.Reach),
            new MoveSpec("Haken", Move.Slide, Y, -0.25f, R.Work),
            new MoveSpec("Gangway", Move.Turn, X, 82, R.Door)
        };

        /// <summary>Suction tower (extras on top of PumpRig): lift cage, rope drum and guide rollers on the jib, cooling flaps.</summary>
        private static readonly MoveSpec[] SuctionTower =
        {
            new MoveSpec("Aufzug", Move.Slide, Y, 6.4f, R.Work),
            new MoveSpec("Seiltrommel", Move.Spin, X, 160, R.Work),
            new MoveSpec("Fuehrungsrolle0", Move.Spin, Z, 260, R.Work),
            new MoveSpec("Fuehrungsrolle1", Move.Spin, Z, -260, R.Work),
            new MoveSpec("Fuehrungsrolle2", Move.Spin, X, 260, R.Work),
            new MoveSpec("Fuehrungsrolle3", Move.Spin, X, -260, R.Work),
            new MoveSpec("Windmesser", Move.Spin, Y, 300, R.Always),
            new MoveSpec("Tuer", Move.Turn, Y, 100, R.Door),
            new MoveSpec("Dachluefter", Move.Spin, Y, 160, R.Always),
            new MoveSpec("Kipphebel0", Move.Turn, X, 9, R.Reach),
            new MoveSpec("Kipphebel1", Move.Turn, X, -9, R.Reach),
            new MoveSpec("Kipphebel2", Move.Turn, X, 9, R.Reach),
            new MoveSpec("Kipphebel3", Move.Turn, X, -9, R.Reach),
            new MoveSpec("Durchflussrad", Move.Spin, Z, 540, R.Work),
            new MoveSpec("Pegelschwimmer", Move.Slide, Y, 1.95f, R.Fill),
            new MoveSpec("Fahrhebel", Move.Turn, X, 26, R.Work),
            new MoveSpec("Schirm", Move.Turn, X, -14, R.Power),
            new MoveSpec("Schauglas", Move.Spin, Z, 420, R.Work),
            new MoveSpec("Kuehlklappe*", Move.Turn, Z, 35, R.Work),
            new MoveSpec("Seilrolle*", Move.Spin, X, 300, R.Work),
            new MoveSpec("Abgasklappe", Move.Turn, Z, -62, R.Work),
            new MoveSpec("Rueckschlagklappe", Move.Turn, X, -38, R.Work),
            new MoveSpec("Auslassrad", Move.Turn, Y, 300, R.Work),
            new MoveSpec("Auslassklappe", Move.Turn, Z, 58, R.Work)
        };

        /// <summary>Silo: the roller gauge, float and counterweight show the fill; intake leaves, shutters and beam lenses work with the flow.</summary>
        private static readonly MoveSpec[] Silo =
        {
            new MoveSpec("Ruettler", Move.Spin, new Vector3(0.2329f, -0.7935f, 0.5623f), 360, R.Work, 1),
            new MoveSpec("Zellenrad", Move.Spin, Z, 120, R.Work, 1),
            new MoveSpec("Foerderstrahl0", Move.Spin, X, 200, R.Work, 1),
            new MoveSpec("Foerderstrahl1", Move.Spin, -X, 200, R.Work, 1),
            new MoveSpec("Linse0", Move.Spin, X, 140, R.Work, 1),
            new MoveSpec("Linse1", Move.Spin, -X, 140, R.Work, 1),
            new MoveSpec("Auslassschieber*", Move.Slide, Y, 0.53f, R.Work, 3),
            new MoveSpec("Zeiger", Move.Turn, new Vector3(0.3827f, 0, -0.9239f), 240, R.Fill, 3),
            new MoveSpec("Walze*", Move.Turn, X, 180, R.Fill, 3, delay: 1),
            new MoveSpec("Schwimmer", Move.Slide, Y, 4.5f, R.Fill, 3),
            new MoveSpec("Gegengewicht", Move.Slide, Y, -4.5f, R.Fill, 3),
            new MoveSpec("Luefter0", Move.Spin, Y, -300, R.Power, 1),
            new MoveSpec("Luefter1", Move.Spin, Y, 300, R.Power, 1),
            new MoveSpec("Entlueftung*", Move.Slide, Y, 0.09f, R.Work, 3),
            new MoveSpec("Warnleuchte", Move.Spin, Y, 220, R.Work, 2),
            new MoveSpec("Einlassblatt0", Move.Turn, X, 78, R.Work, 3),
            new MoveSpec("Einlassblatt1", Move.Turn, -Z, 78, R.Work, 3),
            new MoveSpec("Einlassblatt2", Move.Turn, -X, 78, R.Work, 3),
            new MoveSpec("Einlassblatt3", Move.Turn, Z, 78, R.Work, 3),
            new MoveSpec("Strahlring", Move.Spin, Y, 40, R.Power, 1),
            new MoveSpec("Pultklappe", Move.Turn, X, -98, R.Door),
            new MoveSpec("Schaltschranktuer", Move.Turn, Y, -100, R.Door, 3)
        };

        /// <summary>Great store: four bays with roller gauges, bunker lids and a gantry crane over the roof.</summary>
        private static readonly MoveSpec[] GreatStore =
        {
            new MoveSpec("Linse0", Move.Spin, X, 140, R.Work, 1),
            new MoveSpec("Linse1", Move.Spin, -X, 140, R.Work, 1),
            new MoveSpec("Linse2", Move.Spin, X, 140, R.Work, 1),
            new MoveSpec("Linse3", Move.Spin, -X, 140, R.Work, 1),
            new MoveSpec("Auslassschieber*", Move.Slide, Y, 0.53f, R.Work, 3),
            new MoveSpec("Luefter1", Move.Spin, -Z, 260, R.Power, 1),
            new MoveSpec("Luefter0", Move.Spin, Z, 260, R.Power, 1),
            new MoveSpec("Zeiger", Move.Turn, Z, 240, R.Fill, 3),
            new MoveSpec("Wartungstuer", Move.Turn, Y, -105, R.Door, 3),
            new MoveSpec("Walze*", Move.Turn, X, 180, R.Fill, 3, delay: 1),
            new MoveSpec("Bunkerdeckel0", Move.Slide, X, 0.86f, R.Work, 3),
            new MoveSpec("Bunkerdeckel1", Move.Slide, -X, 0.86f, R.Work, 3),
            new MoveSpec("Bunkerdeckel2", Move.Slide, X, 0.86f, R.Work, 3),
            new MoveSpec("Bunkerdeckel3", Move.Slide, -X, 0.86f, R.Work, 3),
            new MoveSpec("Einlassring", Move.Spin, Y, 90, R.Work, 1),
            new MoveSpec("Warnleuchte", Move.Spin, Y, 220, R.Work, 2),
            new MoveSpec("Kranbruecke", Move.Slide, Z, 1.95f, R.Reach, 1),
            new MoveSpec("Laufkatze", Move.Slide, X, 3.9f, R.Fill, 3),
            new MoveSpec("Greifrohr", Move.Slide, Y, -0.2f, R.Work, 3),
            new MoveSpec("Kranlicht", Move.Spin, Y, 220, R.Work, 2),
            new MoveSpec("Pultklappe", Move.Turn, X, -98, R.Door)
        };

        /// <summary>Cargo dock: sectional gate, boom with beam head, buffers and signal rollers at the pad.</summary>
        private static readonly MoveSpec[] CargoDock =
        {
            new MoveSpec("Tor0", Move.Slide, Y, 2.528f, R.Work, 3),
            new MoveSpec("Tor1", Move.Slide, Y, 1.6387f, R.Work, 3),
            new MoveSpec("Tor2", Move.Slide, Y, 0.7493f, R.Work, 3),
            new MoveSpec("Linse0", Move.Spin, X, 140, R.Work, 1),
            new MoveSpec("Linse1", Move.Spin, X, 140, R.Work, 1),
            new MoveSpec("Linse2", Move.Spin, -Z, 140, R.Work, 1),
            new MoveSpec("Auslassschieber*", Move.Slide, Y, 0.53f, R.Work, 3),
            new MoveSpec("Wartungstuer", Move.Turn, Y, -100, R.Door, 3),
            new MoveSpec("Walze*", Move.Turn, X, 180, R.Fill, 3, delay: 1),
            new MoveSpec("Pultklappe", Move.Turn, X, -98, R.Door),
            new MoveSpec("Zeiger", Move.Turn, -X, 240, R.Fill, 3),
            new MoveSpec("Strahlring", Move.Spin, Y, 90, R.Work, 1),
            new MoveSpec("Einlassklappe0", Move.Turn, -X, 100, R.Work, 3),
            new MoveSpec("Einlassklappe1", Move.Turn, X, 100, R.Work, 3),
            new MoveSpec("Luefter0", Move.Spin, Y, 260, R.Power, 1),
            new MoveSpec("Luefter1", Move.Spin, Y, -260, R.Power, 1),
            new MoveSpec("Warnleuchte", Move.Spin, Y, 220, R.Work, 2),
            new MoveSpec("Ausleger*", Move.Slide, -X, 0.85f, R.Work, 2),
            new MoveSpec("Strahlkopf", Move.Turn, Z, 32, R.Reach, 1),
            new MoveSpec("Leitwalze*", Move.Spin, X, 150, R.Power, 1),
            new MoveSpec("Prallpuffer*", Move.Slide, -X, 0.12f, R.Work, 3),
            new MoveSpec("Signalwalze*", Move.Turn, Y, 180, R.Work, 3)
        };

        /// <summary>Collector station: landing pad with hatch, suction arm and intake ring, roller gauge for the fill.</summary>
        private static readonly MoveSpec[] CollectorStation =
        {
            new MoveSpec("Zeiger", Move.Turn, Z, 240, R.Fill, 3),
            new MoveSpec("Luefter0", Move.Spin, new Vector3(0.7071f, 0, 0.7071f), 240, R.Power, 1),
            new MoveSpec("Foerderstrahl0", Move.Spin, X, 200, R.Work, 1),
            new MoveSpec("Foerderstrahl1", Move.Spin, -X, 200, R.Work, 1),
            new MoveSpec("Linse0", Move.Spin, X, 140, R.Work, 1),
            new MoveSpec("Linse1", Move.Spin, -X, 140, R.Work, 1),
            new MoveSpec("Auslassschieber*", Move.Slide, Y, 0.53f, R.Work, 3),
            new MoveSpec("Pultklappe", Move.Turn, X, -98, R.Door),
            new MoveSpec("Einzugsring", Move.Spin, Y, 160, R.Work, 1),
            new MoveSpec("Lukenklappe0", Move.Slide, -X, 0.5f, R.Work, 3),
            new MoveSpec("Lukenklappe1", Move.Slide, X, 0.5f, R.Work, 3),
            new MoveSpec("Landelichtring", Move.Spin, Y, 45, R.Always, 1),
            new MoveSpec("Walze*", Move.Turn, Y, 180, R.Fill, 3, delay: 1),
            new MoveSpec("Saugarm", Move.Turn, Y, -90, R.Work, 3),
            new MoveSpec("Warnleuchte", Move.Spin, Y, 220, R.Work, 2),
            new MoveSpec("Antenne", Move.Spin, Y, 24, R.Power, 1),
            new MoveSpec("Antennenschuessel", Move.Turn, X, 14, R.Reach, 1)
        };

        /// <summary>Table of a kind, or null while its model has no movements of its own.</summary>
        public static MoveSpec[] Of(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Workshop: return Workshop;
                case BuildingKind.Hangar: return Hangar;
                case BuildingKind.Buffer: return Buffer;
                case BuildingKind.Survey: return Survey;
                case BuildingKind.Teleporter: return Teleporter;
                case BuildingKind.Depot: return Depot;
                case BuildingKind.Sorter: return Sorter;
                case BuildingKind.Merger: return Merger;
                case BuildingKind.DroneSender: return DroneSender;
                case BuildingKind.DroneReceiver: return DroneReceiver;
                case BuildingKind.PumpHub: return PumpHub;
                case BuildingKind.BallTank: return BallTank;
                case BuildingKind.ShorePump: return ShorePump;
                case BuildingKind.FloatPump: return FloatPump;
                case BuildingKind.SuctionTower: return SuctionTower;
                case BuildingKind.Silo: return Silo;
                case BuildingKind.GreatStore: return GreatStore;
                case BuildingKind.CargoDock: return CargoDock;
                case BuildingKind.CollectorStation: return CollectorStation;
                default: return null;
            }
        }
    }
}
