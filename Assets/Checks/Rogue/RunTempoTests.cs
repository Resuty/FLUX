using System;
using System.Numerics;
using NUnit.Framework;

namespace FluxSwarm
{
    public sealed class RunTempoTests
    {
        [Test]
        public void OpeningDamageAndAttackCadenceAllowTimeToReact()
        {
            var game = new RunBattle(seed: 0);
            for (int i = 0; i < 120; i++) game.Step(new RunInput(new Vector2(120, 300), true));
            Assert.That(32f - game.Enemies[0].Health, Is.InRange(7f, 10f));
            game.Reset();
            var idle = new RunInput(Swarm.Center);
            while (game.Tick < RunBattle.SafeTicks) game.Step(idle);
            var first = game.Warning;
            Assert.AreEqual(192, first.ImpactTick - first.StartTick);
            while (game.Tick < RunBattle.SafeTicks + 432) game.Step(idle);
            Assert.AreEqual(432, game.Warning.StartTick - first.StartTick);
        }

        [Test]
        public void OnlyChosenSpeedCardsRaiseTheLimit()
        {
            var skipped = new RunDraft(4);
            var raised = new RunDraft(4);
            for (int i = 0; i < RunBattle.RewardCount; i++)
            {
                if (i % 3 == 0) CollectionAssert.Contains(skipped.Options, RunCard.Speed);
                skipped = skipped.Select(skipped.Options[0] == RunCard.Speed ? skipped.Options[1] : skipped.Options[0]);
                Assert.AreEqual(900, skipped.SpeedLimit);
                if (i < 9 && i % 3 == 0) raised = raised.Select(RunCard.Speed);
                else raised = raised.Select(raised.Options[0] == RunCard.Speed ? raised.Options[1] : raised.Options[0]);
                Assert.AreEqual(900 + 400 * Math.Min(3, i / 3 + 1), raised.SpeedLimit);
                if (i >= 6) CollectionAssert.DoesNotContain(raised.Options, RunCard.Speed);
            }
        }

        [Test]
        public void ReinforcementsOverlapWithoutOpeningAnotherDraftAndDropsHeal()
        {
            var game = new RunBattle(seed: 0);
            int turn = 0, healed = 0, waves = 0;
            bool sawPickup = false, sawAdds = false;
            while (game.Page == RunPage.Battle && game.Tick < 108000)
            {
                var aim = RunRoute.Aim(game, turn++);
                var from = game.Aim;
                for (int i = 0; i < 84 && game.Page == RunPage.Battle; i++)
                {
                    int batch = game.Batch, health = game.Health, count = game.Enemies.Count;
                    var input = RunRoute.Move(from, aim, i);
                    game.Step(input);
                    if (game.Batch > batch)
                    {
                        Assert.AreEqual(RunPage.Battle, game.Page);
                        Assert.IsEmpty(game.Offers);
                        Assert.AreEqual(game.Wave - 1, game.Draft.Picks.Count);
                        if (game.BossWave) sawAdds = true;
                        else
                        {
                            Assert.Greater(game.Enemies.Count, count);
                            if (game.Wave == 1 && game.Batch == 2) Assert.AreEqual(2, game.Kills);
                            for (int j = count; j < game.Enemies.Count; j++) Assert.AreEqual(j, game.Enemies[j].Id);
                        }
                    }
                    if (!sawPickup && game.Pickups.Count > 0)
                    {
                        sawPickup = true;
                        Assert.AreEqual(4, game.Kills);
                        var item = game.Pickups[0];
                        game.SetPaused(true);
                        game.Step(input);
                        Assert.AreEqual(item.SpawnTick, game.Tick);
                        Assert.AreEqual(item, game.Pickups[0]);
                        game.SetPaused(false);
                    }
                    if (game.Healed > 0)
                    {
                        int damage = 0;
                        foreach (var e in game.Events)
                            if (e.Kind == RunDamageKind.EnemyAttack) damage += (int)e.Amount;
                        Assert.AreEqual(health + game.Healed - damage, game.Health);
                        Assert.LessOrEqual(health + game.Healed, RunHealth.Maximum);
                        healed += game.Healed;
                    }
                }
                if (game.Page == RunPage.WallChoice) game.ChooseWalls(LabField.WallRule.Rebound);
                if (game.Page != RunPage.Intermission) continue;
                if (!game.BossWave)
                {
                    waves++;
                    Assert.AreEqual(game.Wave < 10 ? 3 : 4, game.Batch);
                    Assert.AreEqual(game.BatchCount, game.Batch);
                    foreach (var enemy in game.Enemies) Assert.IsFalse(enemy.Alive);
                }
                if (game.Wave == 1)
                {
                    var copy = game.Capture().Play();
                    Assert.IsTrue(copy.Choose(RunCard.Speed));
                    float peak = 0;
                    for (int i = 0; i < 120; i++)
                    {
                        copy.Step(new RunInput(new Vector2(10, 10), true));
                        foreach (var s in copy.Swords) peak = Math.Max(peak, s.Velocity.Length());
                    }
                    Assert.AreEqual(1300, peak, .01f);
                }
                Assert.IsTrue(game.Choose(RunRoute.Pick(game)));
                Assert.AreEqual(900 + 400 * game.Draft.Level(RunCard.Speed), game.Draft.SpeedLimit);
            }
            Assert.AreEqual(RunPage.Victory, game.Page);
            Assert.AreEqual(13, waves);
            Assert.IsTrue(sawAdds && sawPickup);
            Assert.Greater(healed, 0);
            TestContext.WriteLine($"Kills {game.Kills}, restored {healed}, final HP {game.Health}");
            game.Reset();
            Assert.AreEqual(1, game.Batch);
            Assert.IsEmpty(game.Pickups);
        }
    }
}
