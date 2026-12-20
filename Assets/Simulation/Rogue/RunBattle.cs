using System;
using System.Collections.Generic;
using System.Numerics;

namespace FluxSwarm
{
    public sealed class RunBattle
    {
        public const float Dt = Swarm.Dt;
        public const int EnemyCount = 5;
        public const int SafeTicks = 360;
        public const int WarningTicks = 132;
        public const int AttackPeriod = 288;
        public const int RecoveryTicks = 60;
        public const int PlayerTarget = -1;
        public const int WaveCount = 15;
        public const int RewardCount = WaveCount - 1;
        public const int FirstBossWave = 3;
        public const int WarningLimit = 3;
        readonly RunCombat combat;
        readonly List<RunInput> inputs = new List<RunInput>();
        readonly List<int> starts = new List<int>();
        public int Seed => combat.Seed;
        public LabField.WallRule? Walls => combat.Walls;
        public bool BossWave => combat.BossWave;
        public int Batch => combat.Batch;
        public int BatchCount => combat.BatchCount;
        public int BatchTick => combat.BatchTick;
        public IReadOnlyList<RunPickup> Pickups => combat.Pickups;
        public int Healed => combat.Healed;
        public int Tick => combat.Tick;
        public int WaveTick => combat.WaveTick;
        public int Wave => combat.Wave;
        public int Stage => combat.Stage;
        public float Time => Tick * Dt;
        public Vector2 Aim => combat.Aim;
        public Force Mode => combat.Mode;
        public RunPage Page => combat.Page;
        public Phase State => Page == RunPage.Defeat ? Phase.Lost :
            Page == RunPage.Intermission || Page == RunPage.WallChoice || Page == RunPage.Victory ? Phase.Reward : Phase.Battle;
        public int Health => combat.Health;
        public int Kills => combat.Kills;
        public int Pinned => combat.Pinned;
        public int Disabled => combat.Disabled;
        public int Flying => combat.Flying;
        public RunDraft Draft => combat.Draft;
        public IReadOnlyList<RunCard> Offers => combat.Offers;
        public IReadOnlyList<RunSword> Swords => combat.Swords;
        public IReadOnlyList<RunEnemy> Enemies => combat.Enemies;
        public IReadOnlyList<RunDamage> Events => combat.Events;
        public IReadOnlyList<RunWarning> Warnings => combat.Warnings;
        public RunWarning Warning => combat.Warning;
        public RunWarning LastAttack => combat.LastAttack;
        public RunBattle(int seed = 0)
        {
            combat = new RunCombat(new LabField(), seed, true);
        }
        // 壁を指定する旧ルールの対戦とリプレイ用。通常の新規プレイではシードだけを渡す。
        public RunBattle(LabField.WallRule walls, int seed = 0)
        {
            if (walls != LabField.WallRule.Pin && walls != LabField.WallRule.Rebound)
                throw new ArgumentOutOfRangeException(nameof(walls));
            var field = new LabField();
            field.SelectWalls(walls);
            combat = new RunCombat(field, seed);
        }
        public void Reset()
        {
            combat.Reset();
            inputs.Clear();
            starts.Clear();
        }
        public void SetPaused(bool value) => combat.SetPaused(value);
        public bool ChooseWalls(LabField.WallRule walls) => combat.ChooseWalls(walls);
        // 従来の確定操作では最初の候補を選ぶ。
        public bool NextWave() => Offers.Count == 3 && Choose(Offers[0]);
        public bool Choose(RunCard card)
        {
            if (!combat.Choose(card)) return false;
            starts.Add(inputs.Count);
            return true;
        }
        public RunReplay Capture() => new RunReplay(Seed, Walls, combat.WallChoiceTick, inputs.ToArray(), starts.ToArray(), Draft.Picks, Page == RunPage.Paused);
        public void Step(RunInput input)
        {
            if (Page != RunPage.Battle) return;
            inputs.Add(input);
            combat.Step(input);
        }
    }

    public sealed partial class RunCombat
    {
        readonly RunMotion field;
        readonly bool startsNeutral;
        RunSword[] swords = new RunSword[LabField.Count];
        readonly Vector2[] previousPositions = new Vector2[RunCards.MaxSwords];
        readonly List<RunEnemy> enemies = new List<RunEnemy>(40);
        readonly List<RunDamage> events = new List<RunDamage>();
        readonly List<RunWarning> warnings = new List<RunWarning>(RunBattle.WarningLimit);
        readonly bool[] covered = new bool[RunCards.MaxSwords];
        bool[] struck = new bool[40];
        int sequence, waveStart, nextAttackTick, nextCaster, nextBossTick;
        int bossPattern, nextReinforcement, salvo, casts;
        int disabledFlying;
        public int Seed { get; }
        public LabField.WallRule? Walls => Draft.Walls;
        public int? WallChoiceTick { get; private set; }
        public bool BossWave => Wave == RunBattle.WaveCount || (startsNeutral && Wave == RunBattle.FirstBossWave);
        public int Tick => field.Tick;
        public int WaveTick => Tick - waveStart;
        public int Wave { get; private set; }
        public int Stage => (Wave - 1) / 3 + 1;
        public Vector2 Aim => field.Aim;
        public Force Mode => field.Mode;
        public RunPage Page { get; private set; }
        public int Health { get; private set; }
        public int Kills { get; private set; }
        public int Pinned { get; private set; }
        public int Disabled { get; private set; }
        public int Flying => swords.Length - Pinned - disabledFlying;
        public RunDraft Draft { get; private set; }
        public IReadOnlyList<RunCard> Offers => Page == RunPage.Intermission ? Draft.Options : Array.Empty<RunCard>();
        public IReadOnlyList<RunSword> Swords { get; private set; }
        public IReadOnlyList<RunEnemy> Enemies { get; }
        public IReadOnlyList<RunDamage> Events { get; }
        public IReadOnlyList<RunWarning> Warnings { get; }
        public RunWarning Warning
        {
            get
            {
                // 氷で着弾が遅れると、予告順と着弾順が入れ替わる。
                RunWarning first = null;
                foreach (var warning in warnings)
                    if (first == null || warning.ImpactTick < first.ImpactTick ||
                        (warning.ImpactTick == first.ImpactTick && warning.Damage > first.Damage))
                        first = warning;
                return first;
            }
        }
        public RunWarning LastAttack { get; private set; }

        public RunCombat(LabField physics, int seed = 0) : this(physics, seed, false) { }

        internal RunCombat(LabField physics, int seed, bool startsNeutral)
        {
            this.startsNeutral = startsNeutral;
            field = new RunMotion(physics ?? throw new ArgumentNullException(nameof(physics)), startsNeutral);
            Seed = seed;
            Enemies = enemies.AsReadOnly();
            Events = events.AsReadOnly();
            Warnings = warnings.AsReadOnly();
            Pickups = pickups.AsReadOnly();
            Reset();
        }
        public void Reset()
        {
            field.Reset();
            Draft = new RunDraft(Seed, startsNeutral ? null : field.Walls);
            WallChoiceTick = startsNeutral ? null : 0;
            field.Configure(Draft);
            swords = new RunSword[LabField.Count];
            Swords = Array.AsReadOnly(swords);
            Health = RunHealth.Maximum;
            pickups.Clear();
            Healed = 0;
            Kills = Pinned = Disabled = disabledFlying = sequence = 0;
            Array.Clear(covered, 0, covered.Length);
            Array.Clear(struck, 0, struck.Length);
            ResetEffects();
            for (int i = 0; i < swords.Length; i++) swords[i] = new RunSword(field.Blades[i], 0);
            BeginWave(1);
        }
        public void SetPaused(bool value)
        {
            if (value && Page == RunPage.Battle) Page = RunPage.Paused;
            else if (!value && Page == RunPage.Paused) Page = RunPage.Battle;
        }
        public bool NextWave() => Offers.Count == 3 && Choose(Offers[0]);
        public bool ChooseWalls(LabField.WallRule walls)
        {
            if (Page != RunPage.WallChoice || Walls.HasValue ||
                (walls != LabField.WallRule.Rebound && walls != LabField.WallRule.Pin)) return false;
            Draft = Draft.WithWalls(walls);
            WallChoiceTick = Tick;
            field.Configure(Draft);
            Page = RunPage.Intermission;
            return true;
        }
        public bool Choose(RunCard card)
        {
            if (Page != RunPage.Intermission || Wave >= RunBattle.WaveCount) return false;
            RunDraft next = Draft.Select(card);
            if (next == null) return false;
            Draft = next;
            field.Configure(Draft);
            if (swords.Length != field.Blades.Length)
            {
                int old = swords.Length;
                Array.Resize(ref swords, field.Blades.Length);
                for (int i = old; i < swords.Length; i++) swords[i] = new RunSword(field.Blades[i], 0);
                Swords = Array.AsReadOnly(swords);
            }
            BeginWave(Wave + 1);
            Healed = 0;
            CountSwords();
            return true;
        }
        public void Step(RunInput input)
        {
            if (Page != RunPage.Battle) return;
            events.Clear();
            if (BossWave && WaveTick + 1 >= nextReinforcement) Reinforce();
            ExpireIce();
            MoveEnemies(CenterOfSwords());
            for (int i = 0; i < swords.Length; i++) previousPositions[i] = field.Blades[i].Position;
            ApplyFields();
            PrepareRecall(input.Mode);
            field.Step(input.Aim, input.Mode);
            for (int i = 0; i < swords.Length; i++)
            {
                RunSword previous = swords[i];
                LabField.Sword blade = field.Blades[i];
                if (previous.Disabled)
                {
                    previous.Restore(blade);
                    swords[i] = new RunSword(blade, previous.DisabledTicks - 1);
                    continue;
                }
                WallEffects(i, blade);
                if (!blade.Pinned && blade.Velocity.LengthSquared() >= Swarm.MinImpact * Swarm.MinImpact)
                    ResolveCrossings(i, previousPositions[i], blade);
                swords[i] = new RunSword(blade, 0);
            }
            TickBurns();
            CollectPickups();
            bool finished = BossWave ? !enemies[0].Alive : FinishOrReinforce();
            if (finished)
            {
                warnings.Clear();
                Page = Wave == RunBattle.WaveCount ? RunPage.Victory :
                    BossWave ? RunPage.WallChoice : RunPage.Intermission;
            }
            else
            {
                ResolveAttacks();
                if (Health == 0)
                {
                    warnings.Clear();
                    Page = RunPage.Defeat;
                }
            }
            CountSwords();
        }
        Vector2 CenterOfSwords()
        {
            Vector2 sum = Vector2.Zero;
            for (int i = 0; i < swords.Length; i++) sum += swords[i].Position;
            return sum / swords.Length;
        }
        void ResolveCrossings(int index, Vector2 start, LabField.Sword blade)
        {
            if (struck.Length < enemies.Count) Array.Resize(ref struck, enemies.Count * 2);
            Array.Clear(struck, 0, enemies.Count);
            Vector2 end = blade.Position;
            float elapsed = 0;
            float speed = blade.Velocity.Length();
            for (int pass = 0; pass < enemies.Count && speed >= Swarm.MinImpact; pass++)
            {
                int first = -1;
                float earliest = float.PositiveInfinity;
                float amount = 0;
                for (int j = 0; j < enemies.Count; j++)
                {
                    RunEnemy enemy = enemies[j];
                    if (struck[j] || !enemy.Alive) continue;
                    // 貫通後は、残り時間の始点に合わせて敵の位置も進める。
                    Vector2 origin = Vector2.Lerp(enemy.Previous, enemy.Position, elapsed);
                    if (!RunImpact.TryEnter(start - origin, end - enemy.Position, speed,
                        out float fraction, out float damage, startsNeutral)) continue;
                    if (fraction >= earliest) continue;
                    first = j;
                    earliest = fraction;
                    amount = damage;
                }
                if (first < 0) break;
                struck[first] = true;
                RunEnemy target = enemies[first];
                start = Vector2.Lerp(start, end, earliest);
                elapsed += (1f - elapsed) * earliest;
                Vector2 contactCenter = Vector2.Lerp(target.Previous, target.Position, elapsed);
                Vector2 normal = Vector2.Normalize(start - contactCenter);
                if (target.Blocks(normal))
                {
                    Vector2 reflected = Vector2.Reflect(blade.Velocity, normal) * .88f;
                    blade.Velocity = reflected;
                    blade.Facing = Vector2.Normalize(reflected);
                    end = start + normal * .05f + reflected * ((1f - elapsed) * Swarm.Dt);
                    events.Add(new RunDamage(Tick, index, first, ++sequence, RunDamageKind.Reflection, 0));
                    break;
                }
                PhysicalHit(index, target, amount);
                end = start + (end - start) * RunImpact.Retention;
                blade.Velocity *= RunImpact.Retention;
                speed = blade.Velocity.Length();
            }
            blade.Position = end;
        }
        void ResolveAttacks()
        {
            for (int i = warnings.Count - 1; i >= 0; i--)
                if (!enemies[warnings[i].Source].Alive) warnings.RemoveAt(i);
            ScheduleAttacks();
            for (int w = 0; w < warnings.Count;)
            {
                RunWarning attack = warnings[w];
                int count = 0;
                for (int i = 0; i < swords.Length; i++)
                {
                    covered[i] = attack.Covers(swords[i].Position);
                    if (covered[i]) count++;
                }
                attack.Affected = count;
                if (Tick < attack.ImpactTick) { w++; continue; }
                LastAttack = attack;
                warnings.RemoveAt(w);
                Health = Math.Max(0, Health - attack.Damage);
                events.Add(new RunDamage(Tick, attack.Source, RunBattle.PlayerTarget, attack.Id, RunDamageKind.EnemyAttack, attack.Damage));
                RunEnemy caster = enemies[attack.Source];
                if (caster.Kind == RunKind.Boss || caster.Kind == RunKind.Shield)
                {
                    caster.OpenUntil = Tick + (caster.Kind == RunKind.Boss ? 168 : 144);
                    caster.Shielded = false;
                }
                for (int i = 0; i < swords.Length; i++)
                {
                    if (!covered[i]) continue;
                    LabField.Sword blade = field.Blades[i];
                    blade.Velocity = Vector2.Zero;
                    swords[i] = new RunSword(blade, RunBattle.RecoveryTicks);
                }
                if (Health == 0) return;
            }
        }
        void CountSwords()
        {
            Pinned = Disabled = disabledFlying = 0;
            foreach (RunSword sword in swords)
            {
                if (sword.Pinned) Pinned++;
                if (!sword.Disabled) continue;
                Disabled++;
                if (!sword.Pinned) disabledFlying++;
            }
        }
    }
}
