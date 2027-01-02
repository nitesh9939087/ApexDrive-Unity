using System;
using System.Collections.Generic;
using System.Text;

namespace ApexDrive
{
    /// <summary>
    /// What people write to each other in the open world, made fit to be read: no control characters, no marks that change how the line is drawn, no links and no telephone numbers,
    /// and the worst words in English, Hindi and Hinglish with stars in place of their letters. The server does it for everybody; the same code lies here so that the phone and the tests know it.
    /// </summary>
    public static class Manners
    {
        /// <summary>Letters that one line may have.</summary>
        public const int Most = 80;
        /// <summary>ms until one may write the next line, and how many may come at once after a pause.</summary>
        public const int Every = 1500, Burst = 3;

        // Found at the beginning of a word, however often a letter is repeated in it.
        static readonly string[] begins =
        {
            "fuck", "phuck", "motherfuck", "bitch", "biatch", "ashole", "arsehole", "bastard", "cunt", "whore", "slut", "fagot", "retard", "bulshit", "porn",
            "madarchod", "maderchod", "madharchod", "madarchut", "madarjat", "bhenchod", "behenchod", "bahenchod", "behnchod", "bhainchod", "bainchod", "benchod", "bhnchod", "panchod", "penchod",
            "chutiya", "chutiye", "chutia", "chutmarik", "bhosdi", "bhosda", "bhosri", "bhosad", "gandu", "gandmar", "haramkhor", "haramzad", "harami", "mutherfuck", "lodu"
        };
        // Only the whole word, as it stands: a longer or shorter one means something else (gandhi, chutney, chhod do).
        static readonly HashSet<string> whole = new HashSet<string>
        {
            "nigger", "nigga", "niggers", "niggas", "dickhead", "pussy", "fck", "fcuk", "fuk", "fuking", "fuker", "shit", "shits", "shitty", "shithead", "stfu", "kys", "sex", "sexy", "nude", "nudes", "xxx", "rape", "rapist",
            "gaand", "gand", "gaandu", "chut", "choot", "lund", "lawda", "lavda", "loda", "laude", "randi", "raand", "kutiya", "kamina", "kamine", "kaminey", "jhant", "jhaat", "jhaant", "tatti", "suar", "suwar", "bsdk", "bhsdk", "bkl", "mkc", "mkb"
        };
        static readonly string[] hindi = { "मादरचोद", "मादरचोत", "बहनचोद", "बहेनचोद", "भेनचोद", "भोसड़ी", "भोसडी", "भोसड़ी", "चूतिया", "चुतिया", "गांडू", "गाण्डू", "गांड", "गाण्ड", "लंड", "लण्ड", "लौड़ा", "लौडा", "लौड़ा", "रंडी", "रण्डी", "हरामी", "हरामखोर", "हरामज", "झांट" };
        static readonly HashSet<string> ends = new HashSet<string> { "com", "net", "org", "in", "io", "me", "gg", "ru", "xyz", "link", "app", "co", "tk", "ly", "info", "online", "site", "shop", "club", "live", "tv", "ai", "be", "pk", "biz" };

        /// <summary>A line as it may go out to others. Empty: nothing is left of it.</summary>
        public static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return ""; var b = new StringBuilder(Most); int marks = 0; bool gap = false; foreach (char c in raw)
            {
                if (b.Length >= Most) break; var kind = char.GetUnicodeCategory(c); bool joins = c == '\u200c' || c == '\u200d';       // these two belong to Hindi letters
                if (char.IsWhiteSpace(c)) { gap = b.Length > 0; continue; }
                if (char.IsControl(c) || char.IsSurrogate(c) || kind == System.Globalization.UnicodeCategory.Format && !joins || kind == System.Globalization.UnicodeCategory.PrivateUse || kind == System.Globalization.UnicodeCategory.OtherNotAssigned) continue;
                // Signs that stand on a letter: three at most, or the line grows a tower.
                if (kind == System.Globalization.UnicodeCategory.NonSpacingMark || kind == System.Globalization.UnicodeCategory.EnclosingMark) { if (b.Length == 0 || ++marks > 3) continue; } else marks = 0;
                if (gap) { b.Append(' '); gap = false; if (b.Length >= Most) break; } b.Append(c == '<' ? '(' : c == '>' ? ')' : c == '\\' ? '/' : c);
            }
            return Mild(Numbers(Links(b.ToString().Trim())));
        }

        static string Links(string t)
        {
            if (t.IndexOf('.') < 0 && t.IndexOf("://", StringComparison.Ordinal) < 0) return t; var all = t.Split(' '); bool any = false; for (int i = 0; i < all.Length; i++) if (Link(all[i])) { all[i] = "***"; any = true; } return any ? string.Join(" ", all) : t;
        }
        static bool Link(string w)
        {
            w = w.ToLowerInvariant(); if (w.Contains("://") || w.StartsWith("www.", StringComparison.Ordinal)) return true;
            for (int i = w.IndexOf('.'); i > 0 && i + 2 < w.Length; i = w.IndexOf('.', i + 1))
            {
                int e = i + 1; while (e < w.Length && w[e] >= 'a' && w[e] <= 'z') e++; bool path = e < w.Length && (w[e] == '/' || w[e] == ':' || w[e] == '?'), end = e == w.Length || path || w[e] == ',' || w[e] == '!';
                if (end && ends.Contains(w.Substring(i + 1, e - i - 1)) && char.IsLetterOrDigit(w[i - 1]) && (path || i > 1 && char.IsLetterOrDigit(w[i - 2]))) return true;
            }
            return false;
        }
        // Nine digits and more, also with gaps and dashes between them: the number of a telephone.
        static string Numbers(string t)
        {
            for (int i = 0; i < t.Length; i++)
            {
                if (!char.IsDigit(t[i])) continue; int n = 0, e = i, last = i; while (e < t.Length && (char.IsDigit(t[e]) || t[e] == ' ' || t[e] == '-' || t[e] == '.' || t[e] == '(' || t[e] == ')')) { if (char.IsDigit(t[e])) { n++; last = e; } e++; }
                if (n >= 9) { t = t.Substring(0, i) + "***" + t.Substring(last + 1); i += 2; } else i = last;
            }
            return t;
        }

        static char Plain(char c) { switch (c) { case '0': return 'o'; case '1': case '!': case '|': return 'i'; case '3': return 'e'; case '4': case '@': return 'a'; case '5': case '$': return 's'; case '7': case '+': return 't'; default: return char.ToLowerInvariant(c); } }
        static bool Letter(char c) => char.IsLetterOrDigit(c) || c == '@' || c == '$' || c == '!' || c == '|';

        /// <summary>The same line with stars over what nobody wants to read.</summary>
        public static string Mild(string t)
        {
            if (string.IsNullOrEmpty(t)) return ""; foreach (var h in hindi) for (int i = t.IndexOf(h, StringComparison.Ordinal); i >= 0; i = t.IndexOf(h, i + h.Length, StringComparison.Ordinal)) t = t.Substring(0, i) + new string('*', h.Length) + t.Substring(i + h.Length);
            var to = t.ToCharArray(); var word = new StringBuilder(); var at = new List<int>(); int k = 0; bool any = false; while (k < t.Length)
            {
                while (k < t.Length && !Letter(t[k])) k++; word.Clear(); at.Clear(); int from = k; while (k < t.Length && Letter(t[k])) { word.Append(Plain(t[k])); at.Add(k++); }
                // Letters one by one, with gaps or dots between them: read as one word.
                if (word.Length == 1) { int e = k; while (e + 1 < t.Length && !Letter(t[e]) && Letter(t[e + 1]) && (e + 2 >= t.Length || !Letter(t[e + 2]))) { word.Append(Plain(t[e + 1])); at.Add(e + 1); e += 2; } if (word.Length > 2) k = e; }
                if (word.Length < 2 || !Bad(word.ToString().TrimEnd('i') is { Length: > 2 } s && t[at[at.Count - 1]] == '!' ? s : word.ToString())) continue; any = true; for (int i = 1; i < at.Count; i++) to[at[i]] = '*';
            }
            return any ? new string(to) : t;
        }
        static bool Bad(string w)
        {
            if (whole.Contains(w)) return true; var b = new StringBuilder(w.Length); foreach (char c in w) if (b.Length == 0 || b[b.Length - 1] != c) b.Append(c); var once = b.ToString(); foreach (var s in begins) if (once.StartsWith(s, StringComparison.Ordinal)) return true; return once != w && once.Length > 3 && Long(w) && whole.Contains(once);
        }
        // Three of the same letter in a row: nobody writes a real word like this.
        static bool Long(string w) { for (int i = 2; i < w.Length; i++) if (w[i] == w[i - 1] && w[i] == w[i - 2]) return true; return false; }

        /// <summary>How many lines somebody may still write. Counts itself up with the time.</summary>
        public struct Purse
        {
            double since; bool used;
            public bool Take(double now) { const double all = Every * Burst; if (!used || since < now - all) { since = now - all; used = true; } if (since + Every > now) return false; since += Every; return true; }
        }
    }
}
