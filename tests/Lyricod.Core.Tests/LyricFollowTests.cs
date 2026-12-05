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

    [Fact]
    public void ACreditThatStartsNearerDoesNotTakeTheFirstLinesTranslation()
    {
        // QQ Music lists its credits up to the first line; NetEase has the line a little earlier, nearer the last credit.
        const string qrc = """
            [0,203]The (0,100)Story(100,103)
            [204,67]词：milet(204,67)
            [772,204]制作人：Evan Call(772,204)
            [977,1638]So (977,400)don't (1377,400)you (1777,400)worry(2177,438)
            [3673,3482]あなた(3673,1000)に(4673,500)
            """;
        var l = Merged(qrc, "[00:00.817]So don't you worry\n[00:03.525]あなたに", "[00:00.817]所以你不用担心\n[00:03.525]为了不让你知晓");
        Assert.Equal([null, null, null, "所以你不用担心", "为了不让你知晓"], l.Lines.Select(x => x.Translation));
    }

    /// <summary>NetEase's own words beside its own line-timed lyrics, translation and romaji.</summary>
    static Lyrics Netease(string yrc, string lrc, string translation, string? romanization = null) =>
        new RawLyrics { Source = "NetEase", Yrc = yrc, Lrc = lrc, Translation = translation, Romanization = romanization, Ref = LyricsRef.Netease(7) }.Parse()!;

    [Fact]
    public void ALineTimedLongBeforeItsLineTimedCopyKeepsItsTranslation()
    {
        // The words' line starts as the line before ends, two seconds before it is sung: past a second from its translation.
        const string yrc = "[13770,1380](13770,700,0)It's (14470,680,0)time\n[15150,4510](15150,2000,0)But (17150,2510,0)I\n[20810,6240](20810,3000,0)消(23810,3240,0)そ";
        var l = Netease(yrc, "[00:13.689]It's time\n[00:17.097]But I\n[00:20.884]消そ", "[00:13.689]是时候了\n[00:17.097]但我\n[00:20.884]消除", "[00:17.097]ba to ai\n[00:20.884]ke so");
        Assert.Equal(["是时候了", "但我", "消除"], l.Lines.Select(x => x.Translation));
        Assert.Equal([null, "ba to ai", "ke so"], l.Lines.Select(x => x.Pronunciation?.Text));
    }

    [Fact]
    public void LinesTimedALineEarlyTakeTheirOwnTranslations()
    {
        // Theirs is timed as each line ends: nearest the line after it, or no line.
        const string yrc = "[10000,2800](10000,2800,0)One\n[13000,2800](13000,2800,0)Two\n[16000,2800](16000,2800,0)Three";
        var l = Netease(yrc, "[00:12.60]One\n[00:15.70]Two\n[00:18.60]Three", "[00:12.60]一\n[00:15.70]二\n[00:18.60]三");
        Assert.Equal(["一", "二", "三"], l.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void ALineKnownByItsTextTakesNoOthersTranslation()
    {
        // Theirs has a line the words lack, just before one they share: it came first and was the line's translation.
        const string yrc = "[10000,2000](10000,2000,0)Hello\n[20000,2000](20000,2000,0)World";
        var l = Netease(yrc, "[00:09.80](echo)\n[00:10.00]Hello\n[00:20.00]World", "[00:09.80]回声\n[00:10.00]你好\n[00:20.00]世界");
        Assert.Equal(["你好", "世界"], l.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void ALineSungTwiceTakesItsTranslationsInTurn()
    {
        // Both of theirs start nearest the first: the second is the line about to be sung.
        const string yrc = "[10100,300](10100,300,0)Hey\n[10600,300](10600,300,0)Hey";
        var l = Netease(yrc, "[00:10.00]Hey\n[00:10.20]Hey", "[00:10.00]嘿\n[00:10.20]嘿呀");
        Assert.Equal(["嘿", "嘿呀"], l.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void ATranslationTimedApartFromItsLyricsGoesByTime()
    {
        // No entry at the times its lyrics have: the line known by its text still takes the nearest.
        const string yrc = "[10000,2000](10000,2000,0)Hello\n[20000,2000](20000,2000,0)World";
        var l = Netease(yrc, "[00:10.00]Hello\n[00:20.00]World", "[00:10.30]你好\n[00:20.30]世界");
        Assert.Equal(["你好", "世界"], l.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void ALineThatIsSeveralOfTheirsStillTakesOneByTime()
    {
        // The first part's translation is timed a little off its lyrics: it goes by time, the second by its text.
        const string yrc = "[10000,4000](10000,2000,0)Hello (12000,2000,0)world\n[20000,2000](20000,2000,0)Next";
        var l = Netease(yrc, "[00:10.00]Hello\n[00:12.00]world\n[00:20.00]Next", "[00:10.02]你好\n[00:12.00]世界\n[00:20.00]下一句");
        Assert.Equal(["你好 世界", "下一句"], l.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void ALineThatReadsTheSameButIsSungElsewhereIsNotTheirs()
    {
        // The same words, ten seconds on: another line, and the translation is not carried to it.
        const string yrc = "[10000,2000](10000,2000,0)Hello\n[30000,2000](30000,2000,0)World";
        var l = Netease(yrc, "[00:10.00]Hello\n[00:20.00]World", "[00:10.00]你好\n[00:20.00]世界");
        Assert.Equal(["你好", null], l.Lines.Select(x => x.Translation));
    }
}
