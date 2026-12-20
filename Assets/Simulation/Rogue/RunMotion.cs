using System;
using System.Numerics;
using Control = FluxSwarm.LabField.Control;
using WallRule = FluxSwarm.LabField.WallRule;

namespace FluxSwarm
{
    // 通常の戦闘では初期の剣を実験場と共有し、増殖分は戦闘側で追加する。
    internal sealed class RunMotion
    {
        readonly LabField lab;
        readonly bool campaign;
        LabField.Sword[] blades;
        float speedLimit;
        bool expanded;
        public LabField.Sword[] Blades => blades;
        public int Tick { get; private set; }
        public Vector2 Aim { get; private set; }
        public Force Mode { get; private set; }
        public WallRule Walls => lab.Walls;
        public RunMotion(LabField physics, bool campaign)
        {
            lab = physics;
            this.campaign = campaign;
        }

        public void Reset()
        {
            lab.Settings.Restore();
            lab.Reset();
            if (campaign) lab.SelectWalls(WallRule.Rebound);
            blades = lab.Blades;
            speedLimit = LabField.Limit;
            expanded = false;
            Tick = 0;
            Aim = Swarm.Center;
            Mode = Force.Free;
        }

        public void Configure(RunDraft draft)
        {
            var settings = lab.Settings;
            // 壁の効果を選ぶまでは法線方向の速度だけを消し、壁に沿った動きを残す。
            if (draft.Walls.HasValue) lab.SelectWalls(draft.Walls.Value);
            settings[Control.Bounce] = !draft.Walls.HasValue ? 0 : draft.Has(RunCard.Elastic) ? 1f : .88f;
            int completed = draft.Picks.Count / 3;
            float pull = campaign ? 20f + 12f * completed : 72f;
            float push = campaign ? 6000f + 3000f * completed : 19500f;
            settings[Control.Attraction] = pull * (1f + .25f * draft.Level(RunCard.Pull));
            settings[Control.Repulsion] = push * (1f + .25f * draft.Level(RunCard.Push));
            if (campaign) settings[Control.CoastDrag] = 1f;
            settings[Control.TangentDrag] = (campaign ? .4f : .22f) * (1f - .25f * draft.Level(RunCard.Spin));
            speedLimit = draft.SpeedLimit;
            int count = LabField.Count + RunCards.Extra * draft.Level(RunCard.Growth);
            expanded = campaign || count > LabField.Count || speedLimit > LabField.Limit;
            if (count == blades.Length) return;
            int old = blades.Length;
            Array.Resize(ref blades, count);
            for (int i = old; i < count; i++)
            {
                var blade = new LabField.Sword(i % LabField.Count);
                float angle = (i - LabField.Count) * 2.399963f;
                blade.Position = Swarm.Center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (35f + i % 6 * 3f);
                blades[i] = blade;
            }
        }

        public void Step(Vector2 aim, Force mode)
        {
            if (!expanded)
            {
                lab.Step(aim, mode);
                Tick = lab.Tick;
                Aim = lab.Aim;
                Mode = lab.Mode;
                return;
            }
            Aim = Vector2.Clamp(aim, Vector2.Zero, new Vector2(Swarm.Width, Swarm.Height));
            bool recall = mode == Force.Pull && Mode != Force.Pull;
            Mode = mode;
            Tick++;
            var settings = lab.Settings;
            float radial = MathF.Exp(-settings[Control.RadialDrag] * Swarm.Dt);
            float tangent = MathF.Exp(-settings[Control.TangentDrag] * Swarm.Dt);
            float coast = MathF.Exp(-settings[Control.CoastDrag] * Swarm.Dt);
            for (int i = 0; i < blades.Length; i++)
            {
                var blade = blades[i];
                Vector2 offset = i < LabField.Count ? blade.Offset : new Vector2(-blade.Offset.Y, blade.Offset.X) * 1.25f;
                Vector2 delta = Aim - blade.Position;
                float distance = delta.Length();
                Vector2 toward = distance > .001f ? delta / distance : -Vector2.Normalize(offset);
                if (blade.Pinned)
                {
                    blade.Facing = toward;
                    if (!recall) continue;
                    blade.Velocity = toward * (blade.StoredVelocity.Length() * settings[Control.Recall]);
                    blade.StoredVelocity = Vector2.Zero;
                }
                Vector2 v = blade.Velocity;
                if (mode == Force.Pull)
                {
                    Vector2 rest = delta + offset;
                    Vector2 normal = rest.LengthSquared() > .0001f ? Vector2.Normalize(rest) : toward;
                    // 半径方向を強く減衰させ、目標を回り込む動きを残す。
                    Vector2 vr = normal * Vector2.Dot(v, normal);
                    v = vr * radial + (v - vr) * tangent + rest * (settings[Control.Attraction] * blade.Response * Swarm.Dt);
                }
                else
                {
                    if (mode == Force.Push)
                    {
                        float u = MathF.Max(0, 1 - distance / 450f);
                        v -= toward * (settings[Control.Repulsion] * u * u * blade.Response * Swarm.Dt);
                    }
                    v *= coast;
                }
                float speed = v.Length();
                if (speed > speedLimit) v *= speedLimit / speed;
                if (speed < .5f && (mode == Force.Free || (mode == Force.Pull && (delta + offset).LengthSquared() < .01f)))
                    v = Vector2.Zero;
                blade.Velocity = v;
                Drift(blade);
                if (!blade.Pinned && blade.Velocity.LengthSquared() > 1f) blade.Facing = Vector2.Normalize(blade.Velocity);
            }
        }

        static float Crossing(float x, float v, float max) => MathF.Abs(v) < .00001f ?
            float.PositiveInfinity : MathF.Max(0, ((v > 0 ? max : LabField.Edge) - x) / v);

        void Drift(LabField.Sword blade)
        {
            float remaining = Swarm.Dt;
            for (int n = 0; n < 2 && remaining > 0; n++)
            {
                var p = blade.Position;
                var v = blade.Velocity;
                float tx = Crossing(p.X, v.X, Swarm.Width - LabField.Edge);
                float ty = Crossing(p.Y, v.Y, Swarm.Height - LabField.Edge);
                float hit = MathF.Min(tx, ty);
                if (hit > remaining) break;
                // 角に同時に当たったときは、X方向の壁から処理する。
                Vector2 normal = tx <= ty ? new Vector2(v.X > 0 ? -1 : 1, 0) : new Vector2(0, v.Y > 0 ? -1 : 1);
                blade.Position = p + v * hit;
                remaining -= hit;
                bool pin = Walls == WallRule.Pin;
                if (-Vector2.Dot(v, normal) > 80 || pin)
                {
                    blade.ImpactPoint = blade.Position;
                    blade.ImpactNormal = normal;
                    blade.ImpactTick = Tick;
                }
                if (pin)
                {
                    blade.StoredVelocity = v;
                    blade.Velocity = Vector2.Zero;
                    Vector2 toward = Aim - blade.Position;
                    blade.Facing = toward.LengthSquared() > .001f ? Vector2.Normalize(toward) : normal;
                    return;
                }
                blade.Velocity = v - normal * ((1 + lab.Settings[Control.Bounce]) * Vector2.Dot(v, normal));
            }
            blade.Position = Vector2.Clamp(blade.Position + blade.Velocity * remaining,
                new Vector2(LabField.Edge), new Vector2(Swarm.Width - LabField.Edge, Swarm.Height - LabField.Edge));
        }
    }
}
