using PoolVip.Core;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>
    /// Converts between the simulation frame (X along the table, Y across, Z up, right handed) and Unity
    /// world space (X along the table, Z across, Y up, left handed). The cloth surface is at world Y = 0.
    /// </summary>
    public static class CoordMap
    {
        public static float BallRadius = 0.028575f;

        public static Vector3 ToWorld(Vec2 p, float height = 0f) => new Vector3((float)p.X, height, (float)p.Y);
        public static Vector3 ToWorld(float x, float y, float height = 0f) => new Vector3(x, height, y);
        public static Vector3 BallCenter(Vec2 p) => new Vector3((float)p.X, BallRadius, (float)p.Y);
        public static Vec2 ToTable(Vector3 w) => new Vec2(w.x, w.z);
        public static Vector3 Direction(double angle) => new Vector3(Mathf.Cos((float)angle), 0f, Mathf.Sin((float)angle));
        public static double AngleOf(Vector3 worldDir) => System.Math.Atan2(worldDir.z, worldDir.x);

        /// <summary>
        /// Angular velocity (simulation frame) to a Unity rotation axis scaled by rad/s. Swapping Y/Z is a
        /// mirror, which flips the sense of rotation, hence the minus sign.
        /// </summary>
        public static Vector3 SpinAxis(float wx, float wy, float wz) => new Vector3(-wx, -wz, -wy);
    }
}
