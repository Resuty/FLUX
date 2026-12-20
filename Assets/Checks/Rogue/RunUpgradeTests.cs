using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using WallRule = FluxSwarm.LabField.WallRule;

namespace FluxSwarm
{
    public sealed class RunUpgradeTests
    {
        static readonly RunInput Idle = new RunInput(Swarm.Center);

        // 剣の初期状態だけを変え、敵の体力や強化候補、ダメージには手を加えない。
        sealed class Fixture
        {
            public readonly LabField Field = new LabField();
            public readonly RunCombat Game;
            public Fixture(WallRule walls, int seed)
            {
                Field.SelectWalls(walls);
                Game = new RunCombat(Field, seed);
            }
            public void Step(int n = 1)
            {
                for (int i = 0; i < n; i++) Game.Step(Idle);
            }
            public void Park()
            {
                for (int i = 0; i < Field.Blades.Length; i++)
                {
                    var b = Field.Blades[i];
                    b.Position = Swarm.Center;
                    b.Velocity = b.StoredVelocity = Vector2.Zero;
                }
            }
            public void Strike(RunEnemy enemy, float speed = 2390f)
            {
                var blade = Field.Blades[0];
                Vector2 normal = -enemy.Facing;
                blade.Position = enemy.Position + normal * (speed < 1000f ? 32f : 40f);
                blade.Velocity = -normal * speed;
                blade.StoredVelocity = Vector2.Zero;
                Game.Step(Idle);
            }
            public void Clear()
            {
                int limit = 0;
                while (Game.Page == RunPage.Battle && limit++ < 600)
                {
                    RunEnemy first = null;
                    foreach (var enemy in Game.Enemies) if (enemy.Alive) { first = enemy; break; }
                    Assert.IsNotNull(first);
                    Strike(first);
                }
                Assert.Less(limit, 600);
                Assert.AreEqual(Game.Wave == 15 ? RunPage.Victory : RunPage.Intermission, Game.Page);
            }
            public void Reach(int wave)
            {
                while (Game.Wave < wave)
                {
                    Clear();
                    Assert.IsTrue(Game.NextWave());
                }
                Park();
            }
            public RunEnemy Find(RunKind kind)
            {
                foreach (var e in Game.Enemies) if (e.Alive && e.Kind == kind) return e;
                Assert.Fail("该波缺少目标 " + kind);
                return null;
            }
            public RunEnemy WithNeighbor(float range, bool standardOnly = false)
            {
                foreach (var e in Game.Enemies)
                {
                    if (!e.Alive || (standardOnly && e.Kind != RunKind.Standard)) continue;
                    foreach (var other in Game.Enemies)
                        if (other != e && other.Alive && Vector2.Distance(e.Position, other.Position) < range) return e;
                }
                Assert.Fail("缺少相邻敌人");
                return null;
            }
        }

        static int SeedFor(WallRule walls, params RunCard[] cards)
        {
            for (int seed = 0; seed < 100000; seed++)
            {
                var draft = new RunDraft(seed, walls);
                bool ok = true;
                foreach (var card in cards)
                {
                    draft = draft.Select(card);
                    if (draft == null) { ok = false; break; }
                }
                if (ok) return seed;
            }
            Assert.Fail("未找到可复现的合法选卡路径 " + string.Join(",", cards));
            return -1;
        }

        static Fixture Build(WallRule walls, params RunCard[] cards)
        {
            var f = new Fixture(walls, SeedFor(walls, cards));
            foreach (var card in cards)
            {
                f.Clear();
                CollectionAssert.Contains(f.Game.Offers, card);
                Assert.IsTrue(f.Game.Choose(card));
                Assert.IsTrue(f.Game.Draft.Has(card));
            }
            f.Park();
            return f;
        }

        static int Count(RunCombat game, RunDamageKind kind)
        {
            int count = 0;
            foreach (var e in game.Events) if (e.Kind == kind) count++;
            return count;
        }
        static RunDamage Event(RunCombat game, RunDamageKind kind)
        {
            foreach (var e in game.Events) if (e.Kind == kind) return e;
            Assert.Fail("没有产生事件 " + kind);
            return default;
        }

        [TestCase(WallRule.Rebound)]
        [TestCase(WallRule.Pin)]
        public void FifteenClearsGiveExactlyFourteenLegalChoicesAndReset(WallRule walls)
        {
            var f = new Fixture(walls, 37);
            var game = f.Game;
            var mirror = new RunDraft(37, walls);
            int choices = 0;
            for (int wave = 1; wave <= 15; wave++)
            {
                Assert.AreEqual(wave, game.Wave);
                Assert.AreEqual(0, game.Offers.Count);
                Assert.IsFalse(game.Choose(RunCard.Growth));
                f.Clear();
                if (wave == 15) break;
                int tick = game.Tick;
                game.Step(new RunInput(Vector2.Zero, true, true));
                game.SetPaused(true);
                Assert.AreEqual(tick, game.Tick);
                Assert.AreEqual(RunPage.Intermission, game.Page);
                Assert.AreEqual(3, game.Offers.Count);
                CollectionAssert.AreEqual(mirror.Options, game.Offers);
                Assert.AreEqual(3, new HashSet<RunCard>(game.Offers).Count);
                foreach (var card in game.Offers)
                {
                    Assert.IsTrue(game.Draft.Legal(card));
                    Assert.Less(game.Draft.Level(card), RunCards.Cap(card));
                    if (walls == WallRule.Pin) Assert.GreaterOrEqual((int)card, 3);
                    else Assert.IsFalse((int)card >= 3 && (int)card < 6);
                }
                Assert.IsFalse(game.Choose((RunCard)999));
                RunCard pick = game.Offers[(wave + 1) % 3];
                int before = game.Draft.Level(pick);
                Assert.IsTrue(game.Choose(pick));
                Assert.IsFalse(game.Choose(pick));
                Assert.AreEqual(before + 1, game.Draft.Level(pick));
                Assert.AreEqual(tick, game.Tick);
                Assert.AreEqual(0, game.WaveTick);
                Assert.AreEqual(30 + 6 * game.Draft.Level(RunCard.Growth), game.Swords.Count);
                mirror = mirror.Select(pick);
                choices++;
            }
            Assert.AreEqual(14, choices);
            Assert.AreEqual(14, game.Draft.Picks.Count);
            Assert.AreEqual(0, game.Offers.Count);
            Assert.AreEqual(RunPage.Victory, game.Page);
            Assert.IsFalse(game.NextWave());
            game.Reset();
            Assert.AreEqual(0, game.Draft.Picks.Count);
            Assert.AreEqual(30, game.Swords.Count);
            Assert.AreEqual(100, game.Health);
            Assert.AreEqual(0, game.Disabled);
            Assert.AreEqual(0, game.Pinned);
            Assert.AreEqual(0, game.Events.Count);
            foreach (var e in game.Enemies)
            {
                Assert.AreEqual(0, e.BurnStacks);
                Assert.AreEqual(0, e.IceLayers);
                Assert.IsFalse(e.Frozen);
            }
        }

        [Test]
        public void SeededDraftHasAllTwentySevenCardsWithPrerequisitesAndCaps()
        {
            var found = new HashSet<RunCard>();
            var names = new HashSet<string>();
            for (int i = 0; i < RunCards.Count; i++) Assert.IsTrue(names.Add(RunCards.Name((RunCard)i)));
            foreach (WallRule walls in new[] { WallRule.Rebound, WallRule.Pin })
            {
                for (int seed = -20; seed <= 100; seed++)
                {
                    var a = new RunDraft(seed, walls);
                    var b = new RunDraft(seed, walls);
                    for (int wave = 0; wave < 14; wave++)
                    {
                        CollectionAssert.AreEqual(a.Options, b.Options);
                        Assert.AreEqual(3, new HashSet<RunCard>(a.Options).Count);
                        foreach (var card in a.Options)
                        {
                            found.Add(card);
                            int i = (int)card;
                            if (i >= 7 && i <= 9) Assert.IsTrue(a.Has(RunCard.Ignite));
                            if (i >= 11 && i <= 13) Assert.IsTrue(a.Has(RunCard.Frost));
                            if (i >= 15 && i <= 17) Assert.IsTrue(a.Has(RunCard.Discharge));
                            if (card == RunCard.Thermal) Assert.IsTrue(a.Has(RunCard.Ignite) && a.Has(RunCard.Frost));
                            if (card == RunCard.Plasma) Assert.IsTrue(a.Has(RunCard.Ignite) && a.Has(RunCard.Discharge));
                            if (card == RunCard.Cryo) Assert.IsTrue(a.Has(RunCard.Frost) && a.Has(RunCard.Discharge));
                            Assert.Less(a.Level(card), RunCards.Cap(card));
                        }
                        int slot = (seed + 60 + wave * 2) % 3;
                        RunCard pick = a.Options[slot];
                        a = a.Select(pick);
                        b = b.Select(pick);
                    }
                    Assert.AreEqual(0, a.Options.Count);
                }
            }
            Assert.AreEqual(27, found.Count);
        }

        [Test]
        public void GrowthChangesActualOverlapDenominatorAndRecovery()
        {
            var f = Build(WallRule.Pin, RunCard.Growth);
            var g = f.Game;
            Assert.AreEqual(36, g.Swords.Count);
            f.Step(180);
            Assert.IsNotNull(g.Warning);
            Assert.AreEqual(36, g.Warning.Total);
            Assert.AreEqual(RunPattern.Burst, g.Warning.Pattern);
            Vector2 center = g.Warning.Center;
            for (int i = 0; i < f.Field.Blades.Length; i++)
            {
                var b = f.Field.Blades[i];
                b.Position = i < 2 ? center : new Vector2(1100, 300);
                b.Velocity = Vector2.Zero;
            }
            var pinned = f.Field.Blades[29];
            pinned.Position = new Vector2(1190, 300);
            pinned.StoredVelocity = new Vector2(800, 0);
            f.Step();
            Assert.AreEqual(8, g.Warning.Affected);
            Assert.AreEqual(5, g.Warning.Damage);
            Assert.AreEqual(10, RunHealth.DamageFor(8, 30));
            Assert.AreEqual(1, g.Pinned);
            f.Step(RunBattle.WarningTicks - 1);
            Assert.AreEqual(8, g.LastAttack.Affected);
            Assert.AreEqual(36, g.LastAttack.Total);
            Assert.AreEqual(95, g.Health);
            Assert.AreEqual(8, g.Disabled);
            Assert.AreEqual(1, Count(g, RunDamageKind.EnemyAttack));
            f.Step(RunBattle.RecoveryTicks);
            Assert.AreEqual(0, g.Disabled);
            Assert.AreEqual(36, g.Swords.Count);
            g.Reset();
            Assert.AreEqual(30, g.Swords.Count);
            Assert.AreEqual(0, g.Draft.Level(RunCard.Growth));
        }

        [TestCase(RunCard.Pull)]
        [TestCase(RunCard.Push)]
        [TestCase(RunCard.Spin)]
        [TestCase(RunCard.Speed)]
        public void PhysicalTuningChangesIntegratedMotion(RunCard card)
        {
            var f = Build(WallRule.Rebound, card);
            var control = new LabField();
            var a = f.Field.Blades[0];
            var b = control.Blades[0];
            a.Position = b.Position = new Vector2(500, 300);
            a.Velocity = b.Velocity = card == RunCard.Speed ? new Vector2(3000, 0) :
                card == RunCard.Spin ? new Vector2(0, 1000) : Vector2.Zero;
            var input = new RunInput(Swarm.Center, card == RunCard.Pull || card == RunCard.Spin, card == RunCard.Push);
            control.Step(input.Aim, input.Mode);
            f.Game.Step(input);
            if (card == RunCard.Speed)
            {
                Assert.AreEqual(2800f, a.Velocity.Length(), .01f);
                Assert.AreEqual(2400f, b.Velocity.Length(), .01f);
            }
            else if (card == RunCard.Spin)
            {
                Vector2 radial = Vector2.Normalize(Swarm.Center - new Vector2(500, 300) + a.Offset);
                Vector2 tangent = new Vector2(-radial.Y, radial.X);
                Assert.Greater(MathF.Abs(Vector2.Dot(a.Velocity, tangent)), MathF.Abs(Vector2.Dot(b.Velocity, tangent)));
            }
            else Assert.Greater(a.Velocity.Length(), b.Velocity.Length());
            Assert.AreNotEqual(a.Position, b.Position);
        }

        [Test]
        public void SharpAndRepeatedGrowthHaveMeasurableEffects()
        {
            var f = Build(WallRule.Rebound, RunCard.Sharp);
            f.Strike(f.Find(RunKind.Standard), 500f);
            float speed = 500f * MathF.Exp(-.32f * Swarm.Dt);
            Assert.AreEqual(1.25f * speed * speed / (650f * 650f), Event(f.Game, RunDamageKind.Crossing).Amount, .0001f);
            var grown = Build(WallRule.Pin, RunCard.Growth, RunCard.Growth, RunCard.Growth);
            Assert.AreEqual(48, grown.Game.Swords.Count);
            Assert.IsFalse(grown.Game.Draft.Legal(RunCard.Growth));
            Vector2 last = grown.Game.Swords[47].Position;
            grown.Game.Step(new RunInput(new Vector2(1050, 200), true));
            Assert.AreNotEqual(last, grown.Game.Swords[47].Position);
        }

        [Test]
        public void ElasticAndMomentumAffectWallSpeedAndOnlyNextHit()
        {
            var f = Build(WallRule.Rebound, RunCard.Elastic, RunCard.Momentum);
            var blade = f.Field.Blades[0];
            for (int n = 0; n < 2; n++)
            {
                blade.Position = new Vector2(1188, 300);
                blade.Velocity = new Vector2(1000, 0);
                f.Step();
                Assert.AreEqual(-1000f * MathF.Exp(-.32f * Swarm.Dt), blade.Velocity.X, .01f);
            }
            var heavy = f.Find(RunKind.Heavy);
            f.Strike(heavy, 500f);
            float boosted = Event(f.Game, RunDamageKind.Crossing).Amount;
            f.Strike(heavy, 500f);
            Assert.AreEqual(1.5f * Event(f.Game, RunDamageKind.Crossing).Amount, boosted, .001f);
        }

        static Vector2 EdgePoint(RunEnemy enemy)
        {
            Vector2 p = enemy.Position;
            if (p.X < 125) return new Vector2(10, p.Y);
            if (p.X > 1075) return new Vector2(1190, p.Y);
            if (p.Y < 125) return new Vector2(p.X, 10);
            if (p.Y > 475) return new Vector2(p.X, 590);
            return Vector2.Zero;
        }

        [TestCase(WallRule.Rebound, RunCard.Shock, RunDamageKind.WallShock)]
        [TestCase(WallRule.Pin, RunCard.Aftershock, RunDamageKind.RecallShock)]
        public void LocalWallPulsesDamageNearbyEnemyOnce(WallRule walls, RunCard card, RunDamageKind expected)
        {
            var f = Build(walls, card);
            RunEnemy target = null;
            Vector2 at = Vector2.Zero;
            foreach (var enemy in f.Game.Enemies)
            {
                at = EdgePoint(enemy);
                if (at != Vector2.Zero) { target = enemy; break; }
            }
            Assert.IsNotNull(target);
            var b = f.Field.Blades[0];
            Vector2 toward = Vector2.Normalize(at - target.Position);
            b.Position = at - toward * 2;
            b.Velocity = toward * 1000f;
            float hp = target.Health;
            f.Step();
            if (walls == WallRule.Pin)
            {
                Assert.IsTrue(b.Pinned);
                Assert.AreEqual(hp, target.Health);
                f.Game.Step(new RunInput(Swarm.Center, true));
            }
            Assert.AreEqual(hp - 5, target.Health, .001f);
            Assert.AreEqual(5f, Event(f.Game, expected).Amount);
            f.Step();
            Assert.AreEqual(0, Count(f.Game, expected));
        }

        [Test]
        public void PinChargeAndSameBatchResonanceUseTimeAndRatio()
        {
            var f = Build(WallRule.Pin, RunCard.Charge, RunCard.Resonance);
            for (int i = 0; i < 15; i++)
            {
                var b = f.Field.Blades[i];
                b.Position = new Vector2(1190, 290 + i);
                b.StoredVelocity = new Vector2(900, 0);
                b.ImpactTick = f.Game.Tick - (i == 0 ? 240 : 0);
            }
            f.Game.Step(new RunInput(Swarm.Center, true));
            Assert.Greater(f.Game.Swords[0].Velocity.Length(), f.Game.Swords[1].Velocity.Length() + 200f);
            f.Park();
            var heavy = f.Find(RunKind.Heavy);
            f.Strike(heavy, 500f);
            float first = Event(f.Game, RunDamageKind.Crossing).Amount;
            f.Strike(heavy, 500f);
            Assert.AreEqual(1.5f * Event(f.Game, RunDamageKind.Crossing).Amount, first, .001f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FireStacksTickForThreeSecondsAndPauseFreezesTimer(bool blaze)
        {
            var f = blaze ? Build(WallRule.Rebound, RunCard.Ignite, RunCard.Blaze) : Build(WallRule.Rebound, RunCard.Ignite);
            var target = f.Find(RunKind.Standard);
            f.Strike(target, 500f);
            f.Park();
            float before = target.Health;
            Assert.AreEqual(1, target.BurnStacks);
            f.Game.SetPaused(true);
            f.Step(100);
            Assert.AreEqual(before, target.Health);
            f.Game.SetPaused(false);
            f.Step(59);
            Assert.AreEqual(before, target.Health);
            f.Step();
            Assert.AreEqual(blaze ? 2f : 1f, Event(f.Game, RunDamageKind.Burn).Amount);
            f.Step(300);
            Assert.AreEqual(before - (blaze ? 12 : 6), target.Health, .001f);
            Assert.AreEqual(0, target.BurnStacks);
            f.Step(10);
            Assert.AreEqual(before - (blaze ? 12 : 6), target.Health, .001f);
        }

        [Test]
        public void DetonationConsumesFiveStacksAndSpreadReachesNeighbors()
        {
            var burst = Build(WallRule.Rebound, RunCard.Ignite, RunCard.Detonate);
            var heavy = burst.Find(RunKind.Heavy);
            for (int i = 0; i < 4; i++) burst.Strike(heavy, 500f);
            Assert.AreEqual(4, heavy.BurnStacks);
            float hp = heavy.Health;
            burst.Strike(heavy, 500f);
            Assert.AreEqual(0, heavy.BurnStacks);
            Assert.AreEqual(12f, Event(burst.Game, RunDamageKind.Explosion).Amount);
            Assert.Less(heavy.Health, hp - 12f);
            var spread = Build(WallRule.Pin, RunCard.Ignite, RunCard.Spread);
            spread.Reach(6);
            var target = spread.WithNeighbor(185f);
            spread.Strike(target, 500f);
            Assert.Greater(target.BurnStacks, 0);
            for (int i = 0; i < 30 && target.Alive; i++) spread.Strike(target);
            Assert.IsFalse(target.Alive);
            var effect = Event(spread.Game, RunDamageKind.FireSpread);
            Assert.AreEqual(target.Id, effect.Origin);
            Assert.AreNotEqual(target.Id, effect.Target);
            Assert.Greater(spread.Game.Enemies[effect.Target].BurnStacks, 0);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IceSlowsDelaysFreezesAndShattersAtActualThreshold(bool deep)
        {
            var f = deep ? Build(WallRule.Pin, RunCard.Frost, RunCard.Deep) : Build(WallRule.Pin, RunCard.Frost);
            var e = f.Find(RunKind.Standard);
            Vector2 before = e.Position;
            f.Step();
            float normal = Vector2.Distance(before, e.Position);
            f.Strike(e, 500f);
            f.Park();
            before = e.Position;
            f.Step();
            Assert.Less(Vector2.Distance(before, e.Position), normal);
            int limit = deep ? 6 : 8;
            for (int i = 1; i < limit - 1; i++) f.Strike(e, 500f);
            Assert.IsTrue(e.Frozen);
            Assert.AreEqual(limit - 1, e.IceLayers);
            before = e.Position;
            f.Park();
            f.Step();
            Assert.AreEqual(before, e.Position);
            f.Strike(e, 500f);
            Assert.IsFalse(e.Alive);
            Assert.AreEqual(1, Count(f.Game, RunDamageKind.Shatter));
            var delayed = Build(WallRule.Rebound, RunCard.Frost);
            delayed.Step(180);
            RunWarning warning = delayed.Game.Warning;
            Assert.IsNotNull(warning);
            int deadline = warning.ImpactTick;
            delayed.Strike(delayed.Game.Enemies[warning.Source], 500f);
            Assert.AreEqual(deadline + 8, warning.ImpactTick);
        }

        [Test]
        public void BrittleAndIceBurstEnhanceTheFreezingHitAndSplash()
        {
            var f = Build(WallRule.Rebound, RunCard.Frost, RunCard.Brittle, RunCard.IceBurst);
            f.Reach(6);
            var e = f.WithNeighbor(185f);
            for (int i = 0; i < 7; i++) f.Strike(e, 500f);
            Assert.IsTrue(e.Frozen);
            float ordinary = Event(f.Game, RunDamageKind.Crossing).Amount;
            f.Strike(e, 500f);
            Assert.AreEqual(ordinary * 1.75f, Event(f.Game, RunDamageKind.Crossing).Amount, .001f);
            var splash = Event(f.Game, RunDamageKind.IceBurst);
            Assert.AreEqual(10f, splash.Amount);
            Assert.AreNotEqual(e.Id, splash.Target);
        }

        [Test]
        public void HeavyAndBossTakeBoundedIceDamageAndInterruptInsteadOfInstantDeath()
        {
            var f = Build(WallRule.Rebound, RunCard.Frost);
            foreach (int wave in new[] { 3, 15 })
            {
                f.Reach(wave);
                var e = f.Find(wave == 15 ? RunKind.Boss : RunKind.Heavy);
                for (int i = 0; i < 8; i++) f.Strike(e, 500f);
                Assert.IsTrue(e.Alive);
                Assert.AreEqual(24f, Event(f.Game, RunDamageKind.Shatter).Amount);
                Assert.AreEqual(0, e.IceLayers);
                Assert.IsFalse(e.Frozen);
                Assert.AreEqual(f.Game.Tick + 36, e.InterruptedUntil);
                Vector2 at = e.Position;
                f.Park();
                f.Step(10);
                Assert.AreEqual(at, e.Position);
            }
        }

        [Test]
        public void ThermalSettlesRemainingBurnBeforeProtectedShatter()
        {
            var f = Build(WallRule.Pin, RunCard.Ignite, RunCard.Frost, RunCard.Thermal);
            var e = f.Find(RunKind.Heavy);
            for (int i = 0; i < 8; i++) f.Strike(e, 500f);
            Assert.AreEqual(48f, Event(f.Game, RunDamageKind.Thermal).Amount);
            Assert.AreEqual(24f, Event(f.Game, RunDamageKind.Shatter).Amount);
            Assert.AreEqual(0, e.BurnStacks);
            Assert.IsTrue(e.Alive);
        }

        [Test]
        public void LightningNeverRevisitsAndVoltageConductorArcChangeActualChain()
        {
            var basic = Build(WallRule.Rebound, RunCard.Discharge);
            basic.Reach(6);
            basic.Strike(basic.WithNeighbor(180), 500f);
            Assert.That(Count(basic.Game, RunDamageKind.Lightning), Is.InRange(1, 2));
            Assert.AreEqual(2f, Event(basic.Game, RunDamageKind.Lightning).Amount);
            var f = Build(WallRule.Rebound, RunCard.Discharge, RunCard.Voltage, RunCard.Conductor, RunCard.Arc);
            f.Reach(8);
            bool longHop = false, four = false;
            foreach (var e in f.Game.Enemies)
            {
                if (!e.Alive) continue;
                f.Strike(e, 500f);
                var seen = new HashSet<int> { e.Id };
                int hops = 0;
                foreach (var hit in f.Game.Events)
                {
                    if (hit.Kind != RunDamageKind.Lightning) continue;
                    Assert.IsTrue(seen.Add(hit.Target));
                    Assert.AreEqual(4f, hit.Amount);
                    float d = Vector2.Distance(f.Game.Enemies[hit.Origin].Position, f.Game.Enemies[hit.Target].Position);
                    Assert.LessOrEqual(d, 330.01f);
                    if (d > 185) longHop = true;
                    hops++;
                }
                Assert.LessOrEqual(hops, 4);
                if (hops == 4) four = true;
                if (longHop && four) break;
            }
            Assert.IsTrue(longHop);
            Assert.IsTrue(four);
        }

        [Test]
        public void PlasmaAndCryoTransferWithoutRecursiveLightning()
        {
            var f = Build(WallRule.Pin, RunCard.Ignite, RunCard.Discharge, RunCard.Plasma);
            f.Reach(6);
            f.Strike(f.WithNeighbor(180), 500f);
            var fire = Event(f.Game, RunDamageKind.Plasma);
            Assert.Greater(f.Game.Enemies[fire.Target].BurnStacks, 0);
            Assert.LessOrEqual(Count(f.Game, RunDamageKind.Lightning), 2);
            var ice = Build(WallRule.Rebound, RunCard.Frost, RunCard.Discharge, RunCard.Cryo);
            ice.Reach(6);
            ice.Strike(ice.WithNeighbor(180), 500f);
            var cold = Event(ice.Game, RunDamageKind.Cryo);
            Assert.AreEqual(1, ice.Game.Enemies[cold.Target].IceLayers);
            Assert.LessOrEqual(Count(ice.Game, RunDamageKind.Lightning), 2);
            Assert.LessOrEqual(ice.Game.Events.Count, RunCombat.EffectBudget + 3);
            ice.Park();
            ice.Step();
            Assert.AreEqual(0, Count(ice.Game, RunDamageKind.Lightning));
        }

        [TestCase(WallRule.Rebound)]
        [TestCase(WallRule.Pin)]
        public void RecordedMouseChoiceAndPauseReplayThenRetryIsClean(WallRule walls)
        {
            var battle = new RunBattle(walls, 0);
            for (int attempt = 0; attempt < 15 && battle.Page == RunPage.Battle; attempt++)
            {
                battle.Step(Idle);
                for (int i = 0; i < 100; i++) battle.Step(new RunInput(Swarm.Center, true));
                if (battle.Page != RunPage.Battle) break;
                RunEnemy target = null;
                foreach (var e in battle.Enemies) if (e.Alive) { target = e; break; }
                Assert.IsNotNull(target);
                Vector2 aim = Vector2.Clamp(target.Position + Vector2.Normalize(target.Position - Swarm.Center) * 200f,
                    Vector2.Zero, new Vector2(Swarm.Width, Swarm.Height));
                battle.Step(Idle);
                for (int i = 0; i < 95 && target.Alive; i++) battle.Step(new RunInput(aim, true));
            }
            Assert.AreEqual(RunPage.Intermission, battle.Page);
            var before = battle.Capture();
            var choice = battle.Offers[1];
            Assert.IsTrue(battle.Choose(choice));
            int start = battle.Tick;
            for (int i = 0; i < 70; i++) battle.Step(new RunInput(new Vector2(905, 180), true));
            battle.SetPaused(true);
            RunReplay replay = battle.Capture();
            Assert.AreEqual(1, replay.Choices.Count);
            Assert.AreEqual(choice, replay.Choices[0]);
            Assert.AreEqual(start, replay.WaveStarts[0]);
            Assert.AreEqual(0, before.Choices.Count);
            Assert.AreEqual(RunPage.Intermission, before.Play().Page);
            var copy = replay.Play();
            Assert.AreEqual(RunPage.Paused, copy.Page);
            Assert.AreEqual(battle.Tick, copy.Tick);
            Assert.AreEqual(battle.Health, copy.Health);
            CollectionAssert.AreEqual(battle.Draft.Picks, copy.Draft.Picks);
            CollectionAssert.AreEqual(battle.Swords, copy.Swords);
            for (int i = 0; i < battle.Enemies.Count; i++)
            {
                Assert.AreEqual(battle.Enemies[i].Health, copy.Enemies[i].Health);
                Assert.AreEqual(battle.Enemies[i].BurnStacks, copy.Enemies[i].BurnStacks);
                Assert.AreEqual(battle.Enemies[i].IceLayers, copy.Enemies[i].IceLayers);
            }
            battle.Reset();
            Assert.AreEqual(0, battle.Capture().Choices.Count);
            Assert.AreEqual(0, battle.Capture().WaveStarts.Count);
            Assert.AreEqual(0, battle.Draft.Picks.Count);
            Assert.AreEqual(1, replay.Choices.Count);
            Assert.AreEqual(1, replay.Play(start).Draft.Level(choice));
        }
    }
}
