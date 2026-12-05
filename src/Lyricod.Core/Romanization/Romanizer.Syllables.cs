using Lyricod.Core;

namespace Lyricod.Core.Romanization;

/// <summary>
/// A source's Japanese romaji that came without timing (NetEase's), sung with the line's own words.
/// Such romaji is spaced by syllable ("ki mi no na wa"), so each syllable can be found in the line
/// without reading it: a kana is known by its spelling, and kanji are whatever lies between the kana
/// around them. A syllable is then sung when the characters it reads are. Romaji that isn't the
/// line's stays as it came.
/// </summary>
public sealed partial class Romanizer
{
    enum Said { Kana, Open, Latin }

    /// <summary>Characters <c>From</c> up to <c>To</c> of a line and how they're said: a kana with its
    /// small kana and long mark is spelled one of <c>Spelled</c> (a space where it's written as two
    /// syllables); a Latin word is itself; <c>Open</c> (kanji, digits) is one syllable or more,
    /// whatever they are. <c>Aside</c>: which pair of brackets it's in (0: none).</summary>
    record struct Stretch(int From, int To, Said Said, string[]? Spelled = null, int Aside = 0);

    /// <summary><paramref name="romaji"/> as timed syllables whose texts make up the text; null when they aren't the line's, or the line isn't timed by word.</summary>
    internal static List<LyricWord>? SungBySyllable(string romaji, LyricLine line)
    {
        if (SungClock.For(line) is not { } clock) return null;
        var starts = SyllableStarts(romaji);
        List<string> syllables = [.. starts.Select(s => Letters(romaji, s))];
        var stretches = Stretches(line.Text, syllables);
        if (starts.Count == 0 || stretches.Count == 0) return null;
        if (Place(stretches, syllables) is not { } places) return null;
        var words = new List<LyricWord>(starts.Count);
        double last = double.NegativeInfinity;
        for (int k = 0; k < starts.Count; k++)
        {
            // Never before the syllable before it, whatever the line's timing says.
            double start = Math.Max(clock.Start(places[k].From), last);
            words.Add(new LyricWord(start, Math.Max(clock.End(places[k].To) - start, 0), romaji[SyllablePiece(romaji, starts, k)..SyllablePiece(romaji, starts, k + 1)]));
            last = start;
        }
        return words;
    }

    /// <summary>Where each syllable of <paramref name="romaji"/> starts: a run of letters and digits. Marks set them apart as spaces do ("tte、u").</summary>
    static List<int> SyllableStarts(string romaji)
    {
        var starts = new List<int>();
        for (int i = 0; i < romaji.Length; i++)
            if (char.IsLetterOrDigit(romaji[i]) && (i == 0 || !char.IsLetterOrDigit(romaji[i - 1]))) starts.Add(i);
        return starts;
    }

    /// <summary>Where syllable <paramref name="k"/>'s piece of the romaji begins: at the space before it and any mark
    /// written onto its front ("(zu"). A mark written onto the syllable before stays with that one ("ra,").</summary>
    static int SyllablePiece(string romaji, List<int> starts, int k)
    {
        if (k == 0) return 0;
        if (k >= starts.Count) return romaji.Length;
        int at = starts[k], mark = at;
        while (mark > 0 && !char.IsWhiteSpace(romaji[mark - 1]) && !char.IsLetterOrDigit(romaji[mark - 1])) mark--;
        if (mark > 0 && char.IsWhiteSpace(romaji[mark - 1])) at = mark;
        while (at > 0 && char.IsWhiteSpace(romaji[at - 1])) at--;
        return at;
    }

    /// <summary>The syllable of <paramref name="romaji"/> starting at <paramref name="at"/>, lowercase.</summary>
    static string Letters(string romaji, int at)
    {
        int end = at;
        while (end < romaji.Length && char.IsLetterOrDigit(romaji[end])) end++;
        return romaji[at..end].ToLowerInvariant();
    }

    static bool IsSokuon(char c) => c is 'っ' or 'ッ';
    static bool IsSmallKana(char c) => c is 'ゃ' or 'ゅ' or 'ょ' or 'ぁ' or 'ぃ' or 'ぅ' or 'ぇ' or 'ぉ' or 'ゎ' or 'ャ' or 'ュ' or 'ョ' or 'ァ' or 'ィ' or 'ゥ' or 'ェ' or 'ォ' or 'ヮ';
    static bool IsSyllable(char c) => c is >= 'ぁ' and <= 'ゖ' or >= 'ァ' and <= 'ヺ';
    static bool IsLatin(char c) => c < '⺀' && char.IsLetter(c);
    /// <summary>Said somehow: kanji, digits, and any other letter that is neither kana nor Latin.</summary>
    static bool IsOpen(char c) => c != 'ー' && !IsSyllable(c) && !IsLatin(c) && (char.IsLetterOrDigit(c) || char.IsSurrogate(c) || c == '〇');

    /// <summary>The line's text as what is said, in order; marks and spaces are in none. A number the
    /// romaji writes as it is ("100", one of <paramref name="syllables"/>) is a word like a Latin one;
    /// read out, it's like kanji.</summary>
    static List<Stretch> Stretches(string text, List<string> syllables)
    {
        var list = new List<Stretch>();
        int n = text.Length, depth = 0, asides = 0;
        // Where the number at a place ends when the romaji has it; the place itself otherwise.
        int Written(int at)
        {
            int end = at;
            while (end < n && char.IsAsciiDigit(text[end])) end++;
            return end > at && syllables.Contains(text[at..end]) ? end : at;
        }
        for (int i = 0; i < n;)
        {
            int from = i, aside = depth > 0 ? asides : 0;
            // A small っ goes with what it doubles.
            while (i < n && IsSokuon(text[i])) i++;
            if (i < n && Written(i) is var number && number > i)
            {
                list.Add(new Stretch(from, number, Said.Latin, [text[i..number]], aside));
                i = number;
            }
            else if (i < n && IsOpen(text[i]))
            {
                while (i < n && IsOpen(text[i]) && Written(i) == i) i++;
                while (i < n && text[i] == 'ー') i++;
                // Kanji with a small っ between them are one run: nothing says where one's reading ends.
                if (list.Count > 0 && list[^1] is { Said: Said.Open } before && before.To == from) list[^1] = before with { To = i };
                else list.Add(new Stretch(from, i, Said.Open, Aside: aside));
            }
            else if (i < n && IsSyllable(text[i]))
            {
                i++;
                while (i < n && (IsSmallKana(text[i]) || text[i] == 'ー')) i++;
                list.Add(new Stretch(from, i, Said.Kana, Spellings(text[from..i]), aside));
            }
            else if (i > from)
            {
                // A small っ ending a word ("あっ") is a catch in the voice: not written.
            }
            else if (IsLatin(text[i]))
            {
                while (i < n && IsLatin(text[i])) i++;
                list.Add(new Stretch(from, i, Said.Latin, [text[from..i].ToLowerInvariant()], aside));
            }
            else
            {
                if (text[i] is '(' or '（' && depth++ == 0) asides++;
                else if (text[i] is ')' or '）' && depth > 0) depth--;
                i++;
            }
        }
        return list;
    }

    /// <summary>How a kana syllable may be written: は, へ and を as said or as spelled, and a small kana
    /// with the kana before it ("we", "gyu") or as a syllable of its own ("u e", "gi yu").</summary>
    static string[] Spellings(string kana)
    {
        string plain = KanaRomaji.Convert(kana);
        int small = 1;
        while (small < kana.Length && !IsSmallKana(kana[small])) small++;
        if (small < kana.Length)
            return [plain, KanaRomaji.Convert(kana[..small]) + " " + KanaRomaji.Convert((char)(kana[small] + 1) + kana[(small + 1)..])];
        return kana switch
        {
            "は" => [plain, "wa"],
            "へ" => [plain, "e"],
            "を" or "ヲ" => [plain, "o"],
            _ => [plain],
        };
    }

    /// <summary>
    /// Which characters of the line each syllable reads: from and up to, in characters, partway through
    /// one where several syllables share it. Each stretch takes whole syllables: a kana or a Latin word
    /// its spelling, kanji one or more. A Latin word with no space after it may be written onto the
    /// next syllable ("BANku"). What's in brackets may be left out (a backing voice, a kanji's reading
    /// after it). Where more than one way fits (君を想う, "ki mi wo o mo u": the を could be either
    /// "wo" or "o"), the one that keeps kanji nearest two syllables each is taken: most readings are
    /// that long. Null when the syllables aren't the line's.
    /// </summary>
    static (double From, double To)[]? Place(List<Stretch> stretches, List<string> syllables)
    {
        int n = stretches.Count, m = syllables.Count;
        string said = string.Concat(syllables);
        int length = said.Length;
        // Where each syllable starts in the letters, and the syllable each letter is in.
        var first = new int[m + 1];
        var of = new int[length];
        for (int k = 0; k < m; k++)
        {
            first[k + 1] = first[k] + syllables[k].Length;
            of.AsSpan(first[k], syllables[k].Length).Fill(k);
        }
        // For the first stretch in a pair of brackets, the first one after them.
        var past = new int[n];
        for (int i = n - 1; i >= 0; i--)
            if (stretches[i].Aside > 0 && (i == 0 || stretches[i - 1].Aside != stretches[i].Aside))
                for (past[i] = i + 1; past[i] < n && stretches[past[i]].Aside == stretches[i].Aside;) past[i]++;

        // A Latin word with the next stretch straight after it: the romaji may write the two as one syllable.
        bool Glued(int i) => i >= 0 && i + 1 < n && stretches[i].Said == Said.Latin && stretches[i + 1].Said != Said.Latin && stretches[i].To == stretches[i + 1].From;

        // Where stretch i may end in the letters when it starts at letter p.
        IEnumerable<int> Ends(int i, int p)
        {
            if (p >= length || first[of[p]] != p && !Glued(i - 1)) yield break;
            var s = stretches[i];
            int k = of[p], end = first[k + 1];
            if (s.Said == Said.Open)
            {
                // No kanji is read "wo": that's を.
                for (int to = k + 1; to <= m && syllables[to - 1] != "wo"; to++) yield return first[to];
                yield break;
            }
            foreach (var spelled in s.Spelled!)
            {
                if (s.Said == Said.Latin)
                {
                    int q = p + spelled.Length;
                    if (string.CompareOrdinal(said, p, spelled, 0, spelled.Length) == 0 && (q == end || q < end && Glued(i))) yield return q;
                    continue;
                }
                // Each part of the spelling ends a syllable.
                int at = p, syllable = k;
                bool fits = true;
                foreach (var part in spelled.Split(' '))
                {
                    fits = syllable < m && at + part.Length == first[syllable + 1] && string.CompareOrdinal(said, at, part, 0, part.Length) == 0;
                    if (!fits) break;
                    at = first[++syllable];
                }
                if (fits) yield return at;
            }
        }

        // How unlikely it is that stretch i is the letters from p up to q: kanji far from two syllables
        // each, a longer run less so for the same distance.
        double Odd(int i, int p, int q)
        {
            var s = stretches[i];
            if (s.Said != Said.Open) return 0;
            double off = (q == length ? m : of[q]) - of[p] - 2.0 * (s.To - s.From);
            return off * off / (s.To - s.From);
        }

        // The least unlikely way for the stretches from i on to be the letters from p on; infinity when there is none.
        var least = new double[n + 1, length + 1];
        for (int p = 0; p < length; p++) least[n, p] = double.PositiveInfinity;
        for (int i = n - 1; i >= 0; i--)
            for (int p = 0; p <= length; p++)
            {
                least[i, p] = past[i] > 0 ? least[past[i], p] : double.PositiveInfinity;
                foreach (int q in Ends(i, p)) least[i, p] = Math.Min(least[i, p], Odd(i, p, q) + least[i + 1, q]);
            }
        if (double.IsInfinity(least[0, 0])) return null;

        var places = new (double From, double To)[m];
        for (int i = 0, p = 0; i < n;)
        {
            // Of ways as likely as each other, the one where the earlier kanji take the more: measured
            // against QQ Music's own times, that's the right one a little more often.
            int to = -1;
            foreach (int q in Ends(i, p))
                if (Odd(i, p, q) + least[i + 1, q] == least[i, p]) to = q;
            // None: the brackets it starts are left out.
            if (to < 0) { i = past[i]; continue; }
            // The stretch's syllables share its characters, each as much as any other.
            var s = stretches[i];
            double total = 0, done = 0;
            for (int at = p; at < to; at++) total += 1.0 / syllables[of[at]].Length;
            for (int at = p; at < to; at++)
            {
                int k = of[at];
                if (at == first[k]) places[k].From = Within(s, done / total);
                done += 1.0 / syllables[k].Length;
                places[k].To = Within(s, done / total);
            }
            (i, p) = (i + 1, to);
        }
        return places;
    }

    /// <summary>The place <paramref name="share"/> (0 to 1) of the way through a stretch.</summary>
    static double Within(Stretch s, double share)
    {
        double x = share * (s.To - s.From);
        // Exactly between two characters, whatever the sums left over.
        return s.From + (Math.Abs(x - Math.Round(x)) < 1e-6 ? Math.Round(x) : x);
    }
}
