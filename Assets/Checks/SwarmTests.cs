using System.Numerics;
using NUnit.Framework;

namespace FluxSwarm
{
    public class SwarmTests
    {
        static Swarm Battle()
        {
            var game = new Swarm();
            game.Start();
            return game;
        }

        [Test]
        public void MovingCursorWithoutForceCannotMoveBladesOrScore()
        {
            var s = Battle();
            var p = s.Blades[0].Position;
            for (int i = 0; i < 240; i++)
                s.Step(i % 2 == 0 ? Vector2.Zero : Swarm.Center * 2, Force.Free);
            Assert.AreEqual(p, s.Blades[0].Position);
            Assert.AreEqual(0, s.PeakSpeed);
            Assert.IsTrue(s.Targets.TrueForAll(t => t.Health == t.MaxHealth));
        }

        [Test]
        public void FieldsHaveOppositeDirectionsAndDistanceCurves()
        {
            foreach (var f in new[]{Force.Pull, Force.Push})
            {
                var near = Battle();
                var far = Battle();
                near.Step(near.Blades[0].Position + Vector2.UnitX * 40, f);
                far.Step(far.Blades[0].Position + Vector2.UnitX * 320, f);
                float a = near.Blades[0].Velocity.X, b = far.Blades[0].Velocity.X;
                Assert.IsTrue(f == Force.Pull ? b > a && a > 0 : a < b && b < 0);
                near.Step(Vector2.Zero, Force.Free);
                float c = near.Blades[0].Velocity.X;
                Assert.IsTrue(a / c > 1 && a / c < 1.02f);
            }
        }

        static float Hit(float speed)
        {
            var s = Battle();
            var t = s.Targets[0];
            var b = s.Blades[0];
            b.Position = t.Position;
            b.Velocity = new Vector2(speed, 0);
            s.Step(Swarm.Center, Force.Free);
            float hp = t.Health;
            s.Step(Swarm.Center, Force.Free);
            Assert.AreEqual(hp, t.Health);
            if (speed > Swarm.MinImpact) Assert.Less(b.Velocity.Length(), speed * .8f);
            return t.MaxHealth - hp;
        }

        [Test]
        public void DamageIsQuadraticAndOnlyOncePerPass()
        {
            Assert.AreEqual(0, Hit(0));
            Assert.AreEqual(0, Hit(200));
            Assert.AreEqual(Hit(500) * 4, Hit(1000), .001f);
        }

        [Test]
        public void DownedBladesNeedANewPullAndOverlappingStrikesGiveGrace()
        {
            var s = Battle();
            for (int i = 0; i < 2; i++) s.Strikes.Add(new Strike(Swarm.Center, 280, Swarm.Dt));
            for (int i = 0; i < 60; i++) s.Step(Swarm.Center, Force.Pull);
            Assert.AreEqual(20, s.Down);
            s.Step(Swarm.Center, Force.Free);
            for (int i = 0; i < 40; i++) s.Step(Swarm.Center, Force.Pull);
            Assert.AreEqual(20, s.Active);
        }

        [Test]
        public void IdleRunLosesAndCannotWaitOutDefeat()
        {
            var s = Battle();
            for (int i = 0; i < 2400; i++) s.Step(Swarm.Center, Force.Free);
            Assert.AreEqual(Phase.Lost, s.State);
            s.Pick(1);
            s.Start();
            Assert.AreEqual(Phase.Lost, s.State);
            Assert.AreEqual(0, s.Active + s.Down);
        }

        [Test]
        public void ValidRunReachesBossAndWinsWithoutChangingGameStateExternally()
        {
            var s = Battle();
            for (int level = 1; level <= Swarm.LastStage; level++)
            {
                Assert.AreEqual(level, s.Stage);
                Vector2 aim = Swarm.Center;
                for (int tick = 0; tick < 120 * 90 && s.State == Phase.Battle; tick++)
                {
                    if (tick % 126 == 0) aim = s.Targets.Find(t => t.Health > 0).Position;
                    s.Step(aim, tick % 126 < 83 ? Force.Pull : Force.Push);
                }
                if (level == Swarm.LastStage) break;
                Assert.AreEqual(Phase.Reward, s.State);
                s.Pick(0);
                Assert.AreEqual(Phase.Ready, s.State);
                s.Pick(1);
                Assert.AreEqual(20, s.Active);
                s.Start();
            }
            Assert.AreEqual(Phase.Won, s.State);
        }

        [Test]
        public void PerksApplyOnceAndRebuildTheFlock()
        {
            for (int choice = 0; choice < 3; choice++)
            {
                var s = Battle();
                s.Blades[0].State = Condition.Broken;
                for (int wave = 0; wave < 2; wave++)
                {
                    foreach (var t in s.Targets) t.Health = 0;
                    s.Step(Swarm.Center, Force.Free);
                }
                s.Pick(choice);
                Assert.AreEqual(2, s.Stage);
                Assert.AreEqual(choice == 1 ? 27 : 20, s.Active);
                Assert.AreEqual(choice == 0 ? 1.4f : 1f, s.Power);
                Assert.AreEqual(choice == 2 ? .96f : .42f, s.Restitution);
            }
        }
    }
}
