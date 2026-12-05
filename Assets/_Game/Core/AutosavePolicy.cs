namespace PlanetHarvest.Core
{
    /// <summary>
    /// B-11: when the solo player or the host saves on their own (pure). An autosave is due every
    /// <see cref="IntervalMinutes"/> of game time and after a completed contract. A due autosave waits while something
    /// is blocking (<see cref="Blocked"/>: guest, sinking platform, finale, title or join, charges in flight) and runs at
    /// the first free check. A manual save or a load restarts the interval. 0 minutes turns autosave off completely.
    /// </summary>
    public sealed class AutosavePolicy
    {
        /// <summary>Choices in the settings, in minutes (0 = off); the default is 5.</summary>
        public static readonly int[] Choices = { 0, 5, 10, 15 };
        public const int DefaultMinutes = 5;

        private float elapsed;
        private bool contractDue;

        public int IntervalMinutes { get; private set; } = DefaultMinutes;
        public bool Enabled => IntervalMinutes > 0;
        /// <summary>Seconds of game time since the last save.</summary>
        public float Elapsed => elapsed;
        public bool ContractDue => contractDue;

        /// <summary>Nearest valid choice for a stored value (unknown values become the default).</summary>
        public static int Sanitize(int minutes)
        {
            foreach (int choice in Choices)
                if (choice == minutes)
                    return minutes;
            return DefaultMinutes;
        }

        /// <summary>Next choice after <paramref name="minutes"/> in the given direction, wrapping around.</summary>
        public static int Step(int minutes, int direction)
        {
            int index = 0;
            for (int i = 0; i < Choices.Length; i++)
                if (Choices[i] == Sanitize(minutes))
                    index = i;
            index = ((index + direction) % Choices.Length + Choices.Length) % Choices.Length;
            return Choices[index];
        }

        public void SetInterval(int minutes) => IntervalMinutes = Sanitize(minutes);

        /// <summary>A contract was completed: save at the next free check.</summary>
        public void ContractCompleted() => contractDue = true;

        /// <summary>A save or a load happened (manual or automatic): the interval starts again.</summary>
        public void Restart()
        {
            elapsed = 0;
            contractDue = false;
        }

        /// <summary>
        /// Advances by <paramref name="gameSeconds"/> (paused games pass 0) and says whether to save now. When it returns
        /// true the caller saves and the interval has already restarted.
        /// </summary>
        public bool Tick(float gameSeconds, bool blocked)
        {
            if (!Enabled)
            {
                Restart();
                return false;
            }
            if (gameSeconds > 0) elapsed += gameSeconds;
            bool due = contractDue || elapsed >= IntervalMinutes * 60f;
            if (!due || blocked) return false;
            Restart();
            return true;
        }

        /// <summary>
        /// Anything that holds an autosave back: a guest never saves, the platform warns or sinks, the finale plays, the
        /// title or a join is running, or a charge is still in flight.
        /// </summary>
        public static bool Blocked(bool guest, bool platformBusy, bool finale, bool titleOrJoin, bool chargesFlying) =>
            guest || platformBusy || finale || titleOrJoin || chargesFlying;
    }
}
