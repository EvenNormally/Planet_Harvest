using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>The sounds of one vehicle type's engine and how it behaves (<see cref="EngineTone.Of"/>).</summary>
    public readonly struct EngineVoice
    {
        public readonly SoundId Start, Stop, Idle, Run;
        /// <summary>
        /// Layer on top: thrust of the bike and the hauler while they boost, the running tool of the borer and the bucket
        /// wheel, the charge of the crawler. <see cref="Slew"/>: the boom of the bucket wheel turning. None without one.
        /// </summary>
        public readonly SoundId Tool, Slew;
        /// <summary>Metres up to which it is heard (decides who gets one of the few voices).</summary>
        public readonly float Reach;
        /// <summary>Seconds after the start at which the idle takes over, and how long the start fades out under it.</summary>
        public readonly float WakeAt, WakeFade;
        /// <summary>Inertia: seconds the engine takes to follow when it speeds up and when it lets go.</summary>
        public readonly float Rise, Fall;
        /// <summary>Share of the idle left under the full run layer, and how far its pitch may leave 1 in both directions.</summary>
        public readonly float IdleUnder, IdleSpan;
        /// <summary>Idle and run are voices of one chord (alien vehicles): both always take the same pitch.</summary>
        public readonly bool OneChord;
        /// <summary>Mining vehicle: strains when it digs and climbs; a turn on the spot moves its tracks or legs.</summary>
        public readonly bool Heavy;

        public EngineVoice(SoundId start, SoundId stop, SoundId idle, SoundId run, SoundId tool, SoundId slew, float reach,
            float wakeAt, float wakeFade, float rise, float fall, float idleUnder, float idleSpan, bool oneChord, bool heavy)
        {
            Start = start; Stop = stop; Idle = idle; Run = run; Tool = tool; Slew = slew; Reach = reach;
            WakeAt = wakeAt; WakeFade = wakeFade; Rise = rise; Fall = fall; IdleUnder = idleUnder; IdleSpan = idleSpan; OneChord = oneChord; Heavy = heavy;
        }

        /// <summary>The loop of a layer (<see cref="EngineTone.Idle"/> …).</summary>
        public SoundId Layer(int layer) => layer switch
        {
            EngineTone.Idle => Idle,
            EngineTone.Run => Run,
            EngineTone.Tool => Tool,
            _ => Slew
        };
    }

    /// <summary>What a vehicle does this frame, read from the signals of its rig (shares 0 … 1 unless noted).</summary>
    public struct EngineInput
    {
        /// <summary>Speed as a share of the type's cruise, boost beyond it, throttle, turning (−1 … 1), rising or sinking (−1 … 1).</summary>
        public float Speed, Boost, Throttle, Steer, Climb;
        /// <summary>Sine of the slope it drives up (negative downhill), share of the hold in use.</summary>
        public float Slope, Load;
        /// <summary>The tool runs, takes ground away, cannot cut.</summary>
        public bool Digging, Cutting, Stalled;
        /// <summary>Share of the boom's full slewing rate, share of a charging pulse.</summary>
        public float Slew, Charge;
    }

    /// <summary>One engine from frame to frame and, after <see cref="EngineTone.Step"/>, level and pitch of its layers.</summary>
    public struct EngineState
    {
        /// <summary>Seconds since the engine came on.</summary>
        public float Since;
        /// <summary>How fast it turns (0 idle … 1 top), eased by its inertia.</summary>
        public float Rev;
        internal float Boost, Work, Cut, Strain, Slew, Throttle;
        internal float IdleLevel, IdlePitch, RunLevel, RunPitch, ToolLevel, ToolPitch, SlewLevel, SlewPitch;

        public float Level(int layer) => layer switch
        {
            EngineTone.Idle => IdleLevel,
            EngineTone.Run => RunLevel,
            EngineTone.Tool => ToolLevel,
            _ => SlewLevel
        };

        public float Pitch(int layer) => layer switch
        {
            EngineTone.Idle => IdlePitch,
            EngineTone.Run => RunPitch,
            EngineTone.Tool => ToolPitch,
            _ => SlewPitch
        };
    }

    /// <summary>
    /// How an engine sounds (pure): up to four layers whose level and pitch follow speed, boost, load and tool of the
    /// vehicle with the inertia of a machine. The idle always runs, the run layer comes in with speed and climbs from
    /// <see cref="CrawlPitch"/> to <see cref="TopPitch"/>; digging, climbing and a full hold drag the pitch down a little.
    /// </summary>
    public static class EngineTone
    {
        public const int Idle = 0, Run = 1, Tool = 2, Slew = 3, Layers = 4;

        /// <summary>Pitch of the run layer when crawling and at the vehicle's own top speed.</summary>
        public const float CrawlPitch = .7f, TopPitch = 1.6f;
        /// <summary>Highest pitch of both layers of an engine that sings one chord.</summary>
        public const float ChordTop = 1.4f;
        /// <summary>Share of the pitch range that only the boost reaches.</summary>
        public const float BoostShare = .35f;
        /// <summary>Speed (share of the top) from which the run layer is all there.</summary>
        public const float RunFull = .35f;
        /// <summary>Pitch lost at full tool, straight uphill, with a full hold, with a tool that cannot cut, and in all.</summary>
        public const float DigSag = .06f, SlopeSag = .16f, LoadSag = .04f, StallSag = .08f, MostSag = .15f;
        /// <summary>How fast the engine of a mining vehicle at least turns while its tool runs, however slowly it creeps.</summary>
        public const float WorkDemand = .35f;
        /// <summary>Level of a digging tool that turns without cutting.</summary>
        public const float FreeTool = .45f;
        /// <summary>
        /// Pitch at which the buckets of the digging loop strike as often as those of the shown wheel: twelve on a wheel
        /// that turns at <see cref="BucketWheelRig.SpinDegreesPerSecond"/>, against 1.25 a second in the sound.
        /// </summary>
        public const float BucketBeat = 12 * BucketWheelRig.SpinDegreesPerSecond / 360 / 1.25f;
        /// <summary>Range of the pitch of a digging tool.</summary>
        public const float ToolLow = .8f, ToolHigh = 1.2f;
        /// <summary>Seconds a boost needs to come and to go.</summary>
        public const float BoostRise = .25f, BoostFall = .3f;
        /// <summary>Pitch of the crawler's charge when it begins and when it is full.</summary>
        public const float ChargeLow = .8f, ChargeHigh = 1.6f;
        /// <summary>An engine that ran before anyone listened (load, join) counts as this old.</summary>
        public const float LongAgo = 60;

        private static readonly EngineVoice[] Voices =
        {
            new EngineVoice(SoundId.BikeStart, SoundId.BikeStop, SoundId.BikeIdle, SoundId.BikeRun, SoundId.BikeBoost, SoundId.None,
                120, 1, .38f, .3f, .4f, .5f, .1f, false, false),
            new EngineVoice(SoundId.HaulerStart, SoundId.HaulerStop, SoundId.HaulerIdle, SoundId.HaulerRun, SoundId.HaulerBoost, SoundId.None,
                120, 1.2f, .38f, .5f, .6f, .5f, .1f, false, false),
            // Idle and run are the same diesel at two speeds: the slow one leaves almost entirely, or both would beat.
            new EngineVoice(SoundId.DrillStart, SoundId.DrillStop, SoundId.DrillIdle, SoundId.DrillRun, SoundId.DrillAuger, SoundId.None,
                200, 1.8f, .5f, .5f, .6f, .25f, .1f, false, true),
            new EngineVoice(SoundId.WheelStart, SoundId.WheelStop, SoundId.WheelIdle, SoundId.WheelRun, SoundId.WheelDig, SoundId.WheelSlew,
                200, 1.8f, .5f, .6f, .6f, .6f, .05f, false, true),
            new EngineVoice(SoundId.CollectorStart, SoundId.CollectorStop, SoundId.CollectorIdle, SoundId.CollectorRun, SoundId.None, SoundId.None,
                120, 1, .38f, .4f, .5f, .5f, .4f, true, false),
            // The alien idles are made for a narrow band of pitch; with the run layer they climb further, but nearly unheard.
            new EngineVoice(SoundId.CrawlerStart, SoundId.CrawlerStop, SoundId.CrawlerIdle, SoundId.CrawlerRun, SoundId.CrawlerCharge, SoundId.None,
                150, 1.1f, .4f, .4f, .5f, .25f, .4f, true, true),
            new EngineVoice(SoundId.LeviathanStart, SoundId.LeviathanStop, SoundId.LeviathanIdle, SoundId.LeviathanSwim, SoundId.None, SoundId.None,
                300, 1.8f, .5f, .6f, .6f, .25f, .4f, true, true)
        };

        /// <summary>The engine of a type.</summary>
        public static EngineVoice Of(VehicleKind kind) => (uint)kind < (uint)Voices.Length ? Voices[(int)kind] : default;

        /// <summary>The engine comes on. <paramref name="running"/>: it already ran, there is no start to wait for.</summary>
        public static void Begin(ref EngineState state, bool running)
        {
            state = default;
            state.IdlePitch = state.RunPitch = state.ToolPitch = state.SlewPitch = 1;
            if (running) state.Since = LongAgo;
        }

        /// <summary>How hard the engine is asked to turn (0 … 1).</summary>
        public static float Demand(in EngineVoice voice, in EngineInput input)
        {
            float speed = Mathf.Clamp01(input.Speed);
            if (!voice.Heavy) return speed * (1 - BoostShare) + Mathf.Clamp01(input.Boost) * BoostShare;
            // Tracks and legs also work when the machine turns on the spot, a swimmer when it rises, and a tool wants power.
            float other = Mathf.Max(Mathf.Clamp01(Mathf.Abs(input.Steer)) * .8f, Mathf.Clamp01(Mathf.Abs(input.Climb)) * .5f);
            return Mathf.Max(speed, input.Digging ? Mathf.Max(other, WorkDemand) : other);
        }

        /// <summary>One frame of a running engine.</summary>
        public static void Step(in EngineVoice voice, in EngineInput input, ref EngineState state, float seconds)
        {
            if (!(seconds > 0)) return;
            state.Since += seconds;
            float demand = Demand(voice, input);
            state.Rev = Follow(state.Rev, demand, demand > state.Rev ? voice.Rise : voice.Fall, seconds);
            state.Throttle = Follow(state.Throttle, Mathf.Clamp01(input.Throttle), .15f, seconds);
            state.Work = Follow(state.Work, input.Digging ? 1 : 0, .35f, seconds);
            state.Cut = Follow(state.Cut, input.Cutting ? 1 : 0, .2f, seconds);
            float strain = LoadSag * Mathf.Clamp01(input.Load);
            if (voice.Heavy)
                strain += DigSag * state.Work * state.Cut + SlopeSag * Mathf.Clamp01(input.Slope) * Mathf.Clamp01(demand * 2)
                    + (input.Stalled ? StallSag : 0);
            state.Strain = Follow(state.Strain, Mathf.Min(strain, MostSag), .3f, seconds);

            float rev = state.Rev, drag = 1 - state.Strain;
            float run = Smooth(rev / RunFull) * (.65f + .35f * rev) + .1f * state.Throttle * Smooth(rev / .1f);
            // Nothing drives off before the engine has caught.
            float awake = Mathf.Clamp01((state.Since - voice.WakeAt) / Mathf.Max(.01f, voice.WakeFade));
            float caught = Mathf.Clamp01((state.Since - voice.WakeAt * .5f) / Mathf.Max(.01f, voice.WakeFade));
            state.RunLevel = Mathf.Clamp01(run) * caught;
            state.IdleLevel = Mathf.Lerp(1, voice.IdleUnder, Mathf.Clamp01(run)) * awake;
            if (voice.OneChord)
            {
                state.IdlePitch = state.RunPitch = Mathf.Lerp(1, ChordTop, rev) * drag;
                // The bright layer would stand out at top speed.
                state.RunLevel *= 1 - .2f * rev;
            }
            else
            {
                state.RunPitch = Mathf.Lerp(CrawlPitch, TopPitch, rev) * drag;
                float idle = (1 + voice.IdleSpan * rev + .06f * state.Work) * drag;
                state.IdlePitch = Mathf.Clamp(idle, 1 - voice.IdleSpan, 1 + voice.IdleSpan);
            }
            Tools(voice, input, ref state, seconds);
        }

        private static void Tools(in EngineVoice voice, in EngineInput input, ref EngineState state, float seconds)
        {
            state.Slew = Follow(state.Slew, Mathf.Clamp01(Mathf.Abs(input.Slew)), .15f, seconds);
            state.SlewLevel = voice.Slew == SoundId.None ? 0 : Gate(Mathf.Clamp01(state.Slew * 2));
            state.SlewPitch = Mathf.Lerp(.8f, 1.15f, state.Slew);
            switch (voice.Tool)
            {
                case SoundId.None:
                    state.ToolLevel = 0;
                    break;
                case SoundId.BikeBoost:
                case SoundId.HaulerBoost:
                    float wanted = Mathf.Clamp01(input.Boost);
                    state.Boost = Mathf.MoveTowards(state.Boost, wanted, seconds / (wanted > state.Boost ? BoostRise : BoostFall));
                    state.ToolLevel = Gate(state.Boost);
                    state.ToolPitch = Mathf.Lerp(.85f, 1.15f, state.Boost);
                    break;
                case SoundId.CrawlerCharge:
                    float charge = Mathf.Clamp01(input.Charge);
                    state.ToolLevel = charge > 0 ? Mathf.Lerp(.45f, 1, charge) : 0;
                    // Let go, it breaks off where it was instead of sliding down.
                    if (charge > 0) state.ToolPitch = Mathf.Lerp(ChargeLow, ChargeHigh, charge);
                    break;
                default:
                    // A digging tool: spins up, runs free faster and quieter, labours in the rock.
                    state.ToolLevel = Gate(state.Work * Mathf.Lerp(FreeTool, 1, state.Cut));
                    float free = voice.Tool == SoundId.WheelDig ? BucketBeat
                        : Mathf.Lerp(1.12f, 1.04f, state.Cut) * (1 - state.Strain);
                    state.ToolPitch = Mathf.Clamp(Mathf.Lerp(ToolLow, free, state.Work), ToolLow, ToolHigh);
                    break;
            }
        }

        /// <summary>Eases towards a value with a time constant, the same at every frame rate.</summary>
        public static float Follow(float value, float target, float time, float seconds) =>
            time > 0 ? value + (target - value) * (1 - Mathf.Exp(-seconds / time)) : target;

        /// <summary>The last remains of an easing are silence: the loop gives its source back.</summary>
        private static float Gate(float level) => level < .02f ? 0 : level;

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        /// <summary>
        /// Where a vehicle of <paramref name="half"/> its length is heard from an ear: the nearest point of its axis, so one
        /// stands beside a sixty metre body and not beside its middle.
        /// </summary>
        public static Vector3 Nearest(Vector3 centre, Vector3 forward, float half, Vector3 ear) =>
            centre + forward * Mathf.Clamp(Vector3.Dot(ear - centre, forward), -half, half);

        /// <summary>A place no farther from the ear than <paramref name="most"/>, in the same direction (the vehicle one rides).</summary>
        public static Vector3 Within(Vector3 place, Vector3 ear, float most)
        {
            Vector3 way = place - ear;
            float far = way.magnitude;
            return far > most ? ear + way * (most / far) : place;
        }
    }
}
