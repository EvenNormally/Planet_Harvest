using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>The part of <see cref="FunDriver"/> for furniture: sitting down and the trampoline (#545, #546).</summary>
    public sealed partial class FunDriver
    {
        /// <summary>A place on a piece of furniture the local player sits on.</summary>
        public sealed class SeatPlace
        {
            public int Building, Index;
            public BuildingKind Kind;
            public Transform Anchor;
        }

        /// <summary>How far in front of the seat the player stands after getting up (metres).</summary>
        public const float StandOff = .75f;

        private sealed class Cloth
        {
            public int Building;
            public Transform Root, Part;
            public Vector3 Rest;
            /// <summary>Middle of the cloth's top in the frame of <see cref="Root"/> (a building's root lies at its front edge, not under its model).</summary>
            public Vector3 Centre;
            public float BouncedAt = float.NegativeInfinity;
            /// <summary>The model had its cloth when it was looked up (a cloth that is gone since was swapped with its model).</summary>
            public bool HadPart;
        }

        // seat anchors of the furniture last asked for (the HUD asks every frame while the player looks at it)
        private readonly Transform[] seatAnchors = new Transform[4];
        private Transform seatAnchorRoot;
        private int seatAnchorBuilding = -1, seatAnchorCount;

        /// <summary>The seat anchors of a piece of furniture (in <see cref="seatAnchors"/>), looked up once per model.</summary>
        private int SeatAnchors(Building building, Transform root)
        {
            int seats = Mathf.Min(Furnishings.Seats(building.Kind), seatAnchors.Length);
            bool known = seatAnchorBuilding == building.Id && seatAnchorRoot == root && seatAnchorCount == seats;
            for (int i = 0; known && i < seats; i++) known = seatAnchors[i];
            if (known) return seats;
            seatAnchorBuilding = building.Id;
            seatAnchorRoot = root;
            seatAnchorCount = seats;
            for (int i = 0; i < seats; i++) seatAnchors[i] = FunParts.Find(root, Furnishings.SeatName(i));
            return seats;
        }

        private readonly List<Cloth> cloths = new List<Cloth>();
        private readonly bool[] mateAirborne = new bool[CrewRoster.MaxPlayers];
        private int clothRevision = -1, landingSeen;
        private float bouncedAt = float.NegativeInfinity;

        /// <summary>Where the local player sits (null = nowhere).</summary>
        public SeatPlace Seat { get; private set; }
        /// <summary>Bounces of the local player on a trampoline so far.</summary>
        public int Bounces { get; private set; }

        /// <summary>
        /// The interact key on a piece of furniture. True when the key did something (or the furniture has no use and
        /// the key is simply spent); false for buildings that are no furniture.
        /// </summary>
        public bool Use(Building building)
        {
            if (building == null || !Furnishings.Is(building.Kind)) return false;
            var root = miner.Buildings ? miner.Buildings.RootOf(building.Id) : null;
            if (!root) return true;
            if (Furnishings.IsTable(building.Kind))
            {
                TakeSide(building, root);
                return true;
            }
            int seats = SeatAnchors(building, root);
            if (seats == 0) return true;
            // the free seat nearest to where the player looks from
            Transform best = null;
            int bestIndex = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < seats; i++)
            {
                var anchor = seatAnchors[i];
                if (!anchor || Taken(SeatCentre(anchor, building.Kind), Emote.SitSeat) >= 0) continue;
                float distance = (anchor.position - player.transform.position).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = anchor;
                bestIndex = i;
            }
            if (!best)
            {
                SoundBoard.Play(SoundId.UiDenied);
                miner.Notify(UI.Localization.Text("fun.seatTaken"));
                return true;
            }
            Sit(building.Id, bestIndex, best, building.Kind);
            return true;
        }

        /// <summary>Free places on a piece of furniture (the HUD says "taken" instead of offering the key).</summary>
        public int FreeSeats(Building building)
        {
            int seats = building != null ? Furnishings.Seats(building.Kind) : 0;
            var root = seats > 0 && miner.Buildings ? miner.Buildings.RootOf(building.Id) : null;
            if (!root) return 0;
            seats = SeatAnchors(building, root);
            int free = 0;
            for (int i = 0; i < seats; i++)
            {
                var anchor = seatAnchors[i];
                if (anchor && Taken(SeatCentre(anchor, building.Kind), Emote.SitSeat) < 0) free++;
            }
            return free;
        }

        /// <summary>Changes when what the HUD says about the fun in front of the player changes. No allocation.</summary>
        public int GuideSignature
        {
            get
            {
                unchecked
                {
                    int hash = (AimedMate + 1) * 4 + (MateHandUp ? 2 : 0);
                    var registry = miner.Buildings;
                    var aimed = registry && registry.Aimed > 0 ? registry.Ledger.Find(registry.Aimed) : null;
                    if (aimed == null || !Furnishings.Is(aimed.Kind)) return hash;
                    hash = hash * 31 + aimed.Id * 8 + FreeSeats(aimed);
                    var table = Furnishings.IsTable(aimed.Kind) ? Tables.Find(aimed.Id) : null;
                    if (table != null) hash = hash * 31 + table.Game.ScoreA * 64 + table.Game.ScoreB * 8 + (table.Manned ? 2 : 0) + (table.Game.Over ? 1 : 0);
                    return hash;
                }
            }
        }

        /// <summary>The crew seat of another member that holds a place with an emote (-1 = free).</summary>
        private int Taken(Vector3 centre, Emote wanted)
        {
            var crew = miner.Crew;
            if (!crew) return -1;
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                var mate = crew.MemberAt(seat);
                if (mate == null || !mate.Avatar || mate.Location != Station.CrewLocation.Planet) continue;
                if (SeatRule.Holds(centre, mate.Avatar.position, EmoteCode.State(mate.Act), wanted)) return seat;
            }
            return -1;
        }

        /// <summary>Capsule centre of a body sitting on a seat anchor of this kind of furniture.</summary>
        private static Vector3 SeatCentre(Transform anchor, BuildingKind kind)
        {
            Vector3 up = anchor.up;
            return SeatRule.SeatCentre(anchor.position, up) + Vector3.ProjectOnPlane(anchor.forward, up).normalized * Furnishings.SeatForward(kind);
        }

        private void Sit(int building, int index, Transform anchor, BuildingKind kind)
        {
            if (Viewing || held != Emote.None) EndEmote();
            Seat = new SeatPlace { Building = building, Index = index, Anchor = anchor, Kind = kind };
            player.Seated = true;
            PlaceOnSeat();
            if (miner.Equipment) miner.Equipment.gameObject.SetActive(false);
            view.Begin();
            view.Hold(Emote.SitSeat);
            miner.Crew.ShowEmote(Emote.SitSeat);
            SoundBoard.Play(SoundId.EmoteSit);
        }

        private void PlaceOnSeat()
        {
            var anchor = Seat.Anchor;
            Vector3 up = anchor.up;
            Vector3 forward = Vector3.ProjectOnPlane(anchor.forward, up).normalized;
            player.transform.SetPositionAndRotation(SeatCentre(anchor, Seat.Kind), Quaternion.LookRotation(forward, up));
        }

        /// <summary>Gets up. <paramref name="place"/>: step in front of the seat (false: stay where the body is, it is taken elsewhere).</summary>
        public void StandUp(bool place)
        {
            if (Seat == null) return;
            var anchor = Seat.Anchor;
            Seat = null;
            view.Hold(Emote.None);
            view.End();
            if (miner.Crew) miner.Crew.ShowEmote(Emote.None);
            if (!player) return;
            player.Seated = false;
            if (place && anchor)
            {
                // the view ended with the look the player had before; a teleport would level it
                float pitch = player.Pitch;
                StandPose(anchor, out var centre, out var rotation);
                player.Teleport(centre, rotation, player.Gravity);
                player.Pitch = pitch;
            }
            if (miner.Equipment && miner.Riding == null) miner.Equipment.gameObject.SetActive(true);
        }

        /// <summary>
        /// Where a body stands after getting up from a seat: in front of it, or beside or behind it when a wall, a table
        /// or another piece of furniture stands there; on the seat itself when nothing around is free.
        /// </summary>
        private static void StandPose(Transform anchor, out Vector3 centre, out Quaternion rotation)
        {
            Vector3 up = anchor.up;
            StandPose(anchor.position - up * Furnishings.SeatHeight, Vector3.ProjectOnPlane(anchor.forward, up).normalized, up, out centre, out rotation);
        }

        /// <summary>The same for a seat given by the floor point under it, its heading and its up.</summary>
        private static void StandPose(Vector3 floor, Vector3 forward, Vector3 up, out Vector3 centre, out Quaternion rotation)
        {
            Vector3 right = Vector3.Cross(up, forward);
            rotation = Quaternion.LookRotation(forward, up);
            float rise = CharacterAvatar.CentreHeight + .05f;
            int mask = Planets.Placement.PhysicsLayers.BodyMask;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Vector3 way = attempt == 0 ? forward * StandOff : attempt == 1 ? right * 1.1f : attempt == 2 ? -right * 1.1f : -forward * 1.2f;
                Vector3 spot = floor + way;
                centre = spot + up * rise;
                // nothing between the seat and the spot (a railing, a wall), at knee and at chest height
                if (Physics.Linecast(floor + up * .55f, spot + up * .55f, mask, QueryTriggerInteraction.Ignore) ||
                    Physics.Linecast(floor + up, spot + up, mask, QueryTriggerInteraction.Ignore)) continue;
                // floor under the feet (not past the edge of a deck)
                if (!Physics.Raycast(spot + up * .5f, -up, 1.1f, mask, QueryTriggerInteraction.Ignore)) continue;
                // and room for the trunk of the body, clear of the floor it will stand on
                if (!Physics.CheckCapsule(centre - up * .45f, centre + up * .55f, .3f, mask, QueryTriggerInteraction.Ignore)) return;
            }
            centre = floor + up * (Furnishings.SeatHeight + rise);
        }

        /// <summary>
        /// The pose a save keeps for a body that sits on furniture at <paramref name="seated"/> (capsule centre), facing
        /// <paramref name="facing"/>: standing beside the seat, as after getting up (the host's save for a seated guest).
        /// </summary>
        internal static void StandPoseOf(Vector3 seated, Quaternion facing, out Vector3 centre, out Quaternion rotation)
        {
            Vector3 up = facing * Vector3.up, forward = facing * Vector3.forward;
            StandPose(seated - up * CharacterAvatar.CentreHeight - forward * Furnishings.SeatForward(BuildingKind.Bench), forward, up,
                out centre, out rotation);
        }

        /// <summary>
        /// The pose a save keeps for a player who sits: standing in front of the seat, so loading never starts inside
        /// the furniture. False when the player does not sit.
        /// </summary>
        internal bool SavePose(out Vector3 centre, out Quaternion rotation)
        {
            centre = default;
            rotation = default;
            if (Seat == null || !Seat.Anchor || miner.Location != Station.CrewLocation.Planet) return false;
            StandPose(Seat.Anchor, out centre, out rotation);
            return true;
        }

        /// <summary>A frame on a seat: the interact key, a jump or the wish to walk gets up.</summary>
        private bool StepSeat()
        {
            if (Seat == null) return false;
            if (player.InteractPressed || player.JumpPressed || player.RawMove.sqrMagnitude > MoveEnds * MoveEnds) StandUp(true);
            return true;
        }

        /// <summary>Keeps the body on its seat; the seat that is gone or taken by a lower crew seat lets go.</summary>
        private void HoldSeat()
        {
            if (Seat == null) return;
            if (!Seat.Anchor && miner.Location == Station.CrewLocation.Planet)
            {
                // the registry swapped the model under the bench (ground lowered beneath it): the seat is still there
                var root = miner.Buildings ? miner.Buildings.RootOf(Seat.Building) : null;
                if (root) Seat.Anchor = FunParts.Find(root, Furnishings.SeatName(Seat.Index));
            }
            if (!Seat.Anchor || !Seat.Anchor.gameObject.activeInHierarchy || miner.Location != Station.CrewLocation.Planet)
            {
                StandUp(false);
                return;
            }
            PlaceOnSeat();
            int other = Taken(player.transform.position, Emote.SitSeat);
            if (other >= 0 && SeatRule.Yields(miner.Crew.LocalSeat, other)) StandUp(true);
        }

        // ------------------------------------------------------------------ trampoline

        private void RefreshCloths()
        {
            var registry = miner.Buildings;
            if (!registry || registry.Ledger.Revision == clothRevision) return;
            clothRevision = registry.Ledger.Revision;
            cloths.Clear();
            for (int i = 0; i < registry.Ledger.Count; i++)
            {
                var building = registry.Ledger[i];
                if (!Furnishings.IsTrampoline(building.Kind)) continue;
                var root = registry.RootOf(building.Id);
                var part = FunParts.Find(root, Furnishings.Cloth);
                // the view may come a frame after the ledger: look again
                if (!root) { clothRevision = -1; continue; }
                cloths.Add(new Cloth
                {
                    Building = building.Id, Root = root, Part = part, HadPart = part, Rest = part ? part.localPosition : Vector3.zero,
                    Centre = part ? root.InverseTransformPoint(part.position) : new Vector3(0, Furnishings.SeatHeight, 0)
                });
            }
        }

        /// <summary>The trampoline a body at <paramref name="feet"/> stands on or just left (null = none).</summary>
        private Cloth ClothUnder(Vector3 feet)
        {
            for (int i = 0; i < cloths.Count; i++)
            {
                var cloth = cloths[i];
                if (!cloth.Root) continue;
                Vector3 local = cloth.Root.InverseTransformPoint(feet) - cloth.Centre;
                if (local.x * local.x + local.z * local.z <= .9f * .9f && local.y > -.25f && local.y < .85f) return cloth;
            }
            return null;
        }

        /// <summary>Throws the local player off the cloth it stands on, and swings every cloth that was just used.</summary>
        private void StepTrampolines()
        {
            RefreshCloths();
            float now = Time.time;
            bool onCloth = false;
            if (cloths.Count > 0 && player && !player.Seated && !player.Flying && miner.Riding == null &&
                miner.Location == Station.CrewLocation.Planet && now - bouncedAt >= BounceRule.Rest &&
                player.TryFooting(out var hit) && hit.collider)
            {
                var marker = hit.collider.GetComponentInParent<BuildingMarker>();
                Cloth cloth = null;
                if (marker)
                    for (int i = 0; i < cloths.Count; i++)
                        if (cloths[i].Building == marker.Id) cloth = cloths[i];
                onCloth = cloth != null;
                Vector3 up = player.Gravity.Up(player.transform.position);
                Vector3 feet = player.transform.position - up * CharacterAvatar.CentreHeight;
                if (cloth != null && ClothUnder(feet + up * .3f) == cloth)
                {
                    float landing = player.LandingCount != landingSeen ? player.LandingSpeed : 0;
                    landingSeen = player.LandingCount;
                    if (Viewing || held != Emote.None) EndEmote();
                    player.Push(up * BounceRule.TakeOff(landing));
                    bouncedAt = now;
                    cloth.BouncedAt = now;
                    Bounces++;
                    SoundBoard.Play(SoundId.TrampolineBounce);
                }
            }
            // a landing anywhere else is spent: walking onto a cloth later throws with the gentle start, not with an old fall
            if (!onCloth && player && player.IsGrounded) landingSeen = player.LandingCount;
            // crew members: a body that leaves the ground over a cloth was thrown by it
            var crew = miner.Crew;
            for (int seat = 0; crew && seat < CrewRoster.MaxPlayers; seat++)
            {
                var mate = crew.MemberAt(seat);
                bool airborne = mate != null && (mate.Act & ExpeditionCrew.ActAirborne) != 0;
                if (airborne && !mateAirborne[seat] && cloths.Count > 0 && mate.Avatar && mate.Location == Station.CrewLocation.Planet)
                {
                    Vector3 up = player.Gravity.Up(mate.Avatar.position);
                    var cloth = ClothUnder(mate.Avatar.position - up * (CharacterAvatar.CentreHeight - .3f));
                    if (cloth != null)
                    {
                        cloth.BouncedAt = now;
                        SoundBoard.PlayAt(SoundId.TrampolineBounce, mate.Avatar.position);
                    }
                }
                mateAirborne[seat] = airborne;
            }
            for (int i = 0; i < cloths.Count; i++)
            {
                var cloth = cloths[i];
                if (!cloth.Part)
                {
                    // the registry swapped the model under the same root (ground lowered, moved): look the cloth up again
                    if (cloth.HadPart) clothRevision = -1;
                    continue;
                }
                float since = now - cloth.BouncedAt;
                if (since > BounceRule.SwingSeconds + .1f) continue;
                cloth.Part.localPosition = cloth.Rest + Vector3.up * BounceRule.Cloth(since);
            }
        }
    }
}
