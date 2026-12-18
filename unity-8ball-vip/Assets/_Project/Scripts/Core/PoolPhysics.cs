using System;

namespace PoolVip.Core
{
    /// <summary>
    /// Deterministic billiards simulation.
    ///
    /// Model:
    ///  * Each ball has linear velocity v (on the cloth plane) and angular velocity w (3D).
    ///  * Contact point slip u = v + w x (-R ez). While |u| > 0 the ball slides and kinetic cloth friction
    ///    acts against u, changing both v and w; once u reaches zero the ball rolls and only rolling
    ///    resistance acts. This is what produces natural follow, draw and stun.
    ///  * Vertical-axis spin (side spin / english) decays with its own friction and acts at cushions and in
    ///    ball-ball contacts (cut and spin induced throw).
    ///  * Ball-ball: impulse with restitution along the line of centres plus a friction impulse limited by
    ///    the Coulomb cone (throw).
    ///  * Cushions: restitution on the normal component and a friction impulse on the tangential slip,
    ///    which converts side spin into running / check english off the rail.
    ///  * Fixed time step (default 0.5 ms) in double precision, so the same input gives the same result on
    ///    every device and on the server.
    /// </summary>
    public sealed class PoolPhysics
    {
        public readonly PoolConfig Config;
        public readonly TableGeometry Geometry;

        public PoolPhysics(PoolConfig config)
        {
            Config = config;
            Geometry = new TableGeometry(config);
        }

        public PoolPhysics() : this(PoolConfig.Default) { }

        /// <summary>Applies the cue impulse to the cue ball.</summary>
        public void Strike(TableState table, ShotInput shot)
        {
            ref BallState cue = ref table.Balls[0];
            double R = Config.BallRadius;
            Vec2 d = Vec2.FromAngle(shot.Angle);
            double speed = Config.PowerToSpeed(shot.Power);

            double side = Clamp(shot.SpinSide, -1, 1);
            double vert = Clamp(shot.SpinVertical, -1, 1);
            // Keep the tip inside the miscue circle.
            double mag = Math.Sqrt(side * side + vert * vert);
            if (mag > 1) { side /= mag; vert /= mag; }
            double a = side * Config.MaxTipOffset * R;  // horizontal offset (right of the cue line is positive)
            double b = vert * Config.MaxTipOffset * R;  // vertical offset (above centre is positive)

            // Off-centre hits transfer a little less energy into translation (solid sphere, cue mass ~3.2 x ball).
            double massRatio = Config.BallMass / 0.54;
            double offsetTerm = 5.0 * (a * a + b * b) / (2.0 * R * R);
            double v = speed * (1.0 + massRatio) / (1.0 + massRatio + offsetTerm);

            cue.Velocity = d * v;
            // w = (5 / (2 m R^2)) * (r x J), with J = m v d and r = a*right + b*ez
            double k = 5.0 * v / (2.0 * R * R);
            Vec2 topAxis = d.PerpLeft;                 // ez x d
            cue.AngularVelocity = new Vec3(k * b * topAxis.X, k * b * topAxis.Y, k * a);
        }

        /// <summary>Strikes the cue ball and runs the simulation until every ball stops.</summary>
        public ShotRecord SimulateShot(TableState start, ShotInput shot, bool recordFrames = true)
        {
            var table = start.Clone();
            table.StopAll();
            Strike(table, shot);
            var record = new ShotRecord { Input = shot, FrameInterval = Config.FrameInterval };
            Run(table, record, recordFrames);
            record.Final = table;
            return record;
        }

        /// <summary>Advances the table until all balls are at rest (or the time limit is reached).</summary>
        public void Run(TableState table, ShotRecord record, bool recordFrames)
        {
            double dt = Config.TimeStep;
            double time = 0;
            double nextFrame = 0;
            int steps = 0;
            int maxSteps = (int)(Config.MaxSimulationTime / dt);
            var balls = table.Balls;

            while (steps < maxSteps)
            {
                if (recordFrames && time >= nextFrame - 1e-9)
                {
                    record.Frames.Add(Capture(table));
                    nextFrame += Config.FrameInterval;
                }

                bool moving = false;
                for (int i = 0; i < TableState.BallCount; i++)
                {
                    if (balls[i].Pocketed) continue;
                    if (ApplyClothFriction(ref balls[i], dt)) moving = true;
                }
                if (!moving) break;

                for (int i = 0; i < TableState.BallCount; i++)
                {
                    if (balls[i].Pocketed) continue;
                    balls[i].Position += balls[i].Velocity * dt;
                }

                time += dt;
                steps++;

                ResolveBallCollisions(table, record, time);
                ResolveCushions(table, record, time);
                CheckPockets(table, record, time);
            }

            table.StopAll();
            if (recordFrames) record.Frames.Add(Capture(table));
            record.Duration = time;
        }

        private static BallFrame[] Capture(TableState table)
        {
            var f = new BallFrame[TableState.BallCount];
            for (int i = 0; i < TableState.BallCount; i++)
            {
                ref BallState b = ref table.Balls[i];
                f[i] = new BallFrame
                {
                    X = (float)b.Position.X,
                    Y = (float)b.Position.Y,
                    WX = (float)b.AngularVelocity.X,
                    WY = (float)b.AngularVelocity.Y,
                    WZ = (float)b.AngularVelocity.Z,
                    Pocketed = b.Pocketed
                };
            }
            return f;
        }

        /// <summary>Contact point velocity relative to the cloth: u = v + w x (-R ez).</summary>
        public Vec2 ContactSlip(in BallState b)
        {
            double R = Config.BallRadius;
            return new Vec2(b.Velocity.X - R * b.AngularVelocity.Y, b.Velocity.Y + R * b.AngularVelocity.X);
        }

        public BallMotion MotionOf(in BallState b)
        {
            if (b.Pocketed) return BallMotion.Stationary;
            if (ContactSlip(b).Length > 1e-4) return BallMotion.Sliding;
            if (b.Velocity.Length > Config.StopSpeed) return BallMotion.Rolling;
            if (Math.Abs(b.AngularVelocity.Z) > Config.StopSpin) return BallMotion.Spinning;
            return BallMotion.Stationary;
        }

        /// <summary>Applies cloth friction for one step. Returns true while the ball is still moving.</summary>
        private bool ApplyClothFriction(ref BallState b, double dt)
        {
            double R = Config.BallRadius;
            double g = Config.Gravity;
            bool moving = false;

            Vec2 u = ContactSlip(b);
            double slip = u.Length;
            double slipChange = 3.5 * Config.SlidingFriction * g * dt; // |du| per step while sliding

            if (slip > slipChange)
            {
                // Sliding: friction opposes the slip direction.
                Vec2 uh = u / slip;
                double dv = Config.SlidingFriction * g * dt;
                b.Velocity -= uh * dv;
                double dw = 2.5 * dv / R;
                b.AngularVelocity.X -= uh.Y * dw;
                b.AngularVelocity.Y += uh.X * dw;
                moving = true;
            }
            else
            {
                // Slip vanishes within this step: snap to natural roll (v changes by -2/7 u).
                if (slip > 0)
                    b.Velocity -= u * (2.0 / 7.0);

                double speed = b.Velocity.Length;
                double dv = Config.RollingFriction * g * dt;
                if (speed > Config.StopSpeed && speed > dv)
                {
                    b.Velocity -= b.Velocity / speed * dv;
                    moving = true;
                }
                else
                {
                    b.Velocity = Vec2.Zero;
                }
                b.AngularVelocity.X = -b.Velocity.Y / R;
                b.AngularVelocity.Y = b.Velocity.X / R;
            }

            // Vertical-axis spin decay.
            double wz = b.AngularVelocity.Z;
            if (wz != 0)
            {
                double dwz = 2.5 * Config.SpinningFriction * g / R * dt;
                if (Math.Abs(wz) <= dwz || (!moving && Math.Abs(wz) < Config.StopSpin))
                    b.AngularVelocity.Z = 0;
                else
                {
                    b.AngularVelocity.Z = wz - Math.Sign(wz) * dwz;
                    moving = true;
                }
            }
            return moving;
        }

        private void ResolveBallCollisions(TableState table, ShotRecord record, double time)
        {
            var balls = table.Balls;
            double R = Config.BallRadius;
            double minDist = 2 * R;
            double minDistSq = minDist * minDist;

            for (int i = 0; i < TableState.BallCount; i++)
            {
                if (balls[i].Pocketed) continue;
                for (int j = i + 1; j < TableState.BallCount; j++)
                {
                    if (balls[j].Pocketed) continue;
                    Vec2 delta = balls[j].Position - balls[i].Position;
                    double distSq = delta.SqrLength;
                    if (distSq >= minDistSq || distSq < 1e-18) continue;

                    double dist = Math.Sqrt(distSq);
                    Vec2 n = delta / dist;
                    // Separate the balls so they are just touching.
                    double push = (minDist - dist) * 0.5;
                    balls[i].Position -= n * push;
                    balls[j].Position += n * push;

                    double approach = Vec2.Dot(balls[i].Velocity - balls[j].Velocity, n);
                    if (approach <= 0) continue;

                    // Normal impulse (equal masses), per unit mass.
                    double jn = 0.5 * (1 + Config.BallRestitution) * approach;
                    balls[i].Velocity -= n * jn;
                    balls[j].Velocity += n * jn;

                    // Friction impulse removes tangential slip at the contact point (throw), limited by mu * jn.
                    Vec2 t = n.PerpLeft;
                    double slip = Vec2.Dot(balls[i].Velocity - balls[j].Velocity, t)
                                  + R * (balls[i].AngularVelocity.Z + balls[j].AngularVelocity.Z);
                    double jt = slip / 7.0;
                    double maxJt = Config.BallFriction * jn;
                    if (jt > maxJt) jt = maxJt; else if (jt < -maxJt) jt = -maxJt;
                    balls[i].Velocity -= t * jt;
                    balls[j].Velocity += t * jt;
                    double dwz = 2.5 * jt / R;
                    balls[i].AngularVelocity.Z -= dwz;
                    balls[j].AngularVelocity.Z -= dwz;

                    record.Events.Add(new ShotEvent { Type = ShotEventType.BallBall, Time = time, BallA = i, BallB = j, Speed = approach });
                }
            }
        }

        private void ResolveCushions(TableState table, ShotRecord record, double time)
        {
            var balls = table.Balls;
            double R = Config.BallRadius;
            var segments = Geometry.Segments;

            for (int i = 0; i < TableState.BallCount; i++)
            {
                if (balls[i].Pocketed) continue;
                ref BallState b = ref balls[i];
                for (int s = 0; s < segments.Count; s++)
                {
                    var seg = segments[s];
                    Vec2 q = seg.ClosestPoint(b.Position);
                    Vec2 d = b.Position - q;
                    double distSq = d.SqrLength;
                    if (distSq >= R * R || distSq < 1e-18) continue;

                    double dist = Math.Sqrt(distSq);
                    Vec2 n = d / dist;
                    b.Position = q + n * R;

                    double vn = Vec2.Dot(b.Velocity, n);
                    if (vn >= 0) continue;

                    Vec2 t = n.PerpLeft;
                    double vt = Vec2.Dot(b.Velocity, t);
                    double impact = -vn;

                    // Normal: restitution.
                    double vnAfter = impact * Config.CushionRestitution;

                    // Tangential: friction against slip of the contact point (side spin interacts here).
                    double slip = vt - R * b.AngularVelocity.Z;
                    double dvt = -slip * (2.0 / 7.0);
                    double maxDvt = Config.CushionFriction * (1 + Config.CushionRestitution) * impact;
                    if (dvt > maxDvt) dvt = maxDvt; else if (dvt < -maxDvt) dvt = -maxDvt;
                    double vtAfter = vt + dvt;
                    b.AngularVelocity.Z -= 2.5 * dvt / R;

                    // Rolling spin: the part rolling into the cushion is mostly killed/reversed by the nose
                    // (which sits above the ball centre); the part rolling along the cushion is kept.
                    Vec2 rollVel = new Vec2(b.AngularVelocity.Y, -b.AngularVelocity.X) * R; // velocity matching current roll
                    double rn = Vec2.Dot(rollVel, n);
                    double rt = Vec2.Dot(rollVel, t);
                    rn = -rn * Config.CushionSpinRetention;
                    Vec2 newRoll = n * rn + t * rt;
                    b.AngularVelocity.X = -newRoll.Y / R;
                    b.AngularVelocity.Y = newRoll.X / R;

                    b.Velocity = n * vnAfter + t * vtAfter;
                    record.Events.Add(new ShotEvent { Type = ShotEventType.BallCushion, Time = time, BallA = i, BallB = s, Speed = impact });
                }
            }
        }

        private void CheckPockets(TableState table, ShotRecord record, double time)
        {
            var balls = table.Balls;
            var pockets = Geometry.Pockets;
            double limitX = Config.HalfLength + 0.15;
            double limitY = Config.HalfWidth + 0.15;

            for (int i = 0; i < TableState.BallCount; i++)
            {
                if (balls[i].Pocketed) continue;
                ref BallState b = ref balls[i];
                int pocket = -1;
                for (int p = 0; p < pockets.Length; p++)
                {
                    if ((b.Position - pockets[p].Center).SqrLength < pockets[p].CaptureRadius * pockets[p].CaptureRadius)
                    {
                        pocket = p;
                        break;
                    }
                }
                // Safety net: anything that escaped the rails counts as pocketed in the nearest pocket.
                if (pocket < 0 && (Math.Abs(b.Position.X) > limitX || Math.Abs(b.Position.Y) > limitY))
                    pocket = NearestPocket(b.Position);

                if (pocket >= 0)
                {
                    double speed = b.Velocity.Length;
                    b.Pocketed = true;
                    b.PocketIndex = pocket;
                    b.Velocity = Vec2.Zero;
                    b.AngularVelocity = Vec3.Zero;
                    b.Position = pockets[pocket].Center;
                    record.Events.Add(new ShotEvent { Type = ShotEventType.Pocketed, Time = time, BallA = i, BallB = pocket, Speed = speed });
                }
            }
        }

        public int NearestPocket(Vec2 p)
        {
            int best = 0;
            double bestD = double.MaxValue;
            for (int i = 0; i < Geometry.Pockets.Length; i++)
            {
                double d = (Geometry.Pockets[i].Center - p).SqrLength;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>True if the cue ball can be placed at p (on the cloth, not overlapping another ball).</summary>
        public bool IsValidCuePlacement(TableState table, Vec2 p, bool behindHeadString)
        {
            if (!Geometry.IsInsidePlayfield(p, 0.001)) return false;
            if (behindHeadString && p.X > Geometry.HeadStringX) return false;
            double minSq = Math.Pow(2 * Config.BallRadius + 0.001, 2);
            for (int i = 1; i < TableState.BallCount; i++)
            {
                if (table.Balls[i].Pocketed) continue;
                if ((table.Balls[i].Position - p).SqrLength < minSq) return false;
            }
            return true;
        }

        private static double Clamp(double v, double min, double max) => v < min ? min : (v > max ? max : v);
    }
}
