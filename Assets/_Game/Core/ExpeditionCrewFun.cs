using PlanetHarvest.Fun;
using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// The crew's part of the fun (#543 ff.): nudges and game tables. Emotes and sitting need nothing here, they ride
    /// in the display flags of the pose. Everything is display or a small push; nothing is saved.
    /// </summary>
    public sealed partial class ExpeditionCrew
    {
        /// <summary>Largest distance of a nudge (metres, capsule centres) and the least time between two of one member.</summary>
        public const float NudgeReach = 2.2f, NudgeInterval = .8f;

        private float ownNudgeAt = -10;

        /// <summary>The local player nudges the member at <paramref name="seat"/>: a guest asks the host, who checks and tells everybody.</summary>
        public void Nudge(int seat)
        {
            if (IsGuest) Request("nudge", seat);
            else HostNudge(LocalSeat, seat);
        }

        /// <summary>Place, body and display flags of a seat as this machine knows them (the own seat from the player itself).</summary>
        private bool PlaceOf(int seat, out Station.CrewLocation location, out Vector3 position, out int act)
        {
            if (seat == LocalSeat)
            {
                location = miner.Location;
                position = miner.CrewPosition;
                act = LocalAct();
                return true;
            }
            var member = (uint)seat < CrewRoster.MaxPlayers ? members[seat] : null;
            if (member == null || !member.Ready)
            {
                location = default;
                position = default;
                act = 0;
                return false;
            }
            location = member.Location;
            position = member.Position;
            act = member.Act;
            return true;
        }

        /// <summary>Display flags of a crew seat as this machine knows them (0 for an empty seat): what its figure shows.</summary>
        public int ActOf(int seat) => PlaceOf(seat, out _, out _, out int act) ? act : 0;

        /// <summary>A body that takes no push: riding, swimming, sitting on furniture or standing at a game table.</summary>
        public static bool Unpushable(int act)
        {
            if ((act & (ActRiding | ActSwimming)) != 0) return true;
            var emote = EmoteCode.State(act);
            return emote == Characters.Emote.SitSeat || emote == Characters.Emote.Play;
        }

        /// <summary>Host (and solo): checks a nudge and tells every machine; the nudged one pushes its own body.</summary>
        private void HostNudge(int from, int to)
        {
            if (from == to || !PlaceOf(from, out var fromPlace, out var fromPosition, out int fromAct) ||
                !PlaceOf(to, out var toPlace, out var toPosition, out int toAct)) return;
            if (fromPlace != toPlace || (fromAct & ActRiding) != 0 || Unpushable(toAct)) return;
            Vector3 way = toPosition - fromPosition;
            if (way.sqrMagnitude > (NudgeReach + GuestReachSlack) * (NudgeReach + GuestReachSlack)) return;
            float now = Time.unscaledTime;
            var pusher = members[from];
            float last = from == LocalSeat || pusher == null ? ownNudgeAt : pusher.NudgeAt;
            if (now - last < NudgeInterval) return;
            if (from == LocalSeat || pusher == null) ownNudgeAt = now;
            else pusher.NudgeAt = now;
            if (link != null && link.Hosting && ReadyGuests > 0)
                SendToLinked(new CrewPacket { kind = "nudge", seat = to, choice = from, forward = way });
            if (miner.Fun) miner.Fun.NudgeSeen(to, way);
        }

        /// <summary>Host → guests: the state of a running game table (display; a solo game sends nothing).</summary>
        internal void SendTable(int building, float[] state, int playerA, int playerB, TableInput a, TableInput b)
        {
            if (link == null || !link.Hosting || ReadyGuests == 0) return;
            SendToLinked(new CrewPacket
            {
                kind = "table", choice = building, table = state, contact = new Vector3Int(playerA, playerB, 0),
                target = new Vector3(a.X, a.Y, a.Kick ? 1 : 0), normal = new Vector3(b.X, b.Y, b.Kick ? 1 : 0)
            });
        }

        /// <summary>Guest → host: what the local player does at its side of a game table.</summary>
        internal void SendTableInput(int building, TableInput input)
        {
            if (!IsGuest || link == null || !link.Joined || !ready) return;
            var command = Pose("table_input", building);
            command.target = new Vector3(input.X, input.Y, input.Kick ? 1 : 0);
            Send(command);
        }

        /// <summary>Host: a guest's input counts only for the side its body stands at (<see cref="GameTables"/> derives that from the pose).</summary>
        private bool HandleTableIntent(CrewMember m, CrewPacket p)
        {
            if (p.kind != "table_input") return false;
            if (m.Location == Station.CrewLocation.Planet && miner.Fun && miner.Fun.Tables)
                miner.Fun.Tables.SetGuestInput(p.choice, m.Seat, p.target.x, p.target.y, p.target.z > .5f);
            return true;
        }

        private bool ReceiveTable(CrewPacket packet)
        {
            if (packet.kind != "table") return false;
            if (ready && miner.Fun && miner.Fun.Tables)
                miner.Fun.Tables.Receive(packet.choice, packet.table, packet.contact.x, packet.contact.y, packet.target, packet.normal);
            return true;
        }

        /// <summary>Host: intents of the fun. True when the packet was one of them.</summary>
        private bool HandleFunIntent(CrewMember m, CrewPacket p)
        {
            if (p.kind == "nudge")
            {
                HostNudge(m.Seat, p.choice);
                return true;
            }
            return HandleTableIntent(m, p);
        }

        /// <summary>Guest: packets of the fun from the host. True when the packet was one of them.</summary>
        private bool ReceiveFun(CrewPacket packet)
        {
            if (packet.kind == "nudge")
            {
                if (ready && miner.Fun && (uint)packet.seat < CrewRoster.MaxPlayers && packet.forward.sqrMagnitude < 400)
                    miner.Fun.NudgeSeen(packet.seat, packet.forward);
                return true;
            }
            return ReceiveTable(packet);
        }
    }
}
