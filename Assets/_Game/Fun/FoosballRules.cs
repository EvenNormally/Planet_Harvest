using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// Table football as pure rules: X runs from goal to goal (-0.6..0.6), Y across (-0.34..0.34). Side A guards -X and
    /// shoots towards +X. One hand moves all four rods of a side, so the slide is a share of each rod's own travel. Fixed
    /// step and no random numbers, so a guest who continues from a received state sees the game of the host.
    /// </summary>
    public sealed class FoosballRules : ITableGame
    {
        public const float HalfLength = .6f, HalfWidth = .34f, BallRadius = .02f, GoalHalfWidth = .10f;
        public const int WinScore = 5, Rods = 8;
        public const float Step = 1f / 120f;
        /// <summary>Half the foot of a figure across the table, and how far in front of and behind its rod it touches the
        /// surface of the ball while it swings.</summary>
        public const float FigureHalfWidth = .016f, FigureReach = .035f;
        /// <summary>Half the thickness of a figure that hangs still.</summary>
        public const float FigureHalfDepth = .01f;
        public const float SlideSpeed = 1.2f, BallSpeed = 4.5f, ShotSpeed = 3.2f, GoalPause = 1.2f, StartPause = .8f;
        /// <summary>Length of a swing and the lock after it.</summary>
        public const float SwingSeconds = .22f, SwingLock = .12f;
        /// <summary>A ball that makes no way along the table is thrown in again: after the first time where no figure can
        /// reach it, after the second anywhere (nobody plays it, or it shuttles between two figures of one rod).</summary>
        public const float DeadSeconds = 4f, IdleSeconds = 10f;

        private static readonly float[] RodXs = { -.525f, -.375f, -.075f, .225f, .525f, .375f, .075f, -.225f };
        private static readonly float[] Travels = { .2f, .17f, .07f, .13f };
        private static readonly float[][] Offsets =
        {
            new[] { 0f }, new[] { -.12f, .12f }, new[] { -.24f, -.12f, 0f, .12f, .24f }, new[] { -.18f, 0f, .18f }
        };

        public static float RodX(int rod) => RodXs[rod];
        public static int RodSide(int rod) => rod < 4 ? 0 : 1;
        public static int FigureCount(int rod) => Offsets[rod % 4].Length;
        public static float FigureOffset(int rod, int figure) => Offsets[rod % 4][figure];
        public static float RodTravel(int rod) => Travels[rod % 4];

        private const int MaxSteps = 30, Substeps = 4;
        private const float BallX = HalfLength - BallRadius, BallY = HalfWidth - BallRadius;
        private const float ReachX = FigureReach + BallRadius, ReachY = FigureHalfWidth + BallRadius;
        private const float Drag = 1 - .45f * Step, Roll = .12f * Step, WallBounce = .7f, FigureBounce = .5f;
        // Share of the remaining way a rod covers per second: smooths input that is only read per frame.
        private const float Follow = 30f;
        // The foot meets the ball between these two moments of the swing.
        private const float StrikeFrom = .04f, StrikeTo = .15f;
        private const float ThrowSpeed = .7f, StillWay = .04f, AudibleSpeed = .12f, BounceLock = .05f;

        public Vector2 Ball { get; private set; }
        public Vector2 BallVelocity { get; private set; }
        public int ScoreA { get; private set; }
        public int ScoreB { get; private set; }
        public bool Over => Winner >= 0;
        public int Winner => ScoreA >= WinScore ? 0 : ScoreB >= WinScore ? 1 : -1;
        public int Goals { get; private set; }
        public int Hits { get; private set; }
        public int Bounces { get; private set; }
        /// <summary>Seconds until the ball is thrown in. The rods stay playable.</summary>
        public float Pause { get; private set; }

        private readonly float[] slides = new float[Rods];
        private readonly float[] speeds = new float[Rods]; // of this step only, never part of the state
        private Hand handA, handB;
        private float rest, bounceLock, still, stillX;
        private int receiver = 1;

        /// <summary>The kick of one side: seconds of swing and lock left, whether the swing already hit, the last button.</summary>
        private struct Hand
        {
            public float Busy;
            public bool Struck, Held;

            public bool Swinging => Busy > SwingLock;
            public float Swing => SwingSeconds + SwingLock - Busy;
        }

        public FoosballRules() => Reset();

        /// <summary>Slide of a rod in metres.</summary>
        public float Slide(int rod) => slides[rod];

        /// <summary>Angle of a rod in degrees: 0 = figures upright, positive = feet towards the goal the side shoots at.</summary>
        public float Spin(int rod)
        {
            Hand hand = RodSide(rod) == 0 ? handA : handB;
            if (!hand.Swinging) return 0;
            float t = hand.Swing;
            if (t < StrikeFrom) return Mathf.Lerp(0, -50, t / StrikeFrom);
            if (t < StrikeTo) return Mathf.Lerp(-50, 60, (t - StrikeFrom) / (StrikeTo - StrikeFrom));
            return Mathf.Lerp(60, 0, (t - StrikeTo) / (SwingSeconds - StrikeTo));
        }

        /// <summary>New game at 0:0. The first ball goes to the other side than last time; the counters keep growing.</summary>
        public void Reset()
        {
            ScoreA = ScoreB = 0;
            for (int i = 0; i < Rods; i++) slides[i] = 0;
            handA = handB = default;
            rest = 0;
            ThrowIn(1 - receiver, StartPause);
        }

        private void ThrowIn(int to, float pause)
        {
            receiver = to;
            Ball = BallVelocity = Vector2.zero;
            Pause = pause;
            still = stillX = bounceLock = 0;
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
            Press(ref handA, a.Kick);
            Press(ref handB, b.Kick);
            for (int rod = 0; rod < Rods; rod++)
            {
                float share = RodSide(rod) == 0 ? a.Y : b.Y, travel = RodTravel(rod);
                float way = float.IsNaN(share) ? 0 : Mathf.Clamp(share, -1, 1) * travel - slides[rod];
                speeds[rod] = Mathf.Clamp(way * Follow, -SlideSpeed, SlideSpeed);
            }
            if (Pause > 0)
            {
                for (int rod = 0; rod < Rods; rod++) slides[rod] += speeds[rod] * Step;
                Pause = Mathf.Max(0, Pause - Step);
                // The slant alternates, so two still sides do not see the same ball again and again.
                if (Pause <= 0) BallVelocity = new Vector2(receiver == 0 ? -ThrowSpeed : ThrowSpeed, ((Goals + Bounces) % 5 - 2) * .1f);
                return;
            }

            bounceLock = Mathf.Max(0, bounceLock - Step);
            const float part = Step / Substeps;
            for (int i = 0; i < Substeps; i++)
            {
                for (int rod = 0; rod < Rods; rod++) slides[rod] += speeds[rod] * part;
                bool mouth = Mathf.Abs(Ball.x) > BallX;
                Ball += BallVelocity * part;
                Cushion(mouth);
                for (int rod = 0; rod < Rods; rod++)
                {
                    if (Mathf.Abs(Ball.x - RodXs[rod]) > ReachX) continue;
                    if (rod < 4) Meet(rod, ref handA);
                    else Meet(rod, ref handB);
                }
                if (Mathf.Abs(Ball.x) < HalfLength) continue;
                Goal(Ball.x > 0 ? 0 : 1);
                return;
            }
            float speed = BallVelocity.magnitude;
            BallVelocity = speed <= Roll ? Vector2.zero
                : BallVelocity * (Mathf.Min(BallSpeed, speed * Drag - Roll * Drag) / speed);
            Revive();
        }

        private static void Press(ref Hand hand, bool kick)
        {
            hand.Busy = Mathf.Max(0, hand.Busy - Step);
            if (kick && !hand.Held && hand.Busy <= 0)
            {
                hand.Busy = SwingSeconds + SwingLock;
                hand.Struck = false;
            }
            hand.Held = kick;
        }

        /// <summary>Keeps the ball on the field. In the goal mouth the posts lead it instead of the end wall.</summary>
        private void Cushion(bool mouth)
        {
            Vector2 at = Ball, v = BallVelocity;
            float loud = 0;
            if (Mathf.Abs(at.x) > BallX && !mouth && Mathf.Abs(at.y) > GoalHalfWidth) loud = Reflect(ref at.x, ref v.x, BallX);
            loud = Mathf.Max(loud, Reflect(ref at.y, ref v.y, Mathf.Abs(at.x) > BallX ? GoalHalfWidth : BallY));
            Ball = at;
            BallVelocity = v;
            Knock(loud);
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

        private void Knock(float loud)
        {
            if (loud <= AudibleSpeed) return;
            if (bounceLock <= 0) Bounces++;
            bounceLock = BounceLock;
        }

        /// <summary>Swinging feet are off the field: they shoot the ball once or let it pass. Hanging figures block it.</summary>
        private void Meet(int rod, ref Hand hand)
        {
            for (int figure = 0; figure < FigureCount(rod); figure++)
            {
                float y = FigureOffset(rod, figure) + slides[rod], dy = Ball.y - y;
                if (Mathf.Abs(dy) > ReachY) continue;
                if (!hand.Swinging) Block(rod, y);
                else if (!hand.Struck && hand.Swing >= StrikeFrom && hand.Swing <= StrikeTo)
                {
                    hand.Struck = true;
                    Hits++;
                    BallVelocity = Vector2.ClampMagnitude(new Vector2(rod < 4 ? ShotSpeed : -ShotSpeed,
                        dy / ReachY * .9f + speeds[rod] * .5f), BallSpeed);
                }
                return;
            }
        }

        private void Block(int rod, float y)
        {
            var foot = new Vector2(RodXs[rod], y);
            Vector2 from = Ball - foot;
            var near = new Vector2(Mathf.Clamp(from.x, -FigureHalfDepth, FigureHalfDepth),
                Mathf.Clamp(from.y, -FigureHalfWidth, FigureHalfWidth));
            Vector2 away = from - near;
            float distance = away.magnitude;
            if (distance >= BallRadius) return;
            float front = from.x >= 0 ? 1 : -1;
            if (distance > 1e-5f) away /= distance;
            else
            {
                // A figure swung back onto the ball: it leaves to the nearer face.
                away = new Vector2(front, 0);
                near = new Vector2(FigureHalfDepth * front, from.y);
            }

            Vector2 v = BallVelocity;
            float approach = -(v.x * away.x + (v.y - speeds[rod]) * away.y);
            if (approach > 0)
            {
                v += away * ((1 + FigureBounce) * approach);
                v.y += (speeds[rod] - v.y) * .25f * Mathf.Abs(away.x);
                BallVelocity = v;
                Knock(approach);
            }
            Ball = foot + near + away * BallRadius;
            if (Mathf.Abs(Ball.y) <= BallY) return;
            // Pinned between a foot and the side wall: it squirts out along the wall.
            Ball = new Vector2(foot.x + front * (FigureHalfDepth + BallRadius), Ball.y > 0 ? BallY : -BallY);
            BallVelocity = new Vector2(front * Mathf.Max(.4f, Mathf.Abs(v.x)), 0);
        }

        /// <summary>Whether a figure of <paramref name="side"/> (-1 = any) could touch a ball at this spot.</summary>
        public static bool Reachable(Vector2 ball, int side = -1)
        {
            for (int rod = 0; rod < Rods; rod++)
            {
                if (side >= 0 && RodSide(rod) != side || Mathf.Abs(ball.x - RodXs[rod]) > ReachX) continue;
                for (int figure = 0; figure < FigureCount(rod); figure++)
                    if (Mathf.Abs(ball.y - FigureOffset(rod, figure)) <= RodTravel(rod) + ReachY) return true;
            }
            return false;
        }

        private void Revive()
        {
            still += Step;
            if (Mathf.Abs(Ball.x - stillX) > StillWay)
            {
                stillX = Ball.x;
                still = 0;
            }
            if (still >= IdleSeconds || still >= DeadSeconds && !Reachable(Ball)) ThrowIn(1 - receiver, StartPause);
        }

        private void Goal(int by)
        {
            Goals++;
            if (by == 0) ScoreA++;
            else ScoreB++;
            ThrowIn(1 - by, Over ? 0 : GoalPause);
        }

        // ------------------------------------------------------------------ opponent

        private const float BotSpeed = .8f, BotLook = .06f, BotCalm = .8f, BotMiss = .026f;

        /// <summary>
        /// Brings the figure that meets the ball next to its height and shoots when the ball lies in reach. It moves slower
        /// than a hand can and misses the middle of the ball by an amount that follows from the counters.
        /// </summary>
        public TableInput Bot(int side)
        {
            float forward = side == 0 ? 1 : -1;
            int first = side * 4, rod = first;
            float best = float.MaxValue;
            for (int i = first; i < first + 4; i++)
            {
                // A ball that has passed a rod is the business of the next one behind it.
                float ahead = (Ball.x + BallVelocity.x * BotLook - RodXs[i]) * forward;
                float cost = ahead >= -ReachX ? Mathf.Abs(ahead) : 1 - ahead;
                if (cost >= best) continue;
                best = cost;
                rod = i;
            }

            float error = Offset(Hits + Goals * 3 + Bounces + side * 7);
            float height = Ball.y + BallVelocity.y * BotLook + error * BotMiss, travel = RodTravel(rod), slide = slides[rod];
            float want = 0, way = float.MaxValue;
            bool shoot = false;
            for (int figure = 0; figure < FigureCount(rod); figure++)
            {
                float offset = FigureOffset(rod, figure), goal = Mathf.Clamp(height - offset, -travel, travel);
                // A figure that cannot get there counts by how far it stays away.
                float cost = Mathf.Abs(goal - slide) + 4 * Mathf.Abs(height - offset - goal);
                if (cost < way)
                {
                    way = cost;
                    want = goal;
                }
                shoot |= Mathf.Abs(Ball.y - offset - slide) < ReachY * .9f;
            }
            Hand hand = side == 0 ? handA : handB;
            shoot &= Pause <= 0 && hand.Busy <= 0 && Mathf.Abs(Ball.x - RodXs[rod]) < ReachX && Mathf.Abs(BallVelocity.x) < BotCalm;
            float lead = BotSpeed / Follow;
            return new TableInput(0, (slide + Mathf.Clamp(want - slide, -lead, lead)) / travel, shoot);
        }

        /// <summary>-1..1, spread evenly and never repeating as the count grows (golden ratio): no loop of equal rallies.</summary>
        private static float Offset(int count) => Mathf.Repeat(count * .618034f, 1) * 2 - 1;

        // ------------------------------------------------------------------ state

        public int StateLength => 29;

        /// <summary>
        /// 0-1 ball, 2-3 its velocity, 4-11 slides of rods 0-7, 12-13 seconds of swing and lock left (A, B), 14-15 swing
        /// already hit (A, B), 16-17 kick button held (A, B), 18-19 score A and B, 20 goals, 21 hits, 22 bounces, 23 pause,
        /// 24 rest of the step, 25 side the ball is thrown to, 26-27 clock and X of a ball that makes no way, 28 bounce lock.
        /// </summary>
        public void Write(float[] state)
        {
            state[0] = Ball.x; state[1] = Ball.y;
            state[2] = BallVelocity.x; state[3] = BallVelocity.y;
            for (int i = 0; i < Rods; i++) state[4 + i] = slides[i];
            state[12] = handA.Busy; state[13] = handB.Busy;
            state[14] = handA.Struck ? 1 : 0; state[15] = handB.Struck ? 1 : 0;
            state[16] = handA.Held ? 1 : 0; state[17] = handB.Held ? 1 : 0;
            state[18] = ScoreA; state[19] = ScoreB;
            state[20] = Goals; state[21] = Hits; state[22] = Bounces;
            state[23] = Pause; state[24] = rest; state[25] = receiver;
            state[26] = still; state[27] = stillX; state[28] = bounceLock;
        }

        public void Read(float[] state)
        {
            Ball = new Vector2(state[0], state[1]);
            BallVelocity = new Vector2(state[2], state[3]);
            for (int i = 0; i < Rods; i++) slides[i] = state[4 + i];
            handA = new Hand { Busy = state[12], Struck = state[14] > .5f, Held = state[16] > .5f };
            handB = new Hand { Busy = state[13], Struck = state[15] > .5f, Held = state[17] > .5f };
            ScoreA = (int)state[18]; ScoreB = (int)state[19];
            Goals = (int)state[20]; Hits = (int)state[21]; Bounces = (int)state[22];
            Pause = state[23]; rest = state[24]; receiver = (int)state[25];
            still = state[26]; stillX = state[27]; bounceLock = state[28];
        }
    }
}
