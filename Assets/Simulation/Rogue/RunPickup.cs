using System;
using System.Collections.Generic;
using System.Numerics;

namespace FluxSwarm
{
    public readonly struct RunPickup
    {
        public const int Amount = 5;
        public const int Lifetime = 1200;
        public const int Delay = 30;
        public const float Reach = 24f;
        public readonly Vector2 Position;
        public readonly int SpawnTick;

        internal RunPickup(Vector2 position, int tick)
        {
            Position = position;
            SpawnTick = tick;
        }

        internal bool Crossed(Vector2 from, Vector2 to)
        {
            Vector2 travel = to - from;
            float length = travel.LengthSquared();
            float t = length > 0 ? Math.Clamp(Vector2.Dot(Position - from, travel) / length, 0f, 1f) : 0;
            return Vector2.DistanceSquared(Position, from + travel * t) <= Reach * Reach;
        }
    }

    public sealed partial class RunCombat
    {
        readonly List<RunPickup> pickups = new List<RunPickup>();
        public IReadOnlyList<RunPickup> Pickups { get; }
        public int Healed { get; private set; }

        void DropPickup(RunEnemy target)
        {
            if (!startsNeutral || (target.Kind == RunKind.Boss && Wave == RunBattle.WaveCount)) return;
            // 連続ドロップを抑え、強化の抽選に影響しないよう、撃破数で出現を決める。
            if (Kills % 15 == 4 || target.Kind == RunKind.Boss)
                pickups.Add(new RunPickup(target.Position, Tick));
        }

        void CollectPickups()
        {
            Healed = 0;
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                var item = pickups[i];
                int age = Tick - item.SpawnTick;
                if (age >= RunPickup.Lifetime)
                {
                    pickups.RemoveAt(i);
                    continue;
                }
                if (age < RunPickup.Delay || Health >= RunHealth.Maximum) continue;
                for (int j = 0; j < swords.Length; j++)
                {
                    if (swords[j].Disabled || swords[j].Pinned ||
                        !item.Crossed(previousPositions[j], swords[j].Position)) continue;
                    int amount = Math.Min(RunPickup.Amount, RunHealth.Maximum - Health);
                    Health += amount;
                    Healed += amount;
                    pickups.RemoveAt(i);
                    break;
                }
            }
        }
    }
}
