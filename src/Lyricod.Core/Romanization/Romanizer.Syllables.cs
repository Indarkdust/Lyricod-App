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
    /// small kana and long mark is spelled one of <c>Spelled</c>; a Latin word is itself; <c>Open</c>
    /// (kanji, digits) is one syllable or more, whatever they are. <c>Aside</c>: which pair of
    /// brackets it's in (0: none).</summary>
    record struct Stretch(int From, int To, Said Said, string[]? Spelled = null, int Aside = 0);

    /// <summary><paramref name="romaji"/> as timed syllables whose texts make up the text; null when they aren't the line's, or the line isn't timed by word.</summary>
    internal static List<LyricWord>? SungBySyllable(string romaji, LyricLine line)
    {
        if (SungClock.For(line) is not { } clock) return null;
        var starts = SyllableStarts(romaji);
        var stretches = Stretches(line.Text);
        if (starts.Count == 0 || stretches.Count == 0) return null;
        if (Place(stretches, [.. starts.Select(s => Letters(romaji, s))]) is not { } places) return null;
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

    /// <summary>The line's text as what is said, in order; marks and spaces are in none.</summary>
    static List<Stretch> Stretches(string text)
    {
        var list = new List<Stretch>();
        int n = text.Length, depth = 0, asides = 0;
        for (int i = 0; i < n;)
        {
            int from = i, aside = depth > 0 ? asides : 0;
            // A small っ goes with what it doubles.
            while (i < n && IsSokuon(text[i])) i++;
            if (i < n && IsOpen(text[i]))
            {
                // Kanji with a small っ among them are one run: nothing says where one's reading ends.
                while (i < n && (IsOpen(text[i]) || IsSokuon(text[i]) && Ahead(text, i))) i++;
                while (i < n && text[i] == 'ー') i++;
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
                while (i < n && (IsLatin(text[i]) || text[i] is '\'' or '’')) i++;
                list.Add(new Stretch(from, i, Said.Latin, [string.Concat(text[from..i].Where(char.IsLetter)).ToLowerInvariant()], aside));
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

    /// <summary>Whether the small っ at <paramref name="i"/> has a kanji after it.</summary>
    static bool Ahead(string text, int i)
    {
        while (i < text.Length && IsSokuon(text[i])) i++;
        return i < text.Length && IsOpen(text[i]);
    }

    /// <summary>How a kana syllable may be written, in letters: は, へ and を as said or as spelled, and a small
    /// kana with the kana before it ("we", "gyu") or as a syllable of its own ("u e", "gi yu").</summary>
    static string[] Spellings(string kana)
    {
        string plain = KanaRomaji.Convert(kana);
        int small = 1;
        while (small < kana.Length && !IsSmallKana(kana[small])) small++;
        if (small < kana.Length)
            return [plain, KanaRomaji.Convert(kana[..small]) + KanaRomaji.Convert((char)(kana[small] + 1) + kana[(small + 1)..])];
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
    /// one where several syllables share it. The syllables' letters are followed through the line's
    /// stretches, so a syllable written with the one before ("n'a") or in two ("u e") is still found,
    /// and what's in brackets may be left out (a backing voice, a kanji's reading after it). Stretches
    /// with nothing sure between them (kanji either side of a kana that could be part of either's
    /// reading) share their syllables evenly, as the kanji of one stretch do. Null when the syllables
    /// aren't the line's.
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
            if (stretches[i].Aside > 0) past[i] = i + 1 < n && stretches[i + 1].Aside == stretches[i].Aside ? past[i + 1] : i + 1;
        for (int i = n - 1; i > 0; i--)
            if (stretches[i].Aside == stretches[i - 1].Aside) past[i] = 0;

        // Where stretch i may end in the letters when it starts at letter p: after its spelling, or after
        // whole syllables. A syllable written onto a Latin word before it ("BANku") is whole from there.
        IEnumerable<int> Ends(int i, int p)
        {
            var s = stretches[i];
            if (s.Said != Said.Open)
            {
                foreach (var spelled in s.Spelled!)
                    if (string.CompareOrdinal(said, p, spelled, 0, spelled.Length) == 0 && p + spelled.Length <= length) yield return p + spelled.Length;
            }
            else if (p < length && (first[of[p]] == p || i > 0 && stretches[i - 1].Said == Said.Latin))
                for (int k = of[p] + 1; k <= m; k++) yield return first[k];
        }

        // reached[i, p]: the stretches before i can be the first p letters; fits: and the rest can be the rest.
        var reached = new bool[n + 1, length + 1];
        var fits = new bool[n + 1, length + 1];
        reached[0, 0] = true;
        for (int i = 0; i < n; i++)
            for (int p = 0; p <= length; p++)
            {
                if (!reached[i, p]) continue;
                if (past[i] > 0) reached[past[i], p] = true;
                foreach (int q in Ends(i, p)) reached[i + 1, q] = true;
            }
        if (!reached[n, length]) return null;
        fits[n, length] = true;
        for (int i = n - 1; i >= 0; i--)
            for (int p = 0; p <= length; p++)
                fits[i, p] = reached[i, p] && (past[i] > 0 && fits[past[i], p] || Ends(i, p).Any(q => fits[i + 1, q]));

        // Where stretch i starts in the letters, when every way to fit them agrees; -1 otherwise.
        var sure = new int[n + 1];
        for (int i = 0; i <= n; i++)
        {
            sure[i] = -1;
            for (int p = 0, found = 0; p <= length; p++)
                if (fits[i, p]) sure[i] = found++ == 0 ? p : -1;
        }

        var places = new (double From, double To)[m];
        for (int a = 0, b; a < n; a = b)
        {
            b = a + 1;
            while (sure[b] < 0) b++;
            // The letters between two sure places share the characters said there, each syllable as much as any other.
            int chars = 0;
            for (int i = a; i < b; i++) chars += stretches[i].To - stretches[i].From;
            double total = 0, done = 0;
            for (int p = sure[a]; p < sure[b]; p++) total += 1.0 / syllables[of[p]].Length;
            for (int p = sure[a]; p < sure[b]; p++)
            {
                int k = of[p];
                if (p == first[k]) places[k].From = Within(stretches, a, b, done / total * chars, starting: true);
                done += 1.0 / syllables[k].Length;
                places[k].To = Within(stretches, a, b, done / total * chars, starting: false);
            }
        }
        return places;
    }

    /// <summary>
    /// The place <paramref name="x"/> characters into stretches <paramref name="a"/> up to <paramref name="b"/>,
    /// not counting what lies between them. Where one ends, a syllable ends there and the next starts with
    /// the next stretch.
    /// </summary>
    static double Within(List<Stretch> stretches, int a, int b, double x, bool starting)
    {
        // Exactly between two characters, whatever the sums left over.
        if (Math.Abs(x - Math.Round(x)) < 1e-6) x = Math.Round(x);
        for (int i = a; i < b; i++)
        {
            int length = stretches[i].To - stretches[i].From;
            if (x < length || x == length && (!starting || i == b - 1)) return stretches[i].From + x;
            x -= length;
        }
        return stretches[b - 1].To;
    }
}
