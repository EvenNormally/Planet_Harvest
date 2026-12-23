using PlanetHarvest.Art;
using UnityEngine;
using D = PlanetHarvest.Drones.DroneRig;

namespace PlanetHarvest.Drones
{
    /// <summary>
    /// Moving parts of the transport drone (TowDrone): rotors, ducts, landing legs, claw, winch, eye shutters, welding
    /// arm (ENTSCHEIDUNGEN.md #248). The mining fleet, the courier drones and the build drones of an assembly share it;
    /// each passes its own state. Part names and directions come from Tools/Blender/fahrzeuge/manifest/TowDrone.json.
    /// No allocation per step.
    /// </summary>
    public sealed class DroneRig
    {
        public const int Always = 0, Flying = 1, Speed = 2, Climb = 3, Loaded = 4, Docked = 5, Work = 6, Weld = 7, Count = 8;
        /// <summary>Ground speed of full <see cref="Speed"/> (m/s).</summary>
        public const float FullSpeed = 18;
        /// <summary>Climb rate of full <see cref="Climb"/> (m/s).</summary>
        public const float FullClimb = 4;
        /// <summary>A jump larger than this between two steps (teleport, pool reuse) resets the speed reading (m).</summary>
        private const float Jump = 8;

        private static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        private static readonly MoveSpec[] Table =
        {
            // Rotors (odd ones turn the other way), faster in flight and climb; ducts tilt into the flight.
            new MoveSpec("Rotor0", Move.Spin, Y, 360, D.Always), new MoveSpec("Rotor0", Move.Spin, Y, 1080, D.Flying),
            new MoveSpec("Rotor0", Move.Spin, Y, 360, D.Climb),
            new MoveSpec("Rotor1", Move.Spin, Y, -360, D.Always), new MoveSpec("Rotor1", Move.Spin, Y, -1080, D.Flying),
            new MoveSpec("Rotor1", Move.Spin, Y, -360, D.Climb),
            new MoveSpec("Rotor2", Move.Spin, Y, 360, D.Always), new MoveSpec("Rotor2", Move.Spin, Y, 1080, D.Flying),
            new MoveSpec("Rotor2", Move.Spin, Y, 360, D.Climb),
            new MoveSpec("Rotor3", Move.Spin, Y, -360, D.Always), new MoveSpec("Rotor3", Move.Spin, Y, -1080, D.Flying),
            new MoveSpec("Rotor3", Move.Spin, Y, -360, D.Climb),
            new MoveSpec("Gondel0", Move.Turn, X, 22, D.Speed, 2.5f),
            new MoveSpec("Gondel0", Move.Sway, X, 1.5f, D.Flying, 4, rate: 0.4f),
            new MoveSpec("Gondel1", Move.Turn, X, 22, D.Speed, 2.5f),
            new MoveSpec("Gondel1", Move.Sway, X, 1.5f, D.Flying, 4, rate: 0.4f, phase: 0.27f),
            new MoveSpec("Gondel2", Move.Turn, X, 22, D.Speed, 2.5f),
            new MoveSpec("Gondel2", Move.Sway, X, 1.5f, D.Flying, 4, rate: 0.4f, phase: 0.54f),
            new MoveSpec("Gondel3", Move.Turn, X, 22, D.Speed, 2.5f),
            new MoveSpec("Gondel3", Move.Sway, X, 1.5f, D.Flying, 4, rate: 0.4f, phase: 0.81f),
            // Landing legs fold out, extend and level their feet while docked (one ease for leg, telescope and foot).
            new MoveSpec("Landebein0", Move.Turn, new Vector3(0.7071f, 0, 0.7071f), 65, D.Docked, 3),
            new MoveSpec("Landebein1", Move.Turn, new Vector3(0.7071f, 0, -0.7071f), 65, D.Docked, 3),
            new MoveSpec("Landebein2", Move.Turn, new Vector3(-0.7071f, 0, 0.7071f), 65, D.Docked, 3),
            new MoveSpec("Landebein3", Move.Turn, new Vector3(-0.7071f, 0, -0.7071f), 65, D.Docked, 3),
            new MoveSpec("Teleskop0", Move.Slide, new Vector3(-0.7071f, 0, 0.7071f), 0.525f, D.Docked, 3),
            new MoveSpec("Teleskop1", Move.Slide, new Vector3(0.7071f, 0, 0.7071f), 0.525f, D.Docked, 3),
            new MoveSpec("Teleskop2", Move.Slide, new Vector3(-0.7071f, 0, -0.7071f), 0.525f, D.Docked, 3),
            new MoveSpec("Teleskop3", Move.Slide, new Vector3(0.7071f, 0, -0.7071f), 0.525f, D.Docked, 3),
            new MoveSpec("Landefuss0", Move.Turn, new Vector3(0.7071f, 0, 0.7071f), -65, D.Docked, 3),
            new MoveSpec("Landefuss1", Move.Turn, new Vector3(0.7071f, 0, -0.7071f), -65, D.Docked, 3),
            new MoveSpec("Landefuss2", Move.Turn, new Vector3(-0.7071f, 0, 0.7071f), -65, D.Docked, 3),
            new MoveSpec("Landefuss3", Move.Turn, new Vector3(-0.7071f, 0, -0.7071f), -65, D.Docked, 3),
            // Claw: fingers close round the cargo box, then their tips hook below it. Docked takes back what Work opens.
            new MoveSpec("Greifer0", Move.Turn, X, 16, D.Loaded, 3), new MoveSpec("Greifer0", Move.Turn, X, -5, D.Work),
            new MoveSpec("Greifer0", Move.Turn, X, 5, D.Docked),
            new MoveSpec("Greifer0", Move.Sway, X, 0.6f, D.Flying, 4, rate: 0.6f),
            new MoveSpec("Greifer1", Move.Turn, -Z, 16, D.Loaded, 3), new MoveSpec("Greifer1", Move.Turn, -Z, -5, D.Work),
            new MoveSpec("Greifer1", Move.Turn, -Z, 5, D.Docked),
            new MoveSpec("Greifer1", Move.Sway, -Z, 0.6f, D.Flying, 4, rate: 0.6f, phase: 0.25f),
            new MoveSpec("Greifer2", Move.Turn, -X, 16, D.Loaded, 3), new MoveSpec("Greifer2", Move.Turn, -X, -5, D.Work),
            new MoveSpec("Greifer2", Move.Turn, -X, 5, D.Docked),
            new MoveSpec("Greifer2", Move.Sway, -X, 0.6f, D.Flying, 4, rate: 0.6f, phase: 0.5f),
            new MoveSpec("Greifer3", Move.Turn, Z, 16, D.Loaded, 3), new MoveSpec("Greifer3", Move.Turn, Z, -5, D.Work),
            new MoveSpec("Greifer3", Move.Turn, Z, 5, D.Docked),
            new MoveSpec("Greifer3", Move.Sway, Z, 0.6f, D.Flying, 4, rate: 0.6f, phase: 0.75f),
            new MoveSpec("Greifkralle0", Move.Turn, X, 30, D.Loaded, 2.2f),
            new MoveSpec("Greifkralle1", Move.Turn, -Z, 30, D.Loaded, 2.2f),
            new MoveSpec("Greifkralle2", Move.Turn, -X, 30, D.Loaded, 2.2f),
            new MoveSpec("Greifkralle3", Move.Turn, Z, 30, D.Loaded, 2.2f),
            // Winch: a load reels the hook up into the shaft, Work pays it out, Docked takes that back so it stays above the pad.
            // Drum, cable and hook share one ease, otherwise the cable leaves the hook.
            new MoveSpec("Seiltrommel", Move.Turn, X, -879, D.Loaded, 2),
            new MoveSpec("Seiltrommel", Move.Turn, X, 172, D.Work, 2),
            new MoveSpec("Seiltrommel", Move.Turn, X, -172, D.Docked, 2),
            new MoveSpec("Pendel", Move.Sway, X, 4, D.Flying, 4, rate: 0.35f),
            new MoveSpec("Pendel", Move.Sway, X, -3, D.Loaded, 4, rate: 0.35f),
            new MoveSpec("Pendel", Move.Sway, Z, 2.5f, D.Flying, 4, rate: 0.27f),
            new MoveSpec("Pendel", Move.Sway, Z, -2, D.Loaded, 4, rate: 0.27f),
            new MoveSpec("Seil", Move.Swell, Y, -0.889f, D.Loaded, 2), new MoveSpec("Seil", Move.Swell, Y, 0.174f, D.Work, 2),
            new MoveSpec("Seil", Move.Swell, Y, -0.174f, D.Docked, 2),
            new MoveSpec("Haken", Move.Slide, Y, 0.92f, D.Loaded, 2), new MoveSpec("Haken", Move.Slide, Y, -0.18f, D.Work, 2),
            new MoveSpec("Haken", Move.Slide, Y, 0.18f, D.Docked, 2),
            // Head looks round slowly, its eye down at the work; the lids close to a slit while docked and open wide while working.
            new MoveSpec("Sensorkopf", Move.Sway, Y, 28, D.Always, 4, rate: 0.12f),
            new MoveSpec("Sensorkopf", Move.Sway, Y, -20, D.Speed, 4, rate: 0.12f),
            new MoveSpec("Sensorkopf", Move.Sway, Y, -22, D.Work, 4, rate: 0.12f),
            new MoveSpec("Sensorkopf", Move.Turn, Y, 14, D.Work),
            new MoveSpec("Sensorauge", Move.Turn, X, 40, D.Work, 3), new MoveSpec("Sensorauge", Move.Turn, X, 14, D.Loaded),
            new MoveSpec("Sensorauge", Move.Turn, X, -4, D.Docked, 3),
            new MoveSpec("Sensorauge", Move.Sway, X, 4, D.Always, 4, rate: 0.19f),
            new MoveSpec("Blende0", Move.Turn, X, 45, D.Docked, 5), new MoveSpec("Blende0", Move.Turn, X, -16, D.Work),
            new MoveSpec("Blende1", Move.Turn, X, -45, D.Docked, 5), new MoveSpec("Blende1", Move.Turn, X, 16, D.Work),
            // Welding arm: folded unless the drone welds; the flame comes out of the nozzle and flickers (one ease for all its rows).
            new MoveSpec("Werkarm", Move.Turn, X, 30, D.Weld, 3),
            new MoveSpec("Werkunterarm", Move.Turn, X, -128, D.Weld, 2.5f),
            new MoveSpec("Schweissflamme", Move.Slide, new Vector3(0, -0.3746f, -0.9272f), 0.06f, D.Weld, 3),
            new MoveSpec("Schweissflamme", Move.Swell, new Vector3(0, -0.3746f, -0.9272f), 0.5f, D.Weld, 3),
            new MoveSpec("Schweissflamme", Move.Pulse, new Vector3(0, -0.3746f, -0.9272f), 0.22f, D.Weld, 3, rate: 9),
            new MoveSpec("Schweissflamme", Move.Pulse, new Vector3(0, -0.3746f, -0.9272f), 0.14f, D.Weld, 3, rate: 14.3f),
            // Cooling flaps, beacon, fan and aerial.
            new MoveSpec("Kuehlklappe_R", Move.Turn, Y, -16, D.Loaded), new MoveSpec("Kuehlklappe_R", Move.Turn, Y, -14, D.Work),
            new MoveSpec("Kuehlklappe_R", Move.Turn, Y, -10, D.Speed),
            new MoveSpec("Kuehlklappe_R", Move.Sway, Y, -1.5f, D.Speed, 4, rate: 3),
            new MoveSpec("Kuehlklappe_L", Move.Turn, Y, 16, D.Loaded), new MoveSpec("Kuehlklappe_L", Move.Turn, Y, 14, D.Work),
            new MoveSpec("Kuehlklappe_L", Move.Turn, Y, 10, D.Speed),
            new MoveSpec("Kuehlklappe_L", Move.Sway, Y, 1.5f, D.Speed, 4, rate: 3),
            new MoveSpec("Rundumlicht", Move.Spin, Y, 270, D.Flying), new MoveSpec("Rundumlicht", Move.Spin, Y, 270, D.Docked),
            new MoveSpec("Rundumlicht", Move.Spin, Y, 180, D.Loaded),
            new MoveSpec("Luefter0", Move.Spin, Z, 240, D.Always), new MoveSpec("Luefter0", Move.Spin, Z, 540, D.Loaded),
            new MoveSpec("Luefter0", Move.Spin, Z, 540, D.Work),
            new MoveSpec("Antenne0", Move.Turn, X, -13, D.Speed),
            new MoveSpec("Antenne0", Move.Sway, X, 3, D.Flying, 4, rate: 1.7f)
        };

        private readonly PartMotion motion;
        private readonly float[] signals = new float[Count];
        private Vector3 last;
        private bool placed;

        private DroneRig(PartMotion motion)
        {
            this.motion = motion;
            signals[Always] = 1;
        }

        /// <summary>Parts moved by the rig (tests).</summary>
        public int Parts => motion.Parts;

        /// <summary>Last signal values (tests).</summary>
        public float Signal(int index) => (uint)index < Count ? signals[index] : 0;

        /// <summary>The rig of a drone model, or null when the model has none of the parts (primitive fallback).</summary>
        public static DroneRig Create(Transform model)
        {
            if (!model) return null;
            var motion = new PartMotion(model, Table);
            return motion.Parts > 0 ? new DroneRig(motion) : null;
        }

        /// <summary>
        /// Moves the parts on. <paramref name="position"/> and <paramref name="up"/> are world values of the drone
        /// (speed and climb are read from the movement since the last step). <paramref name="working"/> moves winch, claw and
        /// eye; only <paramref name="welding"/> swings the welding arm out and lights its flame.
        /// </summary>
        public void Step(float seconds, Vector3 position, Vector3 up, bool flying, bool loaded, bool docked, bool working,
            bool welding = false)
        {
            if (!(seconds > 0)) return;
            float speed = 0, climb = 0;
            if (placed)
            {
                Vector3 moved = position - last;
                if (moved.sqrMagnitude < Jump * Jump)
                {
                    float rise = Vector3.Dot(moved, up);
                    speed = (moved - up * rise).magnitude / seconds / FullSpeed;
                    climb = rise / seconds / FullClimb;
                }
            }
            last = position;
            placed = true;
            signals[Flying] = flying ? 1 : 0;
            signals[Speed] = flying ? Mathf.Clamp01(speed) : 0;
            signals[Climb] = flying ? Mathf.Clamp01(climb) : 0;
            signals[Loaded] = loaded ? 1 : 0;
            signals[Docked] = docked ? 1 : 0;
            signals[Work] = working ? 1 : 0;
            signals[Weld] = welding ? 1 : 0;
            motion.Step(seconds, signals);
        }

        /// <summary>The drone was hidden or reused: the next step does not read a speed from the jump.</summary>
        public void Reset() => placed = false;
    }
}
