using System.Collections.Generic;
using static SaqrRoyal.Core.MiniJson;

namespace SaqrRoyal.Core
{
    /// <summary>One Texas table in the room list (rpc pt_rooms).</summary>
    public sealed class PokerRoom
    {
        public string Code = "", Name = "", Tier = "new", Area;
        public double Sb, Bb, MinBuy, MaxBuy;
        public int Seats, Players, Humans;
        public readonly List<string> Names = new List<string>();

        public static List<PokerRoom> ParseList(object json)
        {
            var list = new List<PokerRoom>();
            var a = Arr(json);
            if (a == null) return list;
            foreach (var o in a)
            {
                var d = Obj(o);
                if (d == null) continue;
                var r = new PokerRoom
                {
                    Code = Str(d, "code") ?? "", Name = Str(d, "name") ?? "", Tier = Str(d, "tier") ?? "new", Area = Str(d, "area"),
                    Sb = Num(d, "sb"), Bb = Num(d, "bb"), MinBuy = Num(d, "minBuy"), MaxBuy = Num(d, "maxBuy"),
                    Seats = IntOrNull(d, "seats") ?? 9, Players = IntOrNull(d, "players") ?? 0, Humans = IntOrNull(d, "humans") ?? 0,
                };
                var n = Arr(Get(d, "names"));
                if (n != null) foreach (var x in n) if (x is string s) r.Names.Add(s);
                list.Add(r);
            }
            return list;
        }
    }

    public sealed class PokerSeat
    {
        public int Seat, Vip;
        public string Name = "", Uid = "", Action;
        public double Stack, Bet;
        public bool InHand, Folded, AllIn, SitOut, Me, Bot, Shown;
        public List<Card> Hole = new List<Card>();
    }

    public sealed class PokerWinner
    {
        public int Seat;
        public string Name = "", Hand = "";
        public double Amount;
    }

    /// <summary>Hand result kept on the table until the next hand starts (pt_tables.result).</summary>
    public sealed class PokerResult
    {
        public long Hand;
        public double Pot;
        public bool Showdown;
        public readonly List<PokerWinner> Winners = new List<PokerWinner>();

        public static PokerResult Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            var r = new PokerResult { Hand = (long)Num(d, "hand"), Pot = Num(d, "pot"), Showdown = Bool(d, "showdown") };
            var w = Arr(Get(d, "winners"));
            if (w != null)
                foreach (var o in w)
                {
                    var x = Obj(o);
                    if (x == null) continue;
                    r.Winners.Add(new PokerWinner { Seat = IntOrNull(x, "seat") ?? -1, Name = Str(x, "name") ?? "", Hand = Str(x, "hand") ?? "", Amount = Num(x, "amount") });
                }
            return r;
        }
    }

    /// <summary>
    /// The table as the Saqr server sees it (rpc pt_state / pt_join / pt_act). The server deals, runs the
    /// timer, plays the bots and pays the pot; the phone only shows it and sends fold/check/call/raise/allin.
    /// </summary>
    public sealed class PokerState
    {
        public string Code = "", Name = "", State = "waiting";
        public double Sb, Bb, CurBet, MinRaise, Pot, MinBuy, MaxBuy, Chips = -1;
        public int Seats = 9, Dealer = -1, Turn = -1, Me = -1;
        public long HandNo, LeftMs = -1, TurnMs = 15000;
        public double JackpotPool;
        public List<Card> Board = new List<Card>();
        public readonly List<PokerSeat> Players = new List<PokerSeat>();
        public PokerResult Result;

        public bool Live => State == "preflop" || State == "flop" || State == "turn" || State == "river";

        public PokerSeat MySeat
        {
            get
            {
                if (Me < 0) return null;
                foreach (var p in Players) if (p.Seat == Me) return p;
                return null;
            }
        }

        public PokerSeat SeatAt(int seat)
        {
            foreach (var p in Players) if (p.Seat == seat) return p;
            return null;
        }

        public bool MyTurn => Live && Me >= 0 && Turn == Me && MySeat != null && !MySeat.Folded;

        /// <summary>What I still have to put in to stay in the hand.</summary>
        public double ToCall
        {
            get { var m = MySeat; return m == null ? 0 : System.Math.Max(0, CurBet - m.Bet); }
        }

        public static PokerState Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            var s = new PokerState
            {
                Code = Str(d, "code") ?? "", Name = Str(d, "name") ?? "", State = Str(d, "state") ?? "waiting",
                Sb = Num(d, "sb"), Bb = Num(d, "bb"), CurBet = Num(d, "curBet"), MinRaise = Num(d, "minRaise"), Pot = Num(d, "pot"),
                MinBuy = Num(d, "minBuy"), MaxBuy = Num(d, "maxBuy"),
                Seats = IntOrNull(d, "seats") ?? 9, Dealer = IntOrNull(d, "dealer") ?? -1, Turn = IntOrNull(d, "turn") ?? -1,
                Me = IntOrNull(d, "me") ?? -1, HandNo = (long)Num(d, "hand"),
                LeftMs = Get(d, "left") is double l ? (long)l : -1, TurnMs = (long)Num(d, "turnMs", 15000),
                Board = Card.ListFrom(Get(d, "board")), Result = PokerResult.Parse(Get(d, "result")),
            };
            if (Get(d, "chips") is double c) s.Chips = c;
            var jp = Obj(Get(d, "jp"));
            if (jp != null) s.JackpotPool = Num(jp, "pool");
            var ps = Arr(Get(d, "players"));
            if (ps != null)
                foreach (var o in ps)
                {
                    var p = Obj(o);
                    if (p == null) continue;
                    s.Players.Add(new PokerSeat
                    {
                        Seat = IntOrNull(p, "seat") ?? 0, Name = Str(p, "name") ?? "", Uid = Str(p, "uid") ?? "",
                        Action = Str(p, "action"), Stack = Num(p, "stack"), Bet = Num(p, "bet"), Vip = IntOrNull(p, "vip") ?? 0,
                        InHand = Bool(p, "inHand"), Folded = Bool(p, "folded"), AllIn = Bool(p, "allIn"), SitOut = Bool(p, "sitOut"),
                        Me = Bool(p, "me"), Bot = Bool(p, "bot"), Shown = Bool(p, "shown"), Hole = Card.ListFrom(Get(p, "hole")),
                    });
                }
            return s;
        }

        /// <summary>Arabic word for the last action shown under a player's name.</summary>
        public static string ActionText(string a)
        {
            switch (a)
            {
                case "fold": return "طوي";
                case "check": return "تمرير";
                case "call": return "متابعة";
                case "raise": return "زيادة";
                case "allin": return "كل شي";
                case "blind": return "رهان إجباري";
                default: return "";
            }
        }

        public static string StateText(string st)
        {
            switch (st)
            {
                case "preflop": return "قبل الفلوب";
                case "flop": return "الفلوب";
                case "turn": return "التيرن";
                case "river": return "الريفر";
                case "showdown": return "كشف الورق";
                default: return "بانتظار اللاعبين";
            }
        }
    }
}
