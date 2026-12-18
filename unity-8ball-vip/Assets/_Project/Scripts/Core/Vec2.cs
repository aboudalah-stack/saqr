using System;

namespace PoolVip.Core
{
    /// <summary>
    /// Double precision 2D vector used by the deterministic table simulation.
    /// The table plane is X (long axis) / Y (short axis). Z points up out of the cloth.
    /// Kept free of UnityEngine so the same code can run on a server.
    /// </summary>
    [Serializable]
    public struct Vec2 : IEquatable<Vec2>
    {
        public double X;
        public double Y;

        public Vec2(double x, double y) { X = x; Y = y; }

        public static readonly Vec2 Zero = new Vec2(0, 0);

        public double Length => Math.Sqrt(X * X + Y * Y);
        public double SqrLength => X * X + Y * Y;

        public Vec2 Normalized
        {
            get
            {
                double l = Length;
                return l > 1e-12 ? new Vec2(X / l, Y / l) : Zero;
            }
        }

        /// <summary>Rotates the vector 90 degrees counter-clockwise (ez x v).</summary>
        public Vec2 PerpLeft => new Vec2(-Y, X);
        /// <summary>Rotates the vector 90 degrees clockwise (v x ez).</summary>
        public Vec2 PerpRight => new Vec2(Y, -X);

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator -(Vec2 a) => new Vec2(-a.X, -a.Y);
        public static Vec2 operator *(Vec2 a, double s) => new Vec2(a.X * s, a.Y * s);
        public static Vec2 operator *(double s, Vec2 a) => new Vec2(a.X * s, a.Y * s);
        public static Vec2 operator /(Vec2 a, double s) => new Vec2(a.X / s, a.Y / s);

        public static double Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;
        /// <summary>Z component of the 3D cross product.</summary>
        public static double Cross(Vec2 a, Vec2 b) => a.X * b.Y - a.Y * b.X;
        public static double Distance(Vec2 a, Vec2 b) => (a - b).Length;
        public static Vec2 FromAngle(double radians) => new Vec2(Math.Cos(radians), Math.Sin(radians));
        public double Angle => Math.Atan2(Y, X);

        public bool Equals(Vec2 other) => X.Equals(other.X) && Y.Equals(other.Y);
        public override bool Equals(object obj) => obj is Vec2 v && Equals(v);
        public override int GetHashCode() => X.GetHashCode() * 397 ^ Y.GetHashCode();
        public override string ToString() => $"({X:F4}, {Y:F4})";
    }

    /// <summary>Double precision 3D vector, used for ball angular velocity.</summary>
    [Serializable]
    public struct Vec3
    {
        public double X;
        public double Y;
        public double Z;

        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static readonly Vec3 Zero = new Vec3(0, 0, 0);
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public Vec2 XY => new Vec2(X, Y);
        public override string ToString() => $"({X:F3}, {Y:F3}, {Z:F3})";
    }
}
