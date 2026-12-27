using NUnit.Framework;
using PlanetHarvest.Fun;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Air hockey without a scene (<see cref="AirHockeyRules"/>): host and guest compute the same game, the puck stays on
    /// the table and never gets stuck, goals count for the right side and the opponent can be beaten.
    /// </summary>
    public class AirHockeyRulesTests
    {
        private const float Step = AirHockeyRules.Step;
        private const float PuckX = AirHockeyRules.HalfWidth - AirHockeyRules.PuckRadius;
        private const float PuckY = AirHockeyRules.HalfLength - AirHockeyRules.PuckRadius;
        private static readonly TableInput HomeA = new TableInput(0, .8f), HomeB = new TableInput(0, -.8f);
        // Out of the way of a shot at the goal.
        private static readonly TableInput AsideA = new TableInput(-.44f, .3f), AsideB = new TableInput(-.44f, -.3f);

        private static float[] State(ITableGame game)
        {
            var state = new float[game.StateLength];
            game.Write(state);
            return state;
        }

        /// <summary>A running game with the puck and the mallets at a given place (layout of Write).</summary>
        private static AirHockeyRules Set(Vector2 puck, Vector2 velocity, Vector2 malletA, Vector2 malletB, int scoreA = 0, int scoreB = 0)
        {
            var game = new AirHockeyRules();
            float[] state = State(game);
            state[0] = puck.x; state[1] = puck.y; state[2] = velocity.x; state[3] = velocity.y;
            state[4] = malletA.x; state[5] = malletA.y; state[6] = malletB.x; state[7] = malletB.y;
            state[8] = scoreA; state[9] = scoreB;
            state[13] = 0;
            state[21] = puck.x; state[22] = puck.y;
            game.Read(state);
            return game;
        }

        /// <summary>Input that sweeps over the whole table and beyond, so the mallets hit, press and pin the puck.</summary>
        private static TableInput Sweep(float t, float phase) =>
            new TableInput(Mathf.Sin(t * 2.3f + phase) * .7f, Mathf.Sin(t * 1.7f + phase * 2) * 1.2f);

        private static void AssertOnTheTable(AirHockeyRules game, string when)
        {
            Vector2 puck = game.Puck;
            Assert.IsFalse(float.IsNaN(puck.x + puck.y + game.PuckVelocity.x + game.PuckVelocity.y), "NaN " + when);
            Assert.LessOrEqual(Mathf.Abs(puck.x), PuckX + 1e-4f, "side cushion " + when);
            if (Mathf.Abs(puck.x) > AirHockeyRules.GoalHalfWidth + 1e-4f)
                Assert.LessOrEqual(Mathf.Abs(puck.y), PuckY + 1e-4f, "end cushion " + when);
            Assert.Less(Mathf.Abs(puck.y), AirHockeyRules.HalfLength, "goal line " + when);
            Assert.LessOrEqual(game.PuckVelocity.magnitude, AirHockeyRules.PuckSpeed + 1e-3f, "speed " + when);
            if (game.Slipping) return;
            const float contact = AirHockeyRules.PuckRadius + AirHockeyRules.MalletRadius - 1e-3f;
            Assert.GreaterOrEqual((puck - game.MalletA).magnitude, contact, "puck inside mallet A " + when);
            Assert.GreaterOrEqual((puck - game.MalletB).magnitude, contact, "puck inside mallet B " + when);
        }

        [Test]
        public void EqualInputsGiveEqualGames()
        {
            var one = new AirHockeyRules();
            var two = new AirHockeyRules();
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
            var coarse = new AirHockeyRules();
            var fine = new AirHockeyRules();
            for (int i = 0; i < 300; i++)
            {
                TableInput a = Sweep(i, 0), b = Sweep(i, 1);
                for (int k = 0; k < 4; k++) coarse.Advance(1f / 30f, a, b);
                for (int k = 0; k < 16; k++) fine.Advance(1f / 120f, a, b);
                CollectionAssert.AreEqual(State(coarse), State(fine), "round " + i);
            }
        }

        [Test]
        public void TimeBelowOneStepIsKept()
        {
            var game = new AirHockeyRules();
            game.Advance(Step * .6f, HomeA, HomeB);
            Assert.AreEqual(AirHockeyRules.StartPause, game.Pause, 1e-6f, "not a full step yet");
            game.Advance(Step * .6f, HomeA, HomeB);
            Assert.AreEqual(AirHockeyRules.StartPause - Step, game.Pause, 1e-5f);
            Assert.AreEqual(Step * .2f, State(game)[14], 1e-5f, "the rest travels in the state");
        }

        [Test]
        public void AGuestContinuesTheGameOfTheHost()
        {
            var host = new AirHockeyRules();
            for (int i = 0; i < 5000; i++) host.Advance(.011f, host.Bot(0), host.Bot(1));
            var guest = new AirHockeyRules();
            guest.Read(State(host));
            CollectionAssert.AreEqual(State(host), State(guest));
            for (int i = 0; i < 2000; i++)
            {
                host.Advance(.011f, host.Bot(0), host.Bot(1));
                guest.Advance(.011f, guest.Bot(0), guest.Bot(1));
            }
            CollectionAssert.AreEqual(State(host), State(guest));
        }

        [Test]
        public void ThePuckLeavesTheTableOnlyThroughAGoal()
        {
            var game = new AirHockeyRules();
            for (int i = 0; i < 120 * 300; i++)
            {
                if (game.Over) game.Reset();
                // Two opponents, then two hands that press and pin without sense.
                bool wild = i > 120 * 150;
                game.Advance(Step, wild ? Sweep(i * Step, 0) : game.Bot(0), wild ? Sweep(i * Step, 1) : game.Bot(1));
                AssertOnTheTable(game, "in step " + i);
            }
        }

        [Test]
        public void MalletsStayInTheirHalfAndKeepTheirSpeedLimit()
        {
            var game = new AirHockeyRules();
            for (int i = 0; i < 3000; i++)
            {
                Vector2 wasA = game.MalletA;
                game.Advance(Step, new TableInput(i % 200 < 100 ? 9 : -9, i % 300 < 150 ? -9 : 9), new TableInput(9, 9));
                Assert.That(game.MalletA.y, Is.InRange(AirHockeyRules.MalletRadius - 1e-4f, AirHockeyRules.HalfLength - AirHockeyRules.MalletRadius + 1e-4f));
                Assert.That(game.MalletB.y, Is.InRange(-AirHockeyRules.HalfLength + AirHockeyRules.MalletRadius - 1e-4f, -AirHockeyRules.MalletRadius + 1e-4f));
                Assert.LessOrEqual(Mathf.Abs(game.MalletA.x), AirHockeyRules.HalfWidth - AirHockeyRules.MalletRadius + 1e-4f);
                if (game.Pause > 0 && game.Pause < .7f)
                    Assert.LessOrEqual((game.MalletA - wasA).magnitude, AirHockeyRules.MalletSpeed * Step + 1e-4f);
            }
        }

        [Test]
        public void AMovingMalletGivesThePuckItsSpeed()
        {
            var game = Set(new Vector2(0, .4f), Vector2.zero, new Vector2(0, .6f), new Vector2(-.4f, -.8f));
            int hits = game.Hits;
            for (int i = 0; i < 12; i++) game.Advance(Step, new TableInput(0, .1f), AsideB);
            Assert.Less(game.PuckVelocity.y, -3, "struck towards B");
            Assert.AreEqual(0, game.PuckVelocity.x, 1e-3f, "hit in the middle it flies straight");
            Assert.AreEqual(hits + 1, game.Hits, "one stroke is one hit");
        }

        [Test]
        public void ACushionReturnsThePuckALittleSlower()
        {
            var game = Set(new Vector2(.3f, .5f), new Vector2(3, 0), new Vector2(-.4f, .8f), new Vector2(-.4f, -.8f));
            int bounces = game.Bounces;
            for (int i = 0; i < 12; i++) game.Advance(Step, new TableInput(-.4f, .8f), new TableInput(-.4f, -.8f));
            Assert.That(game.PuckVelocity.x, Is.InRange(-2.75f, -2.4f));
            Assert.AreEqual(bounces + 1, game.Bounces);
        }

        [TestCase(1, 1, TestName = "AGoalAtTheEndOfACountsForB")]
        [TestCase(-1, 0, TestName = "AGoalAtTheEndOfBCountsForA")]
        public void AGoalCountsForTheOtherSide(int end, int scorer)
        {
            var game = Set(new Vector2(.05f, end * .8f), new Vector2(0, end * 4), new Vector2(-.44f, .3f), new Vector2(-.44f, -.3f));
            int goals = game.Goals;
            for (int i = 0; i < 30 && game.Goals == goals; i++) game.Advance(Step, AsideA, AsideB);
            Assert.AreEqual(goals + 1, game.Goals);
            Assert.AreEqual(scorer == 0 ? 1 : 0, game.ScoreA);
            Assert.AreEqual(scorer == 1 ? 1 : 0, game.ScoreB);
            Assert.AreEqual(end * AirHockeyRules.ServeY, game.Puck.y, 1e-4f, "the side that conceded plays on");
            Assert.AreEqual(AirHockeyRules.GoalPause, game.Pause, 1e-4f);
        }

        [Test]
        public void InThePauseThePuckWaitsAndTheMalletsMove()
        {
            var game = Set(new Vector2(0, .9f), new Vector2(0, 4), new Vector2(-.44f, .3f), new Vector2(-.44f, -.3f));
            for (int i = 0; i < 12; i++) game.Advance(Step, AsideA, AsideB);
            Vector2 puck = game.Puck, mallet = game.MalletA;
            for (int i = 0; i < 60; i++) game.Advance(Step, new TableInput(0, .36f), AsideB);
            Assert.Greater(game.Pause, 0);
            Assert.AreEqual(puck, game.Puck, "not even a mallet moves it now");
            Assert.Greater((game.MalletA - mallet).magnitude, .2f);
            AssertOnTheTable(game, "in the pause");
        }

        [Test]
        public void AMalletOnTheSpotOfTheNextPuckMakesRoom()
        {
            var spot = new TableInput(0, AirHockeyRules.ServeY);
            var game = Set(new Vector2(.1f, .9f), new Vector2(0, 4), new Vector2(0, AirHockeyRules.ServeY), new Vector2(-.44f, -.3f));
            for (int i = 0; i < 240; i++)
            {
                game.Advance(Step, spot, AsideB);
                AssertOnTheTable(game, "in step " + i);
            }
            Assert.AreEqual(1, game.ScoreB);
        }

        [Test]
        public void FiveGoalsEndTheGameAndResetStartsANewOne()
        {
            var game = Set(new Vector2(0, -.9f), new Vector2(0, -4), new Vector2(-.44f, .3f), new Vector2(-.44f, -.3f), 4, 4);
            Assert.AreEqual(-1, game.Winner);
            for (int i = 0; i < 12; i++) game.Advance(Step, AsideA, AsideB);
            Assert.IsTrue(game.Over);
            Assert.AreEqual(0, game.Winner);
            float[] end = State(game);
            game.Advance(1, HomeA, HomeB);
            CollectionAssert.AreEqual(end, State(game), "nothing moves after the end");

            int goals = game.Goals;
            game.Reset();
            Assert.IsFalse(game.Over);
            Assert.AreEqual(-1, game.Winner);
            Assert.AreEqual(0, game.ScoreA + game.ScoreB);
            Assert.AreEqual(goals, game.Goals, "counters only grow");
            Assert.AreEqual(Vector2.zero, game.Puck);
        }

        [Test]
        public void TheFirstPuckGoesToTheSidesInTurn()
        {
            var game = new AirHockeyRules();
            float[] first = new float[2];
            for (int round = 0; round < 2; round++)
            {
                for (int i = 0; i < 110; i++) game.Advance(Step, HomeA, HomeB);
                first[round] = game.Puck.y;
                game.Reset();
            }
            Assert.Greater(Mathf.Abs(first[0]), .01f);
            Assert.Less(first[0] * first[1], 0);
        }

        [TestCase(.46f, .96f)]
        [TestCase(-.46f, .96f)]
        [TestCase(.46f, .5f)]
        public void APinnedPuckSlipsFree(float x, float y)
        {
            // The hand keeps pressing into the cushion for good.
            var game = Set(new Vector2(x, y), Vector2.zero, new Vector2(x * .7f, y - .12f), new Vector2(0, -.8f));
            var press = new TableInput(x, y);
            float farthest = 0;
            for (int i = 0; i < 180; i++)
            {
                game.Advance(Step, press, HomeB);
                AssertOnTheTable(game, "in step " + i);
                farthest = Mathf.Max(farthest, (game.Puck - new Vector2(x, y)).magnitude);
            }
            Assert.Greater(farthest, .25f, "it came out from behind the mallet");
        }

        [Test]
        public void ARestingPuckIsPushedToTheMiddle()
        {
            var game = Set(new Vector2(.4f, .9f), Vector2.zero, new Vector2(0, .3f), new Vector2(0, -.8f));
            var wait = new TableInput(0, .3f);
            for (int i = 0; i < 120 * 6; i++) game.Advance(Step, wait, HomeB);
            Assert.AreEqual(.9f, game.Puck.y, 1e-4f, "not before its time");
            for (int i = 0; i < 180; i++) game.Advance(Step, wait, HomeB);
            Assert.Less(game.Puck.magnitude, .8f);
        }

        [Test]
        public void TwoOpponentsFinishALivelyGame()
        {
            var game = new AirHockeyRules();
            float seconds = 0;
            for (; seconds < 600 && !game.Over; seconds += 1f / 60f) game.Advance(1f / 60f, game.Bot(0), game.Bot(1));
            Assert.IsTrue(game.Over, "a winner within ten minutes");
            Assert.Greater(game.Hits / seconds, .5f, "at least one hit in two seconds");
        }

        [TestCase(0)]
        [TestCase(1)]
        public void AMalletThatNeverMovesLosesToTheOpponent(int still)
        {
            var game = new AirHockeyRules();
            for (float t = 0; t < 600 && !game.Over; t += 1f / 60f)
                game.Advance(1f / 60f, still == 0 ? HomeA : game.Bot(0), still == 1 ? HomeB : game.Bot(1));
            Assert.AreEqual(1 - still, game.Winner);
        }

        [Test]
        public void BrokenInputNeverReachesTheState()
        {
            var game = new AirHockeyRules();
            var broken = new TableInput(float.NaN, float.PositiveInfinity);
            for (int i = 0; i < 600; i++) game.Advance(Step, broken, new TableInput(float.NegativeInfinity, float.NaN));
            game.Advance(float.NaN, HomeA, HomeB);
            game.Advance(-1, HomeA, HomeB);
            game.Advance(float.PositiveInfinity, HomeA, HomeB);
            foreach (float value in State(game)) Assert.IsFalse(float.IsNaN(value) || float.IsInfinity(value));
        }
    }
}
