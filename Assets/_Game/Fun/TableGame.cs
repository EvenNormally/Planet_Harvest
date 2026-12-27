namespace PlanetHarvest.Fun
{
    /// <summary>
    /// What one side of a game table wants in this moment. Air hockey: <see cref="X"/>, <see cref="Y"/> are the target of
    /// the mallet in table coordinates (metres, the rules clamp it to the own half). Table football: <see cref="Y"/> is the
    /// slide of the rods in -1..1 and <see cref="Kick"/> spins them.
    /// </summary>
    public struct TableInput
    {
        public float X, Y;
        public bool Kick;

        public TableInput(float x, float y, bool kick = false)
        {
            X = x;
            Y = y;
            Kick = kick;
        }
    }

    /// <summary>
    /// A game table for two sides (0 = A, 1 = B): pure rules with a fixed step, no scene objects. The host (or the solo
    /// player) advances it; guests read the state the host sends and advance it between two packets with the same rules.
    /// It never touches the economy or any material (ENTSCHEIDUNGEN.md #94, #547).
    /// </summary>
    public interface ITableGame
    {
        int ScoreA { get; }
        int ScoreB { get; }
        /// <summary>One side reached the winning score.</summary>
        bool Over { get; }
        /// <summary>0 = A, 1 = B, -1 while the game runs.</summary>
        int Winner { get; }
        /// <summary>Counters that only grow (goals, hits of mallet or figure, bounces off a wall): the view plays a sound
        /// when one changes. They travel in the state, so guests hear the same.</summary>
        int Goals { get; }
        int Hits { get; }
        int Bounces { get; }
        /// <summary>Number of floats of <see cref="Write"/> and <see cref="Read"/>.</summary>
        int StateLength { get; }

        void Reset();
        /// <summary>Advances by <paramref name="seconds"/> in fixed steps; the rest is kept for the next call.</summary>
        void Advance(float seconds, TableInput a, TableInput b);
        /// <summary>The input a simple opponent gives for <paramref name="side"/> right now (pure function of the state).</summary>
        TableInput Bot(int side);
        void Write(float[] state);
        void Read(float[] state);
    }
}
