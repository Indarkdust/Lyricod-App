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

    // milet「Anytime Anywhere」: QQ Music's two lines, one line to NetEase.
    const string Anytime = """
        [182330,900]だ(182330,300)か(182630,300)ら(182930,300)
        [183240,4000]あなた(183240,800)と(184040,400)また(184440,800)巡り(185240,800)逢ったら(186040,1200)
        [211640,2900]その(211640,500)涙(212140,500)だって(212640,900)大丈夫(213540,1000)
        [214620,3000]きっと(214620,800)夜(215420,500)が(215920,300)明ける(216220,900)よ(217120,500)
        """;

    [Theory]
    [InlineData("(Anytime anywhere yah)")]
    [InlineData("（Anytime anywhere yah）")]
    public void LinesJoinThoughOnlyTheirsWritesTheBackingVocal(string vocal)
    {
        var l = Merged(Anytime, $"[03:01.97]だから\n[03:03.20]あなたとまた巡り逢ったら\n[03:31.33]その涙だって大丈夫、きっと夜が明けるよ {vocal}",
            "[03:01.97]所以\n[03:03.20]倘若还能再次相遇\n[03:31.33]即使现在泪流不止 长夜也终将会破晓");
        Assert.Equal(["だから", "あなたとまた巡り逢ったら", "その涙だって大丈夫 きっと夜が明けるよ"], l.Lines.Select(x => x.Text));
        Assert.Equal(["所以", "倘若还能再次相遇", "即使现在泪流不止 长夜也终将会破晓"], l.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void LinesJoinThoughTheTwoSpellAWordDifferently()
    {
        // 巡りあったら to one, 巡り逢ったら to the other: one letter of fifteen.
        var l = Merged(Anytime, "[03:01.97]だからあなたとまた巡りあったら\n[03:31.64]その涙だって大丈夫\n[03:34.62]きっと夜が明けるよ", "[03:01.97]所以 倘若还能 再次相遇\n[03:31.64]即使现在泪流不止\n[03:34.62]长夜也终将会破晓");
        Assert.Equal(["だから あなたとまた巡り逢ったら", "その涙だって大丈夫", "きっと夜が明けるよ"], l.Lines.Select(x => x.Text));
        Assert.Equal(["所以 倘若还能 再次相遇", "即使现在泪流不止", "长夜也终将会破晓"], l.Lines.Select(x => x.Translation));
    }

    [Theory]
    [InlineData("あいうえおかきくけこさ", 1)]
    [InlineData("あいうえおかきくけこ", 2)]
    public void OneLetterInTenApartIsTooFarToJoin(string theirs, int lines)
    {
        // Ours ends in another letter than theirs: one of eleven joins, one of ten does not.
        var ours = theirs[5..^1] + "ん";
        var l = Merged($"[1000,2000]あいうえお(1000,2000)\n[3000,2000]{ours}(3000,2000)", $"[00:01.00]{theirs}", "[00:01.00]译文");
        Assert.Equal(lines, l.Lines.Count);
    }

    [Fact]
    public void ALineThatAloneReadsAsMuchLikeTheirsTakesNoOther()
    {
        // One letter short of theirs alone, one letter off with the line after it: near enough, but no more alike.
        const string line = "いろはにほへとちりぬるをわかよたれそつねならむうゐのおくやまけ";
        var l = Merged($"[1000,2000]{line}(1000,2000)\n[3000,2000]次(3000,2000)", $"[00:01.00]{line}こ", "[00:01.00]译文");
        Assert.Equal(["译文", null], l.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void AShortLineBeforeTheirsIsNotPartOfIt()
    {
        // "So" starts nearest their second line and adds two letters to its twenty-three: the rest reads as theirs without it.
        const string qrc = "[160150,500]So(160150,500)\n[160800,2500]That's (160800,500)why (161300,400)I (161700,200)wanna (161900,400)call (162300,400)you (162700,300)my(163000,300)";
        var l = Merged(qrc, "[02:39.50]So\n[02:40.10]That's why I wanna call you my", "[02:39.50]所以\n[02:40.10]这就是为何想称呼你为");
        Assert.Equal([("So", "所以"), ("That's why I wanna call you my", "这就是为何想称呼你为")], l.Lines.Select(x => (x.Text, x.Translation)));
    }

    [Fact]
    public void AJoinedLineTakesTheTranslationWrittenForIt()
    {
        // The line before theirs has no line of ours and starts within a second: its translation came first and took the place.
        var exact = Merged("[268220,1500]昔みたいに(268220,1500)\n[270010,900]Miss (270010,400)you(270410,500)", "[04:27.70]なんだもん\n[04:28.70]昔みたいに　Miss you", "[04:27.70]什么嘛\n[04:28.70]一如既往地 Miss you");
        Assert.Equal(("昔みたいに Miss you", "一如既往地 Miss you"), (exact.Lines[0].Text, exact.Lines[0].Translation));
        var nearly = Merged("[132460,800]Let's (132460,300)get (132760,200)drink(132960,300)\n[133320,1000]You (133320,200)and (133520,200)me (133720,200)together(133920,400)",
            "[02:11.63]shots in sink\n[02:12.72]Let's get drunk you and me together", "[02:11.63]烈酒入喉\n[02:12.72]让我们醉饮你我相伴");
        Assert.Equal(("Let's get drink You and me together", "让我们醉饮你我相伴"), (nearly.Lines[0].Text, nearly.Lines[0].Translation));
    }

    [Fact]
    public void ABackingVocalSungAsItsOwnLineJoinsWithItsLine()
    {
        // Theirs writes it in brackets at the line's end; all three are the line, read nearly alike.
        const string qrc = """
            [125410,2000]Que (125410,300)si (125710,300)esto (126010,300)es (126310,300)para (126610,300)siempre(126910,500)
            [127500,1200]No (127500,400)sabemos(127900,800)
            [128800,1500]No-no-no-no-no(128800,1500)
            """;
        var l = Merged(qrc, "[02:05.09]Que si esto es para siempre, no sabemos (No, no, no, no)", "[02:05.09]这是永恒吗？我们不知道(不知道啊)");
        Assert.Equal("Que si esto es para siempre No sabemos No-no-no-no-no", Assert.Single(l.Lines).Text);
    }

    [Fact]
    public void ALineOfOursIsNotSeveralOfTheirsForItsBrackets()
    {
        // Without the brackets the first line would read as both of theirs, and take the second line's translation.
        const string qrc = "[4070,4000]Yeah (4070,500)haha (4570,500)(정이 (5070,500)없다)(5570,500)모여!(7500,500)\n[9260,700](죽이는 (9260,300)노래)(9560,400)";
        var l = Merged(qrc, "[00:03.73]Yeah haha (정이 없다)\n[00:08.33]모여! (죽이는 노래)", "[00:03.73]没错 哈哈 (没有人情味)\n[00:08.33]相聚于此 (绝妙的歌曲)");
        Assert.Equal(["没错 哈哈 (没有人情味)", "相聚于此 (绝妙的歌曲)"], l.Lines.Select(x => x.Translation));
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
    public void ALineWhoseLineTimedCopyStartsOverASecondEarlyKeepsItsTranslation()
    {
        // milet「The Love We've Made」: NetEase's line-timed lyrics start the line 1.25 s before its words do.
        const string yrc = "[69280,5500](69280,5500,0)Let me hold you\n[76210,4000](76210,4000,0)This is the love that we've made\n[81730,3000](81730,3000,0)Stay";
        var l = Netease(yrc, "[01:08.69]Let me hold you\n[01:14.96]This is the love that we've made\n[01:20.90]Stay", "[01:08.69]让我抱紧你\n[01:14.96]是我和你的爱\n[01:20.90]留下");
        Assert.Equal(["让我抱紧你", "是我和你的爱", "留下"], l.Lines.Select(x => x.Translation));
    }

    [Fact]
    public void LinesSungAgainWhoseCopiesStartEarlyTakeTheirOwnTranslations()
    {
        // Each of theirs starts 1.8 s early, inside the line before: the first is still the first line's.
        const string yrc = "[10000,6000](10000,6000,0)Work\n[16000,6000](16000,6000,0)Work\n[22000,6000](22000,6000,0)Work";
        var l = Netease(yrc, "[00:08.20]Work\n[00:14.20]Work\n[00:20.20]Work", "[00:08.20]甲\n[00:14.20]乙\n[00:20.20]丙");
        Assert.Equal(["甲", "乙", "丙"], l.Lines.Select(x => x.Translation));
    }

    [Theory]
    [InlineData("[00:08.10]", "世界")]
    [InlineData("[00:07.90]", null)]
    public void ACopyOverTwoSecondsAheadIsNotTheLines(string at, string? expected)
    {
        const string yrc = "[4000,2000](4000,2000,0)Hello\n[10000,2000](10000,2000,0)World";
        var l = Netease(yrc, $"[00:04.00]Hello\n{at}World", $"[00:04.00]你好\n{at}世界");
        Assert.Equal(["你好", expected], l.Lines.Select(x => x.Translation));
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
