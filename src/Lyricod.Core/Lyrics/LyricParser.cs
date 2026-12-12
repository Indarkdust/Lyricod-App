using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lyricod.Core;

public static partial class LyricParser
{
    const double MaxTime = 24 * 60 * 60;

    static bool ValidTime(double value) => double.IsFinite(value) && value >= 0 && value <= MaxTime;
    static bool ValidSpan(double start, double duration) => ValidTime(start) && ValidTime(duration) && ValidTime(start + duration);

    static readonly string[] NewLines = ["\r\n", "\n", "\r"];

    static string[] SplitLines(string s) => s.Split(NewLines, StringSplitOptions.None);


    /// <summary>Parses LRC into sorted (time, text) pairs. Also understands NetEase's JSON credit lines: {"t":1000,"c":[{"tx":"作曲: "},{"tx":"周杰伦"}]}.</summary>
    public static List<(double Time, string Text)> ParseLrcEntries(string lrc)
    {
        var entries = new List<(double, string)>();
        foreach (var raw in SplitLines(lrc))
        {
            var line = raw.Trim();
            if (line.StartsWith('{'))
            {
                if (ParseJsonLine(line) is { } credit) entries.Add(credit);
                continue;
            }
            var rest = line.AsSpan();
            var times = new List<double>();
            while (rest.StartsWith("[") && rest.IndexOf(']') is var close and > 0)
            {
                if (ParseTimestamp(rest[1..close]) is { } t) times.Add(t);
                rest = rest[(close + 1)..];
            }
            var text = rest.ToString().Trim();
            foreach (var t in times) entries.Add((t, text));
        }
        return [.. entries.OrderBy(e => e.Item1)]; // stable
    }

    /// <summary>"mm:ss.xx", "mm:ss.xxx" or "mm:ss".</summary>
    public static double? ParseTimestamp(ReadOnlySpan<char> tag)
    {
        int colon = tag.IndexOf(':');
        if (colon < 0 || tag[(colon + 1)..].Contains(':')) return null;
        var sec = tag[(colon + 1)..].ToString().Replace(',', '.');
        if (!double.TryParse(tag[..colon], NumberStyles.Float, CultureInfo.InvariantCulture, out var m)) return null;
        if (!double.TryParse(sec, NumberStyles.Float, CultureInfo.InvariantCulture, out var s)) return null;
        double time = m * 60 + s;
        return ValidTime(m) && ValidTime(s) && ValidTime(time) ? time : null;
    }

    static (double, string)? ParseJsonLine(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("t", out var t) || t.ValueKind != JsonValueKind.Number) return null;
            if (!root.TryGetProperty("c", out var c) || c.ValueKind != JsonValueKind.Array) return null;
            var text = string.Concat(c.EnumerateArray()
                .Select(e => e.ValueKind == JsonValueKind.Object && e.TryGetProperty("tx", out var tx) && tx.ValueKind == JsonValueKind.String
                    ? tx.GetString() : null)
                .Where(s => s != null));
            double time = t.GetDouble() / 1000;
            return ValidTime(time) ? (time, text) : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Builds display lines from LRC. Empty entries act as "line ends here" markers.</summary>
    public static Lyrics? ParseLrc(string lrc, string? translation, string source)
    {
        var entries = ParseLrcEntries(lrc);
        if (entries.Count == 0) return PlainText(string.Join("\n", SplitLines(lrc).Where(l => !l.TrimStart().StartsWith('['))), source);
        var lines = new List<LyricLine>();
        for (int i = 0; i < entries.Count; i++)
        {
            var (start, entryText) = entries[i];
            if (entryText.Length == 0) continue;
            double end = i + 1 < entries.Count ? entries[i + 1].Time : Math.Min(start + 5, MaxTime);
            // Enhanced LRC carries word timings inline: "<00:05.49>词<00:06.50>曲".
            var words = ParseEnhancedWords(entryText, start, end);
            var text = words != null ? string.Concat(words.Select(w => w.Text)).Trim() : EnhancedTag().Replace(entryText, "").Trim();
            if (text.Length == 0) continue;
            lines.Add(new LyricLine { Id = lines.Count, Start = start, End = end, Text = text, Words = words, IsCredit = IsCreditLine(text) });
        }
        if (lines.Count == 0) return null;
        var lyrics = new Lyrics(lines, source);
        if (translation != null) AttachTranslation(translation, lyrics);
        return lyrics;
    }

    [GeneratedRegex(@"<([^<>]*:[^<>]*)>")]
    private static partial Regex EnhancedTag();

    /// <summary>Splits an enhanced-LRC line into timed words, or null if it has no word tags.</summary>
    public static List<LyricWord>? ParseEnhancedWords(string text, double lineStart, double lineEnd)
    {
        var tags = EnhancedTag().Matches(text);
        if (tags.Count == 0 || !ValidTime(lineStart) || !ValidTime(lineEnd) || lineEnd < lineStart) return null;
        double previous = lineStart;
        foreach (Match tag in tags)
        {
            if (ParseTimestamp(tag.Groups[1].Value) is not { } time || time < previous) return null;
            previous = time;
        }
        var words = new List<LyricWord>();
        // Text before the first tag ("Hello <00:02.00>world") starts with the line; the first tag ends it.
        var prefix = text[..tags[0].Index];
        if (prefix.Trim().Length > 0) words.Add(new LyricWord(lineStart, Math.Max(lineEnd - lineStart, 0), prefix));
        for (int i = 0; i < tags.Count; i++)
        {
            var tag = tags[i];
            if (ParseTimestamp(tag.Groups[1].Value) is not { } start) continue;
            int textStart = tag.Index + tag.Length;
            int textEnd = i + 1 < tags.Count ? tags[i + 1].Index : text.Length;
            var word = text[textStart..textEnd];
            // Close the previous word at this tag; the last tag often just marks where the final word ends.
            if (words.Count > 0) words[^1] = words[^1] with { Duration = Math.Max(start - words[^1].Start, 0) };
            if (word.Length == 0) continue;
            words.Add(new LyricWord(start, Math.Max(lineEnd - start, 0), word));
        }
        return words.Count == 0 ? null : words;
    }

    public static Lyrics? PlainText(string text, string source)
    {
        var rows = SplitLines(text).Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('{')) // stray NetEase JSON metadata
            .ToList();
        if (rows.Count == 0) return null;
        var lines = rows.Select((t, i) => new LyricLine { Id = i, Text = t, IsCredit = IsCreditLine(t) }).ToList();
        return new Lyrics(lines, source, isSynced: false);
    }


    [GeneratedRegex(@"^\s*(作词|作詞|作曲|编曲|編曲|制作人|监制|混音|录音|和声|吉他|贝斯|鼓|弦乐|母带|出品|发行|企划|词|曲|OP|SP|Lyricist|Lyrics|Composer|Producer|Arranger|Written by)[^:：]{0,16}[:：]",
        RegexOptions.IgnoreCase)]
    private static partial Regex CreditPattern();

    /// <summary>A short Chinese role ending like an instrument or a job, then a colon ("小号：古嘉䜣"). Musician credits name more roles than the list above.</summary>
    [GeneratedRegex(@"^\s*[㐀-鿿豈-﫿]{0,5}(号|笛|琴|鼓|箫|萧|吉他|贝斯|键盘|合成器|和音|配唱|统筹|协力|师|工程|助理|设计|摄影|版权|演奏|室|乐队|乐团|指挥|监制|策划|编写|出品人)\s*[:：]\s*\S.{0,48}$")]
    private static partial Regex RoleCreditPattern();

    /// <summary>English job titles before a colon ("Guitar：…", "Recording &amp; Mix：…"). Japanese releases list the whole crew this way.</summary>
    [GeneratedRegex(@"^\s*(?:[A-Za-z]+\s+){0,2}(?:Produc|Record|Mix|Master|Guitar|Bass|Drum|Piano|Keyboard|Synth|String|Violin|Viola|Cello|Chorus|Vocal|Programm|Engineer|Direct|Arrang|Compos|Lyric|Words|Music|Illustrat|Movie|Video|Design|Label|Publish|Writ)[A-Za-z]*(?:\s+by)?(?:\s*(?:&|and|/)\s*[A-Za-z]+)*\s*[:：]\s*\S",
        RegexOptions.IgnoreCase)]
    private static partial Regex EnglishRolePattern();

    public static bool IsCreditLine(string text) =>
        CreditPattern().IsMatch(text) || RoleCreditPattern().IsMatch(text) || EnglishRolePattern().IsMatch(text);


    [GeneratedRegex(@"^\[([^,\]]+),([^,\]]+)\]")]
    private static partial Regex TimedLine();

    // Keep ordinary parentheses in the lyric, including ones with commas.
    [GeneratedRegex(@"\((?=\s*[+-]?(?:\d|NaN|Infinity)|[^(),]*,\s*[+-]?(?:\d|NaN|Infinity)|[^(),]*,[^(),]*,\s*-?\d+\))([^(),]*),([^(),]*)(?:,([^()]*))?\)", RegexOptions.IgnoreCase)]
    private static partial Regex WordTag();

    static double Ms(Group g) => double.TryParse(g.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var ms) ? ms / 1000 : double.NaN;

    static bool ValidWords(List<LyricWord> words)
    {
        double previous = 0;
        foreach (var word in words)
        {
            if (!ValidSpan(word.Start, word.Duration) || word.Start < previous) return false;
            previous = word.Start;
        }
        return true;
    }

    /// <summary>Format: [lineStartMs,lineDurMs](wordStartMs,wordDurMs,0)word(…)word</summary>
    public static Lyrics? ParseYrc(string yrc, string? translation, string source, string? follow = null)
    {
        var lines = new List<LyricLine>();
        foreach (var raw in SplitLines(yrc))
        {
            var line = raw.Trim();
            if (line.StartsWith('{'))
            {
                if (ParseJsonLine(line) is (double t, string text) && text.Length > 0)
                    lines.Add(new LyricLine { Start = t, End = Math.Min(t + 1, MaxTime), Text = text, IsCredit = true });
                continue;
            }
            var m = TimedLine().Match(line);
            if (!m.Success) continue;
            double start = Ms(m.Groups[1]), dur = Ms(m.Groups[2]);
            if (!ValidSpan(start, dur)) continue;
            var markers = WordTag().Matches(line, m.Index + m.Length);
            var words = new List<LyricWord>();
            for (int i = 0; i < markers.Count; i++)
            {
                var w = markers[i];
                int textStart = w.Index + w.Length;
                int textEnd = i + 1 < markers.Count ? markers[i + 1].Index : line.Length;
                var text = line[textStart..textEnd];
                if (text.Length == 0) continue;
                words.Add(new LyricWord(Ms(w.Groups[1]), Ms(w.Groups[2]), text));
            }
            RepairMissingSpaces(words);
            bool validWords = markers.Count > 0 && ValidWords(words)
                && line[m.Length..markers[0].Index].Trim().Length == 0
                && markers.All(w => ValidSpan(Ms(w.Groups[1]), Ms(w.Groups[2])) && int.TryParse(w.Groups[3].Value, out _));
            var joined = validWords ? string.Concat(words.Select(w => w.Text)).Trim() : WordTag().Replace(line[m.Length..], "").Trim();
            if (joined.Length == 0) continue;
            lines.Add(new LyricLine { Start = start, End = start + dur, Text = joined, Words = validWords ? words : null, IsCredit = IsCreditLine(joined) });
        }
        return Finish(lines, translation, source, follow);
    }

    static Lyrics? Finish(List<LyricLine> lines, string? translation, string source, string? follow = null)
    {
        if (lines.Count == 0) return null;
        var sorted = lines.OrderBy(l => l.Start).ToList();
        if (!string.IsNullOrEmpty(translation) && !string.IsNullOrEmpty(follow)) sorted = FollowLines(sorted, follow);
        var lyrics = new Lyrics([.. sorted.Select((l, i) => l with { Id = i })], source);
        if (translation != null) AttachTranslation(translation, lyrics);
        return lyrics;
    }

    /// <summary>
    /// Word-timed lines set in the lines their translation was written for (<paramref name="lrc"/>, the same song
    /// line by line), where the two divide a line differently. Lines that together are one of its lines become one
    /// line, so the translation stands under all it translates; a line that is several of its lines is marked to
    /// take each one's translation. A line that reads as one of its lines, alone or joined, is marked with that
    /// one's start, though the two time it differently or a credit starts nearer. Where the texts are the same,
    /// spaces and punctuation aside; lines also join where only a bracketed part, or fewer than one letter in ten,
    /// keeps them apart. Other lines stay, and go by time.
    /// </summary>
    internal static List<LyricLine> FollowLines(List<LyricLine> lines, string lrc)
    {
        var entries = ParseLrcEntries(lrc).Select(e => (e.Time, Text: EnhancedTag().Replace(e.Text, ""))).Where(e => Letters(e.Text).Length > 0).ToList();
        var theirs = entries.Select(e => (e.Time, Letters: Letters(e.Text))).ToList();
        var letters = lines.Select(l => l.IsCredit ? "" : Letters(l.Text)).ToList();
        // Without what stands in brackets: a backing vocal that only one of the two writes down.
        var theirBare = entries.Select(e => Letters(Bracketed().Replace(e.Text, ""))).ToList();
        var bare = lines.Select(l => l.IsCredit ? "" : Letters(Bracketed().Replace(l.Text, ""))).ToList();
        // For each line: how many lines from it on become one, and where the lines of theirs it is start.
        var count = new int[lines.Count];
        var starts = new List<double>?[lines.Count];
        // A line and the first line of theirs that starts nearest it and reads the same are each other's.
        var same = new double?[lines.Count];
        var placed = new bool[theirs.Count];
        for (int i = 0; i < theirs.Count; i++)
            if (NearestStart(lines, theirs[i].Time) is int j && letters[j] == theirs[i].Letters && same[j] == null) (same[j], placed[i]) = (theirs[i].Time, true);
        // A line and a line of theirs that start together and read alike are each other's: neither is part of the line before
        // (a short line sung again, written once by one of the two).
        bool Own(int line, int their) => line < lines.Count && their < theirs.Count && NearestStart(lines, theirs[their].Time) is int at && at == line && letters[line].Length > 0
            && (letters[line].StartsWith(theirs[their].Letters, StringComparison.Ordinal) || theirs[their].Letters.StartsWith(letters[line], StringComparison.Ordinal));
        // Whether the line after k can be part of the line of theirs at i, with those before it.
        bool Goes(int k, int i) => k + 1 < lines.Count && count[k + 1] == 0 && Follows(lines[k], lines[k + 1]) && !Own(k + 1, i + 1);
        // How many lines from j on make up their line exactly, as the two are given; 0 when they don't.
        int Whole(int i, int j, List<string> ours, string want)
        {
            string have = ours[j];
            if (have.Length == 0 || have.Length >= want.Length || !want.StartsWith(have, StringComparison.Ordinal)) return 0;
            int k = j;
            while (have.Length < want.Length && Goes(k, i) && ours[k + 1].Length > 0 && want.AsSpan(have.Length).StartsWith(ours[k + 1], StringComparison.Ordinal))
                have += ours[++k];
            return have == want ? k - j + 1 : 0;
        }
        // How many lines from j on, four at most, read most like their line, when fewer than one letter in ten
        // differs: the two spell a word differently, or one drops a short one. More like it than this line alone,
        // and than the rest without this line: a short line before theirs ("So", a singer's name) is not part of it.
        int Nearly(int i, int j)
        {
            string want = theirs[i].Letters, have = letters[j];
            int best = 0, least = Edits(have, want), length = 0;
            for (int k = j; k - j < 3 && Goes(k, i) && letters[k + 1].Length > 0;)
            {
                have += letters[++k];
                if (Edits(have, want) is var edits && edits < least) (best, least, length) = (k - j + 1, edits, have.Length);
            }
            if (best == 0 || least * 10 >= Math.Max(length, want.Length)) return 0;
            return Edits(string.Concat(letters.Skip(j + 1).Take(best - 1)), want) > least ? best : 0;
        }
        for (int i = 0; i < theirs.Count; i++)
        {
            if (NearestStart(lines, theirs[i].Time) is not int j || count[j] != 0 || starts[j] != null || letters[j].Length == 0 || letters[j] == theirs[i].Letters) continue;
            string want = theirs[i].Letters, have = letters[j];
            if (have.StartsWith(want, StringComparison.Ordinal))
            {
                // This line goes on past theirs: it is their next lines too, if they make it up exactly.
                int m = i;
                while (want.Length < have.Length && m + 1 < theirs.Count && have.AsSpan(want.Length).StartsWith(theirs[m + 1].Letters, StringComparison.Ordinal) && !Own(j + 1, m + 1))
                    want += theirs[++m].Letters;
                if (want != have) continue;
                starts[j] = [.. theirs[i..(m + 1)].Select(t => t.Time)];
                for (int q = i; q <= m; q++) placed[q] = true;
                i = m;
                continue;
            }
            // Their line goes on past this one: with the lines after it, if they make it up.
            int n = Whole(i, j, letters, want);
            if (n == 0) n = Nearly(i, j);
            if (n == 0) n = Whole(i, j, bare, theirBare[i]);
            if (n == 0) continue;
            count[j] = n;
            starts[j] = [theirs[i].Time];
            placed[i] = true;
            for (int q = j + 1; q < j + n; q++) count[q] = -1;
        }
        // A line of theirs left over is the line that reads the same and is sung as it starts, or begins within two
        // seconds after: the two time the line differently, or a credit starts nearer. Further ahead, the words are
        // more often those of another time they are sung.
        for (int i = 0; i < theirs.Count; i++)
        {
            if (placed[i]) continue;
            int best = -1;
            for (int j = 0; j < lines.Count; j++)
                if (count[j] == 0 && starts[j] == null && same[j] == null && letters[j] == theirs[i].Letters
                    && theirs[i].Time > lines[j].Start - 2 && theirs[i].Time < lines[j].End
                    && (best < 0 || Math.Abs(lines[j].Start - theirs[i].Time) < Math.Abs(lines[best].Start - theirs[i].Time))) best = j;
            if (best >= 0) starts[best] = [theirs[i].Time];
        }
        for (int j = 0; j < lines.Count; j++)
            if (count[j] == 0 && starts[j] == null && same[j] is double t) starts[j] = [t];
        var result = new List<LyricLine>(lines.Count);
        for (int j = 0; j < lines.Count; j++)
        {
            if (count[j] < 0) continue;
            var line = count[j] > 1 ? Joined(lines.GetRange(j, count[j])) : lines[j];
            result.Add(starts[j] is { } s ? line with { Theirs = s } : line);
        }
        return result;
    }

    /// <summary>A text's letters and digits, as one compares two transcriptions of a line.</summary>
    static string Letters(string text) =>
        string.Concat(text.Normalize(System.Text.NormalizationForm.FormKC).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant));

    [GeneratedRegex(@"[(（][^()（）]*[)）]")]
    private static partial Regex Bracketed();

    /// <summary>How many letters to change, add or drop to make one text the other.</summary>
    static int Edits(string a, string b)
    {
        int[] before = new int[b.Length + 1], row = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) before[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            row[0] = i;
            for (int j = 1; j <= b.Length; j++) row[j] = Math.Min(Math.Min(before[j], row[j - 1]) + 1, before[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (before, row) = (row, before);
        }
        return before[b.Length];
    }

    /// <summary>Whether <paramref name="next"/> is sung after <paramref name="line"/>, not over it: joined, their words stay in order.</summary>
    static bool Follows(LyricLine line, LyricLine next) => next.Start >= (line.Words is { Count: > 0 } w ? w[^1].Start : line.Start);

    /// <summary>Lines as one, a space between them; word by word when each of them is.</summary>
    static LyricLine Joined(List<LyricLine> parts)
    {
        List<LyricWord>? words = parts.All(p => p.Words is { Count: > 0 }) ? [] : null;
        if (words != null)
            foreach (var part in parts)
            {
                // A space ends the line before, as one ends a word within a line.
                if (words.Count > 0 && !char.IsWhiteSpace(words[^1].Text[^1])) words[^1] = words[^1] with { Text = words[^1].Text + " " };
                words.AddRange(part.Words!);
            }
        var text = words != null ? string.Concat(words.Select(w => w.Text)).Trim() : string.Join(' ', parts.Select(p => p.Text));
        return parts[0] with { End = parts.Max(p => p.End), Text = text, Words = words, Parts = parts };
    }

    /// <summary>
    /// NetEase YRC sometimes drops the space after a word. On a line clearly split per word (most
    /// boundaries carry a space), restores the missing ones between two Latin words. Syllable-split
    /// and CJK lines are untouched.
    /// </summary>
    public static void RepairMissingSpaces(List<LyricWord> words)
    {
        if (words.Count <= 2) return;
        int boundaries = words.Count - 1;
        int spaced = words.Take(boundaries).Count(w => w.Text.Length == 0 || char.IsWhiteSpace(w.Text[^1]));
        if (spaced * 2 <= boundaries) return;
        for (int i = 0; i < boundaries; i++)
        {
            string cur = words[i].Text, next = words[i + 1].Text;
            if (cur.Length == 0 || next.Length == 0) continue;
            char a = cur[^1], b = next[0];
            if (!char.IsWhiteSpace(a) && !char.IsWhiteSpace(b) && IsLatin(a) && char.IsAscii(b) && char.IsLetterOrDigit(b))
                words[i] = words[i] with { Text = cur + " " };
        }
    }

    static bool IsLatin(char c) => char.IsAscii(c) && (char.IsLetterOrDigit(c) || c is '\'' or ',' or '!' or '?');


    /// <summary>
    /// The lyric text inside a decrypted QRC document
    /// (<c>&lt;Lyric_1 LyricType="1" LyricContent="…"/&gt;</c>), or the input if it isn't one.
    /// </summary>
    public static string QrcContent(string doc)
    {
        const string open = "LyricContent=\"";
        int start = doc.IndexOf(open, StringComparison.Ordinal);
        if (start < 0) return doc;
        start += open.Length;
        // The content can hold unescaped quotes, so end at the element's close.
        int close = doc.LastIndexOf("\"/>", StringComparison.Ordinal);
        var content = close >= start ? doc[start..close] : doc[start..];
        return UnescapeHtml(content);
    }

    /// <summary>Format: [lineStartMs,lineDurMs]word(wordStartMs,wordDurMs)word(…). Each word's timing follows it.</summary>
    public static Lyrics? ParseQrc(string qrc, string? translation, string source, string? follow = null)
    {
        var lines = new List<LyricLine>();
        foreach (var raw in SplitLines(QrcContent(qrc)))
        {
            var line = raw.Trim();
            var m = TimedLine().Match(line);
            if (!m.Success) continue;
            double start = Ms(m.Groups[1]), dur = Ms(m.Groups[2]);
            if (!ValidSpan(start, dur)) continue;
            var words = new List<LyricWord>();
            int textStart = m.Index + m.Length;
            var markers = WordTag().Matches(line, textStart);
            foreach (Match w in markers)
            {
                var text = line[textStart..w.Index];
                textStart = w.Index + w.Length;
                if (text.Length == 0) continue;
                words.Add(new LyricWord(Ms(w.Groups[1]), Ms(w.Groups[2]), text));
            }
            bool validWords = markers.Count > 0 && ValidWords(words)
                && line[textStart..].Trim().Length == 0 && markers.All(w => ValidSpan(Ms(w.Groups[1]), Ms(w.Groups[2])) && !w.Groups[3].Success);
            var joined = validWords ? string.Concat(words.Select(w => w.Text)).Trim() : WordTag().Replace(line[m.Length..], "").Trim();
            if (joined.Length == 0) continue;
            lines.Add(new LyricLine { Start = start, End = start + dur, Text = joined, Words = validWords ? words : null, IsCredit = IsCreditLine(joined) });
        }
        return Finish(lines, translation, source, follow);
    }


    /// <summary>The line that starts nearest <paramref name="t"/>, within a second.</summary>
    static int? NearestStart(IReadOnlyList<LyricLine> lines, double t)
    {
        int? best = null;
        double gap = 1.0;
        for (int i = 0; i < lines.Count; i++)
            if (Math.Abs(lines[i].Start - t) < gap) (best, gap) = (i, Math.Abs(lines[i].Start - t));
        return best;
    }

    /// <summary>
    /// The line that is, by its text, the line of its translation's lyrics starting at <paramref name="t"/>
    /// (<see cref="FollowLines"/>): the second number says which of the lines of theirs it is.
    /// </summary>
    static (int Line, int Start)? TheirLine(IReadOnlyList<LyricLine> lines, double t)
    {
        for (int i = 0; i < lines.Count; i++)
            if (lines[i].Theirs is { } starts)
                for (int s = 0; s < starts.Count; s++)
                    if (Math.Abs(starts[s] - t) < 0.01) return (i, s);
        return null;
    }

    /// <summary>
    /// What was found for each line, in the order of its starts. With <paramref name="theirs"/>, a line known by its
    /// text takes what was written for it before any goes by time: one merely near it finds the place taken. The
    /// rest go to the line that starts nearest. One entry for a start: the first stays, as on a line that has its
    /// own already.
    /// </summary>
    static IEnumerable<(int Line, List<T> Found)> ByLine<T>(IReadOnlyList<LyricLine> lines, IEnumerable<(double Time, T Entry)> entries, bool theirs, Func<LyricLine, bool> has)
    {
        var found = new SortedDictionary<(int Line, int Start), T>();
        var rest = new List<(double Time, T Entry)>();
        foreach (var (t, entry) in entries)
        {
            if (!theirs || TheirLine(lines, t) is not { } at) rest.Add((t, entry));
            else if (!has(lines[at.Line])) found.TryAdd(at, entry);
        }
        foreach (var (t, entry) in rest)
            if (NearestStart(lines, t) is int at && !has(lines[at])) found.TryAdd((at, 0), entry);
        return found.GroupBy(f => f.Key.Line).Select(g => (g.Key, g.Select(f => f.Value).ToList()));
    }

    /// <summary>Matches each translated LRC entry to the nearest original line: YRC and LRC timings differ by a few hundred ms.</summary>
    public static void AttachTranslation(string lrc, Lyrics lyrics)
    {
        var entries = ParseLrcEntries(lrc).Where(e => e.Text.Length > 0 && e.Text != "//");
        foreach (var (i, found) in ByLine(lyrics.Lines, entries, theirs: true, l => l.Translation != null))
            lyrics.Lines[i] = lyrics.Lines[i] with { Translation = string.Join(' ', found) };
    }

    /// <summary>How many of a translation's lines have a line of <paramref name="lyrics"/> to stand under, by the rule <see cref="AttachTranslation"/> uses.</summary>
    internal static int Translated(string lrc, Lyrics lyrics) =>
        ByLine(lyrics.Lines, ParseLrcEntries(lrc).Where(e => e.Text.Length > 0 && e.Text != "//"), theirs: true, _ => false).Sum(l => l.Found.Count);

    /// <summary>
    /// The source's romanisation, matched to the nearest line like a translation: NetEase's LRC, or QQ
    /// Music's QRC with a time on every syllable.
    /// </summary>
    /// <param name="translationLines">It was written for the lines the translation was (NetEase's LRC beside
    /// NetEase's translation), not for the lines as the words' source has them.</param>
    public static void AttachPronunciation(string text, Lyrics lyrics, bool translationLines = false)
    {
        var timed = ParseQrc(text, null, "");
        IEnumerable<(double, string, List<LyricWord>?)> entries = timed is { } qrc
            ? qrc.Lines.Select(l => (l.Start, string.Join(' ', (l.Words ?? []).Select(w => w.Text.Trim()).Where(w => w.Length > 0)), Syllables(l)))
            : ParseLrcEntries(text).Select(e => (e.Item1, e.Item2, (List<LyricWord>?)null));
        var said = new List<(double, Pronunciation)>();
        foreach (var (t, raw, syllables) in entries)
        {
            var tidy = string.Join(' ', raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            // Romanisation is Latin letters; QQ heads its own with a Chinese notice.
            if (tidy.Length == 0 || tidy == "//" || tidy.Any(c => c >= '⺀' && c != '　')) continue;
            // The timing only where the syllables make up the text as it's shown.
            said.Add((t, new Pronunciation(tidy) { Words = syllables != null && string.Concat(syllables.Select(w => w.Text)) == tidy ? syllables : null }));
        }
        if (timed == null && translationLines)
        {
            foreach (var (i, found) in ByLine(lyrics.Lines, said, theirs: true, l => l.Pronunciation != null))
                lyrics.Lines[i] = lyrics.Lines[i] with { Pronunciation = found.Count == 1 ? found[0] : Said(found) };
            return;
        }
        // For the lines as the source had them: a joined line's is its parts'.
        var source = lyrics.Lines.SelectMany(l => l.Parts ?? [l]).ToList();
        var theirs = new Pronunciation?[source.Count];
        foreach (var (i, found) in ByLine(source, said, theirs: false, l => l.Pronunciation != null)) theirs[i] = found[0];
        for (int i = 0, n = 0; i < lyrics.Lines.Count; i++)
        {
            var line = lyrics.Lines[i];
            var found = theirs.AsSpan(n, line.Parts?.Count ?? 1).ToArray();
            n += found.Length;
            // Half a joined line's pronunciation isn't the line's: each part with more to say than Latin letters needs its own.
            if (line.Pronunciation != null || line.Parts is { } parts && parts.Where((p, k) => found[k] == null).Any(p => p.Text.Any(c => c > '\u024F' && char.IsLetter(c)))) continue;
            if (found.OfType<Pronunciation>().ToList() is { Count: > 0 } have)
                lyrics.Lines[i] = line with { Pronunciation = have.Count == 1 ? have[0] : Said(have) };
        }
    }

    /// <summary>The pronunciations of a line's parts as the line's, a space between them; timed when each of them is.</summary>
    static Pronunciation Said(List<Pronunciation> parts)
    {
        List<LyricWord>? words = parts.All(p => p.Words is { Count: > 0 }) ? [] : null;
        if (words != null)
            foreach (var part in parts)
                words.AddRange(words.Count == 0 ? part.Words! : part.Words!.Select((w, n) => n == 0 ? w with { Text = " " + w.Text } : w));
        return new Pronunciation(string.Join(' ', parts.Select(p => p.Text))) { Words = words };
    }

    /// <summary>A romaji line's timed syllables, a space before each but the first, so their texts make up the line.</summary>
    static List<LyricWord>? Syllables(LyricLine line)
    {
        var syllables = new List<LyricWord>();
        foreach (var w in line.Words ?? [])
        {
            var s = string.Join(' ', w.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (s.Length > 0) syllables.Add(w with { Text = syllables.Count == 0 ? s : " " + s });
        }
        return syllables.Count > 0 ? syllables : null;
    }

    /// <summary>QQ's lyric API escapes some characters as HTML entities ("&amp;#58;").</summary>
    public static string UnescapeHtml(string s) => s.Contains('&') ? WebUtility.HtmlDecode(s).Replace('\u00A0', ' ') : s;
}
