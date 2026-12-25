using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The vehicles: engines in layers from speed, throttle and load, their tools, suspension and assembly.
    /// Added to the player by <see cref="ExpeditionAudio"/>, which calls <see cref="Initialize"/> once.
    /// <para>Reads only what every machine shows anyway (rig signals, driver, hold, order), so host and guests hear the
    /// same. Engines sound as <see cref="EngineTone"/> says; the nearest two vehicles that run have loops, single sounds
    /// come from all of them.</para>
    /// </summary>
    public sealed class VehicleSound : MonoBehaviour
    {
        /// <summary>Vehicles whose engines are heard at once.</summary>
        public const int Engines = 2;
        /// <summary>
        /// The rider hears the own machine from the seat: its sounds come from its direction, but from no farther than this
        /// (m). The camera of a heavy machine stands up to seventy metres behind it.
        /// </summary>
        private const float SeatDistance = 3.5f, ReachDistance = 6;
        /// <summary>Seconds a loop takes to follow, to go with a stopped engine and to go out of hearing.</summary>
        private const float FollowFade = .1f, StopFade = .06f, LeaveFade = .25f;
        /// <summary>The body settles this long under a new rider before its knocks count (s).</summary>
        private const float Settle = .6f;
        /// <summary>Speed of a called collector's engine (share), which flies by a curve and not by its rig.</summary>
        private const float CallSpeed = .7f;
        /// <summary>Shortest times between two stalls, bites and swallows, and from a bite to the swallow after it (s).</summary>
        private const float StallGap = 1.2f, BiteGap = .9f, SwallowGap = 3.5f, SwallowAfter = .7f;
        /// <summary>Claws that come down together are heard one after the other (s).</summary>
        private const float StepSpread = .07f;
        /// <summary>Shortest time between two crushed plants (s), and how many at once sound in full.</summary>
        private const float CrushGap = .3f, CrushFull = 6;
        /// <summary>Metres up to which an assembly is followed.</summary>
        private const float AssemblyReach = 90;

        /// <summary>What was heard of one vehicle so far.</summary>
        private sealed class Heard
        {
            public EngineState Engine;
            public bool On, Mine, Owned, Ordered, Armed, Gulped, Building;
            public Vector3 Place, Front;
            public readonly ThumpWatch Thump = new ThumpWatch();
            public FallWatch Fall;
            public ImpactWatch Impact;
            public FullWatch Full;
            public RateWatch Crane, Turn;
            public int Steps, Taps, Stalls, Bumps, Bites, ArmMoves;
            public float NextTap, NextStall, NextBite, NextSwallow, SwallowAt, QuietUntil, Charge, Discharge;
        }

        private EarthMining miner;
        private Heard[] vehicles;
        private VoiceRanks ranks;
        private SoundLoop[] layers;
        private readonly int[] voiceOf = new int[Engines];
        private SoundLoop unload, crane, weld, turntable;
        private readonly float[] travel = new float[Suspension.MaxStations];
        private VehicleBay seenBay;
        private int seenLoads, crushedSeen, crushedNow;
        private float nextCrush;

        public void Initialize(EarthMining owner)
        {
            miner = owner;
            vehicles = new Heard[VehicleBay.Count];
            for (int i = 0; i < vehicles.Length; i++) vehicles[i] = new Heard();
            ranks = new VoiceRanks(Engines);
            layers = new SoundLoop[Engines * EngineTone.Layers];
            for (int i = 0; i < layers.Length; i++) layers[i] = new SoundLoop(SoundId.None, FollowFade);
            for (int i = 0; i < voiceOf.Length; i++) voiceOf[i] = -1;
            unload = new SoundLoop(SoundId.VehicleUnloadLoop, .3f);
            crane = new SoundLoop(SoundId.CraneLoop, .2f);
            weld = new SoundLoop(SoundId.WeldLoop, .08f);
            turntable = new SoundLoop(SoundId.TurntableLoop, .2f);
        }

        private void OnDisable()
        {
            if (layers == null) return;
            for (int i = 0; i < layers.Length; i++) layers[i].Cut();
            unload.Cut();
            crane.Cut();
            weld.Cut();
            turntable.Cut();
        }

        private void Update()
        {
            float seconds = Time.deltaTime;
            var bay = miner ? miner.Vehicles : null;
            if (vehicles == null || !bay || seconds <= 0) return;
            // After a load or a join everything is as it is: what runs already runs, nothing has just happened.
            bool fresh = seenBay != bay || seenLoads != bay.Loads;
            seenBay = bay;
            seenLoads = bay.Loads;
            Vector3 ear = SoundBoard.EarPosition(transform.position);

            ranks.Begin();
            float unloading = 0;
            Vector3 unloadPlace = default;
            for (int i = 0; i < vehicles.Length; i++)
            {
                var kind = (VehicleKind)i;
                var heard = vehicles[i];
                Deliver(bay, kind, heard, fresh);
                if (!heard.Owned)
                {
                    heard.On = false;
                    heard.Full.Reset();
                    continue;
                }
                Locate(bay, kind, heard, ear);
                Engine(bay, kind, heard, fresh, ear, seconds);
                Knocks(bay, kind, heard, fresh, seconds);
                Tools(bay, kind, heard, fresh);
                var hold = bay.Cargo(kind);
                bool eats = kind == VehicleKind.Leviathan;
                if (hold == null || eats || fresh) heard.Full.Reset();
                if (hold != null && !eats && hold.Capacity > 0 &&
                    heard.Full.Step(hold.Free < HarvestInventory.CubicMetre, (float)((double)hold.Amount / hold.Capacity), seconds))
                    SoundBoard.PlayAt(SoundId.VehicleFull, heard.Place);
                var rig = bay.Rig(kind);
                if (eats || rig == null || rig.Signal(VehicleRig.Unload) <= 0) continue;
                float near = SoundRules.Rolloff(Vector3.Distance(ear, heard.Place), EngineTone.Of(kind).Reach);
                if (near <= unloading) continue;
                unloading = near;
                unloadPlace = heard.Place;
            }
            ranks.End();
            Drive();
            if (unloading > 0) unload.SetAt(unloadPlace, 1);
            else unload.Stop();
            Plants(bay, fresh);
            Assembly(bay, fresh, ear, seconds);
        }

        /// <summary>Notes who has a body, and sounds when an order has just become a vehicle.</summary>
        private static void Deliver(VehicleBay bay, VehicleKind kind, Heard heard, bool fresh)
        {
            var body = bay.Body(kind);
            bool owned = bay.Owned(kind) && body;
            if (owned && !heard.Owned && heard.Ordered && !fresh) SoundBoard.PlayAt(SoundId.VehicleDelivered, body.position);
            heard.Owned = owned;
            heard.Ordered = !owned && (bay.OrderOpen(kind) || (heard.Ordered && bay.Owned(kind)));
        }

        /// <summary>Where the vehicle and its tool are heard from.</summary>
        private void Locate(VehicleBay bay, VehicleKind kind, Heard heard, Vector3 ear)
        {
            var body = bay.Body(kind);
            var size = VehicleBay.Spec(kind).Size;
            Vector3 up = body.up, forward = body.forward, middle = body.position + up * (size.y * .4f);
            heard.Mine = bay.Rider(kind) >= 0 && bay.Rider(kind) == miner.RiderId;
            // The wheel digs at the end of its slewed boom, the others with their nose.
            Vector3 front = kind == VehicleKind.BucketWheel
                ? middle + Quaternion.AngleAxis(bay.Slew(kind), up) * forward * VehicleUpgrades.ExcavatorBoom
                : middle + forward * (size.z * .5f);
            Vector3 place = EngineTone.Nearest(middle, forward, size.z * .35f, ear);
            heard.Place = heard.Mine ? EngineTone.Within(place, ear, SeatDistance) : place;
            heard.Front = heard.Mine ? EngineTone.Within(front, ear, ReachDistance) : front;
        }

        // ------------------------------------------------------------------ engine

        private void Engine(VehicleBay bay, VehicleKind kind, Heard heard, bool fresh, Vector3 ear, float seconds)
        {
            var voice = EngineTone.Of(kind);
            bool called = bay.Called(kind), on = called || bay.Rider(kind) >= 0;
            if (fresh ? on : on && !heard.On)
            {
                EngineTone.Begin(ref heard.Engine, fresh);
                if (!fresh) SoundBoard.PlayAt(voice.Start, heard.Place);
            }
            else if (!fresh && heard.On && !on) SoundBoard.PlayAt(voice.Stop, heard.Place);
            heard.On = on;
            if (!on) return;
            EngineTone.Step(voice, Read(bay, kind, called), ref heard.Engine, seconds);
            ranks.Offer((int)kind, 0, heard.Place, 1, 1, SoundRules.Rolloff(Vector3.Distance(ear, heard.Place), voice.Reach));
        }

        /// <summary>What the vehicle does now, from the signals that also move its parts.</summary>
        private static EngineInput Read(VehicleBay bay, VehicleKind kind, bool called)
        {
            var input = new EngineInput();
            if (called)
            {
                input.Speed = CallSpeed;
                return input;
            }
            var rig = bay.Rig(kind);
            if (rig == null) return input;
            input.Speed = rig.Signal(VehicleRig.Speed);
            input.Boost = rig.Signal(VehicleRig.Boost);
            input.Throttle = rig.Signal(VehicleRig.Throttle);
            // The leviathan's load is its gullet.
            if (kind != VehicleKind.Leviathan) input.Load = rig.Signal(VehicleRig.Load);
            var driver = bay.Driver(kind);
            if (!driver) return input;
            // The signal measures against a quick turn of a hover bike; a heavy machine turns at a fraction of that.
            input.Steer = Mathf.Clamp(rig.Signal(VehicleRig.Steer) * HeavyTurn, -1, 1);
            input.Climb = rig.Signal(VehicleRig.Climb);
            var body = bay.Body(kind);
            if (bay.Planet) input.Slope = Vector3.Dot(body.forward, (body.position - bay.Planet.transform.position).normalized);
            input.Digging = rig.Signal(VehicleRig.Dig) > 0;
            input.Cutting = input.Digging && driver.ShownCutting;
            input.Stalled = input.Digging && driver.TooHard;
            float rate = bay.Stage(kind).SlewRate;
            input.Slew = rate > 0 ? driver.SlewSpeed / rate : 0;
            // Its swath hums on a low charge; a pulse bends the same sound upwards.
            if (kind == VehicleKind.CrystalCrawler) input.Charge = input.Digging ? SwathCharge : driver.ChargeShare;
            return input;
        }

        /// <summary>Factor from the rig's steering signal to the turn of a heavy machine, and the charge a steady swath sounds like.</summary>
        private const float HeavyTurn = 4, SwathCharge = .25f;

        /// <summary>Gives the loops to the vehicles that hold a voice.</summary>
        private void Drive()
        {
            for (int v = 0; v < Engines; v++)
            {
                int first = v * EngineTone.Layers;
                if (!ranks.Used(v))
                {
                    bool stopped = voiceOf[v] >= 0 && !vehicles[voiceOf[v]].On;
                    if (voiceOf[v] >= 0)
                        for (int layer = 0; layer < EngineTone.Layers; layer++)
                        {
                            layers[first + layer].Fade = stopped ? StopFade : LeaveFade;
                            layers[first + layer].Stop();
                        }
                    voiceOf[v] = -1;
                    continue;
                }
                voiceOf[v] = ranks.Key(v);
                var heard = vehicles[voiceOf[v]];
                var voice = EngineTone.Of((VehicleKind)voiceOf[v]);
                for (int layer = 0; layer < EngineTone.Layers; layer++)
                {
                    var loop = layers[first + layer];
                    var sound = voice.Layer(layer);
                    loop.Fade = FollowFade;
                    if (sound == SoundId.None)
                    {
                        loop.Stop();
                        continue;
                    }
                    loop.Sound = sound;
                    loop.SetAt(layer >= EngineTone.Tool && voice.Heavy ? heard.Front : heard.Place, heard.Engine.Level(layer), heard.Engine.Pitch(layer));
                }
            }
        }

        // ------------------------------------------------------------------ knocks

        /// <summary>Suspension, landing, bumps and claws of a vehicle that is driven.</summary>
        private void Knocks(VehicleBay bay, VehicleKind kind, Heard heard, bool fresh, float seconds)
        {
            var rig = bay.Rig(kind);
            var driver = bay.Driver(kind);
            float weight = VehicleWeight.Of(kind), pitch = VehicleWeight.Pitch(kind);
            if (driver)
            {
                if (!fresh && driver.Bumps > heard.Bumps)
                    SoundBoard.PlayAt(SoundId.VehicleBump, heard.Front, Mathf.Lerp(.5f, 1, driver.BumpForce) * weight, pitch);
                heard.Bumps = driver.Bumps;
            }
            if (rig == null) return;
            Steps(rig, heard, fresh);
            if (!heard.On || !rig.Driven || bay.Called(kind) || heard.Engine.Since < Settle)
            {
                heard.Thump.Reset();
                heard.Fall.Reset();
                heard.Impact.Reset();
                return;
            }
            // A swimmer neither falls nor lands.
            float landed = kind == VehicleKind.Leviathan ? 0 : heard.Fall.Step(rig.Sink, seconds);
            if (landed > 0)
            {
                SoundBoard.PlayAt(SoundId.VehicleLand, heard.Place, FallWatch.Volume(landed) * weight, pitch);
                heard.QuietUntil = Time.time + .4f;
            }
            if (!driver)
            {
                float brake = VehicleBay.Handling(kind), least = ImpactWatch.Least(brake);
                // Someone else's vehicle moves on from pose to pose, a little less evenly than the own one.
                if (!heard.Mine) least *= 1.5f;
                float rise = Mathf.Max(0, -rig.Sink);
                float force = heard.Impact.Step(Mathf.Sqrt(rig.Pace * rig.Pace + rise * rise), brake, least, seconds);
                if (force > 0) SoundBoard.PlayAt(SoundId.VehicleBump, heard.Place, force * weight, pitch);
            }
            // A walker's springs carry its hull; its feet have a sound of their own.
            if (rig.Springs == null || rig.Legs > 0) return;
            int stations = Mathf.Min(rig.Springs.Stations, travel.Length);
            for (int i = 0; i < stations; i++) travel[i] = rig.Springs.Travel(i);
            float knock = heard.Thump.Step(travel, stations, seconds);
            // The slam of a landing already is the bottoming out.
            if (knock > 0 && Time.time >= heard.QuietUntil) SoundBoard.PlayAt(SoundId.SuspensionThump, heard.Place, knock * weight, pitch);
        }

        /// <summary>Claws of a walker: three come down together, heard as a quick patter.</summary>
        private void Steps(VehicleRig rig, Heard heard, bool fresh)
        {
            int steps = rig.Steps, more = steps - heard.Steps;
            heard.Steps = steps;
            if (fresh || more < 0) heard.Taps = 0;
            else if (more > 0) heard.Taps = Mathf.Min(3, heard.Taps + more);
            if (heard.Taps <= 0 || Time.time < heard.NextTap) return;
            Vector3 place = rig.StepPlace;
            if (heard.Mine) place = EngineTone.Within(place, SoundBoard.EarPosition(place), ReachDistance);
            float volume = Mathf.Lerp(.5f, .9f, rig.Signal(VehicleRig.Speed)) * (.55f + .15f * heard.Taps);
            SoundBoard.PlayAt(SoundId.CrawlerStep, place, volume);
            heard.Taps--;
            heard.NextTap = Time.time + StepSpread;
        }

        // ------------------------------------------------------------------ tools

        /// <summary>Single sounds of the tools: swinging out, stalling, pulses, bites, gulps.</summary>
        private static void Tools(VehicleBay bay, VehicleKind kind, Heard heard, bool fresh)
        {
            float now = Time.time;
            var rig = bay.Rig(kind);
            if (kind == VehicleKind.DriftCollector && rig != null)
            {
                bool gulp = rig.Signal(VehicleRig.Charge) > .5f;
                if (gulp && !heard.Gulped && !fresh) SoundBoard.PlayAt(SoundId.CollectorGulp, heard.Place);
                heard.Gulped = gulp;
            }
            var driver = bay.Driver(kind);
            if (!driver) return;

            var mode = bay.Mode(kind);
            bool armed = mode == HeavyMode.Arming || mode == HeavyMode.Work;
            if (armed != heard.Armed && !fresh) SoundBoard.PlayAt(armed ? SoundId.HeavyArm : SoundId.HeavyStow, heard.Front);
            heard.Armed = armed;

            if (driver.Stalls > heard.Stalls && !fresh && now >= heard.NextStall)
            {
                SoundBoard.PlayAt(SoundId.VehicleStall, heard.Front);
                heard.NextStall = now + StallGap;
            }
            heard.Stalls = driver.Stalls;

            if (kind == VehicleKind.CrystalCrawler)
            {
                float discharge = driver.ShownDischarge;
                if (discharge > heard.Discharge + .3f && !fresh)
                {
                    // Nobody but its rider and the host knows how long a pulse was charged.
                    float charge = heard.Charge > 0 ? heard.Charge : .7f;
                    SoundBoard.PlayAt(SoundId.CrawlerPulse, heard.Front, Mathf.Lerp(.55f, 1, charge), Mathf.Lerp(1.15f, .92f, charge));
                    heard.Charge = 0;
                }
                heard.Discharge = discharge;
                if (driver.ChargeShare > 0) heard.Charge = driver.ChargeShare;
            }

            if (kind != VehicleKind.Leviathan) return;
            if (driver.Bites > heard.Bites && !fresh && now >= heard.NextBite)
            {
                SoundBoard.PlayAt(SoundId.LeviathanBite, heard.Front);
                heard.NextBite = now + BiteGap;
                // A gullet that fills up is swallowed down now and then, not after every bite.
                if (driver.GulletShare > .45f && now >= heard.NextSwallow)
                {
                    heard.SwallowAt = now + SwallowAfter;
                    heard.NextSwallow = now + SwallowGap;
                }
            }
            heard.Bites = driver.Bites;
            if (fresh) heard.SwallowAt = 0;
            if (heard.SwallowAt <= 0 || now < heard.SwallowAt) return;
            heard.SwallowAt = 0;
            SoundBoard.PlayAt(SoundId.LeviathanSwallow, heard.Place);
        }

        // ------------------------------------------------------------------ plants

        /// <summary>
        /// Plants under a vehicle. The host counts them; a guest sees plants go and gives them to the nearest vehicle that
        /// is on its way.
        /// </summary>
        private void Plants(VehicleBay bay, bool fresh)
        {
            bool guest = miner.Crew != null && miner.Crew.IsGuest;
            var flora = guest ? miner.Flora : null;
            int crushed = !guest ? bay.PlantsCrushed : flora ? flora.State.RemovedCount : 0;
            int more = crushed - crushedSeen;
            crushedSeen = crushed;
            if (fresh || more < 0) crushedNow = 0;
            else crushedNow += more;
            if (crushedNow <= 0 || Time.time < nextCrush) return;
            int by = guest ? NearestDriving(bay) : (int)bay.CrushedBy;
            if (by >= 0 && vehicles[by].Owned)
                SoundBoard.PlayAt(SoundId.PlantsCrushed, vehicles[by].Place, Mathf.Lerp(.45f, 1, crushedNow / CrushFull));
            crushedNow = 0;
            nextCrush = Time.time + CrushGap;
        }

        /// <summary>The nearest ridden vehicle that moves, -1 without one.</summary>
        private int NearestDriving(VehicleBay bay)
        {
            int best = -1;
            float nearest = float.MaxValue;
            Vector3 ear = SoundBoard.EarPosition(transform.position);
            for (int i = 0; i < vehicles.Length; i++)
            {
                var rig = bay.Rig((VehicleKind)i);
                if (!vehicles[i].Owned || !vehicles[i].On || rig == null || rig.Pace < 2) continue;
                float far = (vehicles[i].Place - ear).sqrMagnitude;
                if (far >= nearest) continue;
                nearest = far;
                best = i;
            }
            return best;
        }

        // ------------------------------------------------------------------ assembly

        /// <summary>Crane, turntable, arms and welding of the assembly next to the listener.</summary>
        private void Assembly(VehicleBay bay, bool fresh, Vector3 ear, float seconds)
        {
            var view = bay.Assembly;
            float nearest = AssemblyReach * AssemblyReach;
            int best = -1;
            AssemblyCue heardCue = default;
            for (int i = 0; view != null && i < vehicles.Length; i++)
            {
                var heard = vehicles[i];
                if (!view.Cue((VehicleKind)i, out var cue) || (cue.Place - ear).sqrMagnitude > AssemblyReach * AssemblyReach)
                {
                    heard.Building = false;
                    continue;
                }
                if (!heard.Building || fresh)
                {
                    heard.Crane.Reset();
                    heard.Turn.Reset();
                    heard.ArmMoves = cue.ArmMoves;
                }
                heard.Building = true;
                heard.Crane.Step(cue.Crane, CraneFull, CraneJump, seconds);
                heard.Turn.Step(cue.Turn, TurnFull, TurnJump, seconds);
                int moves = cue.ArmMoves - heard.ArmMoves;
                heard.ArmMoves = cue.ArmMoves;
                if (moves > 0 && moves <= MostMoves) SoundBoard.PlayAt(SoundId.AssemblyArm, cue.Weld > 0 ? cue.Seam : cue.Place);
                float far = (cue.Place - ear).sqrMagnitude;
                if (far >= nearest) continue;
                nearest = far;
                best = i;
                heardCue = cue;
            }
            if (best < 0)
            {
                crane.Stop();
                weld.Stop();
                turntable.Stop();
                return;
            }
            crane.SetAt(heardCue.Place, vehicles[best].Crane.Level, vehicles[best].Crane.Pitch);
            turntable.SetAt(heardCue.Place, vehicles[best].Turn.Level, vehicles[best].Turn.Pitch);
            weld.SetAt(heardCue.Weld > 0 ? heardCue.Seam : heardCue.Place, heardCue.Weld);
        }

        /// <summary>Crane and turntable: speed per second heard in full (ways, degrees) and the step in one frame that is a jump.</summary>
        private const float CraneFull = 1.5f, CraneJump = .5f, TurnFull = 60, TurnJump = 30;
        /// <summary>More arm moves than this in one frame are a jump of the progress.</summary>
        private const int MostMoves = 3;
    }
}
