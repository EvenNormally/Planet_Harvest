using System;

namespace PlanetHarvest.Core
{
    /// <summary>How a joining crew member got its seat (<see cref="CrewRoster.Claim"/>).</summary>
    public enum SeatClaim
    {
        /// <summary>No seat left: every guest seat is held by a connected member or by an absent member with another id.</summary>
        Full,
        /// <summary>The member's own seat (same id): its saved backpack, tools and skills come back.</summary>
        Returning,
        /// <summary>A held seat without id (a version 22 guest, or a LAN guest): the newcomer carries on with it.</summary>
        Inherited,
        /// <summary>A seat nobody held yet: starter equipment.</summary>
        Fresh
    }

    /// <summary>
    /// Pure seat book of a crew of up to <see cref="MaxPlayers"/>: seat 0 is the host (always held, always present),
    /// seats 1 to 3 are guests. A held seat keeps its member's state in the expedition (backpack, tools, skills) also
    /// while the member is away, so it is saved and counted in the material balance. Ids are Steam ids as text; LAN
    /// guests have none (empty id) and are matched to any held seat without id.
    /// </summary>
    public sealed class CrewRoster
    {
        public const int MaxPlayers = 4;
        public const int HostSeat = 0;
        /// <summary>Longest id and name kept (saves and network data are checked against it).</summary>
        public const int MaxText = 64;

        private readonly bool[] held = new bool[MaxPlayers];
        private readonly bool[] present = new bool[MaxPlayers];
        private readonly string[] ids = new string[MaxPlayers];
        private readonly string[] names = new string[MaxPlayers];

        public CrewRoster()
        {
            Clear();
        }

        /// <summary>Back to a crew of one: only the host seat is held.</summary>
        public void Clear()
        {
            for (int seat = 0; seat < MaxPlayers; seat++)
            {
                held[seat] = seat == HostSeat;
                present[seat] = seat == HostSeat;
                ids[seat] = string.Empty;
                names[seat] = string.Empty;
            }
        }

        public static bool IsGuestSeat(int seat) => seat > HostSeat && seat < MaxPlayers;

        public bool IsHeld(int seat) => (uint)seat < MaxPlayers && held[seat];
        public bool IsPresent(int seat) => (uint)seat < MaxPlayers && present[seat];
        public string IdOf(int seat) => (uint)seat < MaxPlayers ? ids[seat] : string.Empty;
        public string NameOf(int seat) => (uint)seat < MaxPlayers ? names[seat] : string.Empty;

        /// <summary>Guests connected right now.</summary>
        public int PresentGuests
        {
            get
            {
                int count = 0;
                for (int seat = 1; seat < MaxPlayers; seat++) if (present[seat]) count++;
                return count;
            }
        }

        /// <summary>Guest seats with a state (present or away).</summary>
        public int HeldGuests
        {
            get
            {
                int count = 0;
                for (int seat = 1; seat < MaxPlayers; seat++) if (held[seat]) count++;
                return count;
            }
        }

        /// <summary>
        /// Seat for a joining member: its own absent seat (same non-empty id), else a held absent seat without id, else
        /// the first free seat, else none (<see cref="SeatClaim.Full"/>, returns -1). The seat counts as present afterwards.
        /// </summary>
        public int Claim(string id, string name, out SeatClaim claim)
        {
            id = Clean(id);
            name = Clean(name);
            int seat = -1;
            claim = SeatClaim.Full;
            if (id.Length > 0)
                for (int s = 1; s < MaxPlayers && seat < 0; s++)
                    if (held[s] && ids[s] == id)
                    {
                        // The same id twice (a second client of the same account) gets no second seat.
                        if (present[s]) return -1;
                        seat = s;
                        claim = SeatClaim.Returning;
                    }
            for (int s = 1; s < MaxPlayers && seat < 0; s++)
                if (held[s] && !present[s] && ids[s].Length == 0)
                {
                    seat = s;
                    claim = SeatClaim.Inherited;
                }
            for (int s = 1; s < MaxPlayers && seat < 0; s++)
                if (!held[s])
                {
                    seat = s;
                    claim = SeatClaim.Fresh;
                }
            if (seat < 0) return -1;
            held[seat] = present[seat] = true;
            ids[seat] = id;
            if (name.Length > 0 || claim != SeatClaim.Returning) names[seat] = name;
            return seat;
        }

        /// <summary>The member left: the seat stays held with its state, ready for its return.</summary>
        public void Release(int seat)
        {
            if (IsGuestSeat(seat)) present[seat] = false;
        }

        /// <summary>A saved guest seat (absent until its member joins).</summary>
        public void Restore(int seat, string id, string name)
        {
            if (!IsGuestSeat(seat)) throw new ArgumentOutOfRangeException(nameof(seat));
            held[seat] = true;
            present[seat] = false;
            ids[seat] = Clean(id);
            names[seat] = Clean(name);
        }

        /// <summary>Host's own id and name (seat 0).</summary>
        public void SetHost(string id, string name)
        {
            ids[HostSeat] = Clean(id);
            names[HostSeat] = Clean(name);
        }

        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            text = text.Trim();
            return text.Length > MaxText ? text.Substring(0, MaxText) : text;
        }
    }
}
