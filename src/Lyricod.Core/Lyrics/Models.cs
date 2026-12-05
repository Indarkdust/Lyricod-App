using System.Text.Json.Serialization;

namespace Lyricod.Core;

/// <summary>One sung word (or syllable) with its timing, in seconds.</summary>
public sealed record LyricWord(double Start, double Duration, string Text)
{
    public double End => Start + Duration;

    /// <summary>0…1 fill progress of this word at time <paramref name="t"/>.</summary>
    public double Progress(double t) => Duration <= 0 ? (t >= Start ? 1 : 0) : Math.Clamp((t - Start) / Duration, 0, 1);
}

public enum LyricLanguage { Japanese, Korean, Chinese }

/// <summary>How a line is said, in Latin letters: romaji, romanised Korean or pinyin.</summary>
/// <param name="Language">Null until <c>Romanizer.Fill</c> has looked at the line.</param>
public sealed record Pronunciation(string Text, LyricLanguage? Language = null, PronunciationOrigin Origin = PronunciationOrigin.Source)
{
    /// <summary>Its words with their timing, so it can be lit as it's sung: the source's own syllables (QQ Music's romaji), or words timed from the line's (Romanizer.Timing.cs). Their texts, spaces included, make up <see cref="Text"/>. Null without either.</summary>
    public IReadOnlyList<LyricWord>? Words { get; init; }

    /// <summary>The pronunciation of <paramref name="line"/> as a line of its own with its syllables' timing; null without timing.</summary>
    public LyricLine? Sung(LyricLine line) =>
        Words is { Count: > 0 } words ? new LyricLine { Start = line.Start, End = line.End, Text = Text, Words = words } : null;
}

/// <summary>Where a pronunciation came from: the lyric source as given, the source grouped by word, or Lyricod's own.</summary>
public enum PronunciationOrigin { Source, SourceByWord, Lyricod }

public sealed record LyricLine
{
    /// <summary>Row index in its <see cref="Lyrics"/>.</summary>
    public int Id { get; init; }
    public double Start { get; init; }
    public double End { get; init; }
    public string Text { get; init; } = "";
    /// <summary>Present when the source has per-word timing (NetEase YRC, QQ QRC, enhanced LRC).</summary>
    public IReadOnlyList<LyricWord>? Words { get; init; }
    public string? Translation { get; init; }
    public Pronunciation? Pronunciation { get; init; }
    /// <summary>Songwriter / producer line ("作词: 周杰伦"), not sung.</summary>
    public bool IsCredit { get; init; }
    /// <summary>The lines this one was joined from (<c>LyricParser.FollowLines</c>), as the source had them; null for a line as the source had it.</summary>
    internal IReadOnlyList<LyricLine>? Parts { get; init; }
    /// <summary>For a line found by its text among its translation's lyrics (<c>LyricParser.FollowLines</c>): where each line of theirs it is starts. Their translations are this line's, ahead of one that merely starts near it.</summary>
    internal IReadOnlyList<double>? Theirs { get; init; }
}

public sealed class Lyrics
{
    public Lyrics(List<LyricLine> lines, string source, bool isSynced = true)
    {
        Lines = lines;
        Source = source;
        IsSynced = isSynced;
    }

    public List<LyricLine> Lines { get; set; }
    public string Source { get; set; }
    public bool IsSynced { get; set; }
    public LyricsRef? Ref { get; set; }
    /// <summary>How well the song matched what was playing (see <c>TrackMatcher.Score</c>); null for one picked by hand.</summary>
    public double? MatchScore { get; set; }
    /// <summary>Read from the saved copy, so accepted when it was saved, not by this lookup.</summary>
    public bool Saved { get; set; }
    /// <summary>Where the translation came from when another song did: the player's own platform's, laid over the other's word-by-word lines (see <c>LyricsProvider.WordTimed</c>).</summary>
    public LyricsRef? TranslationRef { get; set; }

    public bool IsWordSynced => Lines.Any(l => l.Words != null);

    /// <summary>Index of the line being sung at <paramref name="t"/>, or null before the first line.</summary>
    public int? LineIndex(double t)
    {
        if (!IsSynced || Lines.Count == 0 || t < Lines[0].Start) return null;
        int lo = 0, hi = Lines.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (Lines[mid].Start <= t) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    /// <summary>When the line after the one at <paramref name="t"/> starts, or null on the last one.</summary>
    public double? NextStart(double t)
    {
        if (!IsSynced) return null;
        int next = LineIndex(t) is int i ? i + 1 : 0;
        return next < Lines.Count ? Lines[next].Start : null;
    }

    /// <summary>Two copies of a song start the same line no further apart than this (seconds): so for 96% of 6,951 lines measured.</summary>
    public const double CopySlack = 1;

    /// <summary>
    /// For a better-timed copy about to replace the one showing, as that one starts a line at
    /// <paramref name="lineStart"/>: when this copy starts the line, where that's still a moment away; null where
    /// it has the line already or none is near. Replacing at once would bring the line before back, all but
    /// sung, and then change again. The word-timed copy's start is the later one for three lines in four.
    /// </summary>
    public double? StartsLineAt(double lineStart, double now)
    {
        if (NextStart(now) is not double next || next - lineStart > CopySlack) return null;
        return LineIndex(now) is int on && Lines[on].Start >= lineStart - CopySlack ? null : next;
    }

    public Lyrics Copy() => new([.. Lines], Source, IsSynced) { Ref = Ref, TranslationRef = TranslationRef };
}

[JsonConverter(typeof(JsonStringEnumConverter<LyricsSource>))]
public enum LyricsSource
{
    [JsonStringEnumMemberName("netease")] Netease,
    [JsonStringEnumMemberName("qq")] Qq,
    [JsonStringEnumMemberName("lrclib")] Lrclib,
    [JsonStringEnumMemberName("amll")] Amll,
}

/// <summary>Where a set of lyrics lives: a song in one of the lyric sources.</summary>
/// <param name="Id">NetEase song id, QQ Music songmid, LRCLIB record id, or AMLL TTML DB file name.</param>
/// <param name="QqId">QQ Music's numeric song id, needed for word-by-word lyrics.</param>
public sealed record LyricsRef(
    [property: JsonPropertyName("source")] LyricsSource Source,
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("qqID")] int? QqId = null)
{
    public static LyricsRef Netease(long id) => new(LyricsSource.Netease, id.ToString(System.Globalization.CultureInfo.InvariantCulture));
}

/// <summary>The song a player is playing, as far as finding lyrics is concerned.</summary>
public sealed record Track
{
    public string TrackId { get; init; } = "";
    public string Title { get; init; } = "";
    public string Artist { get; init; } = "";
    public string Album { get; init; } = "";
    /// <summary>Seconds; 0 when the player doesn't say.</summary>
    public double Duration { get; init; }
    /// <summary>QQ Music's ids for the exact recording, when known: lyrics are fetched for it instead of searched.</summary>
    public int? QqSongId { get; init; }
    public string? QqSongMid { get; init; }
    /// <summary>The artist's other names ("Crowd Lu" → 卢广仲), filled in by <c>LyricsProvider</c>; for a video, also
    /// whoever else its title credits.</summary>
    public IReadOnlyList<string> ArtistAliases { get; init; } = [];
    /// <summary>The song's other titles, learned from search results ("Dream lantern" for 夢灯籠).</summary>
    public IReadOnlyList<string> TitleAliases { get; init; } = [];
    /// <summary>The title and the artist were both read from a video's title (see <see cref="VideoTitle"/>):
    /// a result with both is that song whatever its length.</summary>
    public bool ArtistFromTitle { get; init; }
    /// <summary>The video's title as the browser reported it, for a reading of it: the versions it names count
    /// even where the reading cut them away ("… / Off Vocal").</summary>
    public string? RawTitle { get; init; }
}

/// <summary>A search result in Choose Lyrics.</summary>
/// <param name="TitleMatched">The title (or one of its other names) matches the playing one, rather than only the artist and length.</param>
public sealed record LyricsCandidate(LyricsRef Id, string Title, string Artists, string Album, double Duration, double Score, bool TitleMatched = true);
