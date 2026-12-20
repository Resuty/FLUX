using System;
using System.Collections.Generic;
using System.Numerics;

namespace FluxSwarm
{
    public static class RunHealth
    {
        public const int Maximum = 100;
        public static int DamageFor(int affected, int total)
        {
            if (total <= 0 || affected <= 0) return 0;
            // 境界での丸めを避けるため、割合を割り算せずに比較する。
            long percent = 100L * affected;
            if (percent <= 10L * total) return 0;
            if (percent < 25L * total) return 5;
            if (percent < 50L * total) return 10;
            if (percent < 75L * total) return 15;
            return 20;
        }
    }

    public readonly struct RunInput
    {
        public readonly Vector2 Aim;
        public readonly bool Left, Right;
        public Force Mode => Right ? Force.Push : Left ? Force.Pull : Force.Free;
        public RunInput(Vector2 aim, bool left = false, bool right = false)
        {
            Aim = aim;
            Left = left;
            Right = right;
        }
    }

    public enum RunDamageKind
    {
        Crossing, EnemyAttack, Reflection, WallShock, RecallShock, Burn, FireSpread,
        Explosion, Freeze, Shatter, IceBurst, Lightning, Thermal, Plasma, Cryo
    }
    public enum RunKind { Swarm, Standard, Heavy, Shield, Field, Boss }
    public enum RunPattern { Burst, Ring, Sweep, Boundary }
    public enum RunPage { Battle, Intermission, Paused, Victory, Defeat, WallChoice }

    public readonly struct RunDamage
    {
        public readonly int Tick, Source, Target, AttackId, Origin;
        public readonly RunDamageKind Kind;
        public readonly float Amount;
        internal RunDamage(int tick, int source, int target, int attackId, RunDamageKind kind, float amount, int origin = -1)
        {
            Tick = tick;
            Source = source;
            Target = target;
            AttackId = attackId;
            Kind = kind;
            Amount = amount;
            Origin = origin;
        }
    }

    public readonly struct RunSword
    {
        public readonly Vector2 Position, Velocity, Facing, StoredVelocity;
        public readonly Vector2 ImpactPoint, ImpactNormal;
        public readonly int ImpactTick, DisabledTicks;
        public bool Pinned => StoredVelocity.LengthSquared() > 0;
        public bool Disabled => DisabledTicks > 0;
        internal RunSword(LabField.Sword sword, int disabledTicks)
        {
            Position = sword.Position;
            Velocity = sword.Velocity;
            Facing = sword.Facing;
            StoredVelocity = sword.StoredVelocity;
            ImpactPoint = sword.ImpactPoint;
            ImpactNormal = sword.ImpactNormal;
            ImpactTick = sword.ImpactTick;
            DisabledTicks = disabledTicks;
        }
        internal void Restore(LabField.Sword sword)
        {
            sword.Position = Position;
            sword.Velocity = Velocity;
            sword.Facing = Facing;
            sword.StoredVelocity = StoredVelocity;
            sword.ImpactPoint = ImpactPoint;
            sword.ImpactNormal = ImpactNormal;
            sword.ImpactTick = ImpactTick;
        }
    }

    internal struct RunBurn
    {
        public int Source, Attack, Next, Remaining;
    }

    public sealed class RunEnemy
    {
        public const float Radius = 25f;
        public const float MaximumHealth = 32f;
        public const float FieldRadius = 200f;
        public int Id { get; }
        public RunKind Kind { get; }
        public bool Leader { get; }
        public float MaxHealth { get; }
        public Vector2 Position { get; internal set; }
        public Vector2 Facing { get; internal set; }
        public float Health { get; internal set; }
        public bool Alive => Health > 0;
        public bool Pulling { get; internal set; }
        public bool Shielded { get; internal set; }
        public int Tier => Kind != RunKind.Boss ? 0 : Health > MaxHealth * 2f / 3f ? 1 : Health > MaxHealth / 3f ? 2 : 3;
        public int BurnStacks => Burns.Count;
        public int IceLayers { get; internal set; }
        public bool Frozen { get; internal set; }
        public int InterruptedUntil { get; internal set; }
        internal readonly List<RunBurn> Burns = new List<RunBurn>();
        internal int ThawTick;
        internal Vector2 Previous;
        internal int OpenUntil;
        internal RunEnemy(int id, Vector2 position, RunKind kind = RunKind.Standard, bool leader = false, int stage = 1)
        {
            Id = id;
            Position = Previous = position;
            Kind = kind;
            Leader = leader;
            int growth = stage - 1;
            MaxHealth = kind == RunKind.Swarm ? 10f + growth / 2 : kind == RunKind.Heavy ? 165f + 8 * growth :
                kind == RunKind.Shield ? 80f + 5 * growth : kind == RunKind.Field ? 100f + 5 * growth :
                kind == RunKind.Boss ? (stage == 1 ? 300f : 2250f) : MaximumHealth + 2 * growth;
            Health = MaxHealth;
            Vector2 delta = Swarm.Center - position;
            Facing = delta.LengthSquared() > .001f ? Vector2.Normalize(delta) : Vector2.UnitX;
            Shielded = kind == RunKind.Shield || (kind == RunKind.Boss && stage > 1);
            Pulling = true;
        }
        public bool Blocks(Vector2 outwardNormal) => Shielded && Vector2.Dot(outwardNormal, Facing) > 0f;
    }

    public sealed class RunWarning
    {
        public const float Radius = 160f;
        public const float Inner = 100f;
        public const float Outer = 220f;
        public const float HalfBand = 85f;
        public const float Edge = 76f;
        public int Id { get; }
        public int Source { get; }
        public int StartTick { get; }
        public int ImpactTick { get; internal set; }
        public Vector2 Center { get; }
        public Vector2 First { get; }
        public Vector2 Second { get; }
        public RunPattern Pattern { get; }
        public bool Vertical { get; }
        public int Total { get; }
        public int Affected { get; internal set; }
        public int Damage => RunHealth.DamageFor(Affected, Total);
        internal RunWarning(int id, int source, int tick, Vector2 center, int total,
            RunPattern pattern = RunPattern.Burst, bool vertical = false)
        {
            Id = id;
            Source = source;
            StartTick = tick;
            ImpactTick = tick + RunBattle.WarningTicks;
            Center = center;
            Pattern = pattern;
            Vertical = vertical;
            First = center - new Vector2(24, 0);
            Second = center + new Vector2(24, 0);
            Total = total;
        }
        public bool Covers(Vector2 point)
        {
            switch (Pattern)
            {
                case RunPattern.Ring:
                    float r = Vector2.DistanceSquared(point, Center);
                    return r >= Inner * Inner && r <= Outer * Outer;
                case RunPattern.Sweep:
                    return MathF.Abs(Vertical ? point.X - Center.X : point.Y - Center.Y) <= HalfBand;
                case RunPattern.Boundary:
                    return point.X <= Edge || point.X >= Swarm.Width - Edge ||
                        point.Y <= Edge || point.Y >= Swarm.Height - Edge;
                default:
                    return Vector2.DistanceSquared(point, First) <= Radius * Radius ||
                        Vector2.DistanceSquared(point, Second) <= Radius * Radius;
            }
        }
    }

    public static class RunImpact
    {
        public const float ContactRadius = RunEnemy.Radius + 5f;
        public const float Retention = .67f;
        public static bool TryEnter(Vector2 start, Vector2 end, float speed, out float fraction, out float damage,
            bool campaign = false)
        {
            fraction = 0;
            damage = 0;
            if (speed < Swarm.MinImpact) return false;
            Vector2 travel = end - start;
            float lengthSquared = travel.LengthSquared();
            float outside = start.LengthSquared() - ContactRadius * ContactRadius;
            float approach = -Vector2.Dot(start, travel);
            if (outside <= 0 || lengthSquared <= 0 || approach <= 0) return false;
            float discriminant = approach * approach - lengthSquared * outside;
            if (discriminant <= 0) return false;
            // 小さい解の桁落ちを抑えるため、分子を有理化する。
            float entry = outside / (approach + MathF.Sqrt(discriminant));
            if (entry > 1f) return false;
            fraction = entry;
            // 通常の戦闘では高速域でほぼ線形にし、速度強化で威力が急増するのを抑える。
            damage = campaign ? speed * speed / (600f * (600f + speed)) : speed * speed / (650f * 650f);
            return true;
        }
    }

    public sealed class RunReplay
    {
        public int Seed { get; }
        public LabField.WallRule? Walls { get; }
        public int? WallChoiceTick { get; }
        public IReadOnlyList<RunInput> Inputs { get; }
        public IReadOnlyList<int> WaveStarts { get; }
        public IReadOnlyList<RunCard> Choices { get; }
        public bool Paused { get; }
        internal RunReplay(int seed, LabField.WallRule? walls, int? wallChoiceTick, RunInput[] inputs, int[] starts,
            IReadOnlyList<RunCard> choices, bool paused)
        {
            Seed = seed;
            Walls = walls;
            WallChoiceTick = wallChoiceTick;
            Inputs = Array.AsReadOnly(inputs);
            WaveStarts = Array.AsReadOnly(starts);
            Choices = choices;
            Paused = paused;
        }
        public RunBattle Play() => Play(Inputs.Count);
        public RunBattle Play(int steps)
        {
            if (steps < 0 || steps > Inputs.Count) throw new ArgumentOutOfRangeException(nameof(steps));
            var battle = WallChoiceTick == 0 ? new RunBattle(Walls.Value, Seed) : new RunBattle(Seed);
            int next = 0;
            for (int i = 0; i <= steps; i++)
            {
                // 同じステップで壁と強化を選ぶ場合、先に壁を復元して候補をそろえる。
                if (i > 0 && WallChoiceTick == i && !battle.ChooseWalls(Walls.Value))
                    throw new InvalidOperationException("回放流派选择不一致");
                if (next < WaveStarts.Count && WaveStarts[next] == i)
                {
                    if (!battle.Choose(Choices[next])) throw new InvalidOperationException("回放选卡不一致");
                    next++;
                }
                if (i < steps) battle.Step(Inputs[i]);
            }
            if (steps == Inputs.Count && Paused) battle.SetPaused(true);
            return battle;
        }
    }
}
