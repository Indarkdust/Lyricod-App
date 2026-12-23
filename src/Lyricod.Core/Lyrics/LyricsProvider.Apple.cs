using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Lyricod.Core;

public sealed partial class LyricsProvider
{
    // Apple's search takes about 20 calls a minute.
    internal const int AppleCallsAMinute = 15;
    static readonly TimeSpan AppleTimeout = TimeSpan.FromSeconds(4);
    static readonly TimeSpan ApplePause = TimeSpan.FromMinutes(10);

    /// <summary>The other name Apple has for a song; null when it has none. Kept only when Apple answered.</summary>
    readonly ConcurrentDictionary<(string Title, string Artist, string Album, string? Video, long Seconds), (string Title, string Artist)?> _appleNames = new();
    readonly Queue<DateTime> _appleCalls = new();
    DateTime _applePausedUntil;

    /// <summary>
    /// <paramref name="track"/> under the name Apple's store in another region has for it, or null: the original of an
    /// English or romanised name ("Omokage" → おもかげ), or the English of one in kana or Hangul (マライア・キャリー →
    /// Mariah Carey). The lyric services often have a song under one of the two only.
    /// </summary>
    internal async Task<Track?> OtherName(Track track, CancellationToken ct)
    {
        if (track.Title.Length == 0 || track.Artist.Length == 0 || TrackMatcher.Versions(track.Title).Contains("novocals")) return null;
        // Another album or video can be another version under the same title.
        var key = (track.Title, track.Artist, track.Album, track.RawTitle, (long)track.Duration);
        if (!_appleNames.TryGetValue(key, out var name))
        {
            var (answered, found) = await AppleName(track, ct).ConfigureAwait(false);
            if (_appleNames.Count > 200) _appleNames.Clear();
            if (answered) _appleNames[key] = found;
            name = found;
        }
        return name is not { } n ? null : track with
        {
            Title = n.Title, TitleAliases = [.. track.TitleAliases, track.Title],
            Artist = n.Artist, ArtistAliases = [.. track.ArtistAliases, track.Artist],
        };
    }

    async Task<(bool Answered, (string Title, string Artist)? Name)> AppleName(Track track, CancellationToken ct)
    {
        // Each region names songs its own way, so the search goes to one that writes as the player does. A Latin title by an
        // artist in Chinese characters is a romanised one all the same: "Shukumei", Official髭男dism.
        int script = VideoTitle.Script(track.Title + track.Artist);
        if (script == 1) script = VideoTitle.Script(track.Title);
        var store = script switch { 3 => "jp", 2 => "kr", 1 => "hk", _ => "gb" };
        if (await AskApple("search", ct, ("term", $"{track.Title} {track.Artist}"), ("country", store), ("entity", "song"), ("limit", "25")) is not { } results)
            return (false, null);
        // The same title and artist, and what every result is held to: another language, take or length is another recording.
        double enough = track.RawTitle != null ? LyricsSearch.ConfidentScore : track.Duration > 0 ? 7.5 : 6;
        var song = results.Select(r => (Id: Long(Field(r, "trackId")), Name: AppleSong(r), Genre: Str(Field(r, "primaryGenreName")) ?? "",
                Seconds: (Num(Field(r, "trackTimeMillis")) ?? 0) / 1000))
            .Where(s => s.Id != null && TrackMatcher.SameTitle([s.Name.Title], track)
                && Score([s.Name.Title], [s.Name.Artist], s.Seconds, track, s.Name.Album) >= enough)
            .OrderBy(s => track.Duration > 0 ? Math.Abs(s.Seconds - track.Duration) : 0).FirstOrDefault();
        if (song.Id is not { } id) return (true, null);
        var (home, known) = script != 0 ? (["us"], true) : HomeStores(song.Genre);
        foreach (var other in home)
        {
            if (await AskApple("lookup", ct, ("id", id.ToString(CultureInfo.InvariantCulture)), ("country", other)) is not { } named) return (false, null);
            if (named.Select(AppleSong).FirstOrDefault() is not { Title.Length: > 0, Artist.Length: > 0 } there) continue;
            // The same recording, whatever each region calls it; but where "(English ver.)" or "(Live)" is left out, the name is the original's.
            if (!TrackMatcher.KeepsVersion(song.Name.Title, song.Name.Album, there.Title)) continue;
            // Japan's store writes any artist in kana, so there a new name for the artist alone says nothing.
            if (TrackMatcher.Normalize(there.Title) != TrackMatcher.Normalize(track.Title) || known && !TrackMatcher.ArtistMatches([there.Artist], track))
                return (true, (there.Title, there.Artist));
        }
        return (true, null);
    }

    static (string Title, string Artist, string Album) AppleSong(JsonNode song) =>
        (Str(Field(song, "trackName")) ?? "", Str(Field(song, "artistName")) ?? "", Str(Field(song, "collectionName")) ?? "");

    /// <summary>The stores likely to have a song's original name, and whether the genre Apple files it under says which.</summary>
    static (string[] Stores, bool Known) HomeStores(string genre)
    {
        bool Is(params string[] names) => names.Any(n => genre.Contains(n, StringComparison.OrdinalIgnoreCase));
        return Is("J-Pop", "Anime", "Enka", "Kayokyoku", "Japan") ? (["jp"], true) : Is("K-Pop", "Korea") ? (["kr"], true)
            : Is("Mandopop", "Cantopop", "Chinese", "Tai-Pop") ? (["hk", "cn"], true) : (["jp", "kr"], false);
    }

    /// <summary>The results of one call; null when Apple doesn't answer, or isn't asked: past the limit, or soon after it didn't.</summary>
    async Task<List<JsonNode>?> AskApple(string call, CancellationToken ct, params (string Key, string Value)[] query)
    {
        ct.ThrowIfCancellationRequested();
        lock (_appleCalls)
        {
            var now = DateTime.UtcNow;
            while (_appleCalls.TryPeek(out var asked) && now - asked > TimeSpan.FromMinutes(1)) _appleCalls.Dequeue();
            // A search that was let through may finish its lookups.
            if (now < _applePausedUntil || call == "search" && _appleCalls.Count >= AppleCallsAMinute) return null;
            _appleCalls.Enqueue(now);
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(AppleTimeout);
        JsonNode? res = null;
        try { res = await GetJson(new HttpRequestMessage(HttpMethod.Get, $"https://itunes.apple.com/{call}?{Query(query)}"), timeout.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        if (Field(res, "results") is JsonArray results) return [.. Arr(results)];
        lock (_appleCalls) _applePausedUntil = DateTime.UtcNow + ApplePause;
        return null;
    }
}
