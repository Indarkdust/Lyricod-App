namespace Lyricod.Core;

/// <summary>
/// How far an app is taken to play songs before any lyrics say so. <see cref="Music"/>: known to, and its lyrics
/// needn't match closely. <see cref="Followed"/>: the user follows it, so it plays songs, but which ones still has
/// to be sure. <see cref="Other"/>: only what confident lyrics are found for is a song.
/// </summary>
public enum PlayerKind { Other, Followed, Music }

/// <summary>Players whose media sessions are normally songs.</summary>
public static class MusicPlayers
{
    static readonly string[] Executables =
    [
        "cloudmusic.exe", "QQMusic.exe", "Spotify.exe", "AppleMusic.exe", "wmplayer.exe",
        "KuGou.exe", "Kuwo.exe", "KwMusic.exe", "foobar2000.exe", "MusicBee.exe", "AIMP.exe",
        "TIDAL.exe", "Amazon Music.exe", "Deezer.exe", "lx-music-desktop.exe", "LX Music.exe",
        "YesPlayMusic.exe", "Cider.exe",
    ];

    // Players that give Windows a name of their own instead of their file's (LX Music as installed, Folia).
    static readonly string[] AppIds = ["cn.toside.music.desktop", "top.izuna.foliamajor"];

    static readonly string[] PackagePrefixes =
    [
        "AppleInc.AppleMusicWin_", "Microsoft.ZuneMusic_", "SpotifyAB.SpotifyMusic_",
        "AmazonMobileLLC.AmazonMusic_", "Deezer.62021768415AF_",
    ];

    /// <summary>NetEase Cloud Music, which only reports its position with a plugin (InfLink-rs).</summary>
    public static bool IsNetease(string? appId) =>
        !string.IsNullOrWhiteSpace(appId) && appId.Replace('\\', '/').Split('/')[^1].Equals("cloudmusic.exe", StringComparison.OrdinalIgnoreCase);

    /// <summary>The player's own lyric source: NetEase Cloud Music's or QQ Music's, else null.</summary>
    public static LyricsSource? OwnSource(string? appId) =>
        IsNetease(appId) ? LyricsSource.Netease
        : !string.IsNullOrWhiteSpace(appId) && appId.Replace('\\', '/').Split('/')[^1].Equals("QQMusic.exe", StringComparison.OrdinalIgnoreCase) ? LyricsSource.Qq
        : null;

    /// <param name="choice">The app id chosen under Follow, or "auto".</param>
    /// <param name="video">The app says it plays a video. Only that tells anything: browsers, and apps made with
    /// one, say "music" whatever they play.</param>
    public static PlayerKind Kind(string? appId, string choice, bool browser, bool video) =>
        video ? PlayerKind.Other
        : IsMusicPlayer(appId) ? PlayerKind.Music
        : !browser && !string.IsNullOrEmpty(appId) && appId == choice ? PlayerKind.Followed
        : PlayerKind.Other;

    public static bool IsMusicPlayer(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return false;
        if (AppIds.Contains(appId, StringComparer.OrdinalIgnoreCase) || PackagePrefixes.Any(prefix => appId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))) return true;
        // Windows paths also work when Core runs on another OS.
        var name = appId.Replace('\\', '/').Split('/')[^1];
        return Executables.Contains(name, StringComparer.OrdinalIgnoreCase);
    }
}
