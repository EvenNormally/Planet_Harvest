using System;

namespace PlanetHarvest.Station
{
    /// <summary>Abstract round input: left (A), right (D), up (W) and fire (Space).</summary>
    public enum MinigameKey { Left, Right, Up, Fire }

    /// <summary>
    /// A short optional arcade round aboard the station (pure rules, no scene objects). It never touches the economy
    /// or any material. The prompt names the key that currently helps in brackets.
    /// </summary>
    public abstract class MinigameRound
    {
        public int Score { get; protected set; }
        public float TimeLeft { get; protected set; }
        public bool Over { get; private set; }

        protected MinigameRound(float seconds) => TimeLeft = seconds;

        public void Advance(float seconds)
        {
            if (Over || !(seconds > 0)) return;
            TimeLeft = Math.Max(0, TimeLeft - seconds);
            Step(seconds);
            if (TimeLeft <= 0) End();
        }

        public void Press(MinigameKey key)
        {
            if (!Over) Handle(key);
        }

        protected void End() => Over = true;
        protected abstract void Step(float seconds);
        protected abstract void Handle(MinigameKey key);
    }

    /// <summary>
    /// Zero-gravity scrapball: the launcher arm swings, the goal hoop drifts. Throw when both line up. A and D give
    /// the arm a thruster nudge. Ten balls or 40 seconds.
    /// </summary>
    public sealed class ScrapballGame : MinigameRound
    {
        public const int Balls = 10;
        public const float Seconds = 40, HitWindow = .13f;
        private float clock, nudge, flash;
        private readonly Random random;
        /// <summary>Arm and goal positions in -1..1.</summary>
        public float Aim { get; private set; }
        public float Goal { get; private set; }
        public int BallsLeft { get; private set; } = Balls;
        public int Streak { get; private set; }
        /// <summary>1 after a hit, -1 after a miss, fading to 0 (feedback).</summary>
        public int LastThrow => flash > 0 ? lastThrow : 0;
        private int lastThrow;
        public bool Lined => Math.Abs(Aim - Goal) <= HitWindow;

        public ScrapballGame(int seed = 1) : base(Seconds)
        {
            random = new Random(seed);
            Goal = .35f;
        }

        protected override void Step(float seconds)
        {
            clock += seconds;
            flash = Math.Max(0, flash - seconds);
            nudge *= (float)Math.Exp(-seconds * 2);
            Aim = Math.Max(-1, Math.Min(1, (float)Math.Sin(clock * 1.7) * .85f + nudge));
        }

        protected override void Handle(MinigameKey key)
        {
            if (key == MinigameKey.Left) nudge -= .25f;
            if (key == MinigameKey.Right) nudge += .25f;
            // A short cooldown keeps one key press from emptying the rack.
            if (key != MinigameKey.Fire || flash > .15f) return;
            BallsLeft--;
            bool hit = Lined;
            lastThrow = hit ? 1 : -1;
            flash = .5f;
            Streak = hit ? Streak + 1 : 0;
            if (hit)
            {
                Score += Math.Min(3, Streak);
                Goal = (float)(random.NextDouble() * 1.3 - .65);
            }
            if (BallsLeft <= 0) End();
        }
    }

    /// <summary>
    /// The absurdly bureaucratic cargo sorter: every crate comes with a form that names the chute in its small print.
    /// Some forms are still "being processed" and must not be stamped. Forms expire faster and faster.
    /// </summary>
    public sealed class CargoSorterGame : MinigameRound
    {
        public const int Forms = 15;
        public const float Seconds = 45;
        public const int CargoKinds = 6, ClerkRemarks = 4;
        private readonly Random random;
        private float formAge;
        public int FormNumber { get; private set; }
        /// <summary>Index of the crate content and of the clerk's remark (texts live in the UI).</summary>
        public int Cargo { get; private set; }
        public int Remark { get; private set; }
        /// <summary>The form is still being processed: any stamp costs a point.</summary>
        public bool Pending { get; private set; }
        /// <summary>The chute of the current crate.</summary>
        public MinigameKey Chute { get; private set; }
        public int Rejections { get; private set; }
        public float FormSeconds => Math.Max(1.4f, 3.2f - FormNumber * .12f);

        public CargoSorterGame(int seed = 1) : base(Seconds)
        {
            random = new Random(seed);
            Next();
        }

        private void Next()
        {
            if (FormNumber >= Forms) { End(); return; }
            FormNumber++;
            formAge = 0;
            // Every fourth form is still in processing; it clears up on its own.
            Pending = FormNumber % 4 == 0;
            Cargo = random.Next(CargoKinds);
            Remark = random.Next(ClerkRemarks);
            Chute = (MinigameKey)(Cargo % 3);
        }

        protected override void Step(float seconds)
        {
            formAge += seconds;
            if (formAge < (Pending ? 1.2f : FormSeconds)) return;
            if (!Pending) Rejections++;
            Next();
        }

        protected override void Handle(MinigameKey key)
        {
            if (key == MinigameKey.Fire) return;
            if (!Pending && key == Chute) Score++;
            else
            {
                Rejections++;
                Score = Math.Max(0, Score - 1);
            }
            Next();
        }
    }
}
