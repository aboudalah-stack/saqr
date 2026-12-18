using System;

namespace PoolVip.Core
{
    /// <summary>Result of the aiming line calculation shown while the player aims.</summary>
    public struct AimPrediction
    {
        public Vec2 CueStart;
        public Vec2 GhostBall;         // where the cue ball centre is at first contact
        public int HitBall;            // object ball number, -1 if the first thing hit is a cushion
        public Vec2 CushionNormal;
        public Vec2 ObjectDirection;   // travel direction of the object ball after contact
        public Vec2 CueDirection;      // travel direction of the cue ball just after contact (stun line)
        public double CutAngle;        // radians, 0 = full ball
        public bool HitIsLegal;
    }

    public static class AimPredictor
    {
        /// <summary>Traces the cue ball path along angle and finds the first ball or cushion contact.</summary>
        public static AimPrediction Predict(PoolPhysics physics, MatchState match, double angle)
        {
            var table = match.Table;
            double R = physics.Config.BallRadius;
            Vec2 origin = table.Balls[0].Position;
            Vec2 dir = Vec2.FromAngle(angle);
            var p = new AimPrediction { CueStart = origin, HitBall = -1 };

            double best = physics.Geometry.CircleCastCushions(origin, dir, R, out Vec2 normal);
            int hit = -1;
            for (int i = 1; i < TableState.BallCount; i++)
            {
                if (table.Balls[i].Pocketed) continue;
                double t = TableGeometry.RayCircle(origin, dir, table.Balls[i].Position, 2 * R);
                if (t >= 0 && t < best)
                {
                    best = t;
                    hit = i;
                }
            }

            if (best == double.MaxValue) best = 0;
            p.GhostBall = origin + dir * best;

            if (hit >= 0)
            {
                Vec2 obj = table.Balls[hit].Position;
                Vec2 n = (obj - p.GhostBall).Normalized;
                p.HitBall = hit;
                p.ObjectDirection = n;
                // Stun shot: cue ball leaves along the tangent line.
                Vec2 tangent = dir - n * Vec2.Dot(dir, n);
                p.CueDirection = tangent.Normalized;
                double cos = Vec2.Dot(dir, n);
                p.CutAngle = Math.Acos(Math.Max(-1, Math.Min(1, cos)));
                p.HitIsLegal = match.IsBreak || match.IsLegalFirstContact(match.CurrentPlayer, hit);
            }
            else
            {
                p.CushionNormal = normal;
                Vec2 reflected = dir - normal * (2 * Vec2.Dot(dir, normal));
                p.CueDirection = reflected;
            }
            return p;
        }
    }
}
