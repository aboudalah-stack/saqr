using System;
using System.Collections.Generic;

namespace PoolVip.Core
{
    /// <summary>Straight piece of cushion nose (or pocket jaw). Normal points into the playing area.</summary>
    public struct CushionSegment
    {
        public Vec2 A;
        public Vec2 B;
        public Vec2 Normal;
        public bool IsJaw;

        public CushionSegment(Vec2 a, Vec2 b, Vec2 inside, bool isJaw)
        {
            A = a;
            B = b;
            IsJaw = isJaw;
            Vec2 dir = (b - a).Normalized;
            Vec2 n = dir.PerpLeft;
            Vec2 mid = (a + b) * 0.5;
            if (Vec2.Dot(inside - mid, n) < 0) n = -n;
            Normal = n;
        }

        /// <summary>Closest point on the segment to p.</summary>
        public Vec2 ClosestPoint(Vec2 p)
        {
            Vec2 ab = B - A;
            double t = Vec2.Dot(p - A, ab) / ab.SqrLength;
            if (t < 0) t = 0; else if (t > 1) t = 1;
            return A + ab * t;
        }
    }

    public struct Pocket
    {
        public int Index;       // 0 top-left, 1 top-middle, 2 top-right, 3 bottom-left, 4 bottom-middle, 5 bottom-right
        public Vec2 Center;     // capture centre
        public Vec2 Mouth;      // middle of the opening on the cushion line
        public double CaptureRadius;
        public bool IsCorner;
    }

    /// <summary>
    /// Cushion and pocket layout of the table. Origin at the table centre, X along the length.
    /// "Top" is +Y. The head string (break area) is on the -X side.
    /// </summary>
    public sealed class TableGeometry
    {
        public readonly PoolConfig Config;
        public readonly List<CushionSegment> Segments = new List<CushionSegment>();
        public readonly Pocket[] Pockets = new Pocket[6];

        public double HeadStringX => -Config.HalfLength + Config.TableLength * 0.25;
        public Vec2 HeadSpot => new Vec2(HeadStringX, 0);
        public Vec2 FootSpot => new Vec2(Config.HalfLength - Config.TableLength * 0.25, 0);

        public TableGeometry(PoolConfig config)
        {
            Config = config;
            Build();
        }

        private void Build()
        {
            double a = Config.HalfLength;
            double b = Config.HalfWidth;
            double cm = Config.CornerPocketMouth / Math.Sqrt(2.0); // tip offset from the corner along each rail
            double sm = Config.SidePocketMouth * 0.5;
            double j = Config.JawLength / Math.Sqrt(2.0);
            Vec2 inside = Vec2.Zero;

            // Long rails (top y=+b, bottom y=-b), split by the side pockets.
            for (int s = -1; s <= 1; s += 2)
            {
                double y = s * b;
                Segments.Add(new CushionSegment(new Vec2(-a + cm, y), new Vec2(-sm, y), inside, false));
                Segments.Add(new CushionSegment(new Vec2(sm, y), new Vec2(a - cm, y), inside, false));
                // Side pocket jaws: slightly flared outwards.
                Segments.Add(new CushionSegment(new Vec2(-sm, y), new Vec2(-sm - 0.006, y + s * Config.JawLength * 0.8), new Vec2(0, y), true));
                Segments.Add(new CushionSegment(new Vec2(sm, y), new Vec2(sm + 0.006, y + s * Config.JawLength * 0.8), new Vec2(0, y), true));
            }

            // Short rails (x=-a and x=+a).
            for (int s = -1; s <= 1; s += 2)
            {
                double x = s * a;
                Segments.Add(new CushionSegment(new Vec2(x, -b + cm), new Vec2(x, b - cm), inside, false));
            }

            // Corner pocket jaws: two parallel lines at 45 degrees leading into each corner.
            int[] sx = { -1, 1, -1, 1 };
            int[] sy = { 1, 1, -1, -1 };
            for (int k = 0; k < 4; k++)
            {
                Vec2 dir = new Vec2(sx[k], sy[k]).Normalized;
                Vec2 tipLong = new Vec2(sx[k] * (a - cm), sy[k] * b);
                Vec2 tipShort = new Vec2(sx[k] * a, sy[k] * (b - cm));
                Vec2 channelCenter = (tipLong + tipShort) * 0.5 + dir * 0.03;
                Segments.Add(new CushionSegment(tipLong, tipLong + new Vec2(sx[k] * j, sy[k] * j), channelCenter, true));
                Segments.Add(new CushionSegment(tipShort, tipShort + new Vec2(sx[k] * j, sy[k] * j), channelCenter, true));
            }

            // Pockets (index order used by UI and rules).
            Pockets[0] = MakeCorner(0, -1, 1, a, b, cm);
            Pockets[1] = MakeSide(1, 1, b);
            Pockets[2] = MakeCorner(2, 1, 1, a, b, cm);
            Pockets[3] = MakeCorner(3, -1, -1, a, b, cm);
            Pockets[4] = MakeSide(4, -1, b);
            Pockets[5] = MakeCorner(5, 1, -1, a, b, cm);
        }

        private Pocket MakeCorner(int index, int sx, int sy, double a, double b, double cm)
        {
            Vec2 dir = new Vec2(sx, sy).Normalized;
            Vec2 mouth = new Vec2(sx * (a - cm * 0.5), sy * (b - cm * 0.5));
            return new Pocket
            {
                Index = index,
                Mouth = mouth,
                Center = mouth + dir * (Config.CornerCaptureRadius + 0.012),
                CaptureRadius = Config.CornerCaptureRadius,
                IsCorner = true
            };
        }

        private Pocket MakeSide(int index, int sy, double b)
        {
            Vec2 mouth = new Vec2(0, sy * b);
            return new Pocket
            {
                Index = index,
                Mouth = mouth,
                Center = new Vec2(0, sy * (b + Config.SideCaptureRadius + 0.006)),
                CaptureRadius = Config.SideCaptureRadius,
                IsCorner = false
            };
        }

        /// <summary>True when a ball centred at p lies fully on the cloth and does not touch a cushion.</summary>
        public bool IsInsidePlayfield(Vec2 p, double margin = 0)
        {
            double r = Config.BallRadius + margin;
            return Math.Abs(p.X) <= Config.HalfLength - r && Math.Abs(p.Y) <= Config.HalfWidth - r;
        }

        /// <summary>
        /// Sweeps a circle of radius r from origin along unit direction dir and returns the distance to the
        /// first cushion contact (or double.MaxValue). Used by aim prediction.
        /// </summary>
        public double CircleCastCushions(Vec2 origin, Vec2 dir, double r, out Vec2 normal)
        {
            double best = double.MaxValue;
            normal = Vec2.Zero;
            foreach (var seg in Segments)
            {
                // Offset line of the segment.
                Vec2 n = seg.Normal;
                Vec2 a = seg.A + n * r;
                Vec2 b = seg.B + n * r;
                double denom = Vec2.Dot(dir, n);
                if (denom < -1e-9)
                {
                    double t = Vec2.Dot(a - origin, n) / denom;
                    if (t >= 0 && t < best)
                    {
                        Vec2 hit = origin + dir * t;
                        Vec2 ab = b - a;
                        double u = Vec2.Dot(hit - a, ab) / ab.SqrLength;
                        if (u >= 0 && u <= 1)
                        {
                            best = t;
                            normal = n;
                        }
                    }
                }
                // Segment end points behave like small round posts.
                TryCircle(origin, dir, seg.A, r, ref best, ref normal);
                TryCircle(origin, dir, seg.B, r, ref best, ref normal);
            }
            return best;
        }

        private static void TryCircle(Vec2 origin, Vec2 dir, Vec2 c, double r, ref double best, ref Vec2 normal)
        {
            double t = RayCircle(origin, dir, c, r);
            if (t >= 0 && t < best)
            {
                best = t;
                normal = (origin + dir * t - c).Normalized;
            }
        }

        /// <summary>Distance along a ray to a circle of radius r around c, or -1 if missed / starting inside.</summary>
        public static double RayCircle(Vec2 origin, Vec2 dir, Vec2 c, double r)
        {
            Vec2 m = origin - c;
            double bq = Vec2.Dot(m, dir);
            double cq = m.SqrLength - r * r;
            if (cq > 0 && bq > 0) return -1;
            double disc = bq * bq - cq;
            if (disc < 0) return -1;
            double t = -bq - Math.Sqrt(disc);
            return t < 0 ? -1 : t;
        }

        /// <summary>Distance along a ray to a pocket capture circle, -1 if missed.</summary>
        public int RayPocket(Vec2 origin, Vec2 dir, double maxDistance, out double distance)
        {
            distance = double.MaxValue;
            int best = -1;
            for (int i = 0; i < Pockets.Length; i++)
            {
                double t = RayCircle(origin, dir, Pockets[i].Center, Pockets[i].CaptureRadius);
                if (t >= 0 && t <= maxDistance && t < distance)
                {
                    distance = t;
                    best = i;
                }
            }
            return best;
        }
    }
}
