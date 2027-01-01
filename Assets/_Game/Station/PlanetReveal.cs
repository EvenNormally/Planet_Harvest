using PlanetHarvest.Audio;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The first look at the planet: as long as a player has not seen it, the cupola is shut while they are aboard. When they
    /// step in, its lamps go down, the shutters open on the dark side of the planet and the sun rises behind it
    /// (<see cref="PlanetRevealRules"/>). Every machine plays it for its own player: the sun and the shutters are only a
    /// picture, nothing is saved in the game or sent. That it was seen is a mark of the tutorial (per save slot; for a guest
    /// once for all expeditions). Walking away in the middle is allowed: then everything is as always at once.
    /// </summary>
    [DefaultExecutionOrder(-49)]
    public sealed class PlanetReveal : MonoBehaviour
    {
        private SpaceStationHub hub;
        private EarthMining crew;
        private UI.EarthHud hud;
        private bool rehearsal, skipped, measured;
        private int world = -1;
        private float goal;

        /// <summary>The cupola is shut and waits for its first visitor.</summary>
        public bool Waiting { get; private set; }
        /// <summary>The planet is being unveiled, or the sun still glides to its place.</summary>
        public bool Playing { get; private set; }
        /// <summary>Seconds since the first step into the cupola (while <see cref="Playing"/>).</summary>
        public float Elapsed { get; private set; }
        /// <summary>Angle of the sun by <see cref="WindowSunRules.Angle"/>: the real one, or the one of the show.</summary>
        public float SunAngle => Waiting ? PlanetRevealRules.NightAngle : Playing ? PlanetRevealRules.Sun(Elapsed, goal) : WindowSunRules.Angle(hub.Phase);

        public void Initialize(SpaceStationHub station) => hub = station;

        public void Bind(EarthMining owner)
        {
            crew = owner;
            hud = null;
        }

        /// <summary>The show moves the shutters: shut until somebody steps in, then open at least until the sun is up.</summary>
        public bool HoldsShutters => Waiting || (Playing && Elapsed < PlanetRevealRules.SunUp);

        /// <summary>Plays the first look once more at the next step into the cupola (tests, pictures, developers).</summary>
        public void Rehearse()
        {
            End();
            rehearsal = true;
            skipped = false;
        }

        /// <summary>Everything as always at once, for as long as this world is loaded.</summary>
        public void Skip()
        {
            End();
            rehearsal = false;
            skipped = true;
        }

        /// <summary>Test runs, trailers and measurements see the station as it always is, unless they ask for a rehearsal.</summary>
        private bool Automated => measured || Core.ExpeditionCrew.AutosaveSuspended;

        private UI.TutorialGuide Guide
        {
            get
            {
                if (!hud && crew) hud = crew.GetComponent<UI.EarthHud>();
                return hud ? hud.TutorialGuide : null;
            }
        }

        private void Update()
        {
            if (!hub || !crew) return;
            if (world != crew.WorldLoads)
            {
                // Another world: nothing goes on that began in the old one.
                End();
                world = crew.WorldLoads;
                skipped = false;
                measured = FindFirstObjectByType<Core.FrameBenchmark>();
            }
            bool aboard = crew.Location == CrewLocation.Station && !hub.Window.Withheld;
            bool inside = aboard && PlanetRevealRules.Inside(hub.ToLocal(crew.transform.position));
            if (Playing)
            {
                if (aboard) Play();
                else
                {
                    Note();
                    End();
                }
                return;
            }
            var guide = Guide;
            bool unseen = guide != null && guide.Ready && !guide.PlanetSeen;
            if (aboard && !skipped && (rehearsal || (unseen && !Automated)))
            {
                if (!Waiting)
                {
                    Waiting = true;
                    hub.SetShutters(0);
                    if (hub.Hologram) hub.Hologram.SetSize(0);
                }
                // The planet itself is baked in the first second aboard; nobody unveils an empty window.
                if (!inside || !hub.Window.Complete) return;
                Waiting = rehearsal = false;
                Playing = true;
                Elapsed = 0;
                goal = PlanetRevealRules.Goal(WindowSunRules.Angle(hub.Phase));
                return;
            }
            if (Waiting) End();
            if (inside && unseen) Note();
        }

        private void Play()
        {
            float before = Elapsed;
            Elapsed += Time.deltaTime;
            float real = WindowSunRules.Angle(hub.Phase);
            goal = Elapsed < PlanetRevealRules.SunUp ? PlanetRevealRules.Goal(real) : PlanetRevealRules.Follow(goal, real);
            if (Passed(PlanetRevealRules.ShuttersStart, before) && hub.HasShutters)
                CarriedSound.Play(SoundId.StationShutter, hub.ToWorld(hub.Layout.Windows[0].position));
            if (Passed(PlanetRevealRules.SunStart, before)) SoundBoard.Play(SoundId.PlanetReveal);
            if (Passed(PlanetRevealRules.SeenAfter, before)) Note();
            if (HoldsShutters) hub.SetShutters(PlanetRevealRules.Shutters(Elapsed, UI.UiMotion.Reduced));
            hub.RevealDim = PlanetRevealRules.Dim(Elapsed);
            if (hub.Hologram) hub.Hologram.SetSize(PlanetRevealRules.Hologram(Elapsed));
            if (Elapsed >= PlanetRevealRules.Settled) End();
        }

        private bool Passed(float moment, float before) => before < moment && Elapsed >= moment;

        private void Note() => Guide?.NotePlanet();

        /// <summary>The station as it always is.</summary>
        private void End()
        {
            if (!Waiting && !Playing) return;
            bool held = HoldsShutters;
            Waiting = Playing = false;
            Elapsed = 0;
            if (held) hub.RestShutters();
            hub.RevealDim = 0;
            if (hub.Hologram) hub.Hologram.SetSize(1);
        }
    }
}
