using System;
using System.Numerics;

namespace FluxSwarm
{
    // Positions use the original field's pixel coordinates. One step is always 1/120 s.
    // Individual blade response and rest offsets come from the five-stage game's distribution.
    public sealed class LabField
    {
        public const int Count = 30;
        public const float Limit = 2400;
        public const float Edge = 10;
        public const float Dt = Swarm.Dt;

        public enum WallRule { Rebound, Pin }
        public enum Control { Attraction, Repulsion, RadialDrag, TangentDrag, CoastDrag, Bounce, Recall }

        public sealed class Tuning
        {
            static readonly float[] low = { 15, 4000, 0, 0, 0, 0, 0 };
            static readonly float[] high = { 150, 36000, 16, 5, 2, 1, 1 };
            static readonly float[] initial = { 72, 19500, 5.4f, .22f, .32f, .88f, .74f };
            readonly float[] values = (float[])initial.Clone();

            public float this[Control control]
            {
                get => values[(int)control];
                set
                {
                    int i = (int)control;
                    values[i] = Math.Clamp(value, low[i], high[i]);
                }
            }
            public float Normalized(Control control)
            {
                int i = (int)control;
                return (values[i]-low[i])/(high[i]-low[i]);
            }
            public void Adjust(Control control, float fraction)
            {
                int i = (int)control;
                this[control] = low[i]+(high[i]-low[i])*fraction;
            }
            public void Restore()
            {
                initial.CopyTo(values,0);
            }
        }

        public sealed class Sword
        {
            public Vector2 Position, Velocity, Facing;
            public readonly Vector2 Offset;
            public readonly float Response;
            public Vector2 StoredVelocity;
            public bool Pinned => StoredVelocity.LengthSquared() > 0;
            public int ImpactTick = -1000;
            public Vector2 ImpactPoint, ImpactNormal;

            internal Sword(int index)
            {
                var seed = new Blade(index);
                Offset = seed.HomeOffset;
                Facing = seed.Facing;
                Response = 1 + (seed.Response-1)*2f;
                Position = seed.Position;
            }
        }

        public readonly Sword[] Blades = new Sword[Count];
        public readonly Tuning Settings = new Tuning();
        public int Tick { get; private set; }
        public int Pinned { get; private set; }
        public float PeakSpeed { get; private set; }
        public Vector2 Aim { get; private set; }
        public Force Mode { get; private set; }
        public WallRule Walls { get; private set; }

        public LabField() => Reset();

        public void SelectWalls(WallRule rule)
        {
            if (Walls == rule) return;
            Walls = rule;
            // A live switch to rebound releases existing pins using their original collision.
            if (rule != WallRule.Rebound) return;
            foreach (var b in Blades)
            {
                if (!b.Pinned) continue;
                b.Velocity = Reflect(b.StoredVelocity, b.ImpactNormal);
                b.StoredVelocity = Vector2.Zero;
                if (b.Velocity.LengthSquared() > 1) b.Facing = Vector2.Normalize(b.Velocity);
            }
            Pinned = 0;
        }

        public void Reset()
        {
            for (int i=0;i<Count;i++) Blades[i] = new Sword(i);
            Aim = Swarm.Center;
            Mode = Force.Free;
            Tick = Pinned = 0;
            PeakSpeed = 0;
        }

        public void Step(Vector2 aim, Force mode)
        {
            Aim = Vector2.Clamp(aim,Vector2.Zero,new Vector2(Swarm.Width,Swarm.Height));
            bool recall = mode == Force.Pull && Mode != Force.Pull;
            Mode = mode;
            Tick++;
            PeakSpeed = Pinned = 0;
            float radial = MathF.Exp(-Settings[Control.RadialDrag]*Dt);
            float tangent = MathF.Exp(-Settings[Control.TangentDrag]*Dt);
            float coast = MathF.Exp(-Settings[Control.CoastDrag]*Dt);
            foreach (var b in Blades)
            {
                Vector2 delta = Aim-b.Position;
                float distance = delta.Length();
                Vector2 toward = distance > .001f ? delta/distance : -Vector2.Normalize(b.Offset);
                if (b.Pinned)
                {
                    b.Facing = toward;
                    if (!recall) { Pinned++; continue; }
                    // A held sword remembers only part of its incoming speed. No teleport to the pointer.
                    b.Velocity = toward*(b.StoredVelocity.Length()*Settings[Control.Recall]);
                    b.StoredVelocity = Vector2.Zero;
                }

                Vector2 v = b.Velocity;
                if (mode == Force.Pull)
                {
                    // A moving well supplies angular momentum. Static attraction never adds spin.
                    // Independent rest points keep a settled cluster readable.
                    var offset = delta+b.Offset;
                    var normal = offset.LengthSquared() > .0001f ? Vector2.Normalize(offset) : toward;
                    var vr = normal*Vector2.Dot(v,normal);
                    v = vr*radial + (v-vr)*tangent + offset*(Settings[Control.Attraction]*b.Response*Dt);
                }
                else
                {
                    if (mode == Force.Push)
                    {
                        float u = MathF.Max(0,1-distance/450);
                        v -= toward*(Settings[Control.Repulsion]*u*u*b.Response*Dt);
                    }
                    v *= coast;
                }
                float speed = v.Length();
                if (speed>Limit) v *= Limit/speed;
                // Suppress droop at rest without erasing the first small steps of a weak pull.
                if (speed<.5f && (mode==Force.Free ||
                    (mode==Force.Pull && (delta+b.Offset).LengthSquared()<.01f))) v = Vector2.Zero;
                b.Velocity = v;
                Drift(b);
                if (b.Pinned) Pinned++;
                else
                {
                    float actual = b.Velocity.Length();
                    if (actual>1) b.Facing = b.Velocity/actual;
                    PeakSpeed = MathF.Max(PeakSpeed,actual);
                }
            }
        }

        // Resolve the first crossing and travel the remainder of the step after reflection.
        // No blade travels more than 20 px per step, so two hits cover even a corner.
        void Drift(Sword b)
        {
            float remaining = Dt;
            for (int i=0;i<2 && remaining>0;i++)
            {
                Vector2 p=b.Position, v=b.Velocity;
                float tx = Crossing(p.X,v.X,Swarm.Width-Edge);
                float ty = Crossing(p.Y,v.Y,Swarm.Height-Edge);
                float hit = MathF.Min(tx,ty);
                if (hit > remaining) break;
                var normal = tx<=ty ? new Vector2(v.X>0?-1:1,0) : new Vector2(0,v.Y>0?-1:1);
                b.Position = p+v*hit;
                remaining -= hit;
                float impact = -Vector2.Dot(v,normal);
                bool pin = Walls == WallRule.Pin;
                if (impact > 80 || pin)
                {
                    b.ImpactPoint=b.Position;
                    b.ImpactNormal=normal;
                    b.ImpactTick=Tick;
                }
                if (pin)
                {
                    b.StoredVelocity = v;
                    b.Velocity = Vector2.Zero;
                    var toward = Aim-b.Position;
                    b.Facing = toward.LengthSquared()>.001f ? Vector2.Normalize(toward) : normal;
                    return;
                }
                b.Velocity = Reflect(v, normal);
            }
            b.Position = Vector2.Clamp(b.Position+b.Velocity*remaining,
                new Vector2(Edge),new Vector2(Swarm.Width-Edge,Swarm.Height-Edge));
        }

        Vector2 Reflect(Vector2 v, Vector2 n) =>
            v - n*((1 + Settings[Control.Bounce])*Vector2.Dot(v,n));

        static float Crossing(float x,float v,float max) =>
            MathF.Abs(v) < .00001f ? float.PositiveInfinity : MathF.Max(0,((v>0?max:Edge)-x)/v);
    }
}
