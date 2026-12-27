using NUnit.Framework;
using PlanetHarvest.Fun;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Table football without a scene (<see cref="FoosballRules"/>): host and guest compute the same game, rods keep their
    /// travel, a kick shoots once towards the other goal, dead balls come back and the opponent can be beaten.
    /// </summary>
    public class FoosballRulesTests
    {
        private const float Step = FoosballRules.Step;
        private const float BallX = FoosballRules.HalfLength - FoosballRules.BallRadius;
        private const float BallY = FoosballRules.HalfWidth - FoosballRules.BallRadius;
        private const int StrikerA = 3, StrikerB = 7;
        private static readonly TableInput Still = default, Kick = new TableInput(0, 0, true);

        private static float[] State(ITableGame game)
        {
            var state = new float[game.StateLength];
            game.Write(state);
            return state;
        }

        /// <summary>A running game with the ball at a given place and all rods in the middle (layout of Write).</summary>
        private static FoosballRules Set(Vector2 ball, Vector2 velocity, int scoreA = 0, int scoreB = 0)
        {
            var game = new FoosballRules();
            float[] state = State(game);
            state[0] = ball.x; state[1] = ball.y; state[2] = velocity.x; state[3] = velocity.y;
            state[18] = scoreA; state[19] = scoreB;
            state[23] = 0;
            state[27] = ball.x;
            game.Read(state);
            return game;
        }

        /// <summary>Input that slides over the whole travel and beyond and kicks in a different rhythm.</summary>
        private static TableInput Sweep(float t, float phase) =>
            new TableInput(0, Mathf.Sin(t * 5.3f + phase) * 1.3f, Mathf.Sin(t * 7.1f + phase * 2) > .3f);

        private static void AssertOnTheField(FoosballRules game, string when)
        {
            Vector2 ball = game.Ball;
            Assert.IsFalse(float.IsNaN(ball.x + ball.y + game.BallVelocity.x + game.BallVelocity.y), "NaN " + when);
            Assert.LessOrEqual(Mathf.Abs(ball.y), BallY + 1e-4f, "side wall " + when);
            if (Mathf.Abs(ball.y) > FoosballRules.GoalHalfWidth + 1e-4f)
                Assert.LessOrEqual(Mathf.Abs(ball.x), BallX + 1e-4f, "end wall " + when);
            Assert.Less(Mathf.Abs(ball.x), FoosballRules.HalfLength, "goal line " + when);
            Assert.LessOrEqual(game.BallVelocity.magnitude, FoosballRules.BallSpeed + 1e-3f, "speed " + when);
        }

        [Test]
        public void EqualInputsGiveEqualGames()
        {
            var one = new FoosballRules();
            var two = new FoosballRules();
            for (int i = 0; i < 6000; i++)
            {
                TableInput a = Sweep(i * Step, 0), b = Sweep(i * Step, 1);
                one.Advance(Step, a, b);
                two.Advance(Step, a, b);
            }
            Assert.Greater(one.Hits, 0, "the game was played");
            CollectionAssert.AreEqual(State(one), State(two));
        }

        [Test]
        public void TheCutOfTheTimeDoesNotMatter()
        {
            var coarse = new FoosballRules();
            var fine = new FoosballRules();
            for (int i = 0; i < 300; i++)
            {
                TableInput a = Sweep(i, 0), b = Sweep(i, 1);
                for (int k = 0; k < 4; k++) coarse.Advance(1f / 30f, a, b);
                for (int k = 0; k < 16; k++) fine.Advance(1f / 120f, a, b);
                CollectionAssert.AreEqual(State(coarse), State(fine), "round " + i);
            }
        }

        [Test]
        public void AGuestContinuesTheGameOfTheHostEvenInASwing()
        {
            var host = new FoosballRules();
            for (int i = 0; i < 3000; i++) host.Advance(.011f, host.Bot(0), host.Bot(1));
            for (int i = 0; i < 500 && host.Spin(0) == 0; i++) host.Advance(.011f, Sweep(i * .011f, 0), host.Bot(1));
            Assert.AreNotEqual(0, host.Spin(0), "handed over in the middle of a kick");
            var guest = new FoosballRules();
            guest.Read(State(host));
            CollectionAssert.AreEqual(State(host), State(guest));
            for (int i = 0; i < 1500; i++)
            {
                TableInput a = Sweep(i * .011f, 0);
                host.Advance(.011f, a, host.Bot(1));
                guest.Advance(.011f, a, guest.Bot(1));
            }
            CollectionAssert.AreEqual(State(host), State(guest));
        }

        [Test]
        public void TheRodsMirrorEachOther()
        {
            for (int rod = 0; rod < 4; rod++)
            {
                Assert.AreEqual(0, FoosballRules.RodSide(rod));
                Assert.AreEqual(1, FoosballRules.RodSide(rod + 4));
                Assert.AreEqual(-FoosballRules.RodX(rod), FoosballRules.RodX(rod + 4), 1e-6f);
                Assert.AreEqual(FoosballRules.RodTravel(rod), FoosballRules.RodTravel(rod + 4));
                int count = FoosballRules.FigureCount(rod);
                Assert.AreEqual(count, FoosballRules.FigureCount(rod + 4));
                float outermost = FoosballRules.FigureOffset(rod, count - 1) + FoosballRules.RodTravel(rod) + FoosballRules.FigureHalfWidth;
                Assert.Less(outermost, FoosballRules.HalfWidth, "no figure reaches into the wall");
            }
        }

        [Test]
        public void EveryRodKeepsItsTravelAndItsSpeedLimit()
        {
            var game = new FoosballRules();
            var was = new float[FoosballRules.Rods];
            for (int i = 0; i < 600; i++)
            {
                for (int rod = 0; rod < was.Length; rod++) was[rod] = game.Slide(rod);
                game.Advance(Step, new TableInput(0, i < 300 ? 7 : -7), new TableInput(0, i < 300 ? -.5f : .5f));
                for (int rod = 0; rod < was.Length; rod++)
                {
                    Assert.LessOrEqual(Mathf.Abs(game.Slide(rod)), FoosballRules.RodTravel(rod) + 1e-5f);
                    Assert.LessOrEqual(Mathf.Abs(game.Slide(rod) - was[rod]), FoosballRules.SlideSpeed * Step + 1e-5f);
                }
            }
            for (int rod = 0; rod < 4; rod++)
            {
                Assert.AreEqual(-FoosballRules.RodTravel(rod), game.Slide(rod), 1e-3f, "a full slide uses the whole travel");
                Assert.AreEqual(FoosballRules.RodTravel(rod + 4) * .5f, game.Slide(rod + 4), 1e-3f, "half a slide uses half of it");
            }
        }

        [Test]
        public void TheBallLeavesTheFieldOnlyThroughAGoal()
        {
            var game = new FoosballRules();
            for (int i = 0; i < 120 * 300; i++)
            {
                if (game.Over) game.Reset();
                bool wild = i > 120 * 150;
                game.Advance(Step, wild ? Sweep(i * Step, 0) : game.Bot(0), wild ? Sweep(i * Step, 1) : game.Bot(1));
                AssertOnTheField(game, "in step " + i);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        public void AKickSendsABallInReachTowardsTheOtherGoal(int side)
        {
            float forward = side == 0 ? 1 : -1;
            float rod = FoosballRules.RodX(side == 0 ? StrikerA : StrikerB);
            var game = Set(new Vector2(rod + forward * .04f, 0), Vector2.zero);
            int hits = game.Hits;
            for (int i = 0; i < 8; i++) game.Advance(Step, side == 0 ? Kick : Still, side == 1 ? Kick : Still);
            Assert.AreEqual(hits + 1, game.Hits);
            Assert.Greater(game.BallVelocity.x * forward, 2.8f);
            Assert.Greater((game.Ball.x - rod) * forward, .04f);
        }

        [Test]
        public void AKickMissesABallOutOfReach()
        {
            var game = Set(new Vector2(FoosballRules.RodX(StrikerA) + .04f, .09f), Vector2.zero);
            int hits = game.Hits;
            for (int i = 0; i < 40; i++) game.Advance(Step, Kick, Still);
            Assert.AreEqual(hits, game.Hits);
            Assert.AreEqual(Vector2.zero, game.BallVelocity);
        }

        [Test]
        public void TheEdgeOfTheFootGivesTheShotASlant()
        {
            var game = Set(new Vector2(FoosballRules.RodX(StrikerA) + .04f, .02f), Vector2.zero);
            for (int i = 0; i < 8; i++) game.Advance(Step, Kick, Still);
            Assert.Greater(game.BallVelocity.y, .2f);
        }

        [Test]
        public void OnlyANewPressKicksAndNotBeforeTheLockIsOver()
        {
            var game = Set(new Vector2(0, 0), Vector2.zero);
            game.Advance(Step, Kick, Still);
            int swing = Mathf.RoundToInt(FoosballRules.SwingSeconds / Step), locked = Mathf.RoundToInt(FoosballRules.SwingLock / Step);
            float least = 0, most = 0;
            for (int i = 0; i < swing + 1; i++)
            {
                game.Advance(Step, Kick, Still);
                least = Mathf.Min(least, game.Spin(0));
                most = Mathf.Max(most, game.Spin(0));
                Assert.AreEqual(0, game.Spin(4), "the other side does not swing");
            }
            Assert.Less(least, -35, "wound up");
            Assert.Greater(most, 45, "swung through");
            Assert.AreEqual(0, game.Spin(0), "upright again");

            game.Advance(Step, Still, Still);
            for (int i = 0; i < 3; i++) game.Advance(Step, Kick, Still);
            Assert.AreEqual(0, game.Spin(0), "a press within the lock is lost");
            for (int i = 0; i < locked + 5; i++) game.Advance(Step, Kick, Still);
            Assert.AreEqual(0, game.Spin(0), "a held button never kicks again");
            game.Advance(Step, Still, Still);
            for (int i = 0; i < 4; i++) game.Advance(Step, Kick, Still);
            Assert.AreNotEqual(0, game.Spin(0), "a new press does");
        }

        [Test]
        public void AHangingFigureStopsAFastBall()
        {
            // Straight at the goalkeeper of B, faster than any shot.
            var game = Set(new Vector2(.45f, 0), new Vector2(FoosballRules.BallSpeed, 0));
            int bounces = game.Bounces, goals = game.Goals;
            for (int i = 0; i < 12; i++) game.Advance(Step, Still, Still);
            Assert.AreEqual(goals, game.Goals);
            Assert.Less(game.BallVelocity.x, -1);
            Assert.AreEqual(bounces + 1, game.Bounces);
        }

        [TestCase(1, 0, TestName = "AGoalAtTheEndOfBCountsForSideA")]
        [TestCase(-1, 1, TestName = "AGoalAtTheEndOfACountsForSideB")]
        public void AGoalCountsForTheShootingSideAndThePauseFollows(int end, int scorer)
        {
            var game = Set(new Vector2(end * .57f, .05f), new Vector2(end * 3, 0));
            int goals = game.Goals;
            for (int i = 0; i < 4; i++) game.Advance(Step, Still, Still);
            Assert.AreEqual(goals + 1, game.Goals);
            Assert.AreEqual(scorer == 0 ? 1 : 0, game.ScoreA);
            Assert.AreEqual(scorer == 1 ? 1 : 0, game.ScoreB);
            Assert.Greater(game.Pause, FoosballRules.GoalPause - .1f);
            Assert.AreEqual(Vector2.zero, game.Ball);

            for (int i = 0; i < 60; i++) game.Advance(Step, new TableInput(0, 1), Still);
            Assert.AreEqual(Vector2.zero, game.Ball, "the ball waits");
            Assert.AreEqual(FoosballRules.RodTravel(0), game.Slide(0), 1e-3f, "the rods do not");
            while (game.Pause > 0) game.Advance(Step, Still, Still);
            game.Advance(Step, Still, Still);
            Assert.Greater(game.Ball.x * end, 0, "thrown towards the side that conceded");
        }

        [Test]
        public void FiveGoalsEndTheGameAndResetStartsANewOne()
        {
            var game = Set(new Vector2(-.57f, .05f), new Vector2(-3, 0), 4, 4);
            Assert.AreEqual(-1, game.Winner);
            for (int i = 0; i < 4; i++) game.Advance(Step, Still, Still);
            Assert.IsTrue(game.Over);
            Assert.AreEqual(1, game.Winner);
            float[] end = State(game);
            game.Advance(1, Kick, Kick);
            CollectionAssert.AreEqual(end, State(game), "nothing moves after the end");

            int goals = game.Goals;
            game.Reset();
            Assert.IsFalse(game.Over);
            Assert.AreEqual(-1, game.Winner);
            Assert.AreEqual(0, game.ScoreA + game.ScoreB);
            Assert.AreEqual(goals, game.Goals, "counters only grow");
        }

        [Test]
        public void ADeadBallIsThrownInAgain()
        {
            var dead = new Vector2(.45f, .3f);
            Assert.IsFalse(FoosballRules.Reachable(dead));
            var game = Set(dead, Vector2.zero);
            int steps = Mathf.RoundToInt(FoosballRules.DeadSeconds / Step);
            for (int i = 0; i < steps - 12; i++) game.Advance(Step, Still, Still);
            Assert.AreEqual(dead, game.Ball, "not before its time");
            for (int i = 0; i < 24; i++) game.Advance(Step, Still, Still);
            Assert.AreEqual(Vector2.zero, game.Ball);
            Assert.Greater(game.Pause, 0);
            Assert.AreEqual(0, game.ScoreA + game.ScoreB);
        }

        [Test]
        public void ABallNobodyPlaysWaitsLongerButNotForever()
        {
            var ball = new Vector2(FoosballRules.RodX(StrikerA) + .04f, 0);
            Assert.IsTrue(FoosballRules.Reachable(ball, 0));
            Assert.IsFalse(FoosballRules.Reachable(ball, 1));
            var game = Set(ball, Vector2.zero);
            for (int i = 0; i < 120 * 9; i++) game.Advance(Step, Still, Still);
            Assert.AreEqual(ball, game.Ball, "time enough to take aim");
            for (int i = 0; i < 180; i++) game.Advance(Step, Still, Still);
            Assert.AreEqual(Vector2.zero, game.Ball);
        }

        [Test]
        public void AFootDoesNotPinTheBallToTheWall()
        {
            // The outer striker slides over the ball at the side wall.
            var game = Set(new Vector2(FoosballRules.RodX(StrikerA), BallY), Vector2.zero);
            for (int i = 0; i < 120; i++)
            {
                game.Advance(Step, new TableInput(0, 1), Still);
                AssertOnTheField(game, "in step " + i);
            }
            Assert.Greater(Mathf.Abs(game.Ball.x - FoosballRules.RodX(StrikerA)), FoosballRules.FigureHalfDepth + FoosballRules.BallRadius - 1e-3f);
        }

        [Test]
        public void TwoOpponentsFinishALivelyGame()
        {
            var game = new FoosballRules();
            float seconds = 0;
            for (; seconds < 600 && !game.Over; seconds += 1f / 60f) game.Advance(1f / 60f, game.Bot(0), game.Bot(1));
            Assert.IsTrue(game.Over, "a winner within ten minutes");
            Assert.Greater(game.Hits / seconds, .4f, "a shot every few seconds");
        }

        [TestCase(0)]
        [TestCase(1)]
        public void ASideThatNeverMovesLosesToTheOpponent(int still)
        {
            var game = new FoosballRules();
            for (float t = 0; t < 600 && !game.Over; t += 1f / 60f)
                game.Advance(1f / 60f, still == 0 ? Still : game.Bot(0), still == 1 ? Still : game.Bot(1));
            Assert.AreEqual(1 - still, game.Winner);
        }

        [Test]
        public void BrokenInputNeverReachesTheState()
        {
            var game = new FoosballRules();
            for (int i = 0; i < 600; i++)
                game.Advance(Step, new TableInput(float.NaN, float.NaN, i % 60 < 30), new TableInput(0, float.PositiveInfinity));
            game.Advance(float.NaN, Still, Still);
            game.Advance(-1, Still, Still);
            game.Advance(float.PositiveInfinity, Still, Still);
            foreach (float value in State(game)) Assert.IsFalse(float.IsNaN(value) || float.IsInfinity(value));
        }
    }
}
