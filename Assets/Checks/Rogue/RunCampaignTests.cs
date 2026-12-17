using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using WallRule = FluxSwarm.LabField.WallRule;

namespace FluxSwarm
{
    public sealed class RunCampaignTests
    {
        static readonly RunInput Idle = new RunInput(Swarm.Center);

        // 接触夹具仅布置物理初态。每次伤害均经过正式的 LabField 积分和相对路径扫掠。
        sealed class Fixture
        {
            public readonly LabField Field = new LabField();
            public readonly RunCombat Game;

            public Fixture(WallRule walls = WallRule.Rebound)
            {
                Field.SelectWalls(walls);
                Game = new RunCombat(Field, 0);
            }

            public RunEnemy Find(RunKind kind)
            {
                foreach (RunEnemy enemy in Game.Enemies)
                    if (enemy.Alive && enemy.Kind == kind) return enemy;
                Assert.Fail("缺少敌人 " + kind);
                return null;
            }

            public void Strike(RunEnemy enemy, bool front = false)
            {
                Vector2 normal = front ? enemy.Facing : -enemy.Facing;
                var blade = Field.Blades[0];
                blade.Position = enemy.Position + normal * 40f;
                blade.Velocity = -normal * 2390f;
                blade.StoredVelocity = Vector2.Zero;
                Game.Step(Idle);
            }

            public void Clear()
            {
                int limit = 0;
                while (Game.Page == RunPage.Battle && limit++ < 600)
                {
                    RunEnemy target = null;
                    foreach (RunEnemy enemy in Game.Enemies)
                        if (enemy.Alive) { target = enemy; break; }
                    Assert.IsNotNull(target);
                    Strike(target);
                }
                Assert.Less(limit, 600, "物理接触未能清场");
                Assert.AreEqual(Game.Wave == 15 ? RunPage.Victory : RunPage.Intermission, Game.Page);
            }

            public void Reach(int wave)
            {
                while (Game.Wave < wave)
                {
                    Clear();
                    Assert.IsTrue(Game.NextWave());
                }
            }

            public void Wait(int count)
            {
                for (int i = 0; i < count; i++) Game.Step(Idle);
            }
        }

        [TestCase(WallRule.Rebound)]
        [TestCase(WallRule.Pin)]
        public void FifteenPhysicalClearsVisitFiveStagesAndVictoryResets(WallRule walls)
        {
            var fixture = new Fixture(walls);
            var game = fixture.Game;
            int[] low = { 5, 10, 15, 20 };
            int[] high = { 10, 18, 25, 35 };
            int kills = 0;
            for (int wave = 1; wave <= 15; wave++)
            {
                Assert.AreEqual(wave, game.Wave);
                Assert.AreEqual((wave - 1) / 3 + 1, game.Stage);
                Assert.AreEqual(0, game.WaveTick);
                Assert.AreEqual(walls, game.Walls);
                Assert.IsFalse(game.NextWave());
                if (game.Stage <= 4)
                    Assert.That(game.Enemies.Count, Is.InRange(low[game.Stage - 1], high[game.Stage - 1]));
                if (wave == 12) Assert.Greater(game.Enemies.Count, 32);
                kills += game.Enemies.Count;
                fixture.Clear();
                Assert.AreEqual(kills, game.Kills);
                Assert.AreEqual(0, game.Warnings.Count);
                int end = game.Tick;
                game.Step(new RunInput(Vector2.Zero, true));
                Assert.AreEqual(end, game.Tick);
                Assert.AreEqual(wave < 15, game.NextWave());
            }
            Assert.AreEqual(RunPage.Victory, game.Page);
            Assert.IsFalse(game.Enemies[0].Alive);
            game.SetPaused(true);
            Assert.AreEqual(RunPage.Victory, game.Page);
            game.Reset();
            Assert.AreEqual(RunPage.Battle, game.Page);
            Assert.AreEqual(1, game.Wave);
            Assert.AreEqual(0, game.Tick);
            Assert.AreEqual(0, game.Kills);
            Assert.AreEqual(100, game.Health);
            Assert.AreEqual(0, game.Disabled);
            Assert.AreEqual(0, game.Pinned);
            Assert.AreEqual(0, game.Warnings.Count);
            Assert.AreEqual(0, game.Events.Count);
            Assert.IsNull(game.LastAttack);
            Assert.AreEqual(5, game.Enemies.Count);
        }

        [Test]
        public void SwarmLeadersPursueFasterThanHeavyAndIntroduceAnnulus()
        {
            var fixture = new Fixture();
            fixture.Reach(3);
            var swarm = fixture.Find(RunKind.Swarm);
            var heavy = fixture.Find(RunKind.Heavy);
            var standard = fixture.Find(RunKind.Standard);
            Assert.IsTrue(swarm.Leader);
            Assert.IsFalse(fixture.Game.Enemies[1].Leader);
            Assert.Less(swarm.Health, standard.Health);
            Assert.Greater(heavy.Health, standard.Health);
            Vector2 a = swarm.Position, b = heavy.Position;
            fixture.Wait(1);
            Assert.Greater(Vector2.Distance(a, swarm.Position), Vector2.Distance(b, heavy.Position));
            fixture.Wait(179);
            var warning = fixture.Game.Warning;
            Assert.IsNotNull(warning);
            Assert.AreEqual(RunPattern.Ring, warning.Pattern);
            Assert.AreEqual(heavy.Id, warning.Source);
            Assert.IsFalse(warning.Covers(warning.Center));
            Assert.IsTrue(warning.Covers(warning.Center + new Vector2(150, 0)));
            Assert.IsFalse(warning.Covers(warning.Center + new Vector2(230, 0)));
        }

        [Test]
        public void ShieldReflectsFrontAndRearSweepDamages()
        {
            var fixture = new Fixture();
            fixture.Reach(4);
            RunEnemy shield = fixture.Find(RunKind.Shield);
            float hp = shield.Health;
            fixture.Strike(shield, true);
            Assert.AreEqual(hp, shield.Health);
            Assert.Greater(Vector2.Dot(fixture.Field.Blades[0].Velocity, shield.Facing), 0f);
            Assert.IsTrue(HasEvent(fixture.Game, RunDamageKind.Reflection, shield.Id));
            fixture.Strike(shield);
            Assert.Less(shield.Health, hp);
            Assert.IsTrue(HasEvent(fixture.Game, RunDamageKind.Crossing, shield.Id));
        }

        static bool HasEvent(RunCombat game, RunDamageKind kind, int target)
        {
            foreach (RunDamage damage in game.Events)
                if (damage.Kind == kind && damage.Target == target) return true;
            return false;
        }

        [Test]
        public void FieldAlternatesForceAndBoundaryLeavesCenterSafe()
        {
            var fixture = new Fixture();
            fixture.Reach(5);
            RunEnemy source = fixture.Find(RunKind.Field);
            var blade = fixture.Field.Blades[0];
            Vector2 direction = source.Position.X > 600 ? -Vector2.UnitX : Vector2.UnitX;
            blade.Position = source.Position + direction * 55;
            blade.Velocity = Vector2.Zero;
            fixture.Game.Step(Idle);
            Assert.IsTrue(source.Pulling);
            Assert.Less(Vector2.Dot(blade.Velocity, direction), 0);
            fixture.Wait(179);
            var warning = fixture.Game.Warning;
            Assert.IsNotNull(warning);
            Assert.AreEqual(RunPattern.Boundary, warning.Pattern);
            Assert.IsTrue(warning.Covers(new Vector2(10, 300)));
            Assert.IsFalse(warning.Covers(Swarm.Center));
            fixture.Wait(59);
            blade.Position = source.Position + direction * 55;
            blade.Velocity = Vector2.Zero;
            fixture.Game.Step(Idle);
            Assert.IsFalse(source.Pulling);
            Assert.Greater(Vector2.Dot(blade.Velocity, direction), 0);
        }

        [Test]
        public void SharedWarningBudgetActuallyFillsAndNeverExceedsThree()
        {
            var fixture = new Fixture();
            fixture.Reach(6);
            int peak = 0;
            for (int i = 0; i < 900 && fixture.Game.Page == RunPage.Battle; i++)
            {
                fixture.Game.Step(Idle);
                var active = fixture.Game.Warnings;
                peak = Math.Max(peak, active.Count);
                Assert.LessOrEqual(active.Count, 3);
                var ids = new HashSet<int>();
                foreach (RunWarning warning in active)
                {
                    Assert.IsTrue(ids.Add(warning.Source));
                    Assert.IsTrue(fixture.Game.Enemies[warning.Source].Alive);
                    Assert.Less(fixture.Game.Tick, warning.ImpactTick);
                }
            }
            Assert.AreEqual(3, peak);
        }

        [Test]
        public void BossMovesCyclesPatternsOpensShieldAndCallsReinforcements()
        {
            var fixture = new Fixture();
            fixture.Reach(15);
            var game = fixture.Game;
            var boss = game.Enemies[0];
            Assert.AreEqual(RunKind.Boss, boss.Kind);
            Assert.AreEqual(1, boss.Tier);
            Vector2 origin = boss.Position;
            var patterns = new List<RunPattern>();
            int last = -1;
            bool opened = false, closed = false;
            for (int i = 0; i < 1120 && game.Page == RunPage.Battle; i++)
            {
                game.Step(Idle);
                foreach (var warning in game.Warnings)
                {
                    if (warning.Source != 0 || warning.Id == last) continue;
                    last = warning.Id;
                    patterns.Add(warning.Pattern);
                    if (warning.Pattern == RunPattern.Sweep)
                    {
                        Assert.IsTrue(warning.Covers(warning.Center));
                        Vector2 offset = warning.Vertical ? Vector2.UnitX : Vector2.UnitY;
                        Assert.IsFalse(warning.Covers(warning.Center + offset * 100f));
                    }
                }
                if (!boss.Shielded) opened = true;
                if (opened && boss.Shielded) closed = true;
                Assert.LessOrEqual(game.Warnings.Count, RunBattle.WarningLimit);
            }
            Assert.AreNotEqual(origin, boss.Position);
            Assert.IsTrue(opened && closed);
            Assert.Greater(game.Enemies.Count, 1);
            CollectionAssert.AreEqual(new[] { RunPattern.Burst, RunPattern.Sweep, RunPattern.Boundary }, patterns);
        }

        [Test]
        public void BossTiersFollowPhysicalDamageAndDeathEndsWithAddsAlive()
        {
            var fixture = new Fixture();
            fixture.Reach(15);
            fixture.Wait(721);
            var game = fixture.Game;
            var boss = game.Enemies[0];
            Assert.Greater(game.Enemies.Count, 1);
            var tiers = new HashSet<int>();
            for (int i = 0; i < 200 && boss.Alive; i++)
            {
                tiers.Add(boss.Tier);
                fixture.Strike(boss);
            }
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, tiers);
            Assert.AreEqual(RunPage.Victory, game.Page);
            Assert.IsTrue(game.Enemies[1].Alive);
            Assert.AreEqual(0, game.Warnings.Count);
        }

        [TestCase(WallRule.Pin)]
        [TestCase(WallRule.Rebound)]
        public void PauseFreezesWarningInputAndReplayThenResumesExactlyOnce(WallRule walls)
        {
            var battle = new RunBattle(walls, 23);
            for (int i = 0; i < RunBattle.SafeTicks; i++) battle.Step(Idle);
            int tick = battle.Tick;
            RunWarning warning = battle.Warning;
            var sword = battle.Swords[0];
            Vector2 enemy = battle.Enemies[0].Position;
            battle.SetPaused(true);
            for (int i = 0; i < 500; i++) battle.Step(new RunInput(Vector2.Zero, true, true));
            Assert.AreEqual(RunPage.Paused, battle.Page);
            Assert.AreEqual(tick, battle.Tick);
            Assert.AreSame(warning, battle.Warning);
            Assert.AreEqual(sword, battle.Swords[0]);
            Assert.AreEqual(enemy, battle.Enemies[0].Position);
            Assert.AreEqual(tick, battle.Capture().Inputs.Count);
            Assert.AreEqual(RunPage.Paused, battle.Capture().Play().Page);
            battle.SetPaused(false);
            battle.Step(Idle);
            Assert.AreEqual(tick + 1, battle.Tick);
            Assert.AreEqual(Force.Free, battle.Mode);
            Assert.AreEqual(100, battle.Health);
            for (int i = 0; i < 2000 && battle.Page == RunPage.Battle; i++) battle.Step(Idle);
            Assert.AreEqual(RunPage.Defeat, battle.Page);
            Assert.IsNotNull(battle.LastAttack);
            Assert.AreEqual(30, battle.LastAttack.Affected);
            battle.Reset();
            Assert.AreEqual(RunPage.Battle, battle.Page);
            Assert.AreEqual(walls, battle.Walls);
            Assert.AreEqual(0, battle.Capture().Inputs.Count);
            Assert.AreEqual(0, battle.Capture().WaveStarts.Count);
            Assert.IsNull(battle.LastAttack);
        }

        [TestCase(WallRule.Pin)]
        [TestCase(WallRule.Rebound)]
        public void MouseOnlyFirstClearAndIntermissionConfirmationReplay(WallRule walls)
        {
            var battle = new RunBattle(walls);
            for (int attempt = 0; attempt < 15 && battle.Page == RunPage.Battle; attempt++)
            {
                battle.Step(Idle);
                for (int i = 0; i < 100; i++) battle.Step(new RunInput(Swarm.Center, true));
                if (battle.Page != RunPage.Battle) break;
                RunEnemy target = null;
                foreach (var enemy in battle.Enemies) if (enemy.Alive) { target = enemy; break; }
                Assert.IsNotNull(target);
                Vector2 aim = Vector2.Clamp(target.Position + Vector2.Normalize(target.Position - Swarm.Center) * 200f,
                    Vector2.Zero, new Vector2(Swarm.Width, Swarm.Height));
                battle.Step(Idle);
                for (int i = 0; i < 95 && target.Alive; i++) battle.Step(new RunInput(aim, true));
            }
            Assert.AreEqual(RunPage.Intermission, battle.Page);
            int cleared = battle.Tick;
            var before = battle.Capture();
            Assert.IsTrue(battle.NextWave());
            Assert.IsFalse(battle.NextWave());
            Assert.AreEqual(2, battle.Wave);
            Assert.AreEqual(cleared, battle.Tick);
            Assert.AreEqual(RunPage.Intermission, before.Play().Page);
            for (int i = 0; i < 45; i++) battle.Step(new RunInput(new Vector2(930, 220), true));
            RunReplay replay = battle.Capture();
            Assert.AreEqual(1, replay.WaveStarts.Count);
            Assert.AreEqual(cleared, replay.WaveStarts[0]);
            var copy = replay.Play();
            Assert.AreEqual(2, copy.Wave);
            Assert.AreEqual(battle.Tick, copy.Tick);
            Assert.AreEqual(battle.Kills, copy.Kills);
            Assert.AreEqual(battle.Health, copy.Health);
            for (int i = 0; i < battle.Swords.Count; i++) Assert.AreEqual(battle.Swords[i], copy.Swords[i]);
            battle.Reset();
            Assert.AreEqual(1, battle.Wave);
            Assert.AreEqual(0, battle.Capture().WaveStarts.Count);
        }
    }
}
