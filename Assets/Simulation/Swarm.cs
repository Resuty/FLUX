using System;
using System.Collections.Generic;
using System.Numerics;

namespace FluxSwarm
{
    public enum Force { Free, Pull, Push }
    public enum Phase { Ready, Battle, Reward, Lost, Won }
    public enum Perk { Power, Count, Rebound, Recovery, Speed, Penetration }
    public enum Condition { Active, Down, Broken }

    public sealed class Blade
    {
        public Vector2 Position, Velocity, Facing;
        public readonly Vector2 HomeOffset;
        public readonly float Response;
        public Condition State;
        public bool WaitForRelease;
        public float Grace;
        public float RecoveryTime;
        public int Contacts;

        public Blade(int index)
        {
            float angle = index * 2.39996323f;
            Facing = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            HomeOffset = Facing * (6 + MathF.Sqrt(index) * 6.5f);
            Response = .84f + (index * 7 % 17) * .02f;
            Position = Swarm.Center + HomeOffset * 3.4f;
        }
    }

    public sealed class Target
    {
        public Vector2 Position;
        public readonly bool Boss;
        public readonly float Radius, MaxHealth, Period;
        public float Health, Cooldown, HitFlash;
        public int Shots;

        public Target(Vector2 position, int stage, int index, bool boss)
        {
            Position = position;
            Boss = boss;
            Radius = boss ? 49 : 25;
            Health = MaxHealth = boss ? 840 : 24 + stage * 8;
            Period = boss ? 1.6f : 4.8f - stage * .36f;
            Cooldown = 1.2f + index * .52f;
        }
    }

    public sealed class Strike
    {
        public Vector2 Position;
        public float Radius, Delay, Time;
        public Strike(Vector2 at, float radius, float delay)
        {
            Position = at;
            Radius = radius;
            Delay = Time = delay;
        }
    }

    // 左上原点の論理ピクセル座標で、1回につき1/120秒進める。
    public sealed class Swarm
    {
        public const float Width = 1200, Height = 600, Dt = 1f / 120, MinImpact = 245;
        public static readonly Vector2 Center = new Vector2(Width, Height) * .5f;
        public const int LastStage = 5;
        public readonly List<Blade> Blades = new List<Blade>();
        public readonly List<Target> Targets = new List<Target>();
        public readonly List<Strike> Strikes = new List<Strike>();
        public readonly Perk[] Choices = { Perk.Power, Perk.Count, Perk.Rebound };
        public Phase State { get; private set; }
        public int Stage { get; private set; }
        public int Wave { get; private set; }
        public int WaveCount => Stage == LastStage ? 1 : 2;
        public int Active { get; private set; }
        public int Down { get; private set; }
        public int Kills { get; private set; }
        public float Time { get; private set; }
        public float Power { get; private set; } = 1f;
        public float MaxSpeed { get; private set; } = 2100;
        public float Thrust { get; private set; } = 15800;
        public float Restitution { get; private set; } = .42f;
        public float Recall { get; private set; } = .28f;
        public float RetainSpeed { get; private set; } = .67f;
        public float PeakSpeed { get; private set; }
        float waveTime;
        public Swarm() => Prepare(20);

        void Prepare(int count)
        {
            Stage++;
            Wave = 0;
            Strikes.Clear();
            Targets.Clear();
            Blades.Clear();
            for (int i = 0; i < count; i++) Blades.Add(new Blade(i));
            Active = count;
            Down = 0;
            PeakSpeed = 0;
            Spawn();
            State = Phase.Ready;
        }

        void Spawn()
        {
            Wave++;
            waveTime = 0;
            bool final = Stage == LastStage;
            int count = final ? 4 : Stage + 2 + Wave;
            for (int i = 0; i < count; i++)
            {
                float a = (i + .13f * Stage + (Wave - 1) * .49f) * 2 * MathF.PI / count;
                Vector2 at = Center + new Vector2(486 * MathF.Cos(a), 228 * MathF.Sin(a));
                Targets.Add(new Target(at, Stage, i, final && i == 0));
            }
            foreach (var b in Blades) b.Contacts = 0;
        }

        public void Start()
        {
            if (State == Phase.Ready) State = Phase.Battle;
        }

        public void Pick(int choice)
        {
            if (State != Phase.Reward || choice < 0 || choice >= Choices.Length) return;
            int count = Blades.Count;
            switch (Choices[choice])
            {
                case Perk.Power: Power *= 1.4f; break;
                case Perk.Count: count = (int)MathF.Ceiling(count * 1.35f); break;
                case Perk.Rebound: Restitution = .96f; break;
                case Perk.Recovery: Recall = .09f; break;
                case Perk.Speed: MaxSpeed = 3100; Thrust *= 1.5f; break;
                case Perk.Penetration: RetainSpeed = .93f; break;
            }
            Prepare(count);
        }

        public void Step(Vector2 cursor, Force force)
        {
            if (State != Phase.Battle) return;
            Time += Dt;
            waveTime += Dt;
            PeakSpeed = 0;
            MoveTargets();
            foreach (var b in Blades)
            {
                if (b.State == Condition.Broken) continue;
                b.Grace -= Dt;
                if (b.State == Condition.Down)
                {
                    if (force != Force.Pull) b.WaitForRelease = false;
                    b.RecoveryTime = force == Force.Pull && !b.WaitForRelease ? b.RecoveryTime + Dt : 0;
                    if (b.RecoveryTime < Recall) continue;
                    b.State = Condition.Active;
                    b.RecoveryTime = 0;
                }
                MoveBlade(b, cursor, force);
                HitTargets(b);
            }
            ResolveStrikes(force);
            Active = Down = 0;
            foreach (var b in Blades)
            {
                if (b.State == Condition.Active) Active++;
                if (b.State == Condition.Down) Down++;
            }
            // 最後の敵を倒したフレームではクリアを優先する。
            if (!Targets.Exists(t => t.Health > 0))
            {
                Strikes.Clear();
                Targets.Clear();
                if (Wave < WaveCount) Spawn();
                else if (Stage == LastStage) State = Phase.Won;
                else
                {
                    Choices[2] = (Perk)((int)Perk.Rebound + Stage - 1);
                    State = Phase.Reward;
                }
            }
            else if (Active + Down == 0) State = Phase.Lost;
        }

        void MoveBlade(Blade b, Vector2 cursor, Force force)
        {
            Vector2 v = b.Velocity;
            if (force == Force.Pull)
            {
                // 長押しで剣が重ならないよう、ばねの平衡点をずらす。
                Vector2 offset = cursor + b.HomeOffset - b.Position;
                v += (offset * (33 * b.Response) - v * 6.0f) * Dt;
                // 吸引中だけ速度を制限するため、反発後の慣性で上限を超えることがある。
                if (v.LengthSquared() > 1120 * 1120 && v.LengthSquared() > b.Velocity.LengthSquared())
                    v = Vector2.Normalize(v) * MathF.Max(1120, b.Velocity.Length());
            }
            else
            {
                if (force == Force.Push)
                {
                    Vector2 outward = b.Position - cursor;
                    float d = outward.Length();
                    var normal = d > .01f ? outward / d : Vector2.Normalize(b.HomeOffset);
                    float strength = MathF.Max(0, 1 - d / 450);
                    v += normal * (Thrust * strength * strength * b.Response * Dt);
                }
                v *= 1 - .93f * Dt;
            }
            float speed = v.Length();
            if (speed > MaxSpeed) v *= MaxSpeed / speed;
            if (v.LengthSquared() < .25f) v = Vector2.Zero;
            Vector2 p = b.Position + v * Dt;
            if (p.X < 8 || p.X > Width - 8) v.X *= -Restitution;
            if (p.Y < 8 || p.Y > Height - 8) v.Y *= -Restitution;
            b.Position = Vector2.Clamp(p, new Vector2(8), new Vector2(Width - 8, Height - 8));
            b.Velocity = v;
            if (v.LengthSquared() > 1) b.Facing = Vector2.Normalize(v);
            PeakSpeed = MathF.Max(PeakSpeed, MathF.Min(speed, MaxSpeed));
        }

        void HitTargets(Blade b)
        {
            // 判定円に入った瞬間だけ攻撃し、内部にとどまっても連続で当てない。
            int inside = 0;
            for (int i = 0; i < Targets.Count; i++)
            {
                Target t = Targets[i];
                if (t.Health <= 0) continue;
                float r = t.Radius + 5;
                if (Vector2.DistanceSquared(t.Position, b.Position) > r * r) continue;
                float sq = b.Velocity.LengthSquared();
                if ((b.Contacts & (1 << i)) != 0) { inside |= 1 << i; continue; }
                if (sq < MinImpact * MinImpact) continue;
                inside |= 1 << i;
                // ボスの盾は中央側を向く。外側に回り込んでから引くと弱点を狙える。
                if (t.Boss && Vector2.Dot(b.Position - t.Position, Center - t.Position) > 0)
                {
                    b.Velocity *= -.45f;
                    continue;
                }
                t.Health = MathF.Max(0, t.Health - Power * sq / (650f * 650f));
                if (t.Health == 0) Kills++;
                t.HitFlash = .105f;
                b.Velocity *= RetainSpeed;
            }
            b.Contacts = inside;
        }

        void MoveTargets()
        {
            for (int i = 0; i < Targets.Count; ++i)
            {
                Target t = Targets[i];
                if (t.Health <= 0) continue;
                t.HitFlash = MathF.Max(0, t.HitFlash - Dt);
                Blade nearest = null;
                float best = float.MaxValue;
                foreach (var b in Blades)
                {
                    if (b.State == Condition.Broken) continue;
                    float d = Vector2.DistanceSquared(t.Position, b.Position);
                    if (d < best) { best = d; nearest = b; }
                }
                if (nearest == null) continue;
                Vector2 delta = nearest.Position - t.Position;
                if (t.Boss || (Stage >= 3 && Stage < LastStage && i % 3 == 0))
                {
                    float a = (i + .13f * Stage + (Wave - 1) * .49f) * 2 * MathF.PI / Targets.Count;
                    a += waveTime * (t.Boss ? .54f : .38f);
                    t.Position = Center + new Vector2(486 * MathF.Cos(a), 228 * MathF.Sin(a));
                }
                else if (best > 68 * 68)
                    t.Position += Vector2.Normalize(delta) * ((32 + 6 * Stage) * Dt);
                if (!t.Boss && Stage == LastStage && Targets[0].Health > 0)
                {
                    // 半円の盾を見分けられるよう、ボスの輪郭を残す。
                    var away = t.Position - Targets[0].Position;
                    if (away.LengthSquared() < 100 * 100)
                        t.Position = Targets[0].Position + (away.LengthSquared() > 1 ? Vector2.Normalize(away) : Vector2.UnitX) * 100;
                }
                t.Position = Vector2.Clamp(t.Position, new Vector2(t.Radius), new Vector2(Width, Height) - new Vector2(t.Radius));
                t.Cooldown -= Dt;
                if (t.Cooldown > 0) continue;
                t.Cooldown += t.Period;
                t.Shots++;
                if (t.Boss)
                {
                    // 剣が集まる位置を基準に、縦と横の帯を交互に攻撃する。
                    Vector2 axis = t.Shots % 2 == 0 ? Vector2.UnitX : Vector2.UnitY;
                    for (int j = -3; j <= 3; j++)
                    {
                        var at = nearest.Position + axis * (j * 165);
                        if (at.X >= 0 && at.X <= Width && at.Y >= 0 && at.Y <= Height)
                            Strikes.Add(new Strike(at, 106, 1.12f));
                    }
                }
                else Strikes.Add(new Strike(nearest.Position, 88 + 7 * Stage, 1.18f - Stage * .08f));
            }
        }

        void ResolveStrikes(Force force)
        {
            for (int i = Strikes.Count - 1; i >= 0; --i)
            {
                Strike s = Strikes[i];
                bool pending = s.Time > 0;
                s.Time -= Dt;
                if (s.Time <= -.16f) { Strikes.RemoveAt(i); continue; }
                if (s.Time > 0 || !pending) continue;
                foreach (var b in Blades)
                {
                    if (b.State == Condition.Broken || b.Grace > 0 || Vector2.DistanceSquared(b.Position, s.Position) > s.Radius * s.Radius) continue;
                    b.State = b.State == Condition.Active ? Condition.Down : Condition.Broken;
                    b.WaitForRelease = force == Force.Pull;
                    b.Grace = 1.1f;
                    b.Velocity = Vector2.Zero;
                    b.RecoveryTime = 0;
                }
            }
        }
    }
}
