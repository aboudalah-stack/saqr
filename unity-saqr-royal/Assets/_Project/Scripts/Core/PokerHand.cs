using System.Collections.Generic;

namespace SaqrRoyal.Core
{
    /// <summary>What a set of cards makes (for the "your hand" label at the table). Uses the same names as the Pirate board.</summary>
    public static class PokerHand
    {
        /// <summary>0 high card, 1 pair, 2 two pair, 3 three of a kind, 4 straight, 5 flush, 6 full house, 7 four of a kind, 8 straight flush.</summary>
        public static int Category(IList<Card> cards)
        {
            if (cards == null || cards.Count == 0) return -1;
            var byRank = new int[15];
            var bySuit = new int[4];
            foreach (var c in cards) { byRank[c.Rank]++; bySuit[c.Suit]++; }

            for (int s = 0; s < 4; s++)
            {
                if (bySuit[s] < 5) continue;
                var mask = new bool[15];
                foreach (var c in cards) if (c.Suit == s) mask[c.Rank] = true;
                if (HasStraight(mask)) return 8;
            }

            int quads = 0, trips = 0, pairs = 0;
            for (int r = 2; r <= 14; r++)
            {
                if (byRank[r] >= 4) quads++;
                else if (byRank[r] == 3) trips++;
                else if (byRank[r] == 2) pairs++;
            }
            if (quads > 0) return 7;
            if (trips >= 2 || (trips == 1 && pairs >= 1)) return 6;
            for (int s = 0; s < 4; s++) if (bySuit[s] >= 5) return 5;
            var any = new bool[15];
            for (int r = 2; r <= 14; r++) any[r] = byRank[r] > 0;
            if (HasStraight(any)) return 4;
            if (trips > 0) return 3;
            if (pairs >= 2) return 2;
            if (pairs == 1) return 1;
            return 0;
        }

        private static bool HasStraight(bool[] has)
        {
            int run = has[14] ? 1 : 0; // the ace also counts as 1 (A-2-3-4-5)
            for (int r = 2; r <= 14; r++)
            {
                run = has[r] ? run + 1 : 0;
                if (run >= 5) return true;
            }
            return false;
        }

        public static string Name(IList<Card> cards) => Pirate.CategoryText(Category(cards));
    }
}
