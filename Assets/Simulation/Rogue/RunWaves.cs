using System;
using System.Numerics;

namespace FluxSwarm
{
    public sealed partial class RunCombat
    {
        // 序盤は方向転換の時間を確保し、連射中の間隔は変えない。
        int WindupTicks => RunBattle.WarningTicks + (startsNeutral ? 60 : 0);
        int RecoveryInterval(int ticks) => startsNeutral ? ticks * 3 / 2 : ticks;
        int waveKillsAtStart, batchStart, batchSize;
        public int Batch { get; private set; }
        public int BatchTick => Tick - batchStart;
        // ボス戦は時間で増援を呼び、残りの敵にかかわらずボス撃破で終わる。
        public int BatchCount => BossWave ? 0 : !startsNeutral ? 1 : Stage < 4 ? 3 : 4;

        static readonly int[,] Rosters =
        {
            {0,5,0,0,0},{5,2,0,0,0},{6,2,1,0,0},
            {6,4,1,1,0},{8,4,1,1,1},{9,5,2,2,0},
            {8,4,2,2,1},{11,5,2,2,2},{12,6,3,3,1},
            {10,5,2,3,2},{15,6,3,3,2},{18,7,4,4,2},
            {12,6,3,4,3},{16,8,4,4,2}
        };
        void BeginWave(int wave)
        {
            Wave = wave;
            waveStart = Tick;
            waveKillsAtStart = Kills;
            batchStart = Tick;
            Batch = 1;
            Page = RunPage.Battle;
            enemies.Clear();
            events.Clear();
            warnings.Clear();
            pending.Clear();
            LastAttack = null;
            nextCaster = bossPattern = salvo = casts = 0;
            nextAttackTick = wave == 1 ? RunBattle.SafeTicks : RecoveryInterval(wave == RunBattle.WaveCount ? 880 : 180);
            nextBossTick = 150;
            nextReinforcement = 720;
            if (wave == 1)
            {
                batchSize = RunBattle.EnemyCount;
                float rotation = (Seed % 101) * .0025f;
                for (int i = 0; i < RunBattle.EnemyCount; i++)
                {
                    float angle = MathF.PI + rotation + i * (2f * MathF.PI / RunBattle.EnemyCount);
                    Vector2 position = Swarm.Center + new Vector2(480f * MathF.Cos(angle), 234f * MathF.Sin(angle));
                    enemies.Add(new RunEnemy(i, position));
                }
                return;
            }
            if (BossWave)
            {
                enemies.Add(new RunEnemy(0, new Vector2(600, 112), RunKind.Boss, stage: Stage));
                return;
            }
            for (int kind = 0; kind < 5; kind++)
            {
                for (int i = 0; i < Rosters[wave - 1, kind]; i++)
                {
                    int id = enemies.Count;
                    enemies.Add(new RunEnemy(id, Spawn(id), (RunKind)kind, kind == 0 && i % 6 == 0, Stage));
                }
            }
            batchSize = enemies.Count;
        }

        bool FinishOrReinforce()
        {
            // 通常のウェーブでは敵の番号を再利用しない。炎上や予告が元の敵を参照し続けるため。
            int remaining = enemies.Count - (Kills - waveKillsAtStart);
            if (Batch == BatchCount) return remaining == 0;
            int threshold = Wave == 1 && Batch == 1 ? 3 : batchSize / 3;
            if (remaining > 0 && (remaining > threshold || BatchTick < 144)) return false;

            Batch++;
            batchStart = Tick;
            batchSize = Wave == 1 ? 5 : Math.Max(6, Stage * 4);
            int corner = (Seed & 3) + Wave + Batch;
            for (int i = 0; i < batchSize; i++)
            {
                int id = enemies.Count;
                int quadrant = (corner + i / 6) % 4;
                float x = 92 + (i % 6 / 3) * 68;
                float y = 92 + (i % 3) * 66;
                if ((quadrant & 1) != 0) x = Swarm.Width - x;
                if ((quadrant & 2) != 0) y = Swarm.Height - y;
                enemies.Add(new RunEnemy(id, new Vector2(x, y), RunKind.Swarm, i % 6 == 0, Stage));
            }
            nextAttackTick = Math.Max(nextAttackTick, WaveTick + 90);
            return false;
        }
        Vector2 Spawn(int id)
        {
            int slot = (id * 17 + Wave * 7 + (Seed % 40 + 40) % 40) % 40;
            float x = 90 + slot / 10 * 106;
            float y = 84 + (slot / 2 % 5) * 108;
            return new Vector2(slot % 2 == 0 ? x : Swarm.Width - x, y);
        }
        void Reinforce()
        {
            int round = nextReinforcement / 720;
            nextReinforcement += 720;
            int count = Stage == 1 ? 4 : startsNeutral ? 3 : 2;
            for (int i = 0; i < count; i++)
            {
                int id = 1;
                while (id < enemies.Count && enemies[id].Alive) id++;
                if (id > 6) return;
                if (i == 0) { Batch++; batchStart = Tick; }
                RunKind kind = Stage == 1 || i >= 2 ? RunKind.Swarm :
                    i == 0 ? RunKind.Standard : round % 2 == 0 ? RunKind.Shield : RunKind.Swarm;
                var at = new Vector2(i % 2 == 0 ? 88 : 1112, 110 + (round * 97 + i * 153) % 380);
                var enemy = new RunEnemy(id, at, kind, kind == RunKind.Swarm, Stage);
                if (id == enemies.Count) enemies.Add(enemy);
                else enemies[id] = enemy;
            }
        }
        static Vector2 Turn(Vector2 facing, Vector2 desired, float radians)
        {
            if (desired.LengthSquared() < .001f) return facing;
            desired = Vector2.Normalize(desired);
            float angle = MathF.Atan2(facing.X * desired.Y - facing.Y * desired.X, Vector2.Dot(facing, desired));
            angle = Math.Clamp(angle, -radians, radians);
            float c = MathF.Cos(angle), s = MathF.Sin(angle);
            return new Vector2(facing.X * c - facing.Y * s, facing.X * s + facing.Y * c);
        }
        void MoveEnemies(Vector2 center)
        {
            Vector2 lower = new Vector2(64f);
            Vector2 upper = new Vector2(Swarm.Width - 64f, Swarm.Height - 64f);
            int age = WaveTick + 1;
            for (int i = 0; i < enemies.Count; i++)
            {
                RunEnemy enemy = enemies[i];
                enemy.Previous = enemy.Position;
                if (!enemy.Alive || enemy.Frozen || Tick + 1 < enemy.InterruptedUntil) continue;
                Vector2 goal = center;
                float speed = 32f, stop = 120f;
                switch (enemy.Kind)
                {
                    case RunKind.Swarm:
                        speed = enemy.Leader ? 65f : 78f;
                        stop = 58f;
                        if (!enemy.Leader)
                        {
                            int lead = i;
                            while (lead > 0 && !enemies[lead].Leader && enemies[lead - 1].Kind == RunKind.Swarm) lead--;
                            if (lead < enemies.Count && enemies[lead].Alive && enemies[lead].Kind == RunKind.Swarm)
                            {
                                float a = i * 2.4f + age * .008f;
                                goal = enemies[lead].Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 54f;
                                stop = 8f;
                            }
                        }
                        break;
                    case RunKind.Heavy:
                        speed = 15f;
                        stop = 72f;
                        break;
                    case RunKind.Shield:
                        speed = 26f;
                        stop = 130f;
                        enemy.Shielded = Tick + 1 >= enemy.OpenUntil;
                        enemy.Facing = Turn(enemy.Facing, center - enemy.Position, .65f * Swarm.Dt);
                        break;
                    case RunKind.Field:
                        speed = 20f;
                        stop = 156f;
                        enemy.Pulling = (age / 240) % 2 == 0;
                        break;
                    case RunKind.Boss:
                        float angle = age * (.003f + enemy.Tier * .0007f);
                        goal = Swarm.Center + new Vector2(MathF.Sin(angle) * 350f, -MathF.Cos(angle * 1.4f) * 170f);
                        speed = (Stage == 1 ? 32f : 66f) + 22f * enemy.Tier;
                        stop = 1f;
                        enemy.Facing = Turn(enemy.Facing, center - enemy.Position, (.5f + .1f * enemy.Tier) * Swarm.Dt);
                        enemy.Shielded = Stage != 1 && Tick + 1 >= enemy.OpenUntil;
                        break;
                }
                speed *= 1f - .08f * enemy.IceLayers;
                Vector2 delta = goal - enemy.Position;
                float distance = delta.Length();
                if (distance > stop)
                {
                    float advance = MathF.Min(distance - stop, speed * Swarm.Dt);
                    enemy.Position = Vector2.Clamp(enemy.Position + delta * (advance / distance), lower, upper);
                }
            }
        }
        void ApplyFields()
        {
            foreach (RunEnemy enemy in enemies)
            {
                if (!enemy.Alive || enemy.Kind != RunKind.Field || enemy.Frozen || Tick + 1 < enemy.InterruptedUntil) continue;
                for (int i = 0; i < swords.Length; i++)
                {
                    LabField.Sword blade = field.Blades[i];
                    if (swords[i].Disabled || blade.Pinned) continue;
                    Vector2 delta = enemy.Position - blade.Position;
                    float distance = delta.Length();
                    if (distance < .001f || distance >= RunEnemy.FieldRadius) continue;
                    float strength = (1f - distance / RunEnemy.FieldRadius) * 2600f;
                    blade.Velocity += delta * ((enemy.Pulling ? strength : -strength) * Swarm.Dt / distance);
                }
            }
        }
        bool Casting(int id)
        {
            for (int i = 0; i < warnings.Count; i++) if (warnings[i].Source == id) return true;
            return false;
        }
        void Cast(RunEnemy enemy, RunPattern pattern)
        {
            Vector2 center = CenterOfSwords();
            if (pattern == RunPattern.Ring) center = enemy.Position;
            if (pattern == RunPattern.Sweep && enemy.Kind != RunKind.Boss)
                center = swords[(enemy.Id * 7 + casts * 11) % swords.Length].Position;
            var warning = new RunWarning(++sequence, enemy.Id, Tick, center, swords.Length, pattern, (casts & 1) == 0);
            warning.ImpactTick = Tick + WindupTicks + enemy.IceLayers * 8;
            warnings.Add(warning);
            casts++;
        }
        void ScheduleAttacks()
        {
            if (warnings.Count >= RunBattle.WarningLimit) return;
            if (BossWave && WaveTick >= nextBossTick && !Casting(0) &&
                !enemies[0].Frozen && Tick >= enemies[0].InterruptedUntil)
            {
                RunEnemy boss = enemies[0];
                RunPattern pattern = Stage == 1 ? (bossPattern % 2 == 0 ? RunPattern.Ring : RunPattern.Burst) :
                    bossPattern % 3 == 0 ? RunPattern.Burst :
                    bossPattern % 3 == 1 ? RunPattern.Sweep : RunPattern.Boundary;
                Cast(boss, pattern);
                bossPattern++;
                nextBossTick = WaveTick + RecoveryInterval(540 - boss.Tier * 60);
            }
            if (BossWave && Stage == 1) return;
            if (warnings.Count >= RunBattle.WarningLimit || WaveTick < nextAttackTick) return;
            RunKind preferred = Wave == 3 ? RunKind.Heavy : Wave == 4 ? RunKind.Shield : RunKind.Field;
            if (casts == 0 && Wave >= 3 && Wave <= 5)
            {
                for (int i = 0; i < enemies.Count; i++)
                    if (enemies[i].Alive && enemies[i].Kind == preferred) { nextCaster = i; break; }
            }
            for (int i = 0; i < enemies.Count; i++)
            {
                int id = nextCaster % enemies.Count;
                nextCaster = (id + 1) % enemies.Count;
                RunEnemy enemy = enemies[id];
                if (!enemy.Alive || Casting(id) || enemy.Kind == RunKind.Boss || enemy.Frozen ||
                    Tick < enemy.InterruptedUntil || (enemy.Kind == RunKind.Swarm && !enemy.Leader)) continue;
                RunPattern pattern = enemy.Kind == RunKind.Heavy ? RunPattern.Ring :
                    enemy.Kind == RunKind.Shield ? RunPattern.Sweep :
                    enemy.Kind == RunKind.Field ? RunPattern.Boundary : RunPattern.Burst;
                Cast(enemy, pattern);
                if (Wave == 1) nextAttackTick = WaveTick + RecoveryInterval(RunBattle.AttackPeriod);
                else if (Wave < 6 || Wave == RunBattle.WaveCount) nextAttackTick = WaveTick + RecoveryInterval(320);
                else
                {
                    salvo = (salvo + 1) % 3;
                    nextAttackTick = WaveTick + (salvo == 0 ? RecoveryInterval(440) : 52);
                }
                return;
            }
            nextAttackTick = WaveTick + 30;
        }
    }
}
