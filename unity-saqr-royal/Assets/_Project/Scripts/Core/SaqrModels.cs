using System.Collections.Generic;
using static SaqrRoyal.Core.MiniJson;

namespace SaqrRoyal.Core
{
    /// <summary>The player's Saqr account summary (rpc "me").</summary>
    public sealed class SaqrProfile
    {
        public string Name = "", Code = "", Avatar;
        public double Chips;
        public int Vip, Level = 1;
        public double VipPoints;
        public long NextDaily; // unix ms, 0 = ready

        public static SaqrProfile Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            return new SaqrProfile
            {
                Name = Str(d, "name") ?? "", Code = Str(d, "code") ?? "", Avatar = Str(d, "avatar"),
                Chips = Num(d, "chips"), Vip = IntOrNull(d, "vip") ?? 0, Level = IntOrNull(d, "level") ?? 1,
                VipPoints = Num(d, "vipPoints"), NextDaily = (long)Num(d, "nextDaily"),
            };
        }

        public string DisplayName => string.IsNullOrEmpty(Name) ? "لاعب " + (Code.Length >= 4 ? Code.Substring(0, 4) : Code) : Name;
    }

    /// <summary>Result of the daily gift (claim_daily) or a wheel spin (spin_wheel).</summary>
    public sealed class SaqrReward
    {
        public double Amount, Chips, Mult = 1;
        public int SpinsLeft = -1, Segment = -1, Kicks, Voices;
        public long NextDaily;

        /// <summary>The 12 wheel sections clockwise from the top, as the Saqr server has them.</summary>
        public static readonly string[] WheelLabels = { "100M", "50M", "30M", "20M", "5 طرد", "10M", "5M", "2M", "1M", "500K", "10 طرد", "10 صوت" };

        public static SaqrReward Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            return new SaqrReward
            {
                Amount = Num(d, "amount", Num(d, "prize")), Chips = Num(d, "chips"), Mult = Num(d, "mult", 1),
                SpinsLeft = IntOrNull(d, "left") ?? -1, NextDaily = (long)Num(d, "nextDaily"),
                Segment = IntOrNull(d, "seg") ?? -1, Kicks = IntOrNull(d, "kicks") ?? 0, Voices = IntOrNull(d, "voices") ?? 0,
            };
        }
    }

    public sealed class LeaderRow
    {
        public long Rank;
        public string Name = "";
        public int Vip;
        public double Value;
        public bool Me;
    }

    /// <summary>Hall of fame (rpc leaderboard_kind, kind "wealth" or "level").</summary>
    public sealed class SaqrLeaderboard
    {
        public readonly List<LeaderRow> Top = new List<LeaderRow>();
        public long MyRank;
        public double MyValue;

        public static SaqrLeaderboard Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            var b = new SaqrLeaderboard();
            var top = Arr(Get(d, "top"));
            if (top != null)
                foreach (var r in top)
                {
                    var o = Obj(r);
                    if (o == null) continue;
                    b.Top.Add(new LeaderRow { Rank = (long)Num(o, "rank"), Name = Str(o, "name") ?? "", Vip = IntOrNull(o, "vip") ?? 0, Value = Num(o, "val"), Me = Bool(o, "me") });
                }
            var me = Obj(Get(d, "me"));
            if (me != null) { b.MyRank = (long)Num(me, "rank"); b.MyValue = Num(me, "val"); }
            return b;
        }
    }
}
