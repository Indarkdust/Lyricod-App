namespace Lyricod.Core;

public enum SongState { Checking, Song, NotSong }

public static class SongRecognition
{
    public static SongState Classify(PlayerKind player, bool pinned, bool searching, bool hasLyrics) =>
        player != PlayerKind.Other || pinned || hasLyrics ? SongState.Song
        : searching ? SongState.Checking : SongState.NotSong;
}
