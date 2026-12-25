namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The last few ids somebody noted, each given back once (pure, no allocation after construction). The registries note
    /// what the local player asked to take down: that sound plays at the click, only the removals of others are heard when
    /// the thing disappears.
    /// </summary>
    public sealed class RecentIds
    {
        private readonly int[] ids;
        private int next;

        /// <param name="size">How many ids are remembered; the oldest is forgotten first.</param>
        public RecentIds(int size = 16)
        {
            ids = new int[size];
        }

        /// <summary>Remembers an id (&gt; 0).</summary>
        public void Note(int id)
        {
            ids[next] = id;
            next = (next + 1) % ids.Length;
        }

        /// <summary>Whether the id was noted; it is forgotten with this.</summary>
        public bool Take(int id)
        {
            if (id <= 0) return false;
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] != id) continue;
                ids[i] = 0;
                return true;
            }
            return false;
        }
    }
}
