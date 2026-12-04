using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Lyricod.Core.Romanization;
using ToolGood.Words;

namespace Lyricod.Core;

/// <summary>Scores how well a search result matches the playing track.</summary>
public static partial class TrackMatcher
{
    [GeneratedRegex(@"[\(（\[【].*?[\)）\]】]")]
    private static partial Regex BracketedPart();

    [GeneratedRegex(@"[\(（\[【](.+?)[\)）\]】]")]
    private static partial Regex BracketContent();

    /// <summary>Traditional → Simplified Chinese (幹 = 干), lower case, no bracketed suffixes, letters and digits only.</summary>
    public static string Normalize(string s)
    {
        s = WordsHelper.ToSimplifiedChinese(s).ToLowerInvariant();
        // Drop bracketed suffixes: "(Live)", "（伴奏）", "[Remastered]", "- 2011 Remaster".
        s = BracketedPart().Replace(s, "");
        int dash = s.IndexOf(" - ", StringComparison.Ordinal);
        if (dash >= 0) s = s[..dash];
        var sb = new StringBuilder(s.Length);
        foreach (var r in s.EnumerateRunes())
            if (IsAlphanumeric(r)) sb.Append(r.ToString());
        return sb.ToString();
    }

    /// <summary>Letters, marks and numbers.</summary>
    internal static bool IsAlphanumeric(Rune r) => Rune.GetUnicodeCategory(r) switch
    {
        UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter
            or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark
            or UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber => true,
        _ => false,
    };

    /// <summary>"几分之几 (You Complete Me)" → ["You Complete Me"].</summary>
    public static IEnumerable<string> Bracketed(string s) => BracketContent().Matches(s).Select(m => m.Groups[1].Value);

    // Another language's version: "English ver.", "(Japanese Version)", "English edition", "英文版", "粤语版", QQ Music's
    // "(日语)", "JP Ver.", "Versión en Inglés", "Versão em Português", Hong Kong releases' "(粤)".
    const string Chinese = "英文|日文|中文|韩文|英语|日语|日本语|韩语|粤语|国语|普通话|华语|闽南语|台语|泰语|西班牙语|西语|法语|德语|意大利语|葡萄牙语|葡语";
    const string Romance = @"ingl[eéê]sa?|espa[nñ]ola?|espanhola?|castellan[oa]|portugu[eéê]sa?|franc[eéê]sa?|italian[oa]|alem[aá]na?|alem[aã]o?|japon[eéê]sa?|corean[oa]";
    [GeneratedRegex(@"(english|japanese|chinese|mandarin|cantonese|korean|thai|spanish|french|german|italian|portuguese)\s*(ver(sion)?|edition)\b|[\(（\[【]\s*(english|japanese|chinese|mandarin|cantonese|korean|thai|spanish|french|german|italian|portuguese)\s*[\)）\]】]|(" + Chinese + @"|英|日|韩|粤)\s*(版|ver)|[\(（\[【]\s*(" + Chinese + @"|粤)\s*[\)）\]】]|\b(jpn?|kr|kor|eng)\s*ver(sion)?\b|\bvers(i[oó]n|[aã]o)\s*(en\s+|em\s+)?(" + Romance + @")(?![\p{L}])|(?<![\p{L}])(" + Romance + @")\s*vers(i[oó]n|[aã]o)\b")]
    private static partial Regex LanguageVersion();

    [GeneratedRegex("^(" + Chinese + "|粤)$")]
    private static partial Regex LanguageWord();

    // An instrument playing the tune is no vocals too; a guitar cover is often sung, so only fingerstyle is.
    [GeneratedRegex(@"finger\s*style|指弹|ソロギター|(?<![a-z])(?:violin|viola|cello|piano|harp|flute|sax(?:ophone)?|erhu|guzheng|music\s*box|小提琴|钢琴|二胡|古筝|八音盒|ピアノ|オルゴール)\s*(?:cover|sheet|翻奏|演奏)|instrumental|\binst\b|伴奏|纯音乐|off\s*vocal|karaoke|カラオケ|オフボーカル|backing\s*track|消音|no\s*vocals?")]
    private static partial Regex NoVocals();

    // Another take of the same song. These words are common in titles ("Live Forever"), so in a song's title
    // they only count in a bracketed part or after " - "; a video's can be anywhere around the song's name
    // (VideoTitle.Score). A dance cover is danced to the song as released.
    [GeneratedRegex(@"\blive\b|现场|演唱会|\btour\b|ツアー|巡演|巡回|remix|\bmix\b|acoustic|piano|钢琴|(?<!dance\s)\bcover\b|翻自|翻唱|sped\s*up|slowed|加速|\bdj\b")]
    private static partial Regex Variant();

    // Words that make a bracket a note, but no kind of take of their own; a year too: "(日本武道館 2023)".
    [GeneratedRegex(@"session|unplugged|a\s?cap+ella|re-?master|ライ[ブヴ]|アコースティック|弾き語り|라이브|어쿠스틱|テーマ|『|(?<!\d)(?:19|20)\d\d(?!\d)")]
    private static partial Regex OtherNote();

    // Recordings a title names in words that read like something else: "inside you - From THE FIRST TAKE" like a
    // tie-in, a broadcast cut with nothing around it ("Anytime Anywhere TVサイズ 1stクール") or as a version ("TV ver.").
    [GeneratedRegex(@"first\s*take")]
    private static partial Regex FirstTake();

    [GeneratedRegex(@"(?<![a-z])tv[\s-]*(?:size|サイズ|ver(?:sion)?|edit)")]
    private static partial Regex TvSize();

    // "us -acoustic ver.-", "Fly High -Orchestra Ver.-(milet with NHK交響楽団)": a note between hyphens.
    [GeneratedRegex(@"(?<=\s)-(?!\s)([^-]+)-(?=\s|$|[\(（\[【])")]
    private static partial Regex HyphenNote();

    // "Live版", "赵本山DJ阿卓版": a Latin word ends where Chinese begins, which \b doesn't see.
    [GeneratedRegex(@"(?<=[a-z])(?=[⺀-\uffff])|(?<=[⺀-\uffff])(?=[a-z])")]
    private static partial Regex ScriptEdge();

    /// <summary>All of a text's letters and digits, Traditional as Simplified: unlike <see cref="Normalize"/>, brackets and suffixes too.</summary>
    internal static string Letters(string s) => string.Concat(WordsHelper.ToSimplifiedChinese(s).ToLowerInvariant().EnumerateRunes()
        .Where(IsAlphanumeric).Select(r => r.ToString()));

    /// <summary>One name for a take however it is written: "现场" and "Tour" are "live".</summary>
    static string TakeKind(string word) => word switch
    {
        "现场" or "演唱会" or "tour" or "ツアー" or "巡演" or "巡回" => "live",
        "钢琴" => "piano",
        "翻自" or "翻唱" => "cover",
        "加速" => "spedup",
        _ => word.StartsWith("sped", StringComparison.Ordinal) ? "spedup" : word,
    };

    /// <summary>What some titles say of the recording (see <see cref="Recording"/>), and all their letters.</summary>
    internal sealed record RecordingNotes(HashSet<string> Kinds, HashSet<string> More, HashSet<string> Said, string Text);

    /// <summary>
    /// The recording some titles name besides the song, from their notes (in brackets, after " - ", between hyphens,
    /// from a bare "TVサイズ" on): its kinds of take ("live", "mix", "novocals"), what else those notes say ("5am",
    /// "at Budokan"), and what any other note says ("Radio Edit", "Taylor's Version", "重生版"). A guest, a tie-in
    /// and a release's label ("2011 Remaster", "Original Mix") say nothing about the recording.
    /// </summary>
    /// <param name="playing">The playing title: what a note says in words is only read in its script.</param>
    internal static RecordingNotes Recording(IEnumerable<string> titles, string playing)
    {
        int script = VideoTitle.Script(BareTitle(playing));
        bool latin = LatinOnly(playing);
        HashSet<string> kinds = [], more = [], said = [];
        var all = new StringBuilder();
        foreach (var title in titles)
        {
            all.Append(Letters(title)).Append(' ');
            var s = ScriptEdge().Replace(WordsHelper.ToSimplifiedChinese(title).ToLowerInvariant().Replace(" – ", " - ").Replace(" — ", " - "), " ");
            if (NoVocals().IsMatch(s)) kinds.Add("novocals");
            // Outside brackets: "[Live at Proctor's Theater, NY - 1993]" is one note.
            int dash = BracketedPart().Replace(s, m => new string(' ', m.Length)).IndexOf(" - ", StringComparison.Ordinal);
            var main = BareTitle(dash >= 0 ? s[..dash] : s);
            // A translated name ("我好想你 (苏打绿版)" as "I Miss You So (sodagreen Version)") words its notes its own way.
            bool same = VideoTitle.Script(BareTitle(title)) == script;
            // A bracket that opens the title is part of its name: "(I Can't Get No) Satisfaction".
            var notes = BracketContent().Matches(s).Where(m => Letters(s[..m.Index]).Length > 0).Select(m => m.Groups[1].Value)
                .Concat(HyphenNote().Matches(s).Select(m => m.Groups[1].Value)).Append(dash >= 0 ? BareTitle(s[(dash + 3)..]) : "")
                .Append(TvSize().Match(main) is { Success: true } cut ? main[cut.Index..] : "");
            foreach (var note in notes)
            {
                // Names to the note's end, whatever they hold: "(feat. MØ & DJ Snake)", "(From "Trolls World Tour")".
                if (VideoTitle.Names().IsMatch(note) && !FirstTake().IsMatch(note)) continue;
                var found = Variant().Matches(note).Select(m => TakeKind(m.Value)).ToList();
                if (NoVocals().IsMatch(note)) found.Add("novocals");
                if (FirstTake().IsMatch(note)) found.Add("firsttake");
                if (TvSize().IsMatch(note)) found.Add("tvsize");
                // What is left once the takes, a language and the words any release carries are out.
                var rest = LanguageVersion().Replace($"({note})", " ");
                foreach (var known in new[] { NoVocals(), Variant(), FirstTake(), TvSize(), VideoTitle.PlainWord() }) rest = known.Replace(rest, " ");
                var text = Letters(rest);
                // A reissue's label, and a catalogue's name for the recording itself: "2015 Paisley Park Remaster", "Original Mix", "2019 Mix".
                if (found.Count == 0 && (note.Contains("remaster") || note.Contains("re-master")) || found is ["mix"] && text.Length is 0 or 4 && text.All(char.IsDigit)) continue;
                kinds.UnionWith(found);
                if (text.Length == 0 || !same) continue;
                if (found.Count > 0) more.Add(text);
                // Not a tie-in. Outside Latin titles a note with no word for a version is the song's other name or a
                // line of it: "봄날 (Spring Day)", "降温 (该说是我想你 还是天冷了)".
                else if (!VideoTitle.Credit().IsMatch(note) && (VideoTitle.OtherTake().IsMatch(note) || latin && LatinOnly(title))) said.Add(text);
            }
        }
        return new(kinds, more, said, all.ToString());
    }

    /// <summary>
    /// Whether two titles name the same recording: the same kinds of take, nothing that differs where both say more
    /// of one ("Live" and "Live at Budokan" may be one; "5am mix" and "eyes mix" are not), and every other note said
    /// by the other too, in a note or not ("G.E.M.重生版" is "重生版", "What Doesn't Kill You (Stronger)" is
    /// "Stronger (What Doesn't Kill You)"; "Radio Edit" is not the song with no note).
    /// </summary>
    internal static bool SameRecording(RecordingNotes a, RecordingNotes b)
    {
        static bool Covered(HashSet<string> notes, HashSet<string> by) => notes.All(n => by.Any(o => o.Contains(n) || n.Contains(o)));
        static bool Says(RecordingNotes x, string note) => x.Text.Contains(note) || x.Said.Any(o => note.Contains(o));
        return a.Kinds.SetEquals(b.Kinds) && (a.More.Count == 0 || b.More.Count == 0 || Covered(a.More, b.More) && Covered(b.More, a.More))
            && a.Said.All(n => Says(b, n)) && b.Said.All(n => Says(a, n));
    }

    /// <summary>What a title says it is besides the song: "lang:en" (an English version), "novocals" (an instrumental), "variant" (live, remix, cover…).</summary>
    public static HashSet<string> Versions(string title)
    {
        var s = WordsHelper.ToSimplifiedChinese(title).ToLowerInvariant();
        var kinds = new HashSet<string>();
        foreach (Match m in LanguageVersion().Matches(s)) kinds.Add("lang:" + LanguageOf(m.Value));
        if (NoVocals().IsMatch(s)) kinds.Add("novocals");
        int dash = s.IndexOf(" - ", StringComparison.Ordinal);
        var suffixes = string.Join(' ', Bracketed(s)) + (dash >= 0 ? " " + s[dash..] : "");
        if (Variant().IsMatch(suffixes)) kinds.Add("variant");
        return kinds;
    }

    /// <summary>With the language its album is in: "Your Name. (English edition)".</summary>
    static HashSet<string> Versions(string title, string album) =>
        [.. Versions(title), .. Versions(album).Where(v => v.StartsWith("lang:", StringComparison.Ordinal))];

    /// <summary>Whether another name of a song still says the language, the take and the missing vocals its title or album names.</summary>
    internal static bool KeepsVersion(string title, string album, string other)
    {
        var takes = Recording([other], other).Kinds;
        // Anywhere in it: "勝利の鳴動 ～絆ノ奇跡 & 竈門禰豆子のうたREMIX～".
        takes.UnionWith(Variant().Matches(Lower(other, edges: true)).Select(m => TakeKind(m.Value)));
        return Versions(title, album).All(v => v == "variant" || Versions(other).Contains(v)) && Recording([title], title).Kinds.IsSubsetOf(takes);
    }

    /// <summary>The takes a note names: "live", "remix", "slowed".</summary>
    /// <param name="video">A video's words outside its brackets, where "LIVE映像" says live (see <see cref="ScriptEdge"/>);
    /// in a note "抖音DJ版" stays that edition's name.</param>
    internal static HashSet<string> Takes(string note, bool video = false) =>
        [.. Variant().Matches(Lower(note, video)).Select(m => Regex.Replace(m.Value, @"\s+", ""))];

    /// <summary>
    /// Whether a video's text opens with a take: "Live at Nippon Budokan", "“LIVE” Music Video"; not "Long Live to Us",
    /// nor "DJ Snake", a name.
    /// </summary>
    internal static bool OpensWithTake(string text) =>
        Lower(text, edges: true) is var s && Variant().Match(s) is { Success: true, Index: var at, Value: not "dj" } && Letters(s[..at]).Length == 0;

    static string Lower(string s, bool edges)
    {
        s = WordsHelper.ToSimplifiedChinese(s).ToLowerInvariant();
        return edges ? ScriptEdge().Replace(s, " ") : s;
    }

    /// <summary>Whether a text names only a version ("Live", "伴奏", "English Ver."), not a song.</summary>
    internal static bool OnlyVersion(string s)
    {
        var t = WordsHelper.ToSimplifiedChinese(s).ToLowerInvariant();
        // What a bracket held: "粤" from "【粤】". English names stay titles: there are songs called "German".
        if (LanguageWord().IsMatch(t.Trim())) return true;
        t = Variant().Replace(NoVocals().Replace(LanguageVersion().Replace(t, ""), ""), "");
        return Normalize(t).Length == 0 && Versions($"({s})").Count > 0;
    }

    static string LanguageOf(string marker)
    {
        bool Has(params string[] parts) => parts.Any(marker.Contains);
        return Has("english", "英", "eng", "ingl") ? "en"
            : Has("japanese", "日", "jp", "japon") ? "ja"
            : Has("korean", "韩", "kr", "kor", "corean") ? "ko"
            : Has("cantonese", "粤") ? "yue"
            : Has("thai", "泰") ? "th"
            : Has("spanish", "西", "espa", "castellan") ? "es"
            : Has("french", "法", "franc") ? "fr"
            : Has("german", "德", "alem") ? "de"
            : Has("italian", "意") ? "it"
            : Has("portuguese", "葡", "portugu") ? "pt"
            : Has("闽南", "台语") ? "nan"
            : "zh";
    }

    /// <summary>
    /// A Latin title for one written in kana, either way round ("BETELGEUSE" for ベテルギウス), as
    /// YouTube Music and Spotify often show them. Compared by consonants, the way katakana spells
    /// English: r for l, b for v, vowels in between.
    /// </summary>
    public static bool SoundsAlike(string a, string b)
    {
        if (KanaOnly(a) && LatinOnly(b)) (a, b) = (b, a);
        else if (!(LatinOnly(a) && KanaOnly(b))) return false;
        string latin = Consonants(a), kana = Consonants(KanaRomaji.Convert(b));
        int shorter = Math.Min(latin.Length, kana.Length);
        // Katakana drops some English sounds ("-er" becomes a long vowel): one slip in a long title.
        return shorter >= 3 && (latin == kana || shorter >= 5 && Distance(latin, kana) <= 1);
    }

    static bool LatinOnly(string s) => s.Any(char.IsLetter) && s.All(c => !char.IsLetter(c) || c < 'ɐ');

    static bool KanaOnly(string s) => s.Count(KanaRomaji.IsKana) >= 2 && s.All(c => !char.IsLetter(c) || KanaRomaji.IsKana(c));

    /// <summary>"betelgeuse" → "btrgs": no vowels, y or h, l as r, v as b, c and q as k, no doubles.</summary>
    static string Consonants(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            var sounds = c switch { 'l' => "r", 'v' => "b", 'c' or 'q' => "k", 'x' => "ks", _ => c.ToString() };
            foreach (char k in sounds)
            {
                if (k is < 'a' or > 'z' || "aeiouyh".Contains(k) || sb.Length > 0 && sb[^1] == k) continue;
                sb.Append(k);
            }
        }
        return sb.ToString();
    }

    static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int diagonal = row[0];
            row[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int above = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }
        return row[b.Length];
    }

    public static string BareTitle(string title) => Regex.Replace(title, @"\s*[\(（\[【].*?[\)）\]】]", "");

    /// <summary>Whether any of <paramref name="artists"/> is the playing artist, under any of their names.</summary>
    public static bool ArtistMatches(IEnumerable<string> artists, Track track)
    {
        var playing = new[] { track.Artist }.Concat(track.ArtistAliases)
            .Select(name => (Name: name, Key: Normalize(name))).Where(p => p.Key.Length > 0).ToList();
        return artists.Any(name => Normalize(name) is { Length: > 0 } key && playing.Any(p =>
            p.Key.Length >= key.Length ? ContainsArtist(p.Name, p.Key, key) : ContainsArtist(name, key, p.Key)));
    }

    static bool ContainsArtist(string credit, string creditKey, string nameKey)
    {
        if (creditKey == nameKey) return true;
        if (!creditKey.Contains(nameKey)) return false;
        // One or two Latin letters often occur inside an unrelated artist's name.
        if (nameKey.Length > 2 || !nameKey.All(char.IsAsciiLetter)) return true;
        return VideoTitle.CreditSeparator().Split(credit).SelectMany(VideoTitle.Names).Any(name => Normalize(name) == nameKey);
    }

    /// <summary>The playing title, its bracketed parts and its learned other titles, normalised.</summary>
    public static HashSet<string> WantedTitles(Track track) =>
        new[] { track.Title }.Concat(Bracketed(track.Title)).Concat(track.TitleAliases).Select(Normalize).Where(s => s.Length > 0).ToHashSet();

    /// <summary>Whether one of <paramref name="titles"/> is the playing title (or one of its other
    /// names): exactly, contained, or sounding the same in kana. The result's <paramref name="duration"/> lets a note
    /// speak for a name that can't be compared (see <see cref="TitleScore"/>).</summary>
    public static bool TitleMatches(IEnumerable<string> titles, Track track, double duration = 0) => TitleScore(titles.ToList(), track, duration) > 0;

    /// <summary>Whether one of <paramref name="titles"/> is as good as the playing title itself.</summary>
    internal static bool SameTitle(IEnumerable<string> titles, Track track) => TitleScore(titles.ToList(), track, 0) == 3;

    /// <summary>3 for the same name, 1.5 for one within the other or of the same sounds, 0 for another song's.</summary>
    static double TitleScore(List<string> titles, Track track, double duration)
    {
        var wanted = Names(track.Title).Concat(track.TitleAliases.Select(t => (Name: t, Note: false)))
            .Select(w => (w.Name, Key: Normalize(w.Name), w.Note)).ToList();
        // An upload named after the whole video.
        var video = Letters(track.RawTitle ?? "");
        double best = 0;
        bool sharedNote = false, alikeNote = false;
        var offered = titles.SelectMany(t => Names(t).Concat(WithoutArtist(t, track) is { } song ? Names(song) : [])).ToList();
        foreach (var (name, note) in offered)
        {
            var key = Normalize(name);
            if (video.Length > 0 && Letters(name) == video) return 3;
            foreach (var w in wanted.Where(w => w.Key.Length > 0 && key.Length > 0))
            {
                bool same = key == w.Key, alike = key.Contains(w.Key) || w.Key.Contains(key);
                // Two songs can share a note: "Love Story (Taylor's Version)", "You Belong With Me (Taylor's Version)".
                if (note && w.Note)
                {
                    sharedNote |= same;
                    // "(Inst.)" and "(Instrumental)", but not "(feat. V)" and "(feat. Verbal Jint)".
                    alikeNote |= same || alike && !VideoTitle.Credit().IsMatch(name.ToLowerInvariant());
                }
                else if (same) return 3;
                // Only a name within a name: "(Live)" isn't in "Alive", nor "us" in "Inside You (Acoustic)".
                else if (alike && !note && !w.Note || SoundsAlike(w.Name, name)) best = 1.5;
            }
        }
        // It does confirm a name that nearly matches: "작사가 (feat. Swings)", "작사가 Lyricist (feat. Swings)".
        if (best > 0) return sharedNote ? 3 : best;
        // And hints at a name that can't be compared, romanised or translated, where the lengths agree:
        // "Omokage (produced by Vaundy)", "おもかげ (produced by Vaundy)".
        if (!alikeNote || track.Duration <= 0 || duration <= 0 || Math.Abs(duration - track.Duration) >= 1) return 0;
        static bool Latin(string name) => VideoTitle.Script(name) == 0 && name.Any(char.IsLetter);
        static bool Other(string name) => VideoTitle.Script(name) != 0;
        var ours = wanted.Where(w => !w.Note).Select(w => BareTitle(w.Name)).ToList();
        var theirs = offered.Where(o => !o.Note).Select(o => BareTitle(o.Name)).ToList();
        return ours.All(Latin) && theirs.All(Other) || ours.All(Other) && theirs.All(Latin) ? 1.5 : 0;
    }

    /// <summary>
    /// The song in an upload titled "Taylor Swift - Lover (First Dance Remix)"; none in "Black Sabbath - 2012 Remaster", the
    /// band's song of that name, while "Paranoid (2012 Remaster)" plays.
    /// </summary>
    static string? WithoutArtist(string title, Track track)
    {
        int dash = title.IndexOf(" - ", StringComparison.Ordinal);
        if (dash <= 0) return null;
        // "Major Lazer" is one of "Major Lazer & DJ Snake".
        var artists = track with { ArtistAliases = [.. track.ArtistAliases, .. VideoTitle.CreditSeparator().Split(track.Artist)] };
        var song = title[(dash + 3)..];
        return VideoTitle.Credited([title[..dash]], artists) && !Bracketed(track.Title).Any(b => IsNote(b) && Normalize(b) == Normalize(song)) ? song : null;
    }

    /// <summary>
    /// A title and its brackets, each with whether it may only be a note. A bracket with no word for one is part of the name
    /// when it opens the title ("(Today I Met) The Boy I'm Gonna Marry") or gives it in another script ("봄날 (Spring Day)").
    /// A note between hyphens counts too: "おもかげ -self cover-".
    /// </summary>
    static IEnumerable<(string Name, bool Note)> Names(string title)
    {
        int script = VideoTitle.Script(BareTitle(title));
        return BracketContent().Matches(title).Select(m => (m.Groups[1].Value,
                IsNote(m.Groups[1].Value) || Letters(title[..m.Index]).Length > 0 && VideoTitle.Script(m.Groups[1].Value) == script))
            .Concat(HyphenNote().Matches(title).Select(m => (m.Groups[1].Value, true)).Where(n => IsNote(n.Value)))
            .Prepend((title, false));
    }

    /// <summary>Whether a bracket is about the recording, a guest or a tie-in: "Live", "Xmas Ver.", "2009 Mono", "feat. X".</summary>
    static bool IsNote(string bracket)
    {
        var s = WordsHelper.ToSimplifiedChinese(bracket).ToLowerInvariant();
        return Versions($"({s})").Count > 0 || VideoTitle.OtherTake().IsMatch(s) || VideoTitle.Credit().IsMatch(s)
            || TvSize().IsMatch(s) || FirstTake().IsMatch(s) || OtherNote().IsMatch(s) || Letters(VideoTitle.PlainWord().Replace(s, " ")).All(char.IsDigit);
    }

    /// <param name="album">The result's album: "English edition" marks a version too.</param>
    public static double Score(IEnumerable<string> titles, IEnumerable<string> artists, double duration, Track track, string? album = null)
    {
        var titleList = titles.ToList();
        var artistList = artists.ToList();
        double score = TitleScore(titleList, track, duration);
        // No title in common: only the same artist with the same length identifies the song (an
        // English title for a song listed only in Chinese). Anything looser is another song by that
        // artist.
        if (score == 0 && (track.Duration <= 0 || duration <= 0 || Math.Abs(duration - track.Duration) >= 3)) score -= 3;

        // Versions: the English version of a Japanese song can share its title, artist and length, but not its words.
        var playingVersions = Versions(track.Title, track.Album);
        var offeredVersions = titleList.SelectMany(Versions).ToHashSet();
        if (album != null) offeredVersions.UnionWith(Versions(album).Where(v => v.StartsWith("lang:", StringComparison.Ordinal)));
        // Another language or no vocals: wrong lyrics however well the rest matches.
        foreach (var v in offeredVersions.Except(playingVersions)) if (v != "variant") score -= 6;
        // The player names a version the result doesn't: likely the other one.
        foreach (var v in playingVersions.Except(offeredVersions)) if (v != "variant") score -= 2;
        // A video's notes are read by VideoTitle.Score; here another take only counts against the result.
        if (track.RawTitle != null) { if (offeredVersions.Contains("variant") && !playingVersions.Contains("variant")) score -= 1.5; }
        // Another recording of the song (a mix, a session, a TV cut), whichever of the two is playing: its lines
        // are timed to it, and no length tells "Always You" from its "5am mix", a second apart.
        else if (!SameRecording(Recording([track.Title], track.Title), Recording(titleList, track.Title))) score -= 6;

        // The artist under any of their names. A known artist who doesn't match counts
        // against: that's how covers (same title and length) lose to the original.
        if (ArtistMatches(artistList, track)) score += 3;
        else if (artistList.Count > 0 && new[] { track.Artist }.Concat(track.ArtistAliases).Any(a => Normalize(a).Length > 0)) score -= 3;

        if (track.Duration > 0 && duration > 0)
        {
            double diff = Math.Abs(duration - track.Duration);
            if (diff < 1) score += 2.5;
            else if (diff < 3) score += 1.5;
            else if (diff < 6) score += 0.5;
            else if (diff > 15) score -= 4;
        }
        return score;
    }
}
