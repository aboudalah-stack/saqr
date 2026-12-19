using System.Collections.Generic;
using static SaqrRoyal.Core.MiniJson;

namespace SaqrRoyal.Core
{
    /// <summary>A player's card (rpc player_card).</summary>
    public sealed class PlayerCard
    {
        public string Id = "", Name = "", Code = "";
        public double Chips, Best, Peak;
        public int Level, Vip, Rounds, Wins, Likes, Friends;
        public long Rank;
        public bool Me, Online;

        public static PlayerCard Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            return new PlayerCard
            {
                Id = Str(d, "id") ?? "", Name = Str(d, "name") ?? "", Code = Str(d, "code") ?? "",
                Chips = Num(d, "chips"), Best = Num(d, "best"), Peak = Num(d, "peak"),
                Level = IntOrNull(d, "level") ?? 1, Vip = IntOrNull(d, "vip") ?? 0, Rounds = IntOrNull(d, "rounds") ?? 0,
                Wins = IntOrNull(d, "wins") ?? 0, Likes = IntOrNull(d, "likes") ?? 0, Friends = IntOrNull(d, "friends") ?? 0,
                Rank = (long)Num(d, "rank"), Me = Bool(d, "me"), Online = Bool(d, "online"),
            };
        }
    }

    /// <summary>A quick message or emote sent at a Texas table (rpc pt_fx_since).</summary>
    public sealed class TableFx
    {
        public long Id;
        public int From = -1, To = -1;
        public string Kind = "", Item = "";

        /// <summary>Reads {last, fx:[...]}; returns the new "last" id.</summary>
        public static long ParseSince(object json, List<TableFx> into, long after)
        {
            var d = Obj(json);
            if (d == null) return after;
            var a = Arr(Get(d, "fx"));
            if (a != null)
                foreach (var o in a)
                {
                    var x = Obj(o);
                    if (x == null) continue;
                    into.Add(new TableFx
                    {
                        Id = (long)Num(x, "id"), From = IntOrNull(x, "from") ?? -1, To = IntOrNull(x, "to") ?? -1,
                        Kind = Str(x, "kind") ?? "", Item = Str(x, "item") ?? "",
                    });
                }
            return Get(d, "last") is double l ? (long)l : after;
        }

        /// <summary>Emote number from "e7", or -1.</summary>
        public int EmoteIndex
        {
            get
            {
                if (Kind != "emote" || Item.Length < 2 || Item[0] != 'e') return -1;
                return int.TryParse(Item.Substring(1), out var n) ? n : -1;
            }
        }
    }

    /// <summary>Another player's big Pirate win this round (settle_round bigWins).</summary>
    public sealed class BigWin
    {
        public string Id = "", Name = "";
        public double Payout, Staked;

        public static List<BigWin> ParseList(object json)
        {
            var r = new List<BigWin>();
            var a = Arr(json);
            if (a == null) return r;
            foreach (var o in a)
            {
                var x = Obj(o);
                if (x == null) continue;
                r.Add(new BigWin { Id = Str(x, "id") ?? "", Name = Str(x, "name") ?? "", Payout = Num(x, "payout"), Staked = Num(x, "staked") });
            }
            return r;
        }
    }
}
