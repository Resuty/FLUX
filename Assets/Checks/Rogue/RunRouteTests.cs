using System;
using System.Numerics;
using WallRule = FluxSwarm.LabField.WallRule;
using NUnit.Framework;

namespace FluxSwarm
{
    // 0.5秒ごとに狙いを変え、最初の0.25秒で敵の奥まで動かす。5ステップ離してから吸引または反発する。
    // 操作と選択肢だけで進め、敵や乱数の状態には書き込まない。
    static class RunRoute
    {
        static readonly RunCard[] Priority = {
            RunCard.Discharge, RunCard.Ignite, RunCard.Plasma, RunCard.Growth, RunCard.Arc,
            RunCard.Speed, RunCard.Sharp, RunCard.Frost, RunCard.Cryo, RunCard.Shock,
            RunCard.Aftershock, RunCard.Resonance, RunCard.Momentum, RunCard.Voltage, RunCard.Charge
        };

        public static RunCard Pick(RunBattle game)
        {
            foreach (RunCard preferred in Priority)
                foreach (RunCard offer in game.Offers)
                    if (offer == preferred) return preferred;
            return game.Offers[0];
        }

        public static RunInput Aim(RunBattle game, int turn)
        {
            Vector2 center = Vector2.Zero;
            foreach (var sword in game.Swords) center += sword.Position;
            center /= game.Swords.Count;
            RunEnemy target = null;
            float best = float.NegativeInfinity;
            foreach (var e in game.Enemies)
            {
                if (!e.Alive) continue;
                float score = Vector2.Distance(e.Position, center);
                if (e.Kind == RunKind.Boss) score += 2000;
                if (e.Kind == RunKind.Field) score += 650;
                if (game.Warning?.Source == e.Id) score += 200;
                if (score <= best) continue;
                target = e;
                best = score;
            }
            Vector2 delta = target.Position - center;
            Vector2 dir = delta.Length() > 1 ? Vector2.Normalize(delta) : Vector2.UnitY;
            bool close = delta.Length() < 170;
            if (game.Pinned < game.Swords.Count / 2 && (turn % 5 == 4 || close && turn % 2 == 0))
                return new RunInput(center, false, true);
            Vector2 point = target.Position + dir * 160;
            if (target.Shielded)
            {
                Vector2 side = new Vector2(-target.Facing.Y, target.Facing.X);
                point = Vector2.Dot(target.Facing, delta) > 0 ? target.Position + target.Facing * 160 :
                    target.Position - target.Facing * 180 + side * (turn % 2 == 0 ? 60 : -60);
            }
            else if (close) point = target.Position + new Vector2(dir.Y, -dir.X) * 230;
            return new RunInput(Vector2.Clamp(point, new Vector2(5), new Vector2(1195, 595)), true);
        }

        public static RunInput Move(Vector2 from, RunInput aim, int step)
        {
            Vector2 point = Vector2.Lerp(from, aim.Aim, Math.Min(1f, (step + 1) / 30f));
            return new RunInput(point, step >= 5 && aim.Left, step >= 5 && aim.Right);
        }
    }

    public sealed class RunRouteTests
    {
        [TestCase(WallRule.Rebound)]
        [TestCase(WallRule.Pin)]
        public void MouseOnlyVictoryReplayAndDefeatAfterRestart(WallRule walls)
        {
            var game = new RunBattle(walls, 0);
            int turns = 0, wallHits = 0, lightning = 0;
            var hits = new int[5];
            var damage = new double[Enum.GetValues(typeof(RunDamageKind)).Length];
            while (game.Page == RunPage.Battle && game.Tick < 120 * 900)
            {
                var aim = RunRoute.Aim(game, turns++);
                Vector2 from = game.Aim;
                for (int i = 0; i < 60 && game.Page == RunPage.Battle; i++)
                {
                    game.Step(RunRoute.Move(from, aim, i));
                    foreach (var e in game.Events)
                    {
                        if (e.Kind == RunDamageKind.EnemyAttack) hits[(int)e.Amount / 5]++;
                        else damage[(int)e.Kind] += e.Amount;
                        if (e.Kind == RunDamageKind.Lightning) lightning++;
                        if (e.Kind == (walls == WallRule.Pin ? RunDamageKind.RecallShock : RunDamageKind.WallShock))
                            wallHits++;
                        if (e.Kind == RunDamageKind.Shatter && game.Enemies[e.Target].Kind == RunKind.Boss)
                            Assert.LessOrEqual(e.Amount, 24f);
                    }
                }
                if (game.Page != RunPage.Intermission) continue;
                Assert.AreEqual(3, game.Offers.Count);
                Assert.AreEqual(game.Wave - 1, game.Draft.Picks.Count);
                Assert.IsTrue(game.Choose(RunRoute.Pick(game)));
            }
            RunReplay record = game.Capture();
            TestContext.WriteLine($"{walls} seed {record.Seed} {game.Page} wave {game.Wave} ticks {game.Tick} HP {game.Health} kills {game.Kills}");
            TestContext.WriteLine("waves " + string.Join(",", record.WaveStarts));
            TestContext.WriteLine("picks " + string.Join(",", record.Choices));
            TestContext.WriteLine("hits 0/5/10/15/20 " + string.Join(",", hits));
            TestContext.WriteLine("raw damage by RunDamageKind " + string.Join(",", damage));
            Assert.AreEqual(RunPage.Victory, game.Page);
            Assert.AreEqual(15, game.Wave);
            Assert.AreEqual(14, record.Choices.Count);
            Assert.AreEqual(14, record.WaveStarts.Count);
            Assert.AreEqual(RunKind.Boss, game.Enemies[0].Kind);
            Assert.IsFalse(game.Enemies[0].Alive);
            if (walls == WallRule.Rebound)
            {
                // 第4ウェーブ最初の掃射後は、半面に盾を持つ敵に反撃できる。
                int start = record.WaveStarts[2];
                var casting = record.Play(start + 180);
                Assert.AreEqual(RunPattern.Sweep, casting.Warning.Pattern);
                int id = casting.Warning.Source;
                Assert.IsTrue(casting.Enemies[id].Shielded);
                var after = record.Play(casting.Warning.ImpactTick + 1);
                Assert.IsTrue(after.Enemies[id].Alive);
                Assert.IsFalse(after.Enemies[id].Shielded);
            }
            Assert.Greater(wallHits, 0);
            Assert.Greater(lightning, 0);
            Assert.AreEqual(game.Tick, record.Inputs.Count);
            var copy = record.Play();
            Assert.AreEqual(game.Tick, copy.Tick);
            Assert.AreEqual(game.Page, copy.Page);
            Assert.AreEqual(game.Health, copy.Health);
            Assert.AreEqual(game.Kills, copy.Kills);
            CollectionAssert.AreEqual(game.Swords, copy.Swords);
            CollectionAssert.AreEqual(record.Choices, copy.Draft.Picks);
            CollectionAssert.AreEqual(record.WaveStarts, copy.Capture().WaveStarts);

            game.Reset();
            for (int i = 0; i < 3600 && game.Page == RunPage.Battle; i++)
                game.Step(new RunInput(Swarm.Center));
            Assert.AreEqual(RunPage.Defeat, game.Page);
            Assert.AreEqual(0, game.Health);
            Assert.AreEqual(RunPage.Defeat, game.Capture().Play().Page);
            game.Reset();
            Assert.AreEqual(100, game.Health);
            Assert.AreEqual(0, game.Tick);
            Assert.AreEqual(0, game.Kills);
            Assert.IsNull(game.LastAttack);
            Assert.AreEqual(0, game.Events.Count + game.Warnings.Count + game.Disabled + game.Pinned);
            Assert.AreEqual(LabField.Count, game.Swords.Count);
            Assert.AreEqual(0, game.Draft.Picks.Count);
            Assert.AreEqual(0, game.Capture().Inputs.Count);
            Assert.AreEqual(14, record.Choices.Count);
        }
    }
}
