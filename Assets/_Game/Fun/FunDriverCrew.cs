using PlanetHarvest.Audio;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>The part of <see cref="FunDriver"/> between players: high-fives, nudges and what the others' emotes sound like.</summary>
    public sealed partial class FunDriver
    {
        /// <summary>How close and how central a crew member must stand in the view for the interact key to mean it.</summary>
        public const float MateReach = 1.9f, MateAngle = 32f;
        /// <summary>Seconds after the second hand went up until the hands meet (the arm needs that long).</summary>
        public const float ClapDelay = .32f;
        /// <summary>Velocity change of a nudge along the push and upwards (m/s).</summary>
        public const float NudgePush = 6.5f, NudgeLift = 2.8f;

        private readonly float[] handAt = { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
        private readonly float[] handUsed = { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
        private readonly float[] gestureHeard = new float[CrewRoster.MaxPlayers];
        private readonly bool[] mateSeen = new bool[CrewRoster.MaxPlayers];
        private readonly Emote[] emoteHeard = new Emote[CrewRoster.MaxPlayers];
        private readonly SoundLoop[] mateDance = new SoundLoop[CrewRoster.MaxPlayers];
        private float ownHandAt = float.NegativeInfinity;

        /// <summary>The crew member the interact key would mean right now (-1 = none) and whether its hand is up.</summary>
        public int AimedMate { get; private set; } = -1;
        public bool MateHandUp { get; private set; }
        /// <summary>High-fives the local player took part in (tests, and one day a statistic).</summary>
        public int HighFives { get; private set; }
        /// <summary>Claps seen anywhere in the crew.</summary>
        public int Claps { get; private set; }

        private void OwnHandUp() => ownHandAt = Time.unscaledTime;

        /// <summary>Finds the crew member in front of the player; E gives a high-five to a raised hand, else a nudge.</summary>
        private bool StepMate()
        {
            AimedMate = -1;
            MateHandUp = false;
            var crew = miner.Crew;
            if (!crew || !miner.View) return false;
            Vector3 eye = miner.View.transform.position, look = miner.View.transform.forward;
            float best = MateAngle;
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                var mate = crew.MemberAt(seat);
                if (mate == null || !mate.Avatar || !mate.Avatar.gameObject.activeInHierarchy || mate.Location != miner.Location) continue;
                Vector3 way = mate.Avatar.position - eye;
                if (way.sqrMagnitude > MateReach * MateReach) continue;
                float angle = Vector3.Angle(look, way);
                if (angle >= best) continue;
                bool handUp = mate.GestureCode == (int)Characters.Gesture.HighFive && Time.unscaledTime - mate.GestureAt < HighFiveRule.Window;
                // who sits, plays or rides takes no nudge: the key stays free for the seat or the table beside them
                if (!handUp && ExpeditionCrew.Unpushable(mate.Act)) continue;
                best = angle;
                AimedMate = seat;
                MateHandUp = handUp;
            }
            if (AimedMate < 0 || !player.InteractPressed) return false;
            if (MateHandUp) Perform(new EmoteEntry("highfive", Characters.Gesture.HighFive));
            else
            {
                crew.ShowGesture(Characters.Gesture.Interact);
                crew.Nudge(AimedMate);
            }
            return true;
        }

        /// <summary>
        /// The host says somebody was nudged: everybody hears it at that member, the member itself is pushed.
        /// <paramref name="push"/> is the direction in the frame of the member's place (station-local aboard).
        /// </summary>
        internal void NudgeSeen(int seat, Vector3 push)
        {
            var crew = miner.Crew;
            if (!crew || !player) return;
            if (seat != crew.LocalSeat)
            {
                var mate = crew.MemberAt(seat);
                if (mate != null && mate.Avatar && mate.Avatar.gameObject.activeInHierarchy) SoundBoard.PlayAt(SoundId.CrewNudge, mate.Avatar.position);
                return;
            }
            SoundBoard.Play(SoundId.CrewNudge);
            if (Seat != null || Table != null || miner.Riding != null || player.Seated) return;
            if (Viewing || held != Emote.None) EndEmote();
            Vector3 up = player.Gravity.Up(player.transform.position);
            Vector3 world = miner.Location == Station.CrewLocation.Station && miner.Hub ? miner.Hub.ToWorld(Quaternion.identity) * push : push;
            Vector3 flat = Vector3.ProjectOnPlane(world, up);
            if (flat.sqrMagnitude < 1e-6f) flat = -player.transform.forward;
            player.Push(flat.normalized * NudgePush + up * NudgeLift);
        }

        /// <summary>Hands that meet, and what the other players' emotes sound like. Every frame, on every client.</summary>
        private void WatchCrew()
        {
            var crew = miner.Crew;
            if (!crew) return;
            float now = Time.unscaledTime;
            int local = crew.LocalSeat;
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                if (seat == local)
                {
                    handAt[seat] = ownHandAt;
                    continue;
                }
                var mate = crew.MemberAt(seat);
                bool there = mate != null && mate.Avatar && mate.Avatar.gameObject.activeInHierarchy && mate.Location == miner.Location;
                handAt[seat] = there && mate.GestureCode == (int)Characters.Gesture.HighFive ? mate.GestureAt : float.NegativeInfinity;
                var emote = there ? EmoteCode.State(mate.Act) : Emote.None;
                if (there && !mateSeen[seat])
                {
                    // whoever is found like this (joined, came back from the station) makes no sound for what it does already
                    gestureHeard[seat] = mate.GestureAt;
                    emoteHeard[seat] = emote;
                }
                mateSeen[seat] = there;
                if (there && mate.GestureAt != gestureHeard[seat])
                {
                    GestureSound((Gesture)mate.GestureCode, mate.Avatar.position, false);
                    gestureHeard[seat] = mate.GestureAt;
                }
                if (emote != emoteHeard[seat])
                {
                    if (emote == Emote.SitGround || emote == Emote.SitSeat) SoundBoard.PlayAt(SoundId.EmoteSit, mate.Avatar.position);
                    emoteHeard[seat] = emote;
                }
                // the groove of a dancing crew member leaks out of its helmet
                if (emote == Emote.Dance)
                {
                    mateDance[seat] ??= new SoundLoop(SoundId.EmoteDance, .3f);
                    mateDance[seat].SetAt(mate.Avatar.position, .7f);
                }
                else mateDance[seat]?.Stop();
            }
            for (int a = 0; a < CrewRoster.MaxPlayers; a++)
            {
                // a hand answered at the last moment still claps: the arms need ClapDelay to meet
                if (now - handAt[a] > HighFiveRule.Window + ClapDelay || handAt[a] == handUsed[a]) continue;
                for (int b = a + 1; b < CrewRoster.MaxPlayers; b++)
                {
                    if (now - handAt[b] > HighFiveRule.Window + ClapDelay || handAt[b] == handUsed[b]) continue;
                    if (now < Mathf.Max(handAt[a], handAt[b]) + ClapDelay) continue;
                    if (!Body(a, out var placeA, out var forwardA) || !Body(b, out var placeB, out var forwardB)) continue;
                    Vector3 up = player.Gravity.Up(placeA);
                    if (!HighFiveRule.Meets(placeA, forwardA, handAt[a], placeB, forwardB, handAt[b], up)) continue;
                    handUsed[a] = handAt[a];
                    handUsed[b] = handAt[b];
                    Vector3 feet = up * CharacterAvatar.CentreHeight;
                    Vector3 point = HighFiveRule.Point(placeA - feet, placeB - feet, up);
                    SoundBoard.PlayAt(SoundId.EmoteHighFive, point);
                    miner.Confetti(point, up);
                    Claps++;
                    if (a == local || b == local) HighFives++;
                    break;
                }
            }
        }

        /// <summary>Capsule centre and heading of a seat's body in the world.</summary>
        private bool Body(int seat, out Vector3 place, out Vector3 forward)
        {
            if (seat == miner.Crew.LocalSeat)
            {
                place = player.transform.position;
                forward = player.transform.forward;
                return true;
            }
            var mate = miner.Crew.MemberAt(seat);
            if (mate == null || !mate.Avatar)
            {
                place = forward = default;
                return false;
            }
            place = mate.Avatar.position;
            forward = mate.Avatar.forward;
            return true;
        }

        private void StopCrewSounds()
        {
            for (int i = 0; i < mateDance.Length; i++) mateDance[i]?.Cut();
        }
    }
}
