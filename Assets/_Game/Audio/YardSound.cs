using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The yard of the orbital cannon (<see cref="YardTone"/>, <see cref="LoaderTone"/>): the containers in the ring, the loader
    /// arm, platform and shaft, the grav lifts, and what barrel and valves do round a shot, whose own sound is
    /// <see cref="CannonVoice"/>. Reads the state host and guests show; driven by <see cref="LogisticsSound"/>.
    /// </summary>
    internal sealed class YardSound
    {
        private const float SirenEvery = .9f, SirenReach = 400;
        /// <summary>The lid turns shut after the ready signal, and the containers of a new stage unlock one after the other (s).</summary>
        private const float SealAfter = .45f, OpenAfter = .2f, OpenEvery = .28f;
        /// <summary>After landing the valves let go and the jaws close round the shaft (s).</summary>
        private const float VentAfterLanding = .5f, GripAfterLanding = .9f;
        /// <summary>The barrel comes back out of the breech, and the valves open, this long after the shot (s).</summary>
        private const float ReturnAfterShot = .27f, VentAfterShot = .35f;
        /// <summary>A shorter way down (m) is no landing.</summary>
        private const float LeastDrop = .2f;
        private const float LoaderReach = 150;

        private readonly CapsuleState[] states = new CapsuleState[HarvestInventory.MaterialSlots];
        private readonly long[] loads = new long[HarvestInventory.MaterialSlots];
        private readonly float[] filledAt = new float[HarvestInventory.MaterialSlots], opensAt = new float[HarvestInventory.MaterialSlots];
        private readonly SoundVoices fill = new SoundVoices(1, .3f);
        private readonly SoundLoop drive = new SoundLoop(SoundId.LoaderMove, .12f), sink = new SoundLoop(SoundId.PlatformSink, .3f);

        private LoaderStage furthest;
        private Vector3 clawAt;
        private float clawSpeed;
        private float drop, sinkSpeed, sunk, nextSiren;
        private float ventAt = float.PositiveInfinity, gripAt = float.PositiveInfinity;
        private bool alarmed;
        private bool[] lifts = System.Array.Empty<bool>();
        private float shotAge = -1;
        private int arrivals;

        /// <summary>One frame. <paramref name="quiet"/>: take over what stands without a sound (loaded, joined).</summary>
        public void Step(EarthMining miner, Vector3 ear, bool quiet, float seconds)
        {
            var elevator = miner.Elevator;
            Containers(elevator, ear, quiet);
            Loader(elevator, ear, quiet, seconds);
            Platform(elevator, ear, quiet, seconds);
            Lifts(elevator, ear, quiet);
            Shot(elevator, ear, quiet);
            int now = elevator.Freight.Arrivals;
            if (now > arrivals && !quiet)
            {
                // Aboard the cargo docks where the crew stands; on the planet the orbit only answers.
                if (miner.Location == CrewLocation.Station && miner.Hub) CarriedSound.Play(SoundId.CargoArrived, miner.Hub.transform.position);
                else SoundBoard.Play(SoundId.OrbitArrival);
            }
            arrivals = now;
        }

        /// <summary>Everything silent (the owner goes).</summary>
        public void Stop()
        {
            fill.Stop();
            drive.Stop();
            sink.Stop();
        }

        // ------------------------------------------------------------------ containers

        private void Containers(EarthElevator elevator, Vector3 ear, bool quiet)
        {
            var freight = elevator.Freight;
            var materials = freight.Program.Materials;
            float now = Time.time;
            int opening = 0;
            fill.Begin(ear);
            for (int i = 0; i < materials.Count; i++)
            {
                var material = materials[i].Id;
                int slot = (int)material;
                var state = freight.State(material);
                long load = freight.StageLoad(material);
                var cue = quiet ? ContainerCue.None : YardTone.Cue(states[slot], state);
                if (quiet || cue != ContainerCue.None)
                {
                    filledAt[slot] = float.NegativeInfinity;
                    opensAt[slot] = float.PositiveInfinity;
                }
                else if (load > loads[slot]) filledAt[slot] = now;
                states[slot] = state;
                loads[slot] = load;
                if (cue == ContainerCue.Opened) opensAt[slot] = now + OpenAfter + OpenEvery * opening++;
                else if (cue == ContainerCue.Filled)
                {
                    Vector3 neck = Neck(elevator, material);
                    SoundBoard.PlayAt(SoundId.ContainerFull, neck);
                    SoundBoard.PlayAt(SoundId.ContainerSeal, neck, 1, 1, SealAfter);
                }
                if (now >= opensAt[slot])
                {
                    opensAt[slot] = float.PositiveInfinity;
                    SoundBoard.PlayAt(SoundId.ContainerOpen, Neck(elevator, material));
                }
                if (state != CapsuleState.Filling || now - filledAt[slot] > YardTone.FillHold) continue;
                long capacity = freight.StageCapacity(material);
                float share = capacity > 0 ? (float)((double)load / capacity) : 0;
                fill.Offer(slot, SoundId.ContainerFillLoop, Neck(elevator, material), .85f, YardTone.FillPitch(share), YardTone.FillReach);
            }
            fill.End();
        }

        private static Vector3 Neck(EarthElevator elevator, MaterialId material)
        {
            var container = elevator.Container(material);
            return container ? container.transform.position + elevator.transform.up * container.NeckHeight : elevator.IntakePoint;
        }

        // ------------------------------------------------------------------ loader arm

        private void Loader(EarthElevator elevator, Vector3 ear, bool quiet, float seconds)
        {
            var stage = elevator.Loader.Stage;
            var arm = elevator.Rig?.Arm;
            Vector3 claw = arm != null ? arm.TipWorld : Neck(elevator, elevator.Freight.Flying);
            // In the frame of the platform: its own way down is not the arm's.
            Vector3 at = elevator.transform.InverseTransformPoint(claw);
            if (quiet)
            {
                clawSpeed = 0;
                furthest = stage;
            }
            else if (seconds > 0)
            {
                float speed = arm != null && stage != LoaderStage.Rest ? (at - clawAt).magnitude / seconds : 0;
                clawSpeed += (speed - clawSpeed) * Mathf.Min(1, seconds * 12);
            }
            clawAt = at;
            Follow(drive, claw, LoaderTone.DriveLevel(clawSpeed), LoaderTone.DrivePitch(clawSpeed), ear, LoaderReach);
            if (quiet) return;
            var cue = LoaderTone.Reach(stage, ref furthest);
            if (cue != SoundId.None) SoundBoard.PlayAt(cue, cue == SoundId.LoaderDrop ? elevator.MuzzlePoint : claw);
        }

        // ------------------------------------------------------------------ platform and shaft

        private void Platform(EarthElevator elevator, Vector3 ear, bool quiet, float seconds)
        {
            float before = drop, now = Time.time;
            drop = elevator.PlatformDrop;
            // Guests know no warning, only the way that is left.
            bool alarm = elevator.PlatformAlarm || !Mathf.Approximately(drop, elevator.PlatformTarget);
            Vector3 deck = elevator.transform.position;
            if (quiet)
            {
                alarmed = alarm;
                sinkSpeed = sunk = 0;
                ventAt = gripAt = float.PositiveInfinity;
                sink.Stop();
                return;
            }
            float way = Mathf.Max(0, drop - before);
            sunk += way;
            if (seconds > 0) sinkSpeed += (way / seconds - sinkSpeed) * Mathf.Min(1, seconds * 6);
            float share = sinkSpeed / Mathf.Max(.1f, elevator.PlatformSettings.Speed);
            Follow(sink, deck, share < .03f ? 0 : YardTone.SinkLevel(share), YardTone.SinkPitch(share), ear, SirenReach);
            if (alarm && now >= nextSiren)
            {
                nextSiren = now + SirenEvery;
                SoundBoard.PlayAt(SoundId.PlatformSiren, elevator.MuzzlePoint);
            }
            if (alarm != alarmed)
            {
                alarmed = alarm;
                // The jaws let go of the shaft for the way down and bite again after it.
                if (alarm) SoundBoard.PlayAt(SoundId.ShaftClamp, deck, .7f, 1.1f);
                else gripAt = now + (sunk >= LeastDrop ? GripAfterLanding : 0);
                if (!alarm && sunk >= LeastDrop)
                {
                    SoundBoard.PlayAt(SoundId.PlatformSettle, deck);
                    ventAt = now + VentAfterLanding;
                }
                sunk = 0;
            }
            if (now >= ventAt)
            {
                ventAt = float.PositiveInfinity;
                SoundBoard.PlayAt(SoundId.SteamVent, deck, .6f);
            }
            if (now >= gripAt)
            {
                gripAt = float.PositiveInfinity;
                SoundBoard.PlayAt(SoundId.ShaftClamp, deck);
            }
        }

        /// <summary>The grav lifts at the ramps: the nearest one that switched on.</summary>
        private void Lifts(EarthElevator elevator, Vector3 ear, bool quiet)
        {
            var all = elevator.Lifts;
            if (lifts.Length != all.Count)
            {
                lifts = new bool[all.Count];
                quiet = true;
            }
            float nearest = float.PositiveInfinity;
            Vector3 place = default;
            for (int i = 0; i < lifts.Length; i++)
            {
                var lift = all[i];
                bool appears = lift.Active && !lifts[i];
                lifts[i] = lift.Active;
                if (!appears || quiet) continue;
                Vector3 end = (lift.GroundEnd - ear).sqrMagnitude < (lift.DeckEnd - ear).sqrMagnitude ? lift.GroundEnd : lift.DeckEnd;
                float square = (end - ear).sqrMagnitude;
                if (square >= nearest) continue;
                nearest = square;
                place = end;
            }
            if (nearest < float.PositiveInfinity) SoundBoard.PlayAt(SoundId.LiftAppear, place);
        }

        // ------------------------------------------------------------------ round the shot

        /// <summary>Valves and barrel of a shot, also of one that is only shown (finale, developer mode).</summary>
        private void Shot(EarthElevator elevator, Vector3 ear, bool quiet)
        {
            var frame = elevator.Firing;
            if (!frame.Active)
            {
                shotAge = -1;
                return;
            }
            // One that is joined in the middle goes on without the cues that are over.
            float before = shotAge < 0 ? (frame.Age > .5f ? frame.Age : -1) : frame.Age < shotAge ? -1 : shotAge;
            shotAge = frame.Age;
            if (quiet) return;
            Vector3 foot = elevator.transform.position + elevator.transform.up * (elevator.Rig != null ? elevator.Rig.BarrelFoot : 9);
            if (YardTone.Crossed(before, frame.Age, FiringSequence.LockSeconds)) SoundBoard.PlayAt(SoundId.SteamVent, foot, .35f, 1.1f);
            // What the shot sets off arrives together with its bang.
            float travel = Vector3.Distance(ear, foot) / CannonVoice.SoundSpeed;
            if (YardTone.Crossed(before, frame.Age, FiringSequence.BlastAt + ReturnAfterShot))
                SoundBoard.PlayAt(SoundId.RecoilReturn, foot, 1, 1, travel);
            if (YardTone.Crossed(before, frame.Age, FiringSequence.BlastAt + VentAfterShot))
                SoundBoard.PlayAt(SoundId.SteamVent, foot, Mathf.Lerp(.6f, 1, elevator.Shot.Power), 1, travel);
        }

        /// <summary>Drives a loop only where it can be heard: beyond its reach it gives its source back.</summary>
        private static void Follow(SoundLoop loop, Vector3 place, float level, float pitch, Vector3 ear, float reach)
        {
            if (level > .001f && (place - ear).sqrMagnitude < reach * reach) loop.SetAt(place, level, pitch);
            else loop.Stop();
        }
    }
}
