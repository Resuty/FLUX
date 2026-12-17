using System;
using System.Numerics;
using NUnit.Framework;
using WallRule = FluxSwarm.LabField.WallRule;

namespace FluxSwarm
{
    public sealed class RunBattleTests
    {
        static readonly RunInput Idle = new RunInput(Swarm.Center);

        static void Advance(RunBattle battle, int count, RunInput input)
        {
            for (int i = 0; i < count; i++) battle.Step(input);
        }

        static RunBattle FirstWarning(WallRule walls = WallRule.Rebound)
        {
            var battle = new RunBattle(walls);
            Advance(battle, RunBattle.SafeTicks - 1, Idle);
            Assert.IsNull(battle.Warning);
            Assert.AreEqual(100, battle.Health);
            Assert.AreEqual(0, battle.Kills);
            foreach (RunEnemy enemy in battle.Enemies)
                Assert.AreEqual(RunEnemy.MaximumHealth, enemy.Health);
            battle.Step(Idle);
            Assert.IsNotNull(battle.Warning);
            Assert.AreEqual(RunBattle.SafeTicks, battle.Warning.StartTick);
            Assert.AreEqual(30, battle.Warning.Total);
            Assert.AreEqual(30, battle.Warning.Affected);
            Assert.AreEqual(20, battle.Warning.Damage);
            return battle;
        }

        static void SameSword(RunSword actual, LabField.Sword expected)
        {
            Assert.AreEqual(expected.Position, actual.Position);
            Assert.AreEqual(expected.Velocity, actual.Velocity);
            Assert.AreEqual(expected.Facing, actual.Facing);
            Assert.AreEqual(expected.StoredVelocity, actual.StoredVelocity);
            Assert.AreEqual(expected.ImpactTick, actual.ImpactTick);
            Assert.AreEqual(expected.ImpactPoint, actual.ImpactPoint);
            Assert.AreEqual(expected.ImpactNormal, actual.ImpactNormal);
        }

        [Test]
        public void FixedStepMouseMotionMatchesLabIncludingNaturalSpinAndCoasting()
        {
            Assert.AreEqual(1f / 120f, RunBattle.Dt);
            var battle = new RunBattle(WallRule.Rebound);
            var lab = new LabField();
            Assert.AreEqual(30, battle.Swords.Count);
            Assert.AreEqual(5, battle.Enemies.Count);
            Vector2 initialEnemy = battle.Enemies[0].Position;
            float angular = 0;
            for (int i = 0; i < 96; i++)
            {
                float angle = (i - 45) * .075f;
                Vector2 aim = i < 45 ? Swarm.Center : Swarm.Center +
                    new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 15f;
                var input = new RunInput(aim, i < 84 || i >= 92, i >= 92);
                lab.Step(aim, input.Mode);
                battle.Step(input);
                Assert.AreEqual(i + 1, battle.Tick);
                Assert.AreEqual(lab.Mode, battle.Mode);
                Assert.AreEqual(lab.Aim, battle.Aim);
                for (int j = 0; j < lab.Blades.Length; j++)
                    SameSword(battle.Swords[j], lab.Blades[j]);
                if (i == 83)
                {
                    foreach (RunSword sword in battle.Swords)
                    {
                        Vector2 r = sword.Position - Swarm.Center;
                        angular += MathF.Abs(r.X * sword.Velocity.Y - r.Y * sword.Velocity.X);
                    }
                }
                if (i == 87)
                {
                    Assert.AreEqual(Force.Free, battle.Mode);
                    Assert.Greater(battle.Swords[0].Velocity.Length(), 1f);
                }
            }
            Assert.Greater(angular, 1f);
            Assert.AreEqual(Force.Push, battle.Mode);
            Assert.AreNotEqual(initialEnemy, battle.Enemies[0].Position);
            Assert.AreEqual(96f / 120f, battle.Time, .000001f);
        }

        [TestCase(WallRule.Rebound)]
        [TestCase(WallRule.Pin)]
        public void WallContactAndRecallFollowOriginalLab(WallRule walls)
        {
            var battle = new RunBattle(walls);
            var lab = new LabField();
            lab.SelectWalls(walls);
            Vector2 aim = new Vector2(1200, 300);
            for (int i = 0; i < 120; i++)
            {
                battle.Step(new RunInput(aim, true));
                lab.Step(aim, Force.Pull);
                SameSword(battle.Swords[0], lab.Blades[0]);
                if (battle.Swords[0].ImpactTick == battle.Tick) break;
            }
            RunSword hit = battle.Swords[0];
            Assert.AreEqual(battle.Tick, hit.ImpactTick);
            Assert.AreEqual(new Vector2(-1, 0), hit.ImpactNormal);
            Assert.AreEqual(1190f, hit.ImpactPoint.X, .001f);
            if (walls == WallRule.Rebound)
            {
                Assert.IsFalse(hit.Pinned);
                Assert.Less(hit.Velocity.X, 0f);
                Assert.AreEqual(0, battle.Pinned);
                return;
            }
            Assert.IsTrue(hit.Pinned);
            Assert.Greater(battle.Pinned, 0);
            Assert.AreEqual(Vector2.Zero, hit.Velocity);
            Vector2 other = new Vector2(530, 190);
            battle.Step(new RunInput(other, true));
            lab.Step(other, Force.Pull);
            SameSword(battle.Swords[0], lab.Blades[0]);
            Assert.IsTrue(battle.Swords[0].Pinned);
            Assert.AreEqual(hit.Position, battle.Swords[0].Position);
            Assert.Less(battle.Swords[0].Facing.X, 0);
            battle.Step(new RunInput(other));
            lab.Step(other, Force.Free);
            Assert.IsTrue(battle.Swords[0].Pinned);
            battle.Step(new RunInput(other, true));
            lab.Step(other, Force.Pull);
            SameSword(battle.Swords[0], lab.Blades[0]);
            Assert.IsFalse(battle.Swords[0].Pinned);
            Assert.Less(battle.Swords[0].Velocity.X, 0f);
            Assert.AreNotEqual(other, battle.Swords[0].Position);
        }

        [Test]
        public void ActualCrossingDealsSpeedSquaredDamageAndLosesMomentum()
        {
            var battle = new RunBattle(WallRule.Rebound);
            var lab = new LabField();
            Vector2 aim = new Vector2(0, 300);
            for (int i = 0; i < 120; i++)
            {
                lab.Step(aim, Force.Pull);
                battle.Step(new RunInput(aim, true));
                if (battle.Events.Count == 0) continue;
                RunDamage hit = battle.Events[0];
                Assert.AreEqual(RunDamageKind.Crossing, hit.Kind);
                Assert.AreEqual(battle.Tick, hit.Tick);
                Assert.Greater(hit.AttackId, 0);
                float speed = lab.Blades[hit.Source].Velocity.Length();
                Assert.GreaterOrEqual(speed, Swarm.MinImpact);
                Assert.AreEqual(speed * speed / (650f * 650f), hit.Amount, .0001f);
                Assert.AreEqual(speed * RunImpact.Retention,
                    battle.Swords[hit.Source].Velocity.Length(), .001f);
                Assert.Less(battle.Enemies[hit.Target].Health, RunEnemy.MaximumHealth);
                return;
            }
            Assert.Fail("左吸穿越未产生真实伤害事件");
        }

        [Test]
        public void OverlappingWarningUsesUnionAndRecomputesPartialDamageAtImpact()
        {
            var probe = FirstWarning(WallRule.Pin);
            var pull = new RunInput(new Vector2(1100, 300), true);
            int movement = 0;
            int expected = 0;
            for (int step = 1; step < RunBattle.WarningTicks; step++)
            {
                probe.Step(pull);
                RunWarning warning = probe.Warning;
                Assert.IsNotNull(warning);
                int union = 0, summed = 0;
                foreach (RunSword sword in probe.Swords)
                {
                    bool a = Vector2.DistanceSquared(sword.Position, warning.First) <= RunWarning.Radius * RunWarning.Radius;
                    bool b = Vector2.DistanceSquared(sword.Position, warning.Second) <= RunWarning.Radius * RunWarning.Radius;
                    if (a || b) union++;
                    if (a) summed++;
                    if (b) summed++;
                }
                Assert.AreEqual(union, warning.Affected);
                Assert.AreEqual(RunHealth.DamageFor(union, 30), warning.Damage);
                if (union >= 4 && union <= 22 && RunHealth.DamageFor(summed, 30) > warning.Damage)
                {
                    movement = step;
                    expected = union;
                    break;
                }
            }
            Assert.Greater(movement, 0, "需要出现重叠计数会跨档的部分覆盖");
            var battle = FirstWarning(WallRule.Pin);
            int id = battle.Warning.Id;
            Advance(battle, RunBattle.WarningTicks - movement, Idle);
            Advance(battle, movement, pull);
            Assert.IsNull(battle.Warning);
            Assert.IsNotNull(battle.LastAttack);
            Assert.AreEqual(id, battle.LastAttack.Id);
            Assert.AreEqual(expected, battle.LastAttack.Affected);
            Assert.AreEqual(30, battle.LastAttack.Total);
            Assert.AreEqual(100 - RunHealth.DamageFor(expected, 30), battle.Health);
            Assert.AreEqual(expected, battle.Disabled);
            int attackEvents = 0;
            foreach (RunDamage damage in battle.Events)
            {
                if (damage.Kind != RunDamageKind.EnemyAttack) continue;
                attackEvents++;
                Assert.AreEqual(id, damage.AttackId);
                Assert.AreEqual(RunBattle.PlayerTarget, damage.Target);
                Assert.AreEqual(battle.LastAttack.Source, damage.Source);
                Assert.AreEqual(battle.LastAttack.Damage, damage.Amount);
            }
            Assert.AreEqual(1, attackEvents);
            int hp = battle.Health;
            Advance(battle, 20, Idle);
            Assert.AreEqual(hp, battle.Health);
        }

        [Test]
        public void MovingDuringWarningAvoidsDamageAndLeavesPinnedSwordsInTotal()
        {
            var battle = FirstWarning(WallRule.Pin);
            int landing = battle.Warning.ImpactTick;
            var pull = new RunInput(new Vector2(1200, 300), true);
            Advance(battle, RunBattle.WarningTicks - 1, pull);
            Assert.IsNotNull(battle.Warning);
            Assert.AreEqual(0, battle.Warning.Affected);
            Assert.AreEqual(0, battle.Warning.Damage);
            Assert.Greater(battle.Pinned, 0);
            Assert.AreEqual(30, battle.Warning.Total);
            Assert.AreEqual(100, battle.Health);
            battle.Step(pull);
            Assert.AreEqual(landing, battle.Tick);
            Assert.IsNull(battle.Warning);
            Assert.IsNotNull(battle.LastAttack);
            Assert.AreEqual(0, battle.LastAttack.Affected);
            Assert.AreEqual(100, battle.Health);
            Assert.AreEqual(0, battle.Disabled);
        }

        [Test]
        public void KillingCasterCancelsPendingAttack()
        {
            var battle = FirstWarning();
            int source = battle.Warning.Source;
            int deadline = battle.Warning.ImpactTick;
            Vector2 aim = new Vector2(0, 300);
            for (int i = 0; i < RunBattle.WarningTicks && battle.Enemies[source].Alive; i++)
                battle.Step(new RunInput(aim, true));
            Assert.IsFalse(battle.Enemies[source].Alive);
            Assert.Less(battle.Tick, deadline);
            Assert.IsNull(battle.Warning);
            Advance(battle, deadline - battle.Tick, Idle);
            Assert.IsNull(battle.LastAttack);
            Assert.AreEqual(100, battle.Health);
        }

        [Test]
        public void DisabledSwordsFreezeThenRecoverWithoutReleaseOrPermanentLoss()
        {
            var battle = FirstWarning();
            Advance(battle, RunBattle.WarningTicks - 1, Idle);
            Assert.AreEqual(100, battle.Health);
            Assert.AreEqual(0, battle.Disabled);
            battle.Step(Idle);
            Assert.AreEqual(80, battle.Health);
            Assert.AreEqual(30, battle.Disabled);
            Assert.AreEqual(30, battle.LastAttack.Affected);
            Assert.AreEqual(0, battle.Flying);
            Vector2 initial = battle.Swords[0].Position;
            var held = new RunInput(new Vector2(900, 300), true);
            Advance(battle, RunBattle.RecoveryTicks - 1, held);
            Assert.AreEqual(initial, battle.Swords[0].Position);
            Assert.AreEqual(1, battle.Swords[0].DisabledTicks);
            Assert.AreEqual(80, battle.Health);
            battle.Step(held);
            Assert.AreEqual(0, battle.Disabled);
            Assert.AreEqual(30, battle.Flying);
            battle.Step(held);
            Assert.AreNotEqual(initial, battle.Swords[0].Position);
            Assert.Greater(battle.Swords[0].Velocity.X, 0f);
            Assert.AreEqual(30, battle.Swords.Count);
        }

        [Test]
        public void FiveFullHitsExhaustHealthAndResetAllTransientState()
        {
            var battle = new RunBattle(WallRule.Pin, 17);
            int hits = 0;
            int previousId = 0;
            for (int i = 0; i < 2000 && battle.State == Phase.Battle; i++)
            {
                battle.Step(Idle);
                if (battle.LastAttack == null || battle.LastAttack.Id == previousId) continue;
                previousId = battle.LastAttack.Id;
                hits++;
                Assert.AreEqual(30, battle.LastAttack.Affected);
                Assert.AreEqual(100 - 20 * hits, battle.Health);
            }
            Assert.AreEqual(5, hits);
            Assert.AreEqual(Phase.Lost, battle.State);
            Assert.AreEqual(0, battle.Health);
            Assert.AreEqual(30, battle.Disabled);
            int end = battle.Tick;
            battle.Step(new RunInput(Vector2.Zero, true));
            Assert.AreEqual(end, battle.Tick);
            RunReplay failed = battle.Capture();
            Assert.AreEqual(end, failed.Inputs.Count);
            battle.Reset();
            Assert.AreEqual(0, battle.Tick);
            Assert.AreEqual(Phase.Battle, battle.State);
            Assert.AreEqual(100, battle.Health);
            Assert.AreEqual(WallRule.Pin, battle.Walls);
            Assert.AreEqual(17, battle.Seed);
            Assert.AreEqual(0, battle.Disabled);
            Assert.AreEqual(0, battle.Kills);
            Assert.AreEqual(0, battle.Pinned);
            Assert.AreEqual(0, battle.Events.Count);
            Assert.AreEqual(0, battle.Capture().Inputs.Count);
            Assert.IsNull(battle.Warning);
            Assert.IsNull(battle.LastAttack);
            Assert.AreEqual(Force.Free, battle.Mode);
            var lab = new LabField();
            for (int i = 0; i < lab.Blades.Length; i++) SameSword(battle.Swords[i], lab.Blades[i]);
            foreach (RunEnemy enemy in battle.Enemies) Assert.AreEqual(32f, enemy.Health);
            Assert.AreEqual(Phase.Lost, failed.Play().State);
        }

        [TestCase(WallRule.Rebound)]
        [TestCase(WallRule.Pin)]
        public void FirstWaveCanBeClearedUsingOnlyMouseSnapshots(WallRule walls)
        {
            var battle = new RunBattle(walls);
            for (int attempt = 0; attempt < 15 && battle.State == Phase.Battle; attempt++)
            {
                battle.Step(Idle);
                Advance(battle, 100, new RunInput(Swarm.Center, true));
                if (battle.State != Phase.Battle) break;
                RunEnemy target = null;
                foreach (RunEnemy enemy in battle.Enemies)
                    if (enemy.Alive) { target = enemy; break; }
                Assert.IsNotNull(target);
                Vector2 direction = Vector2.Normalize(target.Position - Swarm.Center);
                Vector2 aim = Vector2.Clamp(target.Position + direction * 200f,
                    Vector2.Zero, new Vector2(Swarm.Width, Swarm.Height));
                battle.Step(Idle);
                for (int i = 0; i < 95 && target.Alive && battle.State == Phase.Battle; i++)
                    battle.Step(new RunInput(aim, true));
            }
            Assert.AreEqual(Phase.Reward, battle.State);
            Assert.AreEqual(RunBattle.EnemyCount, battle.Kills);
            Assert.Greater(battle.Health, 0);
            Assert.IsNull(battle.Warning);
            foreach (RunEnemy enemy in battle.Enemies) Assert.AreEqual(0f, enemy.Health);
            int finish = battle.Tick;
            battle.Step(new RunInput(Vector2.Zero, false, true));
            Assert.AreEqual(finish, battle.Tick);
            Assert.AreEqual(Phase.Reward, battle.Capture().Play().State);
        }

        static void CompareState(RunBattle a, RunBattle b)
        {
            Assert.AreEqual(a.Seed, b.Seed);
            Assert.AreEqual(a.Walls, b.Walls);
            Assert.AreEqual(a.Tick, b.Tick);
            Assert.AreEqual(a.Mode, b.Mode);
            Assert.AreEqual(a.Aim, b.Aim);
            Assert.AreEqual(a.State, b.State);
            Assert.AreEqual(a.Kills, b.Kills);
            Assert.AreEqual(a.Health, b.Health);
            Assert.AreEqual(a.Pinned, b.Pinned);
            Assert.AreEqual(a.Disabled, b.Disabled);
            Assert.AreEqual(a.Swords.Count, b.Swords.Count);
            for (int i = 0; i < a.Swords.Count; i++)
                Assert.AreEqual(a.Swords[i], b.Swords[i]);
            for (int i = 0; i < a.Enemies.Count; i++)
            {
                Assert.AreEqual(a.Enemies[i].Position, b.Enemies[i].Position);
                Assert.AreEqual(a.Enemies[i].Health, b.Enemies[i].Health);
            }
            CompareWarning(a.Warning, b.Warning);
            CompareWarning(a.LastAttack, b.LastAttack);
            Assert.AreEqual(a.Events.Count, b.Events.Count);
            for (int i = 0; i < a.Events.Count; i++) Assert.AreEqual(a.Events[i], b.Events[i]);
        }

        static void CompareWarning(RunWarning a, RunWarning b)
        {
            Assert.AreEqual(a == null, b == null);
            if (a == null) return;
            Assert.AreEqual(a.Id, b.Id);
            Assert.AreEqual(a.Source, b.Source);
            Assert.AreEqual(a.StartTick, b.StartTick);
            Assert.AreEqual(a.ImpactTick, b.ImpactTick);
            Assert.AreEqual(a.First, b.First);
            Assert.AreEqual(a.Second, b.Second);
            Assert.AreEqual(a.Affected, b.Affected);
            Assert.AreEqual(a.Damage, b.Damage);
        }

        [TestCase(WallRule.Rebound)]
        [TestCase(WallRule.Pin)]
        public void RecordedSeedAndInputsReproduceIntermediateAndFinalStates(WallRule walls)
        {
            var battle = new RunBattle(walls, 37);
            var different = new RunBattle(walls, 38);
            Assert.AreNotEqual(battle.Enemies[0].Position, different.Enemies[0].Position);
            Advance(battle, RunBattle.SafeTicks + 15, Idle);
            RunReplay warning = battle.Capture();
            Assert.IsNotNull(battle.Warning);
            CompareState(battle, warning.Play());
            Advance(battle, RunBattle.WarningTicks - 15, Idle);
            Assert.AreEqual(80, battle.Health);
            Assert.AreEqual(30, battle.Disabled);
            RunReplay impact = battle.Capture();
            CompareState(battle, impact.Play());
            for (int i = 0; i < 320; i++)
            {
                float angle = i * .055f;
                Vector2 aim = Swarm.Center + new Vector2(400 * MathF.Cos(angle), 190 * MathF.Sin(angle));
                battle.Step(new RunInput(aim, i % 90 < 63, i % 90 >= 70));
            }
            RunReplay replay = battle.Capture();
            Assert.AreEqual(battle.Tick, replay.Inputs.Count);
            CompareState(battle, replay.Play());
            CompareState(warning.Play(), replay.Play(warning.Inputs.Count));
            CompareState(impact.Play(), replay.Play(impact.Inputs.Count));
            battle.Reset();
            Assert.AreEqual(RunBattle.SafeTicks + 15, warning.Inputs.Count);
            Assert.AreEqual(80, replay.Play(impact.Inputs.Count).Health);
        }
    }
}
