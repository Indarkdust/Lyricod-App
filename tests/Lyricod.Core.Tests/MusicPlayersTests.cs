namespace Lyricod.Core.Tests;

public class MusicPlayersTests
{
    [Theory]
    [InlineData("cloudmusic.exe")]
    [InlineData("QQMusic.exe")]
    [InlineData("SPOTIFY.EXE")]
    [InlineData(@"C:\Program Files\MusicBee\MusicBee.exe")]
    [InlineData("AppleInc.AppleMusicWin_nzyj5cx40ttqa!App")]
    [InlineData("microsoft.zunemusic_8wekyb3d8bbwe!Microsoft.ZuneMusic")]
    [InlineData("Amazon Music.exe")]
    [InlineData("cn.toside.music.desktop")]
    [InlineData("top.izuna.foliamajor")]
    public void RecognizesMusicPlayers(string appId) => Assert.True(MusicPlayers.IsMusicPlayer(appId));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("MSEdge")]
    [InlineData("308046B0AF4A39CB")]
    [InlineData("firefox.exe")]
    [InlineData("Microsoft.ZuneVideo_8wekyb3d8bbwe!App")]
    [InlineData("NotSpotify.exe")]
    [InlineData("Spotify.exe.backup")]
    [InlineData("AppleInc.AppleMusicWinFake_123!App")]
    [InlineData(@"C:\Spotify.exe\video.exe")]
    [InlineData("cn.toside.music.desktop.other")]
    public void EverythingElseNeedsEvidence(string? appId) => Assert.False(MusicPlayers.IsMusicPlayer(appId));

    const string MediaPlayer = "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic";

    [Theory]
    [InlineData("MusicPlayer2.exe", "auto", false, false, PlayerKind.Other)]
    [InlineData("MusicPlayer2.exe", "MusicPlayer2.exe", false, false, PlayerKind.Followed)]
    [InlineData("MusicPlayer2.exe", "fooyin.exe", false, false, PlayerKind.Other)] // the one followed isn't open
    [InlineData("MSEdge", "MSEdge", true, false, PlayerKind.Other)]
    [InlineData("mpv.exe", "mpv.exe", false, true, PlayerKind.Other)]
    [InlineData(MediaPlayer, "auto", false, false, PlayerKind.Music)]
    [InlineData(MediaPlayer, MediaPlayer, false, false, PlayerKind.Music)]
    [InlineData(MediaPlayer, MediaPlayer, false, true, PlayerKind.Other)]
    [InlineData(null, "auto", false, false, PlayerKind.Other)]
    [InlineData("", "", false, false, PlayerKind.Other)]
    public void TheFollowedAppPlaysSongsAndAVideoNeedsEvidence(string? appId, string choice, bool browser, bool video, PlayerKind kind) =>
        Assert.Equal(kind, MusicPlayers.Kind(appId, choice, browser, video));
}

public class LyricsSearchTests
{
    [Theory]
    [InlineData("Hello", "Singer", 0, 120, 6, true)]
    [InlineData("Hello", "", 120, 120.5, 5.5, true)]
    [InlineData("Hello", "", 120, 122, 4.5, false)]
    [InlineData("Hello", "", 0, 120, 3, false)]
    [InlineData("Singer - Hello (Official Video)", "Singer", 120, 120, 8.5, true)]
    [InlineData("Singer - Hello (Official Video)", "Singer", 0, 120, 6, true)]
    [InlineData("Minecraft but every minute the world changes", "Gamer", 600, 120, -10, false)]
    [InlineData("Hello", "My daily vlog", 600, 120, -4, false)]
    [InlineData("Hello", "Singer", 2400, 120, 2, false)]
    [InlineData("Unrelated title", "Singer", 120, 120, 5.5, false)]
    public void CalibratesAgainstTheMatcher(string title, string artist, double playingLength, double length, double score, bool accepted)
    {
        var search = new LyricsSearch(false);
        var track = search.Prepare(new Track { Title = title, Artist = artist, Duration = playingLength });
        var actual = TrackMatcher.Score(["Hello"], ["Singer"], length, track);
        Assert.Equal(score, actual);
        Assert.Equal(accepted, search.Accepts(actual, TrackMatcher.TitleMatches(["Hello"], track)));
    }

    [Fact]
    public void PrefixNeedsTheArtistsNameAndDoesNotChangeMusicPlayers()
    {
        var song = new Track { Title = "Singer - Hello (Official Video)", Artist = "Singer" };
        Assert.Same(song, new LyricsSearch(true).Prepare(song));
        Assert.Equal("Hello (Official Video)", new LyricsSearch(false).Prepare(song).Title);
        var vlog = song with { Artist = "Someone else" };
        Assert.Same(vlog, new LyricsSearch(false).Prepare(vlog));
    }

    [Fact]
    public void VersionPenaltiesStillApply()
    {
        var song = new Track { Title = "Hello", Artist = "Singer", Duration = 120 };
        var score = TrackMatcher.Score(["Hello (instrumental)"], ["Singer"], 120, song);
        Assert.True(score < LyricsSearch.ConfidentScore);
        Assert.False(new LyricsSearch(false).Accepts(score, true));
    }

    [Theory]
    [InlineData("cloudmusic.exe", true)]
    [InlineData("CloudMusic.EXE", true)]
    [InlineData(@"C:\Program Files\NetEase\CloudMusic\cloudmusic.exe", true)]
    [InlineData("QQMusic.exe", false)]
    [InlineData(null, false)]
    public void KnowsNetease(string? appId, bool netease) => Assert.Equal(netease, MusicPlayers.IsNetease(appId));
}
