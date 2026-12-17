using NUnit.Framework;
using System;
using System.Numerics;
using static FluxSwarm.LabField;

namespace FluxSwarm
{
    public sealed class LabFieldTests
    {
        static readonly Vector2 Center = Swarm.Center;

        [Test]
        public void StationaryCursorGathersWithoutInventingMotionOrASpin()
        {
            var s=new LabField();
            Assert.AreEqual(30,s.Blades.Length);
            var p=s.Blades[0].Position;
            for (int i=0;i<120;i++) s.Step(new Vector2(i*7,50),Force.Free);
            Assert.AreEqual(p,s.Blades[0].Position);
            for (int i=0;i<420;i++) s.Step(Center,Force.Pull);
            foreach(var b in s.Blades)
            {
                Assert.Less(Vector2.Distance(b.Position,Center+b.Offset),1);
                Assert.Less(b.Velocity.Length(),3);
            }
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void DrawingCirclesCreatesLastingRotationInEitherDirection(int sign)
        {
            var s=new LabField();
            for (int i=0;i<120;i++) s.Step(Center,Force.Pull);
            for (int i=0;i<222;i++)
            {
                float a=sign*i*MathF.PI/48;
                s.Step(Center+new Vector2(MathF.Cos(a),MathF.Sin(a))*Math.Min(80,(222-i)*4),Force.Pull);
            }
            for (int i=0;i<120;i++) s.Step(Center,Force.Pull);
            int rotating=0;
            foreach(var b in s.Blades)
            {
                var p=b.Position-Center;
                if (sign*(p.X*b.Velocity.Y-p.Y*b.Velocity.X)>25000) rotating++;
            }
            Assert.GreaterOrEqual(rotating,22);
        }

        [Test]
        public void IndependentDragOnlyDampsTheChosenAxisAndCoastKeepsHeading()
        {
            var s=new LabField();
            var b=s.Blades[0];
            b.Position=Center+b.Offset+new Vector2(100,0);
            b.Velocity=new Vector2(600,400);
            s.Settings[Control.TangentDrag]=0;
            s.Settings[Control.RadialDrag]=15;
            s.Step(Center,Force.Pull);
            Assert.AreEqual(400,b.Velocity.Y,.01);
            Assert.Less(b.Velocity.X,530);
            var v=b.Velocity;
            s.Step(Vector2.Zero,Force.Free);
            Assert.Greater(Vector2.Dot(Vector2.Normalize(v),Vector2.Normalize(b.Velocity)),.99999);
            Assert.Less(b.Velocity.Length(),v.Length());
        }

        [Test]
        public void ReboundReflectsAtTheCrossingAndKeepsRemainingTravel()
        {
            var s=new LabField();
            var b=s.Blades[0];
            s.Settings[Control.CoastDrag]=0;
            s.Settings[Control.Bounce]=.5f;
            b.Position=new Vector2(Edge+2,200);
            b.Velocity=new Vector2(-1200,120);
            s.Step(Center,Force.Free);
            Assert.AreEqual(new Vector2(600,120),b.Velocity);
            Assert.AreEqual(Edge+4,b.Position.X,.001);
            Assert.AreEqual(201,b.Position.Y,.001);
            Assert.AreEqual(0,s.Pinned);
        }

        [Test]
        public void SameBurstCanPinAllAndRecallTowardANewPoint()
        {
            var s=new LabField();
            s.SelectWalls(WallRule.Pin);
            for(int i=0;i<150;i++) s.Step(Center,Force.Push);
            Assert.AreEqual(Count,s.Pinned);
            var target=Center+new Vector2(-70,45);
            foreach(var b in s.Blades) Assert.AreEqual(Vector2.Zero,b.Velocity);
            s.Step(target,Force.Free);
            foreach(var b in s.Blades)
                Assert.Greater(Vector2.Dot(b.Facing,Vector2.Normalize(target-b.Position)),.999f);
            s.Step(target,Force.Pull);
            Assert.AreEqual(0,s.Pinned);
            foreach(var b in s.Blades) Assert.Greater(Vector2.Dot(b.Velocity,target-b.Position),0);
        }

        [Test]
        public void SwitchingBuildsResolvesExistingPinsAndResetPreservesTuning()
        {
            var s=new LabField();
            s.SelectWalls(WallRule.Pin);
            for(int i=0;i<150;i++) s.Step(Center,Force.Push);
            s.Settings.Adjust(Control.Bounce,1);
            s.SelectWalls(WallRule.Rebound);
            Assert.AreEqual(0,s.Pinned);
            foreach(var b in s.Blades) Assert.Greater(Vector2.Dot(b.ImpactNormal,b.Velocity),0);
            s.Reset();
            Assert.AreEqual(0,s.Tick);
            Assert.AreEqual(1,s.Settings[Control.Bounce]);
            s.Settings.Restore();
            Assert.Less(s.Settings[Control.Bounce],1);
        }
    }
}
