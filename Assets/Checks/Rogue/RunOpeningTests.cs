using System;
using System.Numerics;
using NUnit.Framework;
using WallRule = FluxSwarm.LabField.WallRule;

namespace FluxSwarm
{
    public sealed class RunOpeningTests
    {
        [Test]
        public void OpeningLimitsBothForcesAndSlidesAlongWalls()
        {
            var game = new RunBattle(seed: 0);
            var left = new RunInput(new Vector2(120, 300), true);
            for (int i = 0; i < 120; i++) game.Step(left);
            Assert.That(game.Enemies[0].Health, Is.InRange(1f, 31.99f));
            TestContext.WriteLine($"First target after 1s: {game.Enemies[0].Health:F2} HP");
            game.Reset();
            for (int i = 0; i < 120; i++)
                game.Step(new RunInput(Swarm.Center + new Vector2(450 * MathF.Cos(i * .05f), 230 * MathF.Sin(i * .05f)), true));
            TestContext.WriteLine($"Circle after 1s: {game.Kills} kills");
            Assert.LessOrEqual(game.Kills, 1);

            game.Reset();
            bool touched = false;
            float peak = 0;
            for (int i = 0; i < 180; i++)
            {
                game.Step(new RunInput(Swarm.Center, false, true));
                foreach (var s in game.Swords)
                {
                    peak = Math.Max(peak, s.Velocity.Length());
                    if (s.ImpactTick != game.Tick) continue;
                    touched = true;
                    Assert.AreEqual(0, Vector2.Dot(s.Velocity, s.ImpactNormal), .001f);
                }
            }
            Assert.IsTrue(touched);
            Assert.That(peak, Is.InRange(Swarm.MinImpact, 901f));
            Assert.AreEqual(0, game.Pinned);
        }

        [TestCase(WallRule.Rebound)]
        [TestCase(WallRule.Pin)]
        public void BossUnlocksOneRuleAndKeepsAllFourteenRewards(WallRule rule)
        {
            var game = new RunBattle(seed: 0);
            int turn = 0;
            Assert.IsFalse(game.ChooseWalls(rule));
            while (game.Page == RunPage.Battle && game.Tick < 120 * 900)
            {
                var input = RunRoute.Aim(game, turn++);
                var from = game.Aim;
                for (int i = 0; i < 84 && game.Page == RunPage.Battle; i++)
                    game.Step(RunRoute.Move(from, input, i));
                if (game.Page == RunPage.WallChoice)
                {
                    Assert.AreEqual(3, game.Wave);
                    Assert.AreEqual(RunKind.Boss, game.Enemies[0].Kind);
                    Assert.IsFalse(game.Enemies[0].Alive);
                    Assert.IsNull(game.Walls);
                    Assert.IsEmpty(game.Offers);
                    Assert.IsFalse(game.NextWave());
                    Assert.IsFalse(game.ChooseWalls((WallRule)99));
                    var before = game.Capture();
                    int tick = game.Tick, health = game.Health;
                    var swords = game.Swords;
                    Assert.AreEqual(2, before.Choices.Count);
                    game.Step(input);
                    Assert.IsTrue(game.ChooseWalls(rule));
                    Assert.IsFalse(game.ChooseWalls(rule == WallRule.Pin ? WallRule.Rebound : WallRule.Pin));
                    Assert.AreEqual(tick, game.Tick);
                    Assert.AreEqual(health, game.Health);
                    Assert.AreSame(swords, game.Swords);
                    CollectionAssert.AreEqual(before.Choices, game.Draft.Picks);
                    Assert.AreEqual(RunPage.WallChoice, before.Play().Page);
                    Assert.AreEqual(RunPage.Intermission, game.Capture().Play().Page);
                }
                if (game.Page != RunPage.Intermission) continue;
                Assert.AreEqual(3, game.Offers.Count);
                foreach (RunCard card in game.Offers)
                {
                    if (game.Wave < 3) Assert.GreaterOrEqual((int)card, 6);
                    if ((int)card < 6) Assert.AreEqual(rule, (int)card < 3 ? WallRule.Rebound : WallRule.Pin);
                }
                Assert.IsTrue(game.Choose(RunRoute.Pick(game)));
            }
            var record = game.Capture();
            TestContext.WriteLine($"{rule} {game.Page} wave {game.Wave} tick {game.Tick} HP {game.Health}");
            TestContext.WriteLine("starts " + string.Join(",", record.WaveStarts));
            TestContext.WriteLine("choices " + string.Join(",", record.Choices));
            Assert.AreEqual(RunPage.Victory, game.Page);
            Assert.AreEqual(14, record.Choices.Count);
            Assert.AreEqual(record.WaveStarts[2], record.WallChoiceTick);
            Assert.IsNull(record.Play(record.WaveStarts[2] - 1).Walls);
            var copy = record.Play();
            Assert.AreEqual(rule, copy.Walls);
            Assert.AreEqual(game.Page, copy.Page);
            Assert.AreEqual(game.Health, copy.Health);
            CollectionAssert.AreEqual(game.Swords, copy.Swords);
            game.Reset();
            Assert.IsNull(game.Walls);
            Assert.IsNull(game.Capture().WallChoiceTick);
            Assert.IsEmpty(game.Draft.Picks);
            Assert.IsFalse(game.ChooseWalls(rule));
        }
    }
}
