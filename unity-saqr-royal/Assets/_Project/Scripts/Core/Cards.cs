using System;
using System.Collections.Generic;

namespace SaqrRoyal.Core
{
    /// <summary>
    /// A playing card as the Saqr server sends it: one number 0..51, rank = n / 4 + 2 (2..14, 14 = ace),
    /// suit = n % 4 in the order spades, hearts, diamonds, clubs (same as the Saqr web app).
    /// </summary>
    public readonly struct Card
    {
        public readonly int Rank;  // 2..14
        public readonly int Suit;  // 0 spades, 1 hearts, 2 diamonds, 3 clubs

        public Card(int rank, int suit) { Rank = rank; Suit = suit; }

        public static Card FromId(int n) => new Card(n / 4 + 2, ((n % 4) + 4) % 4);
        public int Id => (Rank - 2) * 4 + Suit;
        public bool Red => Suit == 1 || Suit == 2;

        public static readonly string[] SuitSymbols = { "\u2660", "\u2665", "\u2666", "\u2663" };
        public string SuitText => SuitSymbols[Suit];

        public string RankText
        {
            get
            {
                switch (Rank)
                {
                    case 11: return "J";
                    case 12: return "Q";
                    case 13: return "K";
                    case 14: return "A";
                    default: return Rank.ToString();
                }
            }
        }

        public override string ToString() => RankText + SuitText;

        /// <summary>Reads a JSON array of card numbers (nulls are skipped).</summary>
        public static List<Card> ListFrom(object json)
        {
            var list = new List<Card>();
            if (json is List<object> a)
                foreach (var o in a)
                    if (o is double d) list.Add(FromId((int)d));
            return list;
        }
    }

    /// <summary>Coin amounts written short like the Saqr app: 950, 12.5K, 1.97M, 3B ...</summary>
    public static class Coins
    {
        private static readonly string[] Units = { "K", "M", "B", "T", "Q", "Qi", "Sx", "Sp", "Oct", "Non", "Dec" };

        public static string Short(double n)
        {
            if (double.IsNaN(n) || double.IsInfinity(n)) return "0";
            bool neg = n < 0;
            n = Math.Floor(Math.Abs(n));
            // like JoPoker: plain up to 9999, then K / M / B... with up to two decimals (14.05M, 653.45K)
            if (n < 10000) return (neg ? "-" : "") + n.ToString("0");
            int k = Math.Min(Units.Length, (int)Math.Floor(Math.Log10(n) / 3));
            double v = n / Math.Pow(10, k * 3);
            v = Math.Floor(v * 100) / 100;
            return (neg ? "-" : "") + v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + Units[k - 1];
        }
    }
}
