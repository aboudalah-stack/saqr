using System.Collections.Generic;
using System.Text;

namespace PoolVip.Core.Online
{
    /// <summary>
    /// Unity's built-in text draws characters one by one, left to right, so Arabic comes out with separate,
    /// reversed letters. Fix() picks the joined letter shapes (Unicode presentation forms, lam-alef included)
    /// and puts the line in visual order, keeping Latin words and numbers readable.
    /// </summary>
    public static class ArabicText
    {
        // isolated form for each letter, and whether it also joins to the following letter
        private static readonly Dictionary<char, (int iso, bool dual)> Forms = new Dictionary<char, (int, bool)>
        {
            ['\u0621'] = (0xFE80, false), ['\u0622'] = (0xFE81, false), ['\u0623'] = (0xFE83, false),
            ['\u0624'] = (0xFE85, false), ['\u0625'] = (0xFE87, false), ['\u0626'] = (0xFE89, true),
            ['\u0627'] = (0xFE8D, false), ['\u0628'] = (0xFE8F, true), ['\u0629'] = (0xFE93, false),
            ['\u062A'] = (0xFE95, true), ['\u062B'] = (0xFE99, true), ['\u062C'] = (0xFE9D, true),
            ['\u062D'] = (0xFEA1, true), ['\u062E'] = (0xFEA5, true), ['\u062F'] = (0xFEA9, false),
            ['\u0630'] = (0xFEAB, false), ['\u0631'] = (0xFEAD, false), ['\u0632'] = (0xFEAF, false),
            ['\u0633'] = (0xFEB1, true), ['\u0634'] = (0xFEB5, true), ['\u0635'] = (0xFEB9, true),
            ['\u0636'] = (0xFEBD, true), ['\u0637'] = (0xFEC1, true), ['\u0638'] = (0xFEC5, true),
            ['\u0639'] = (0xFEC9, true), ['\u063A'] = (0xFECD, true), ['\u0641'] = (0xFED1, true),
            ['\u0642'] = (0xFED5, true), ['\u0643'] = (0xFED9, true), ['\u0644'] = (0xFEDD, true),
            ['\u0645'] = (0xFEE1, true), ['\u0646'] = (0xFEE5, true), ['\u0647'] = (0xFEE9, true),
            ['\u0648'] = (0xFEED, false), ['\u0649'] = (0xFEEF, false), ['\u064A'] = (0xFEF1, true),
        };

        private static readonly Dictionary<char, int> LamAlef = new Dictionary<char, int>
        {
            ['\u0622'] = 0xFEF5, ['\u0623'] = 0xFEF7, ['\u0625'] = 0xFEF9, ['\u0627'] = 0xFEFB,
        };

        private static bool IsHaraka(char c) => c >= '\u064B' && c <= '\u0652';
        private static bool IsArabic(char c) => (c >= '\u0600' && c <= '\u06FF') || (c >= '\uFB50' && c <= '\uFEFF');
        private static bool JoinsNext(char c) => c == '\u0640' || (Forms.TryGetValue(c, out var f) && f.dual);
        private static bool JoinsPrev(char c) => c == '\u0640' || (Forms.ContainsKey(c) && c != '\u0621');

        public static bool HasArabic(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (IsArabic(c)) return true;
            return false;
        }

        public static string Fix(string s)
        {
            if (!HasArabic(s)) return s;
            var lines = s.Split('\n');
            for (int i = 0; i < lines.Length; i++) lines[i] = Visual(Shape(lines[i]));
            return string.Join("\n", lines);
        }

        private static char Prev(string s, int i)
        {
            for (int k = i - 1; k >= 0; k--) if (!IsHaraka(s[k])) return s[k];
            return '\0';
        }

        private static char Next(string s, int i, out int index)
        {
            for (int k = i + 1; k < s.Length; k++) if (!IsHaraka(s[k])) { index = k; return s[k]; }
            index = -1;
            return '\0';
        }

        /// <summary>Chooses the joined form of every letter (logical order kept).</summary>
        public static string Shape(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!Forms.TryGetValue(c, out var f)) { sb.Append(c); continue; }
                char prev = Prev(s, i);
                bool joinPrev = JoinsNext(prev);
                char next = Next(s, i, out int nextIndex);

                if (c == '\u0644' && LamAlef.TryGetValue(next, out int la))
                {
                    sb.Append((char)(la + (joinPrev ? 1 : 0)));
                    for (int k = i + 1; k < nextIndex; k++) sb.Append(s[k]); // keep harakat between them
                    i = nextIndex;
                    continue;
                }

                bool joinNext = f.dual && JoinsPrev(next);
                int code;
                if (!f.dual) code = f.iso + (joinPrev ? 1 : 0);
                else if (joinPrev && joinNext) code = f.iso + 3;
                else if (joinPrev) code = f.iso + 1;
                else if (joinNext) code = f.iso + 2;
                else code = f.iso;
                sb.Append((char)code);
            }
            return sb.ToString();
        }

        private static bool IsLtr(char c) =>
            (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '\u0660' && c <= '\u0669');

        /// <summary>Reverses the line for right-to-left display, keeping runs of Latin letters and digits in order.</summary>
        public static string Visual(string s)
        {
            var chars = s.ToCharArray();
            System.Array.Reverse(chars);
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] == '(') chars[i] = ')';
                else if (chars[i] == ')') chars[i] = '(';
            }
            int n = chars.Length;
            int start = 0;
            while (start < n)
            {
                if (!IsLtr(chars[start])) { start++; continue; }
                int end = start;
                // a run may contain spaces, dots, commas, colons and slashes between LTR characters
                while (end + 1 < n && (IsLtr(chars[end + 1]) || (" .,:/-+%".IndexOf(chars[end + 1]) >= 0 && end + 2 < n && IsLtr(chars[end + 2]))))
                    end++;
                System.Array.Reverse(chars, start, end - start + 1);
                start = end + 1;
            }
            return new string(chars);
        }
    }
}
