using System.Net;
using System.Text.Json;

namespace Lyricod.Core.Tests;

/// <summary>Songs the lyric services have only under the name Apple's store in another region gives them.</summary>
public class OtherNameTests
{
    sealed record Song(string Title, string Artist, double Seconds, string Lines, string? Translation = null, string Genre = "J-Pop");

    /// <summary>NetEase, LRCLIB and Apple's stores as a test fills them; every other request finds nothing.</summary>
    sealed class Services : IDisposable
    {
        readonly TempDirectory _dir = new();
        public List<Song> Netease { get; } = [];
        public List<Song> Lrclib { get; } = [];
        /// <summary>The song by store; its place in the list is its id in all of them.</summary>
        public Dictionary<string, List<Song>> Apple { get; } = [];
        public List<string> AskedApple { get; } = [];
        public int NeteaseSearches { get; private set; }
        public HttpStatusCode AppleStatus { get; set; } = HttpStatusCode.OK;
        public LyricsProvider Provider { get; private set; }

        public Services() => Provider = Started();
        /// <summary>Lyricod started again: what it remembered is gone, what it saved is not.</summary>
        public void Restart() => Provider = Started();

        LyricsProvider Started() => new(_dir.Path, "test", new StubHandler(request =>
        {
            var uri = request.RequestUri!;
            var query = uri.Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
            object? answer = null;
            // Untimed lyrics are only taken from the exact lookup.
            if (uri.AbsolutePath == "/api/get")
            {
                if (Lrclib.FirstOrDefault(l => l.Lines == Untimed && l.Title == query["track_name"]) is not { } exact) return new HttpResponseMessage(HttpStatusCode.NotFound);
                answer = new { id = 9, trackName = exact.Title, artistName = exact.Artist, duration = exact.Seconds, plainLyrics = exact.Lines };
            }
            if (uri.AbsolutePath.Contains("cloudsearch") && query["type"] == "1") NeteaseSearches++;
            if (uri.Host == "itunes.apple.com")
            {
                AskedApple.Add($"{uri.AbsolutePath.Trim('/')} {query["country"]}");
                if (AppleStatus != HttpStatusCode.OK) return new HttpResponseMessage(AppleStatus);
                var store = Apple.GetValueOrDefault(query["country"], []).Select((s, i) => (Song: s, Id: i));
                answer = new { results = store.Where(s => query.TryGetValue("id", out var id) ? id == $"{s.Id}" : Found(s.Song, query["term"]))
                    .Select(s => new { trackId = s.Id, trackName = s.Song.Title, artistName = s.Song.Artist, trackTimeMillis = s.Song.Seconds * 1000, primaryGenreName = s.Song.Genre }) };
            }
            else if (uri.AbsolutePath.Contains("cloudsearch") && query["type"] == "1")
                answer = new { result = new { songs = Netease.Select((s, i) => (Song: s, Id: i + 1)).Where(s => Found(s.Song, query["s"]))
                    .Select(s => new { id = s.Id, name = s.Song.Title, ar = new[] { new { name = s.Song.Artist } }, dt = s.Song.Seconds * 1000 }) } };
            else if (uri.AbsolutePath.Contains("lyric/v1") && Netease[int.Parse(query["id"]) - 1] is var sung)
                answer = new { lrc = new { lyric = sung.Lines }, tlyric = new { lyric = sung.Translation ?? "" } };
            else if (uri.Host == "lrclib.net" && uri.AbsolutePath == "/api/search")
                answer = Lrclib.Select((s, i) => (Song: s, Id: i + 1)).Where(s => s.Song.Lines != Untimed && Found(s.Song, query["q"]))
                    .Select(s => new { id = s.Id, trackName = s.Song.Title, artistName = s.Song.Artist, duration = s.Song.Seconds, syncedLyrics = s.Song.Lines });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer == null ? "{}" : JsonSerializer.Serialize(answer)) };
        }));

        // By any word: the services return other songs by the artist too.
        static bool Found(Song song, string query) => query.Split(' ').Any(word => $"{song.Title} {song.Artist}".Contains(word, StringComparison.OrdinalIgnoreCase));
        public Task<Lyrics?> Look(Track track, bool browser = false, Action<Lyrics>? onFirstSynced = null) => Provider.GetLyrics(track, ct: TestContext.Current.CancellationToken,
            search: new LyricsSearch(isMusicPlayer: !browser, isBrowser: browser), onFirstSynced: onFirstSynced);
        public void Age(Track track, double days) => File.SetLastWriteTimeUtc(Path.Combine(_dir.Path, LyricsProvider.CacheKey(track) + ".json"), DateTime.UtcNow.AddDays(-days));
        public void Dispose() => _dir.Dispose();
    }

    const string Sung = "[00:01.00]影も僕を見ていた\n[00:05.00]君のことはわかるから\n[00:09.00]失くしたことで流れ着いた",
        Untimed = "影も僕を見ていた\n君のことはわかるから\n失くしたことで流れ着いた", Translated = "[00:01.00]影子也看着我\n[00:05.00]因为我懂你\n[00:09.00]因失去而漂流至此";
    static readonly Track Kaikou = new() { Title = "Kaikou", Artist = "milet", Duration = 255 };
    static Services WithKaikou()
    {
        var services = new Services { Apple = { ["gb"] = [new("Kaikou", "milet", 255, "")], ["jp"] = [new("邂逅", "milet", 255, "")] } };
        services.Netease.Add(new("邂逅", "milet", 255, Sung, Translated));
        return services;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ARomanisedNameFindsTheOriginal(bool browser)
    {
        using var services = WithKaikou();
        services.Netease.Insert(0, new("Anytime Anywhere", "milet", 230, "[00:01.00]ありふれて"));
        var lyrics = await services.Look(Kaikou, browser);
        Assert.Equal("因为我懂你", lyrics?.Lines[1].Translation);
        Assert.Equal(["search gb", "lookup jp"], services.AskedApple);
    }

    /// Apple has both versions of 夢灯籠 at the same length to the millisecond.
    [Theory]
    [InlineData("Dream lantern", true, "夢灯籠", "ああ このまま僕たちの声が")]
    [InlineData("Dream lantern (English ver.)", true, "夢灯籠 (English Version)", "Ah, if our voices could just")]
    [InlineData("Dream lantern (English ver.)", false, null, null)] // Japan's store leaves the version out: that's the original's name
    [InlineData("Anytime Anywhere", true, null, "ありふれて でも特別で")] // an English title says nothing of the words
    public async Task TheVersionATitleNamesIsKept(string title, bool storeSaysVersion, string? name, string? line)
    {
        using var services = new Services { Apple = {
            ["gb"] = [new("Dream Lantern", "RADWIMPS", 131.667, "", Genre: "Rock"), new("Dream Lantern (English Version)", "RADWIMPS", 131.667, "", Genre: "Rock")],
            ["jp"] = [new("夢灯籠", "RADWIMPS", 131.667, ""), new(storeSaysVersion ? "夢灯籠 (English Version)" : "夢灯籠", "RADWIMPS", 131.667, "")] } };
        services.Netease.AddRange([new("夢灯籠", "RADWIMPS", 131.667, "[00:01.00]ああ このまま僕たちの声が"),
            new("夢灯籠 (English ver.)", "RADWIMPS", 131.667, "[00:01.00]Ah, if our voices could just"), new("Anytime Anywhere", "RADWIMPS", 230, "[00:01.00]ありふれて でも特別で")]);
        var track = new Track { Title = title, Artist = "RADWIMPS", Duration = title == "Anytime Anywhere" ? 230 : 131.667 };
        Assert.Equal(name, (await services.Provider.OtherName(track, TestContext.Current.CancellationToken))?.Title);
        if (line != null) Assert.Equal(line, (await services.Look(track))?.Lines[0].Text);
    }

    /// The studio song's lyrics are timed to the studio song, and a cover isn't the artist's.
    [Theory]
    [InlineData("milet - Kaikou / Live at CENTRAL26", "milet", 340)]
    [InlineData("milet - Kaikou", "Ysabelle Cuevas, milet", 255)]
    [InlineData("GTA V - Kaikou", "V", 255)]
    public async Task AVideoOfAnotherRecordingIsNotRenamed(string video, string appleArtist, double seconds)
    {
        using var services = new Services { Apple = { ["gb"] = [new("Kaikou", appleArtist, 255, "")], ["jp"] = [new("邂逅", appleArtist, 255, "")] } };
        services.Netease.Add(new("邂逅", appleArtist, 255, Sung));
        Assert.Null(await services.Look(new Track { Title = video, Artist = "Some Channel", Duration = seconds }, browser: true));
        Assert.Equal(["search gb"], services.AskedApple);
    }

    /// Filed under a genre that says nothing, a Korean song is only written in kana in Japan's store: the artist, not the title.
    [Fact]
    public async Task AnArtistInKanaIsNotTheNameLookedFor()
    {
        using var services = new Services { Apple = { ["gb"] = [new("Want To See Crazy", "TAEYEON", 230, "", Genre: "Soundtrack")],
            ["jp"] = [new("Want To See Crazy", "テヨン", 230, "")], ["kr"] = [new("미치게 보고싶은", "태연", 230, "")] } };
        var named = await services.Provider.OtherName(new Track { Title = "Want To See Crazy", Artist = "TAEYEON", Duration = 230 }, TestContext.Current.CancellationToken);
        Assert.Equal("미치게 보고싶은", named?.Title);
    }

    /// What was found for one version isn't the other's, though title, artist and length agree.
    [Fact]
    public async Task ANameIsRememberedForItsOwnVersion()
    {
        using var services = WithKaikou();
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal("邂逅", (await services.Provider.OtherName(Kaikou, ct))?.Title);
        Assert.Null(await services.Provider.OtherName(Kaikou with { Album = "eyes (English edition)" }, ct));
        Assert.Null(await services.Provider.OtherName(Kaikou with { RawTitle = "milet - Kaikou / Live at CENTRAL26", ArtistFromTitle = true }, ct));
        Assert.Equal("邂逅", (await services.Provider.OtherName(Kaikou, ct))?.Title);
    }

    /// The matcher doesn't know these words for a take, so the studio song would pass for it.
    [Theory]
    [InlineData("Kaikou (Acoustic)", "邂逅 (アコースティック)")]
    [InlineData("Kaikou (Live)", "邂逅")]
    public async Task ANameThatLosesTheTakeIsNotUsed(string shown, string home)
    {
        using var services = new Services { Apple = { ["gb"] = [new(shown, "milet", 255, "")], ["jp"] = [new(home, "milet", 255, "")] } };
        Assert.Null(await services.Provider.OtherName(Kaikou with { Title = shown }, TestContext.Current.CancellationToken));
    }

    /// NetEase has the song under a Chinese spelling only: artist and length still find it.
    [Fact]
    public async Task AnEnglishNameDoesNotRuleOutTheArtistsSongOfThatLength()
    {
        using var services = new Services { Apple = { ["jp"] = [new("紅蓮の弓矢", "Linked Horizon", 316, "")], ["us"] = [new("Guren no Yumiya", "Linked Horizon", 316, "")] } };
        services.Netease.Add(new("红莲之弓矢", "Linked Horizon", 316, "[00:01.00]踏まれた花の名前も知らずに"));
        Assert.NotNull(await services.Look(new Track { Title = "紅蓮の弓矢", Artist = "Linked Horizon", Duration = 316 }));
    }

    /// Each region words a note its own way; the id says it's the same recording.
    [Theory]
    [InlineData("Sisters 2016 (Parallel Universe Version)", "姐妹2016 (平行宇宙版)")]
    [InlineData("Kaikou Live at Nippon Budoukan", "邂逅 (Live at 日本武道館)")]
    [InlineData("THE ROAR OF VICTORY - Kizuna no Kiseki & Kamado Nezuko no Uta REMIX -", "勝利の鳴動 ～絆ノ奇跡 & 竈門禰豆子のうたREMIX～")]
    public async Task ANoteWordedAnotherWayIsTheSameRecording(string shown, string home)
    {
        using var services = new Services { Apple = { ["gb"] = [new(shown, "Singer", 321, "")], ["jp"] = [new(home, "Singer", 321, "")] } };
        var named = await services.Provider.OtherName(new Track { Title = shown, Artist = "Singer", Duration = 321 }, TestContext.Current.CancellationToken);
        Assert.Equal(home, named?.Title);
    }

    /// The database gives no length to check, so a copy timed to another cut shows in its lines only.
    [Theory]
    [InlineData(LyricsSource.Amll, 0, true)]
    [InlineData(LyricsSource.Amll, 2, false)]
    [InlineData(LyricsSource.Netease, 2, true)]
    public void ADatabaseCopyHasToStartItsLinesWhereTheFoundOnesDo(LyricsSource source, double late, bool adds)
    {
        Lyrics Copy(double by, string? translation) => new([.. new[] { "影も僕を見ていた", "君のことはわかるから", "失くしたことで流れ着いた" }
            .Select((text, i) => new LyricLine { Start = 1 + 4 * i + by, Text = text, Translation = translation })], "test", true);
        Assert.Equal(adds, LyricsProvider.AddsTo(Copy(0, null), new RawLyrics { Ref = new(source, "1") }, Copy(late, "影子也看着我")));
    }

    [Fact]
    public async Task ALatinTitleByAnArtistInChineseCharactersIsLookedUpToo()
    {
        using var services = new Services { Apple = { ["gb"] = [new("Shukumei", "Official髭男dism", 281, "")], ["jp"] = [new("宿命", "Official髭男dism", 281, "")] } };
        var named = await services.Provider.OtherName(new Track { Title = "Shukumei", Artist = "Official髭男dism", Duration = 281 }, TestContext.Current.CancellationToken);
        Assert.Equal("宿命", named?.Title);
    }

    [Fact]
    public async Task AWesternArtistInKatakanaFindsTheEnglishName()
    {
        using var services = new Services { Apple = { ["jp"] = [new("恋人たちのクリスマス", "マライア・キャリー", 241, "")], ["us"] = [new("All I Want for Christmas Is You", "Mariah Carey", 241, "")] } };
        services.Netease.Add(new("All I Want for Christmas Is You", "Mariah Carey", 241, "[00:01.00]I don't want a lot for Christmas"));
        var lyrics = await services.Look(new Track { Title = "恋人たちのクリスマス", Artist = "マライア・キャリー", Duration = 241 });
        Assert.Equal("I don't want a lot for Christmas", lyrics?.Lines[0].Text);
    }

    [Theory]
    [InlineData(Sung, true)]
    [InlineData(Untimed, true)]
    [InlineData("[00:01.00]まったく別の歌の言葉\n[00:05.00]ここには同じ行がない\n[00:09.00]だから替えないでおく", false)]
    public async Task AListenersUploadGivesWayToTheSameWordsWithATranslation(string upload, bool gives)
    {
        using var services = WithKaikou();
        services.Lrclib.Add(new("Kaikou", "milet", 255, upload));
        Lyrics? first = null;
        var lyrics = await services.Look(Kaikou, onFirstSynced: l => first = l);
        Assert.Equal(upload == Untimed ? null : "LRCLIB", first?.Source);
        Assert.Equal(gives ? "NetEase" : "LRCLIB", lyrics?.Source);
    }

    [Fact]
    public async Task AnUntimedUploadGivesWayToTimedLines()
    {
        using var services = WithKaikou();
        services.Netease[0] = services.Netease[0] with { Translation = null };
        services.Lrclib.Add(new("Kaikou", "milet", 255, Untimed));
        Assert.Equal("NetEase", (await services.Look(Kaikou))?.Source);
    }

    [Fact]
    public async Task ASavedUploadIsLookedUpByTheOtherNameTheNextDay()
    {
        using var services = WithKaikou();
        services.Lrclib.Add(new("Kaikou", "milet", 255, Sung));
        services.AppleStatus = HttpStatusCode.ServiceUnavailable;
        Assert.Equal("LRCLIB", (await services.Look(Kaikou))?.Source);
        services.AppleStatus = HttpStatusCode.OK;
        services.Restart();
        Assert.Equal("LRCLIB", (await services.Look(Kaikou))?.Source);
        services.Age(Kaikou, days: 2);
        Assert.Equal("NetEase", (await services.Look(Kaikou))?.Source);
    }

    [Fact]
    public async Task WithItsNameKnownTheArtistsOtherSongOfThatLengthIsLeftOut()
    {
        using var services = new Services { Apple = { ["gb"] = [new("Black Orange", "David Tao", 195.4, "", Genre: "Mandopop")], ["hk"] = [new("黑色柳丁", "陶喆", 195.4, "")] } };
        services.Netease.Add(new("Angeline", "David Tao", 195.4, "[00:01.00]女孩触犯海洋的戒律"));
        var track = new Track { Title = "Black Orange", Artist = "David Tao", Duration = 195.4 };
        Assert.Null(await services.Look(track));
        // Without a name to go by, the artist and the length are all there is.
        using var unknown = new Services();
        unknown.Netease.AddRange(services.Netease);
        Assert.NotNull(await unknown.Look(track));
    }

    [Fact]
    public async Task AppleIsAskedOnceAndOnlyForASongTheServicesLack()
    {
        using var services = WithKaikou();
        services.Netease.Add(new("Hello", "Singer", 120, "[00:01.00]Hello"));
        Assert.NotNull(await services.Look(new Track { Title = "Hello", Artist = "Singer", Duration = 120 }));
        Assert.NotNull(await services.Look(new Track { Title = "邂逅", Artist = "milet", Duration = 255 }));
        Assert.Null(await services.Look(new Track { Title = "Kaikou (Instrumental)", Artist = "milet", Duration = 255 }));
        Assert.Empty(services.AskedApple);
        for (int i = 0; i < 2; i++) Assert.Null(await services.Look(new Track { Title = "Unheard", Artist = "Nobody", Duration = 100 }));
        Assert.Equal(["search gb"], services.AskedApple);
    }

    /// Only a music player shows a song without a title match, so only for one is it worth asking a second time.
    [Fact]
    public async Task AnotherPlayersSongIsNotSearchedForTwice()
    {
        async Task<int> Searches(bool musicPlayer)
        {
            using var services = new Services();
            Assert.Null(await services.Provider.GetLyrics(new Track { Title = "Unheard", Artist = "Nobody", Duration = 100 }, ct: TestContext.Current.CancellationToken,
                search: new LyricsSearch(musicPlayer)));
            return services.NeteaseSearches;
        }
        Assert.True(await Searches(musicPlayer: false) < await Searches(musicPlayer: true));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, LyricsProvider.AppleCallsAMinute)]
    [InlineData(HttpStatusCode.Forbidden, 1)]
    public async Task AppleIsLeftAloneAfterAMinutesCallsOrARefusal(HttpStatusCode status, int calls)
    {
        using var services = new Services { AppleStatus = status };
        for (int i = 0; i < LyricsProvider.AppleCallsAMinute + 5; i++) Assert.Null(await services.Look(new Track { Title = $"Unheard {i}", Artist = "Nobody", Duration = 100 }));
        Assert.Equal(calls, services.AskedApple.Count);
    }
}
