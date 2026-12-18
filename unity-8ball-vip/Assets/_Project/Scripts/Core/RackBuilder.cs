using System;
using System.Collections.Generic;

namespace PoolVip.Core
{
    /// <summary>Builds a standard 8-ball rack: 8 in the centre, one solid and one stripe on the back corners.</summary>
    public static class RackBuilder
    {
        public static TableState NewRack(PoolPhysics physics, int seed)
        {
            var cfg = physics.Config;
            var geo = physics.Geometry;
            var table = new TableState();
            var rng = new Random(seed);
            double R = cfg.BallRadius;
            double gap = 0.0006; // real racks are never perfectly tight; the small gaps make the break spread naturally
            double rowSpacing = (2 * R + gap) * Math.Sqrt(3) / 2;
            Vec2 apex = geo.FootSpot;

            // Rack positions row by row (row 0 = apex). Index 4 is the centre of row 2 (the 8 ball).
            var spots = new List<Vec2>();
            for (int row = 0; row < 5; row++)
            {
                for (int k = 0; k <= row; k++)
                {
                    double x = apex.X + row * rowSpacing;
                    double y = (k - row * 0.5) * (2 * R + gap);
                    spots.Add(new Vec2(x, y));
                }
            }

            var solids = new List<int> { 1, 2, 3, 4, 5, 6, 7 };
            var stripes = new List<int> { 9, 10, 11, 12, 13, 14, 15 };
            Shuffle(solids, rng);
            Shuffle(stripes, rng);

            var order = new int[15];
            order[4] = 8;
            bool solidLeft = rng.Next(2) == 0;
            order[10] = solidLeft ? Pop(solids) : Pop(stripes);   // back row, first corner
            order[14] = solidLeft ? Pop(stripes) : Pop(solids);   // back row, second corner
            // Apex: random ball; remaining spots alternate groups where possible.
            var rest = new List<int>();
            rest.AddRange(solids);
            rest.AddRange(stripes);
            Shuffle(rest, rng);
            int ri = 0;
            for (int s = 0; s < 15; s++)
                if (order[s] == 0) order[s] = rest[ri++];

            for (int s = 0; s < 15; s++)
            {
                int n = order[s];
                // Sub-millimetre jitter makes each break different, while staying deterministic for the seed.
                double jx = (rng.NextDouble() - 0.5) * 0.0005;
                double jy = (rng.NextDouble() - 0.5) * 0.0005;
                table.Balls[n].Position = spots[s] + new Vec2(jx, jy);
                table.Balls[n].Pocketed = false;
                table.Balls[n].PocketIndex = -1;
            }

            table.Balls[0].Position = new Vec2(geo.HeadStringX - 0.05, 0);
            table.Balls[0].Pocketed = false;
            table.Balls[0].PocketIndex = -1;
            table.StopAll();
            return table;
        }

        /// <summary>Puts a pocketed ball back on the foot spot (or the nearest free spot behind it).</summary>
        public static void SpotBall(PoolPhysics physics, TableState table, int number)
        {
            var geo = physics.Geometry;
            double R = physics.Config.BallRadius;
            Vec2 p = geo.FootSpot;
            for (int attempt = 0; attempt < 200; attempt++)
            {
                bool free = true;
                for (int i = 0; i < TableState.BallCount; i++)
                {
                    if (i == number || table.Balls[i].Pocketed) continue;
                    if ((table.Balls[i].Position - p).Length < 2 * R + 0.001) { free = false; break; }
                }
                if (free && geo.IsInsidePlayfield(p)) break;
                p = new Vec2(p.X + R * 0.5, p.Y);
            }
            table.Balls[number].Position = p;
            table.Balls[number].Pocketed = false;
            table.Balls[number].PocketIndex = -1;
            table.Balls[number].Velocity = Vec2.Zero;
            table.Balls[number].AngularVelocity = Vec3.Zero;
        }

        private static int Pop(List<int> list)
        {
            int v = list[list.Count - 1];
            list.RemoveAt(list.Count - 1);
            return v;
        }

        private static void Shuffle(List<int> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int k = rng.Next(i + 1);
                int t = list[i]; list[i] = list[k]; list[k] = t;
            }
        }
    }
}
