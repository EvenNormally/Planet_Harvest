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
        public const int Always = 0, Flying = 1, Speed = 2, Climb = 3, Loaded = 4, Docked = 5, Work = 6, Count = 7;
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
            new MoveSpec("Gondel*", Move.Turn, X, 20, D.Speed), new MoveSpec("Gondel*", Move.Sway, X, 2, D.Flying),
            // Landing legs fold out, extend and level their feet while docked.
            new MoveSpec("Landebein0", Move.Turn, new Vector3(.6905f, 0, .7234f), 65, D.Docked),
            new MoveSpec("Landebein1", Move.Turn, new Vector3(.6905f, 0, -.7234f), 65, D.Docked),
            new MoveSpec("Landebein2", Move.Turn, new Vector3(-.6905f, 0, .7234f), 65, D.Docked),
            new MoveSpec("Landebein3", Move.Turn, new Vector3(-.6905f, 0, -.7234f), 65, D.Docked),
            new MoveSpec("Teleskop0", Move.Slide, new Vector3(-.7234f, 0, .6905f), .5f, D.Docked),
            new MoveSpec("Teleskop1", Move.Slide, new Vector3(.7234f, 0, .6905f), .5f, D.Docked),
            new MoveSpec("Teleskop2", Move.Slide, new Vector3(-.7234f, 0, -.6905f), .5f, D.Docked),
            new MoveSpec("Teleskop3", Move.Slide, new Vector3(.7234f, 0, -.6905f), .5f, D.Docked),
            new MoveSpec("Landefuss0", Move.Turn, new Vector3(.6905f, 0, .7234f), -65, D.Docked),
            new MoveSpec("Landefuss1", Move.Turn, new Vector3(.6905f, 0, -.7234f), -65, D.Docked),
            new MoveSpec("Landefuss2", Move.Turn, new Vector3(-.6905f, 0, .7234f), -65, D.Docked),
            new MoveSpec("Landefuss3", Move.Turn, new Vector3(-.6905f, 0, -.7234f), -65, D.Docked),
            // Claw fingers close round a load, open while working and swing a little in flight.
            new MoveSpec("Greifer0", Move.Turn, X, 12, D.Loaded), new MoveSpec("Greifer0", Move.Turn, X, -8, D.Work),
            new MoveSpec("Greifer0", Move.Sway, X, 1.5f, D.Flying),
            new MoveSpec("Greifer1", Move.Turn, -Z, 12, D.Loaded), new MoveSpec("Greifer1", Move.Turn, -Z, -8, D.Work),
            new MoveSpec("Greifer1", Move.Sway, -Z, 1.5f, D.Flying),
            new MoveSpec("Greifer2", Move.Turn, -X, 12, D.Loaded), new MoveSpec("Greifer2", Move.Turn, -X, -8, D.Work),
            new MoveSpec("Greifer2", Move.Sway, -X, 1.5f, D.Flying),
            new MoveSpec("Greifer3", Move.Turn, Z, 12, D.Loaded), new MoveSpec("Greifer3", Move.Turn, Z, -8, D.Work),
            new MoveSpec("Greifer3", Move.Sway, Z, 1.5f, D.Flying),
            // Winch: the hook is reeled in under a load and lowered while working.
            new MoveSpec("Seiltrommel", Move.Turn, X, -1150, D.Loaded), new MoveSpec("Seiltrommel", Move.Turn, X, 390, D.Work),
            new MoveSpec("Pendel", Move.Sway, X, 4, D.Flying), new MoveSpec("Pendel", Move.Sway, X, -3, D.Speed),
            new MoveSpec("Seil", Move.Swell, Y, -.964f, D.Loaded), new MoveSpec("Seil", Move.Swell, Y, .326f, D.Work),
            new MoveSpec("Haken", Move.Slide, Y, .74f, D.Loaded), new MoveSpec("Haken", Move.Slide, Y, -.25f, D.Work),
            new MoveSpec("Haken", Move.Bob, Y, .015f, D.Flying),
            // Eye looks around slowly; its shutters close while docked and open wide while working.
            new MoveSpec("Sensorkopf", Move.Sway, Y, 30, D.Always, rate: .15f), new MoveSpec("Sensorkopf", Move.Sway, Y, -22, D.Speed),
            new MoveSpec("Blende0", Move.Turn, X, 45, D.Docked), new MoveSpec("Blende0", Move.Turn, X, -18, D.Work),
            new MoveSpec("Blende1", Move.Turn, X, -45, D.Docked), new MoveSpec("Blende1", Move.Turn, X, 18, D.Work),
            new MoveSpec("Werkarm", Move.Turn, X, 50, D.Work), new MoveSpec("Schweissflamme", Move.Slide, Z, .024f, D.Work),
            new MoveSpec("Schweissflamme", Move.Swell, Z, .6f, D.Work),
            new MoveSpec("Kuehlklappe_R", Move.Turn, Y, -24, D.Speed), new MoveSpec("Kuehlklappe_R", Move.Turn, Y, -18, D.Work),
            new MoveSpec("Kuehlklappe_L", Move.Turn, Y, 24, D.Speed), new MoveSpec("Kuehlklappe_L", Move.Turn, Y, 18, D.Work),
            new MoveSpec("Rundumlicht", Move.Spin, Y, 360, D.Flying), new MoveSpec("Rundumlicht", Move.Spin, Y, 360, D.Docked),
            new MoveSpec("Antenne0", Move.Turn, X, -14, D.Speed), new MoveSpec("Antenne0", Move.Sway, X, 3, D.Flying)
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
        /// (speed and climb are read from the movement since the last step).
        /// </summary>
        public void Step(float seconds, Vector3 position, Vector3 up, bool flying, bool loaded, bool docked, bool working)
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
            motion.Step(seconds, signals);
        }

        /// <summary>The drone was hidden or reused: the next step does not read a speed from the jump.</summary>
        public void Reset() => placed = false;
    }
}
