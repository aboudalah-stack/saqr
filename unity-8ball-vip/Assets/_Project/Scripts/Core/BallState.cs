using System;

namespace PoolVip.Core
{
    public enum BallGroup { None = 0, Solids = 1, Stripes = 2 }

    public enum BallMotion { Stationary, Sliding, Rolling, Spinning }

    /// <summary>Full physical state of one ball.</summary>
    [Serializable]
    public struct BallState
    {
        public int Number;          // 0 = cue ball, 1..7 solids, 8 = eight ball, 9..15 stripes
        public Vec2 Position;
        public Vec2 Velocity;
        public Vec3 AngularVelocity; // rad/s, table frame (Z up)
        public bool Pocketed;
        public int PocketIndex;      // -1 when on the table

        public bool OnTable => !Pocketed;

        public static BallGroup GroupOf(int number)
        {
            if (number >= 1 && number <= 7) return BallGroup.Solids;
            if (number >= 9 && number <= 15) return BallGroup.Stripes;
            return BallGroup.None;
        }
    }

    /// <summary>All 16 balls. Index equals ball number.</summary>
    [Serializable]
    public sealed class TableState
    {
        public const int BallCount = 16;
        public BallState[] Balls = new BallState[BallCount];

        public TableState()
        {
            for (int i = 0; i < BallCount; i++)
            {
                Balls[i].Number = i;
                Balls[i].PocketIndex = -1;
            }
        }

        public ref BallState Cue => ref Balls[0];

        public TableState Clone()
        {
            var c = new TableState();
            Array.Copy(Balls, c.Balls, BallCount);
            return c;
        }

        public void StopAll()
        {
            for (int i = 0; i < BallCount; i++)
            {
                Balls[i].Velocity = Vec2.Zero;
                Balls[i].AngularVelocity = Vec3.Zero;
            }
        }

        public int CountOnTable(BallGroup group)
        {
            int n = 0;
            for (int i = 1; i < BallCount; i++)
                if (Balls[i].OnTable && BallState.GroupOf(i) == group) n++;
            return n;
        }
    }
}
