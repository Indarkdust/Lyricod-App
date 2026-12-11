namespace Lyricod.Core;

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

    public static bool IsMusicPlayer(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return false;
        if (AppIds.Contains(appId, StringComparer.OrdinalIgnoreCase) || PackagePrefixes.Any(prefix => appId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))) return true;
        // Windows paths also work when Core runs on another OS.
        var name = appId.Replace('\\', '/').Split('/')[^1];
        return Executables.Contains(name, StringComparer.OrdinalIgnoreCase);
    }
}
