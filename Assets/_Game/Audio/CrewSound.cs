using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The other miners of the crew: their steps, jumps and running tools, from where their figures are and what their
    /// poses show, and who joins or leaves. Added to the player by <see cref="ExpeditionAudio"/>, which calls
    /// <see cref="Initialize"/> once. Single hits of their tools are heard through the ground they break.
    /// </summary>
    public sealed class CrewSound : MonoBehaviour
    {
        /// <summary>A figure that is further away (m) from one frame to the next has jumped there (teleport, first pose).</summary>
        private const float JumpStep = 6;
        /// <summary>Metres around the ears in which feet are followed at all (a little more than a step reaches).</summary>
        private const float FeetWithin = 32;
        /// <summary>Rising faster than this (m/s) at the moment the ground is gone is a jump, not an edge.</summary>
        private const float JumpFrom = 1.5f;
        /// <summary>Seconds a charge of another player is assumed to need: its heat is not in the pose.</summary>
        private const float ChargeSeconds = 1.6f;
        /// <summary>From the centre of a body down to the ground under its soles, with the slack of an eased pose (m).</summary>
        private const float GroundProbe = 1.7f;

        /// <summary>What is known of one seat.</summary>
        private sealed class Miner
        {
            public bool Linked, Placed, Air, Swims;
            public Vector3 At;
            public CrewLocation Location;
            public float Speed, Fall, Heat, Grip;
            public StepCadence Cadence;
            public ToolRun Run;
            public MiningTool Tool;
            public readonly SoundLoop Loop = new SoundLoop(SoundId.None, .1f), Load = new SoundLoop(SoundId.None, .1f);

            public void Hush()
            {
                Placed = false;
                Run = default;
                Loop.Stop();
                Load.Stop();
            }
        }

        private EarthMining miner;
        private RadialPlayer player;
        private readonly Miner[] seats = new Miner[CrewRoster.MaxPlayers];
        private int seenLoads = -1, seenSeat = -1;
        private bool seenGuest;
        private float quiet;

        public void Initialize(EarthMining owner)
        {
            miner = owner;
            player = owner.GetComponent<RadialPlayer>();
            for (int i = 0; i < seats.Length; i++) seats[i] = new Miner();
        }

        private void LateUpdate()
        {
            var crew = miner ? miner.Crew : null;
            if (!crew || !player || !miner.Planet) return;
            float seconds = Time.deltaTime;
            if (miner.WorldLoads != seenLoads || crew.LocalSeat != seenSeat || crew.IsGuest != seenGuest)
            {
                seenLoads = miner.WorldLoads;
                seenSeat = crew.LocalSeat;
                seenGuest = crew.IsGuest;
                quiet = ToolSound.QuietSeconds;
            }
            else if (quiet > 0) quiet -= seconds;
            Vector3 ear = SoundBoard.EarPosition(miner.transform.position);
            for (int seat = 0; seat < seats.Length; seat++)
            {
                var known = seats[seat];
                var member = crew.MemberAt(seat);
                bool linked = member != null;
                if (linked != known.Linked && quiet <= 0) SoundBoard.Play(linked ? SoundId.CrewJoin : SoundId.CrewLeave);
                known.Linked = linked;
                var figure = crew.AvatarOf(seat);
                if (linked && figure) Follow(known, member, figure.position, ear, seconds);
                else known.Hush();
            }
        }

        private void Follow(Miner known, CrewMember member, Vector3 place, Vector3 ear, float seconds)
        {
            // The station moves on under its crew: on board everything counts in its own frame.
            bool aboard = member.Location == CrewLocation.Station;
            Vector3 up = aboard ? miner.Hub.transform.up : (place - miner.Planet.transform.position).normalized;
            Vector3 at = aboard ? miner.Hub.ToLocal(place) : place;
            Vector3 way = at - known.At;
            known.At = at;
            bool here = known.Placed && known.Location == member.Location && way.sqrMagnitude < JumpStep * JumpStep;
            known.Placed = true;
            known.Location = member.Location;
            Tool(known, member, place, seconds);
            if (seconds <= 0) return;
            if (aboard) way = miner.Hub.transform.TransformDirection(way);
            bool near = here && (place - ear).sqrMagnitude < FeetWithin * FeetWithin;
            Feet(known, member.Act, place, way, up, near, aboard, seconds);
        }

        private void Feet(Miner known, int act, Vector3 place, Vector3 way, Vector3 up, bool near, bool aboard, float seconds)
        {
            bool rides = (act & ExpeditionCrew.ActRiding) != 0, swims = (act & ExpeditionCrew.ActSwimming) != 0;
            bool air = !rides && !swims && (act & ExpeditionCrew.ActAirborne) != 0;
            if (!near || rides)
            {
                known.Air = air;
                known.Swims = swims;
                known.Speed = known.Fall = 0;
                known.Cadence.Stand();
                return;
            }
            float rise = Vector3.Dot(way, up), climb = rise / seconds;
            float metres = (way - up * rise).magnitude;
            known.Speed = Mathf.Lerp(known.Speed, metres / seconds, 1 - Mathf.Exp(-seconds * 12));
            if (swims != known.Swims) SoundBoard.PlayAt(swims ? SoundId.WaterEnter : SoundId.WaterLeave, place, .8f);
            known.Swims = swims;
            Vector3 soles = place - up;
            if (air)
            {
                if (!known.Air)
                {
                    known.Fall = 0;
                    if (climb > JumpFrom) SoundBoard.PlayAt(SoundId.JumpUp, soles);
                }
                known.Air = true;
                known.Fall = Mathf.Max(-climb, Mathf.Lerp(known.Fall, 0, seconds * 2));
                known.Cadence.Stand();
                return;
            }
            if (!swims && (act & ExpeditionCrew.ActClimbing) != 0)
            {
                known.Air = false;
                known.Fall = 0;
                known.Cadence.Stand();
                known.Grip += way.magnitude;
                if (known.Grip < WallClimb.GripWay) return;
                known.Grip = 0;
                // The hold is not in the pose: what lies beside the miner is mostly what it climbs.
                SoundBoard.PlayAt(StepSound.On(MaterialId.Stone), place, .7f);
                return;
            }
            if (known.Air)
            {
                known.Air = false;
                if (!swims) SoundBoard.PlayAt(StepSound.Landing(known.Fall, out float volume), soles, volume);
                known.Cadence.Land();
                return;
            }
            if (swims)
            {
                known.Cadence.Stand();
                return;
            }
            if (!known.Cadence.Step(metres, known.Speed, StepSound.CrewShare, seconds)) return;
            var step = SoundId.StepDeck;
            if (!aboard)
            {
                if (!Physics.Raycast(place, -up, out var ground, GroundProbe, PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore)) return;
                step = PlayerSound.Ground(miner, player, ground, place, up);
            }
            SoundBoard.PlayAt(step, soles, StepSound.Volume(known.Speed), StepSound.Pitch(known.Speed));
        }

        /// <summary>
        /// A tool that runs or charges in the hands of another miner; the pose says no more than that it does. A lash that is
        /// held ready looks the same as one that only points at rock, so it has no loop here.
        /// </summary>
        private static void Tool(Miner known, CrewMember member, Vector3 place, float seconds)
        {
            var tool = member.Tools.Active;
            if (!known.Run.Running) known.Tool = tool;
            bool charges = HandToolCatalog.Input(known.Tool) == ToolInput.Charge;
            bool digs = ToolTone.Load(known.Tool) != SoundId.None;
            bool held = tool == known.Tool && (charges || digs) && (member.Act & ExpeditionCrew.ActHolding) != 0 &&
                (member.Act & (charges ? ExpeditionCrew.ActAiming : ExpeditionCrew.ActWorking)) != 0;
            var cue = known.Run.Step(held, held && digs, ToolTone.LoopAfter(known.Tool), seconds);
            if (cue == RunCue.Start)
            {
                known.Heat = 0;
                known.Loop.Sound = ToolTone.Loop(known.Tool);
                known.Load.Sound = ToolTone.Load(known.Tool);
                SoundBoard.PlayAt(ToolTone.Start(known.Tool), place);
            }
            else if (cue == RunCue.Stop) SoundBoard.PlayAt(ToolTone.Stop(known.Tool), place, .7f);
            if (!known.Run.Loops)
            {
                known.Loop.Stop();
                known.Load.Stop();
                return;
            }
            known.Heat = Mathf.Min(1, known.Heat + seconds / ChargeSeconds);
            if (charges) known.Loop.SetAt(place, Mathf.Lerp(.6f, 1, known.Heat), ToolTone.ChargePitch(known.Heat));
            else known.Loop.SetAt(place, 1);
            if (digs) known.Load.SetAt(place, known.Run.Load);
        }

        private void OnDisable()
        {
            foreach (var seat in seats) seat?.Hush();
        }
    }
}
