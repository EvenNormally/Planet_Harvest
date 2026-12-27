using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// Air hockey as pure rules: x across (-0.5..0.5), y along the table (-1..1), side A stands at +y and guards the goal
    /// there. Fixed step and no random numbers, so a guest who continues from a received state sees the game of the host.
    /// </summary>
    public sealed class AirHockeyRules : ITableGame
    {
        public const float HalfWidth = .5f, HalfLength = 1f, PuckRadius = .04f, MalletRadius = .06f, GoalHalfWidth = .17f;
        public const int WinScore = 5;
        public const float Step = 1f / 120f;
        public const float MalletSpeed = 5f, PuckSpeed = 6f, GoalPause = 1.2f, StartPause = .8f;
        /// <summary>Distance from the centre line at which the puck waits for the side that conceded.</summary>
        public const float ServeY = .35f;
        /// <summary>The puck may stay on one spot this long before it gets a push towards the middle.</summary>
        public const float StallSeconds = 7f;

        private const int MaxSteps = 30, Substeps = 4;
        private const float Contact = PuckRadius + MalletRadius;
        private const float PuckX = HalfWidth - PuckRadius, PuckY = HalfLength - PuckRadius;
        private const float Damping = 1 - .35f * Step, WallBounce = .9f, MalletBounce = .8f;
        // Share of the remaining way a mallet covers per second. It smooths the jumps of a mouse that is only read per frame.
        private const float Follow = 40f;
        private const float MinHitSpeed = .6f, AudibleSpeed = .1f, HitLock = .08f, BounceLock = .05f;
        private const float JamSeconds = .4f, SlipSeconds = .25f, FreeSpeed = 1.2f, StallRadius = .15f, StartSpeed = .7f;

        public Vector2 Puck { get; private set; }
        public Vector2 PuckVelocity { get; private set; }
        public Vector2 MalletA { get; private set; }
        public Vector2 MalletB { get; private set; }
        public int ScoreA { get; private set; }
        public int ScoreB { get; private set; }
        public bool Over => Winner >= 0;
        public int Winner => ScoreA >= WinScore ? 0 : ScoreB >= WinScore ? 1 : -1;
        public int Goals { get; private set; }
        public int Hits { get; private set; }
        public int Bounces { get; private set; }
        /// <summary>Seconds until the puck is in play again. The mallets stay playable.</summary>
        public float Pause { get; private set; }
        /// <summary>A jammed puck slides under the mallets for a moment; only then may the two overlap.</summary>
        public bool Slipping => slip > 0;

        private float rest, hitLock, bounceLock, jam, slip, stall;
        private Vector2 stallAt;
        private int starter = 1;

        public AirHockeyRules() => Reset();

        /// <summary>New game at 0:0. The first puck goes to the other side than last time; the counters keep growing.</summary>
        public void Reset()
        {
            ScoreA = ScoreB = 0;
            starter = 1 - starter;
            MalletA = new Vector2(0, .75f);
            MalletB = new Vector2(0, -.75f);
            rest = 0;
            Place(Vector2.zero, StartPause);
        }

        private void Place(Vector2 at, float pause)
        {
            Puck = at;
            PuckVelocity = Vector2.zero;
            Pause = pause;
            hitLock = bounceLock = jam = slip = stall = 0;
            stallAt = at;
        }

        public void Advance(float seconds, TableInput a, TableInput b)
        {
            if (Over || !(seconds > 0)) return;
            rest += seconds;
            // A tiny tolerance and the snap to zero keep the count independent of how the time is cut into calls.
            int steps = rest >= MaxSteps * Step ? MaxSteps : (int)(rest / Step + 1e-3f);
            rest = steps == MaxSteps ? 0 : rest - steps * Step;
            if (rest < 1e-5f) rest = 0;
            for (int i = 0; i < steps && !Over; i++) Tick(a, b);
        }

        private void Tick(TableInput a, TableInput b)
        {
            Vector2 driveA = Drive(MalletA, a, 0), driveB = Drive(MalletB, b, 1);
            if (Pause > 0)
            {
                MalletA = Yield(MalletA + driveA * Step, 0);
                MalletB = Yield(MalletB + driveB * Step, 1);
                Pause = Mathf.Max(0, Pause - Step);
                if (Pause <= 0 && Mathf.Abs(Puck.y) < .01f) PuckVelocity = new Vector2(0, starter == 0 ? StartSpeed : -StartSpeed);
                return;
            }

            hitLock = Mathf.Max(0, hitLock - Step);
            bounceLock = Mathf.Max(0, bounceLock - Step);
            slip = Mathf.Max(0, slip - Step);
            bool squeezed = false;
            const float part = Step / Substeps;
            for (int i = 0; i < Substeps; i++)
            {
                MalletA += driveA * part;
                MalletB += driveB * part;
                bool mouth = Mathf.Abs(Puck.y) > PuckY;
                Puck += PuckVelocity * part;
                Cushion(mouth);
                if (slip <= 0)
                {
                    Strike(MalletA, driveA, 0);
                    Strike(MalletB, driveB, 1);
                    Vector2 wasA = MalletA, wasB = MalletB;
                    MalletA = Yield(MalletA, 0);
                    MalletB = Yield(MalletB, 1);
                    squeezed |= wasA != MalletA || wasB != MalletB;
                }
                if (Mathf.Abs(Puck.y) < HalfLength) continue;
                Goal(Puck.y > 0 ? 1 : 0);
                return;
            }
            PuckVelocity = Vector2.ClampMagnitude(PuckVelocity * Damping, PuckSpeed);
            Unjam(squeezed);
        }

        private static Vector2 Drive(Vector2 mallet, TableInput input, int side)
        {
            // A broken target (NaN) leaves the mallet where it is.
            var target = new Vector2(float.IsNaN(input.X) ? mallet.x : input.X, float.IsNaN(input.Y) ? mallet.y : input.Y);
            return Vector2.ClampMagnitude((OwnHalf(target, side) - mallet) * Follow, MalletSpeed);
        }

        private static Vector2 OwnHalf(Vector2 at, int side)
        {
            const float x = HalfWidth - MalletRadius, near = MalletRadius, far = HalfLength - MalletRadius;
            return new Vector2(Mathf.Clamp(at.x, -x, x), side == 0 ? Mathf.Clamp(at.y, near, far) : Mathf.Clamp(at.y, -far, -near));
        }

        /// <summary>Keeps the puck on the table. In the goal mouth the posts lead it instead of the end cushion.</summary>
        private void Cushion(bool mouth)
        {
            Vector2 at = Puck, v = PuckVelocity;
            float loud = 0;
            if (Mathf.Abs(at.y) > PuckY && !mouth && Mathf.Abs(at.x) > GoalHalfWidth) loud = Reflect(ref at.y, ref v.y, PuckY);
            loud = Mathf.Max(loud, Reflect(ref at.x, ref v.x, Mathf.Abs(at.y) > PuckY ? GoalHalfWidth : PuckX));
            Puck = at;
            PuckVelocity = v;
            if (loud <= AudibleSpeed) return;
            if (bounceLock <= 0) Bounces++;
            bounceLock = BounceLock;
        }

        private static float Reflect(ref float at, ref float speed, float limit)
        {
            if (Mathf.Abs(at) <= limit) return 0;
            float side = at > 0 ? 1 : -1, outward = speed * side;
            at = limit * side;
            if (outward <= 0) return 0;
            speed = -speed * WallBounce;
            return outward;
        }

        private void Strike(Vector2 mallet, Vector2 drive, int side)
        {
            Vector2 away = Puck - mallet;
            float distance = away.magnitude;
            if (distance >= Contact) return;
            away = distance > 1e-5f ? away / distance : new Vector2(0, side == 0 ? -1 : 1);
            float approach = -Vector2.Dot(PuckVelocity - drive, away);
            if (approach > 0)
            {
                Vector2 v = PuckVelocity + away * ((1 + MalletBounce) * approach);
                float speed = v.magnitude;
                if (speed < MinHitSpeed) v = speed > .01f ? v * (MinHitSpeed / speed) : away * MinHitSpeed;
                PuckVelocity = Vector2.ClampMagnitude(v, PuckSpeed);
                if (hitLock <= 0 && approach > AudibleSpeed) Hits++;
                hitLock = HitLock;
            }
            bool mouth = Mathf.Abs(Puck.y) > PuckY;
            Puck = mallet + away * Contact;
            Cushion(mouth);
        }

        /// <summary>The cushion wins: a mallet that would press the puck into it is held back.</summary>
        private Vector2 Yield(Vector2 mallet, int side)
        {
            Vector2 away = mallet - Puck;
            float distance = away.magnitude;
            if (distance >= Contact - 1e-5f) return mallet;
            away = distance > 1e-5f ? away / distance : new Vector2(0, side == 0 ? 1 : -1);
            return OwnHalf(Puck + away * Contact, side);
        }

        /// <summary>No stalemate: a puck pinned to a cushion slips free at once, one that stays on its spot after a while.</summary>
        private void Unjam(bool squeezed)
        {
            jam = Mathf.Max(0, jam + (squeezed ? Step : -Step));
            stall += Step;
            if ((Puck - stallAt).sqrMagnitude > StallRadius * StallRadius)
            {
                stallAt = Puck;
                stall = 0;
            }
            if (jam < JamSeconds && stall < StallSeconds) return;
            float distance = Puck.magnitude;
            PuckVelocity = distance > .05f ? Puck * (-FreeSpeed / distance) : new Vector2(0, starter == 0 ? FreeSpeed : -FreeSpeed);
            slip = SlipSeconds;
            jam = stall = 0;
        }

        private void Goal(int by)
        {
            Goals++;
            if (by == 0) ScoreA++;
            else ScoreB++;
            Place(new Vector2(0, by == 0 ? -ServeY : ServeY), Over ? 0 : GoalPause);
            // A mallet on the spot of the puck makes room at once.
            MalletA = Yield(MalletA, 0);
            MalletB = Yield(MalletB, 1);
        }

        // ------------------------------------------------------------------ opponent

        private const float BotHome = .8f, BotGuardSpeed = 1.1f, BotStrikeSpeed = 1.9f, BotCalm = 1.5f;

        /// <summary>
        /// Guards the goal and strikes a calm puck. It asks for targets close to its mallet, which keeps it slower than a
        /// hand, and its aim is off by an amount that follows from the counters: beatable, yet without random numbers.
        /// </summary>
        public TableInput Bot(int side)
        {
            // Mirrored so that the own goal always lies at +1.
            float own = side == 0 ? 1 : -1;
            Vector2 mallet = side == 0 ? MalletA : MalletB, puck = Puck, v = PuckVelocity;
            mallet.y *= own;
            puck.y *= own;
            v.y *= own;
            float error = Offset(Hits + Goals * 3 + side * 7);

            var target = new Vector2(Mathf.Clamp(puck.x * .6f + error * .05f, -.2f, .2f), BotHome);
            float speed = BotGuardSpeed;
            if (Pause <= 0 && puck.y > -.02f && v.magnitude < BotCalm)
            {
                speed = BotStrikeSpeed;
                Vector2 aim = (new Vector2(error * .22f, -1) - puck).normalized;
                Vector2 behind = puck - aim * (Contact + .05f);
                if (behind.y > HalfLength - MalletRadius) target = puck; // no room behind it: dig it out
                else if (mallet.y < puck.y + .03f) target = new Vector2(puck.x + (puck.x > 0 ? -.17f : .17f), puck.y + .15f);
                else if (Vector2.Dot((puck - mallet).normalized, aim) > .93f) target = puck + aim * .1f;
                else target = behind;
            }
            else if (Pause <= 0 && v.y > .3f && puck.y < BotHome)
            {
                float x = Mathf.PingPong(puck.x + v.x * ((BotHome - puck.y) / v.y) + PuckX, 2 * PuckX) - PuckX;
                target.x = Mathf.Clamp(x + error * .07f, -.22f, .22f);
            }
            target = mallet + Vector2.ClampMagnitude(target - mallet, speed / Follow);
            return new TableInput(target.x, target.y * own);
        }

        /// <summary>-1..1, spread evenly and never repeating as the count grows (golden ratio): no loop of equal rallies.</summary>
        private static float Offset(int count) => Mathf.Repeat(count * .618034f, 1) * 2 - 1;

        // ------------------------------------------------------------------ state

        public int StateLength => 24;

        /// <summary>
        /// 0-1 puck, 2-3 its velocity, 4-5 mallet A, 6-7 mallet B, 8-9 score A and B, 10 goals, 11 hits, 12 bounces,
        /// 13 pause, 14 rest of the step, 15 side of the first puck, 16 hit lock, 17 bounce lock, 18 jam clock, 19 slip,
        /// 20 stall clock, 21-22 spot of the stall clock, 23 winner (only to read, follows from the score).
        /// </summary>
        public void Write(float[] state)
        {
            state[0] = Puck.x; state[1] = Puck.y;
            state[2] = PuckVelocity.x; state[3] = PuckVelocity.y;
            state[4] = MalletA.x; state[5] = MalletA.y;
            state[6] = MalletB.x; state[7] = MalletB.y;
            state[8] = ScoreA; state[9] = ScoreB;
            state[10] = Goals; state[11] = Hits; state[12] = Bounces;
            state[13] = Pause; state[14] = rest; state[15] = starter;
            state[16] = hitLock; state[17] = bounceLock; state[18] = jam; state[19] = slip;
            state[20] = stall; state[21] = stallAt.x; state[22] = stallAt.y;
            state[23] = Winner;
        }

        public void Read(float[] state)
        {
            Puck = new Vector2(state[0], state[1]);
            PuckVelocity = new Vector2(state[2], state[3]);
            MalletA = new Vector2(state[4], state[5]);
            MalletB = new Vector2(state[6], state[7]);
            ScoreA = (int)state[8]; ScoreB = (int)state[9];
            Goals = (int)state[10]; Hits = (int)state[11]; Bounces = (int)state[12];
            Pause = state[13]; rest = state[14]; starter = (int)state[15];
            hitLock = state[16]; bounceLock = state[17]; jam = state[18]; slip = state[19];
            stall = state[20]; stallAt = new Vector2(state[21], state[22]);
        }
    }
}
