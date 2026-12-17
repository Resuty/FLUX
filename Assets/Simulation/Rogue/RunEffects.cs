using System;
using System.Collections.Generic;
using System.Numerics;

namespace FluxSwarm
{
    public sealed partial class RunCombat
    {
        public const int EffectBudget = 48;
        readonly int[] bounces = new int[RunCards.MaxSwords];
        readonly float[] resonance = new float[RunCards.MaxSwords];
        readonly bool[] recalled = new bool[RunCards.MaxSwords];
        readonly HashSet<int> visited = new HashSet<int>();
        readonly HashSet<int> spreadTargets = new HashSet<int>();
        readonly Queue<Pulse> pending = new Queue<Pulse>();
        int remaining;

        readonly struct Pulse
        {
            public readonly int Sword, Target, Attack, Origin;
            public readonly float Amount;
            public readonly RunDamageKind Kind;
            public Pulse(int sword, int target, int attack, int origin, RunDamageKind kind, float amount)
            {
                Sword = sword;
                Target = target;
                Attack = attack;
                Origin = origin;
                Kind = kind;
                Amount = amount;
            }
        }

        void ResetEffects()
        {
            Array.Clear(bounces, 0, bounces.Length);
            Array.Clear(resonance, 0, resonance.Length);
            Array.Clear(recalled, 0, recalled.Length);
            pending.Clear();
            visited.Clear();
            spreadTargets.Clear();
            remaining = 0;
        }

        void PrepareRecall(Force mode)
        {
            Array.Clear(recalled, 0, swords.Length);
            if (Walls != LabField.WallRule.Pin || mode != Force.Pull || Mode == Force.Pull) return;
            int count = 0;
            for (int i = 0; i < swords.Length; i++)
            {
                var blade = field.Blades[i];
                if (swords[i].Disabled || !blade.Pinned) continue;
                count++;
                recalled[i] = true;
                if (Draft.Has(RunCard.Charge))
                {
                    float age = Math.Clamp((Tick - blade.ImpactTick) / 240f, 0f, 1f);
                    blade.StoredVelocity *= 1f + .5f * age;
                }
            }
            if (!Draft.Has(RunCard.Resonance)) return;
            for (int i = 0; i < swords.Length; i++)
                if (recalled[i]) resonance[i] = count / (float)swords.Length;
        }

        void WallEffects(int index, LabField.Sword blade)
        {
            if (recalled[index] && Draft.Has(RunCard.Aftershock))
            {
                BeginEffects();
                Area(index, ++sequence, -1, previousPositions[index], 120f, RunDamageKind.RecallShock, 5f);
                Drain();
            }
            if (Walls != LabField.WallRule.Rebound || blade.ImpactTick != Tick) return;
            if (Draft.Has(RunCard.Momentum)) bounces[index] = Math.Min(2, bounces[index] + 1);
            if (!Draft.Has(RunCard.Shock)) return;
            BeginEffects();
            Area(index, ++sequence, -1, blade.ImpactPoint, 120f, RunDamageKind.WallShock, 5f);
            Drain();
        }

        void BeginEffects()
        {
            pending.Clear();
            spreadTargets.Clear();
            remaining = EffectBudget;
        }

        void Enqueue(int sword, int attack, int origin, RunEnemy target, RunDamageKind kind, float amount)
        {
            if (remaining <= 0 || !target.Alive) return;
            remaining--;
            pending.Enqueue(new Pulse(sword, target.Id, attack, origin, kind, amount));
        }

        void Area(int sword, int attack, int origin, Vector2 center, float radius, RunDamageKind kind, float amount)
        {
            foreach (var target in enemies)
            {
                if (!target.Alive || Vector2.DistanceSquared(center, target.Position) > radius * radius) continue;
                if (kind == RunDamageKind.IceBurst && target.Id == origin) continue;
                if (kind == RunDamageKind.FireSpread && (target.Id == origin || !spreadTargets.Add(target.Id))) continue;
                Enqueue(sword, attack, origin, target, kind, amount);
            }
        }

        void Drain()
        {
            while (pending.Count > 0)
            {
                Pulse pulse = pending.Dequeue();
                RunEnemy target = enemies[pulse.Target];
                if (!target.Alive) continue;
                if (pulse.Kind == RunDamageKind.FireSpread || pulse.Kind == RunDamageKind.Plasma)
                {
                    events.Add(new RunDamage(Tick, pulse.Sword, target.Id, pulse.Attack, pulse.Kind, 0, pulse.Origin));
                    Burn(pulse.Sword, pulse.Attack, target);
                }
                else if (pulse.Kind == RunDamageKind.Cryo)
                {
                    events.Add(new RunDamage(Tick, pulse.Sword, target.Id, pulse.Attack, pulse.Kind, 0, pulse.Origin));
                    Chill(pulse.Sword, pulse.Attack, target);
                }
                else Hurt(pulse.Sword, pulse.Attack, target, pulse.Kind, pulse.Amount, pulse.Origin);
            }
        }

        void Hurt(int sword, int attack, RunEnemy target, RunDamageKind kind, float amount, int origin = -1)
        {
            if (!target.Alive) return;
            target.Health = MathF.Max(0, target.Health - amount);
            events.Add(new RunDamage(Tick, sword, target.Id, attack, kind, amount, origin));
            if (target.Alive) return;
            Kills++;
            DropPickup(target);
            if (target.BurnStacks > 0 && Draft.Has(RunCard.Spread))
                Area(sword, attack, target.Id, target.Position, 190f, RunDamageKind.FireSpread, 0);
            target.Burns.Clear();
            target.Frozen = false;
            target.IceLayers = 0;
        }

        void PhysicalHit(int sword, RunEnemy target, float amount)
        {
            BeginEffects();
            int attack = ++sequence;
            amount *= 1f + .25f * Draft.Level(RunCard.Sharp);
            amount *= 1f + .25f * bounces[sword];
            amount *= 1f + resonance[sword];
            bounces[sword] = 0;
            resonance[sword] = 0;
            if (target.Frozen && Draft.Has(RunCard.Brittle)) amount *= 1.75f;
            bool burning = target.BurnStacks > 0 || Draft.Has(RunCard.Ignite);
            Hurt(sword, attack, target, RunDamageKind.Crossing, amount);
            if (target.Alive && Draft.Has(RunCard.Ignite)) Burn(sword, attack, target);
            if (target.Alive && Draft.Has(RunCard.Frost)) Chill(sword, attack, target);
            if (Draft.Has(RunCard.Discharge)) Chain(sword, attack, target, burning);
            Drain();
        }

        void Burn(int sword, int attack, RunEnemy target)
        {
            target.Burns.Add(new RunBurn { Source = sword, Attack = attack, Next = Tick + 60, Remaining = 6 });
            if (target.BurnStacks < 5 || !Draft.Has(RunCard.Detonate)) return;
            target.Burns.Clear();
            Area(sword, attack, target.Id, target.Position, 150f, RunDamageKind.Explosion, 12f);
        }

        void TickBurns()
        {
            if (!Draft.Has(RunCard.Ignite)) return;
            foreach (RunEnemy target in enemies)
            {
                for (int i = target.Burns.Count - 1; i >= 0 && target.Alive; i--)
                {
                    RunBurn burn = target.Burns[i];
                    if (Tick < burn.Next) continue;
                    BeginEffects();
                    Hurt(burn.Source, burn.Attack, target, RunDamageKind.Burn, Draft.Has(RunCard.Blaze) ? 2f : 1f, target.Id);
                    if (target.Alive)
                    {
                        burn.Remaining--;
                        burn.Next += 60;
                        if (burn.Remaining == 0) target.Burns.RemoveAt(i);
                        else target.Burns[i] = burn;
                    }
                    Drain();
                    if (target.Burns.Count <= i) i = target.Burns.Count;
                }
            }
        }

        void ExpireIce()
        {
            if (!Draft.Has(RunCard.Frost)) return;
            foreach (var target in enemies)
            {
                if (target.IceLayers == 0 || Tick + 1 < target.ThawTick) continue;
                target.IceLayers = 0;
                target.Frozen = false;
            }
        }

        void Chill(int sword, int attack, RunEnemy target)
        {
            int limit = Draft.Has(RunCard.Deep) ? 6 : 8;
            target.IceLayers++;
            target.ThawTick = Tick + 240;
            foreach (var warning in warnings)
                if (warning.Source == target.Id)
                    warning.ImpactTick = Math.Min(warning.StartTick + WindupTicks + 64, warning.ImpactTick + 8);
            if (target.IceLayers == limit - 1)
            {
                target.Frozen = true;
                target.ThawTick = Tick + (target.Kind == RunKind.Boss || target.Kind == RunKind.Heavy ? 48 : 120);
                events.Add(new RunDamage(Tick, sword, target.Id, attack, RunDamageKind.Freeze, 0, target.Id));
                return;
            }
            if (target.IceLayers < limit) return;
            target.Frozen = false;
            target.IceLayers = 0;
            bool protectedEnemy = target.Kind == RunKind.Heavy || target.Kind == RunKind.Boss;
            if (protectedEnemy)
            {
                target.InterruptedUntil = Tick + 36;
                for (int i = warnings.Count - 1; i >= 0; i--)
                    if (warnings[i].Source == target.Id) warnings.RemoveAt(i);
            }
            if (Draft.Has(RunCard.Thermal) && target.BurnStacks > 0)
            {
                int ticks = 0;
                foreach (var burn in target.Burns) ticks += burn.Remaining;
                target.Burns.Clear();
                Hurt(sword, attack, target, RunDamageKind.Thermal, ticks * (Draft.Has(RunCard.Blaze) ? 2f : 1f), target.Id);
            }
            if (target.Alive) Hurt(sword, attack, target, RunDamageKind.Shatter, protectedEnemy ? 24f : target.Health, target.Id);
            if (Draft.Has(RunCard.IceBurst)) Area(sword, attack, target.Id, target.Position, 190f, RunDamageKind.IceBurst, 10f);
        }

        void Chain(int sword, int attack, RunEnemy start, bool burning)
        {
            visited.Clear();
            visited.Add(start.Id);
            RunEnemy current = start;
            int hops = Draft.Has(RunCard.Conductor) ? 4 : 2;
            float range = Draft.Has(RunCard.Arc) ? 330f : 185f;
            for (int hop = 0; hop < hops; hop++)
            {
                RunEnemy next = null;
                float best = range * range;
                foreach (var candidate in enemies)
                {
                    if (!candidate.Alive || visited.Contains(candidate.Id)) continue;
                    float d = Vector2.DistanceSquared(current.Position, candidate.Position);
                    if (d > best || (next != null && d == best)) continue;
                    best = d;
                    next = candidate;
                }
                if (next == null) break;
                visited.Add(next.Id);
                Enqueue(sword, attack, current.Id, next, RunDamageKind.Lightning, Draft.Has(RunCard.Voltage) ? 4f : 2f);
                bool transfer = burning && Draft.Has(RunCard.Plasma);
                if (transfer) Enqueue(sword, attack, current.Id, next, RunDamageKind.Plasma, 0);
                if (Draft.Has(RunCard.Cryo)) Enqueue(sword, attack, current.Id, next, RunDamageKind.Cryo, 0);
                burning = transfer || next.BurnStacks > 0;
                current = next;
            }
        }
    }
}
