using System.Text.Json;
using Lyricod.Core;

namespace Lyricod.Core.Tests;

/// <summary>Word-timed lines set in the lines their translation was written for (<c>LyricParser.FollowLines</c>).</summary>
public class LyricFollowTests
{
    /// <summary>QQ Music's words under NetEase's translation, as saved once merged.</summary>
    static Lyrics Merged(string qrc, string lrc, string translation, string? romanization = null) => new RawLyrics
    {
        Source = "QQ Music + NetEase", Qrc = qrc, Translation = translation, Romanization = romanization,
        Ref = new LyricsRef(LyricsSource.Qq, "mid", 1), TranslationRef = LyricsRef.Netease(7), TranslationLrc = lrc,
    }.Parse()!;

    // ヨルシカ「パレード」: QQ Music ends a line where NetEase goes on.
    const string Parade = """
        [25940,3000]心(25940,300)が(26240,300)ある(26540,300)と(26840,300)する(27140,300)なら(27440,300)
        [29100,3000]君(29100,300)は(29400,300)そこ(29700,300)なん(30000,300)だろう(30300,300)から(30600,300)
        [33000,2000]次(33000,500)の(33500,500)行(34000,500)
        """;

    [Fact]
    public void LinesThatTogetherAreOneOfTheTranslationsBecomeOne()
    {
        var l = Merged(Parade, "[00:25.94]心があるとするなら君はそこなんだろうから\n[00:33.10]次の行", "[00:25.94]如果那里存在心脏的话 你一定在其中吧\n[00:33.10]下一行");
        Assert.Equal(["心があるとするなら 君はそこなんだろうから", "次の行"], l.Lines.Select(x => x.Text));
        Assert.Equal(["如果那里存在心脏的话 你一定在其中吧", "下一行"], l.Lines.Select(x => x.Translation));
        Assert.Equal([0, 1], l.Lines.Select(x => x.Id));
        var line = l.Lines[0];
        Assert.Equal((25.94, 32.1), (line.Start, Math.Round(line.End, 9)));
        // Every word keeps its own time; a space ends the line that was.
        Assert.Equal(12, line.Words!.Count);
        Assert.Equal("なら ", line.Words[5].Text);
        Assert.Equal(29.1, line.Words[6].Start, 9);
        Assert.Equal(line.Text, string.Concat(line.Words.Select(w => w.Text)));
    }

    [Fact]
    public void LinesThatReadDifferentlyStay()
    {
        // Another transcription of the line: not theirs to join.
        var l = Merged(Parade, "[00:25.94]心があるとするなら君はそこにいるんだろう\n[00:33.10]次の行", "[00:25.94]译文\n[00:33.10]下一行");
        Assert.Equal(3, l.Lines.Count);
        Assert.Equal(["译文", null, "下一行"], l.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void ALineSungOverTheOneBeforeStays()
    {
        // The second line starts before the first's last word: joined, the words would be out of order.
        const string qrc = "[1000,3000]あ(1000,500)い(3000,500)\n[2000,1000]う(2000,500)";
        var l = Merged(qrc, "[00:01.00]あいう", "[00:01.00]译文");
        Assert.Equal(["あい", "う"], l.Lines.Select(x => x.Text));
    }

    [Fact]
    public void AShortLineSungAgainStaysItsOwnLine()
    {
        // One platform writes the word once where the other writes it twice: the line after reads like the rest of this one, and is its own.
        var twice = Merged("[60000,1500]Baby (60000,700)baby(60700,700)\n[62200,1500]Baby (62200,700)baby(62900,700)", "[01:00.00]Baby\n[01:01.95]Baby", "[01:00.00]宝贝\n[01:01.95]宝贝啊");
        Assert.Equal(["宝贝", "宝贝啊"], twice.Lines.Select(x => x.Translation));
        var once = Merged("[60000,1000]Oh(60000,1000)\n[75000,1000]Oh(75000,1000)", "[01:00.00]Oh oh\n[01:15.00]Oh", "[01:00.00]哦\n[01:15.00]哦啊");
        Assert.Equal([("Oh", "哦"), ("Oh", "哦啊")], once.Lines.Select(x => (x.Text, x.Translation)));
    }

    [Theory]
    [InlineData("", "你永远不会知道 知道")]
    [InlineData("噢", "你永远不会知道 知道 噢")]
    public void ALineThatIsSeveralOfTheTranslationsTakesEachOnesTranslation(string ooh, string expected)
    {
        const string qrc = """
            [147000,1890]You (147000,300)never (147300,300)know (147600,300)know (147900,300)ooh(148600,290)
            [149550,1500]내 (149550,300)좋은(149850,300)
            """;
        var l = Merged(qrc, "[02:27.09]You never know know\n[02:28.86]ooh\n[02:29.01]내 좋은", $"[02:27.09]你永远不会知道 知道\n[02:28.86]{ooh}\n[02:29.01]只看到我好的一面就行");
        // The next line's translation, though nearer "ooh" than its own line's start, stays the next line's.
        Assert.Equal([expected, "只看到我好的一面就行"], l.Lines.Select(x => x.Translation));
        Assert.Equal(["You never know know ooh", "내 좋은"], l.Lines.Select(x => x.Text));
    }

    [Theory]
    [InlineData("♪")]
    [InlineData("Guitar: Bob")]
    public void ALineWithoutLettersAfterItTakesNoneOfItsTranslations(string after)
    {
        var qrc = $"[147000,1890]You (147000,300)never (147300,300)know (147600,300)ooh(148600,290)\n[149200,500]{after}(149200,500)";
        var l = Merged(qrc, "[02:27.09]You never know\n[02:28.86]ooh", "[02:27.09]你永远不会知道\n[02:28.86]噢");
        Assert.Equal(["你永远不会知道 噢", null], l.Lines.Select(x => x.Translation));
    }

    const string Dream = """
        [1000,2000]夢(1000,500)に(1500,500)
        [3000,2000]Oh (3000,500)yeah(3500,500)
        [5000,2000]咲(5000,500)く(5500,500)
        [9000,1000]次(9000,1000)
        """;
    const string DreamLrc = "[00:01.00]夢に Oh yeah 咲く\n[00:09.00]次";
    const string DreamTranslation = "[00:01.00]在梦里绽放\n[00:09.00]下一个";

    [Fact]
    public void QqRomajiOfTheJoinedLinesMakesUpTheLines()
    {
        const string romaji = "[1000,2000]yu (1000,200)me (1200,300)ni (1500,500)\n[5000,2000]sa (5000,500)ku (5500,500)\n[9000,1000]tsu (9000,500)gi (9500,500)";
        var l = Merged(Dream, DreamLrc, DreamTranslation, romaji);
        Assert.Equal(["夢に Oh yeah 咲く", "次"], l.Lines.Select(x => x.Text));
        // "Oh yeah" has none and needs none.
        var p = l.Lines[0].Pronunciation!;
        Assert.Equal("yu me ni sa ku", p.Text);
        Assert.Equal(["yu", " me", " ni", " sa", " ku"], p.Words!.Select(w => w.Text));
        Assert.Equal([1.0, 1.2, 1.5, 5.0, 5.5], p.Words!.Select(w => w.Start));
        Assert.Equal("tsu gi", l.Lines[1].Pronunciation?.Text);
    }

    [Fact]
    public void HalfAJoinedLinesRomajiIsNotShown()
    {
        var l = Merged(Dream, DreamLrc, DreamTranslation, "[1000,2000]yu (1000,200)me (1200,300)ni (1500,500)\n[9000,1000]tsu (9000,500)gi (9500,500)");
        Assert.Null(l.Lines[0].Pronunciation);
        Assert.Equal("tsu gi", l.Lines[1].Pronunciation?.Text);
    }

    [Fact]
    public void NeteaseRomajiStandsUnderTheLineItWasWrittenFor()
    {
        // Borrowed with the translation: one entry for the whole of NetEase's line.
        var l = Merged(Dream, DreamLrc, DreamTranslation, "[00:01.00]yu me ni Oh yeah sa ku\n[00:09.00]tsu gi");
        Assert.Equal(["yu me ni Oh yeah sa ku", "tsu gi"], l.Lines.Select(x => x.Pronunciation?.Text));
    }

    [Theory]
    [InlineData("[00:01.00]yu me ni\n[00:05.00]sa ku", "yu me ni sa ku")]
    [InlineData("[00:01.00]yu me ni", null)]
    public void NeteaseWordsUnderQqLinesKeepTheirOwnRomaji(string romaji, string? expected)
    {
        // NetEase's romaji goes by NetEase's lines, here the ones joined.
        var l = new RawLyrics
        {
            Source = "NetEase + QQ Music", Yrc = "[1000,2000](1000,500,0)夢(1500,500,0)に\n[5000,2000](5000,500,0)咲(5500,500,0)く",
            Lrc = "[00:01.00]夢に\n[00:05.00]咲く", Romanization = romaji, Ref = LyricsRef.Netease(7),
            Translation = "[00:01.20]在梦里绽放", TranslationRef = new LyricsRef(LyricsSource.Qq, "mid"), TranslationLrc = "[00:01.20]夢に 咲く",
        }.Parse()!;
        Assert.Equal("夢に 咲く", Assert.Single(l.Lines).Text);
        Assert.Equal("在梦里绽放", l.Lines[0].Translation);
        Assert.Equal(expected, l.Lines[0].Pronunciation?.Text);
    }

    [Fact]
    public void APlatformsOwnWordsFollowItsOwnLines()
    {
        var l = new RawLyrics
        {
            Source = "NetEase", Yrc = "[1000,2000](1000,500,0)夢(1500,500,0)に\n[5000,2000](5000,500,0)咲(5500,500,0)く",
            Lrc = "[00:01.00]夢に咲く", Translation = "[00:01.00]在梦里绽放", Romanization = "[00:01.00]yu me ni sa ku", Ref = LyricsRef.Netease(7),
        }.Parse()!;
        var line = Assert.Single(l.Lines);
        Assert.Equal(("夢に 咲く", "在梦里绽放", "yu me ni sa ku"), (line.Text, line.Translation, line.Pronunciation?.Text));
        // Without a translation there is nothing to follow them for.
        foreach (var none in new[] { null, "" })
        {
            var plain = new RawLyrics { Source = "NetEase", Yrc = "[1000,2000](1000,500,0)夢(1500,500,0)に\n[5000,2000](5000,500,0)咲(5500,500,0)く", Lrc = "[00:01.00]夢に咲く", Translation = none }.Parse()!;
            Assert.Equal(2, plain.Lines.Count);
        }
    }

    [Fact]
    public void TheMergeKeepsTheLinesItsTranslationWasWrittenFor()
    {
        var words = new RawLyrics { Source = "QQ Music", Qrc = Parade, Ref = new LyricsRef(LyricsSource.Qq, "mid", 1) };
        var first = new RawLyrics
        {
            Source = "NetEase", Lrc = "[00:25.94]心があるとするなら君はそこなんだろうから\n[00:33.10]次の行",
            Translation = "[00:25.94]如果那里存在心脏的话 你一定在其中吧\n[00:33.10]下一行", Ref = LyricsRef.Netease(7),
        };
        var merged = LyricsProvider.WithTranslation(words, first)!;
        Assert.Equal(first.Lrc, merged.TranslationLrc);
        // Saved and read again, the lines are joined as they were.
        var saved = JsonSerializer.Deserialize<RawLyrics>(JsonSerializer.Serialize(merged))!;
        Assert.Equal(["如果那里存在心脏的话 你一定在其中吧", "下一行"], saved.Parse()!.Lines.Select(x => x.Translation));
        // Saved by a version before: as that version showed it.
        saved.TranslationLrc = null;
        Assert.Equal(["如果那里存在心脏的话 你一定在其中吧", null, "下一行"], saved.Parse()!.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void TheMergeCountsEachTranslationALineTakes()
    {
        // The translation's platform divides every line in two: each word-timed line holds both halves' translations, none is lost.
        var words = new RawLyrics
        {
            Source = "QQ Music", Ref = new LyricsRef(LyricsSource.Qq, "mid", 1),
            Qrc = "[1000,4000]夢(1000,500)に (1500,500)咲(3000,500)く(3500,500)\n[6000,4000]花(6000,500)が (6500,500)散(8000,500)る(8500,500)",
        };
        var first = new RawLyrics
        {
            Source = "NetEase", Lrc = "[00:01.00]夢に\n[00:03.00]咲く\n[00:06.00]花が\n[00:08.00]散る",
            Translation = "[00:01.00]在梦里\n[00:03.00]绽放\n[00:06.00]花儿\n[00:08.00]凋零", Ref = LyricsRef.Netease(7),
        };
        var merged = LyricsProvider.WithTranslation(words, first)!;
        Assert.Equal("QQ Music + NetEase", merged.Source);
        Assert.Equal(["在梦里 绽放", "花儿 凋零"], merged.Parse()!.Lines.Select(x => x.Translation));
    }
}
