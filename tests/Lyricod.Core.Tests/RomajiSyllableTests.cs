using Lyricod.Core.Romanization;

namespace Lyricod.Core.Tests;

/// A source's romaji that came without timing, sung with the line's words (Romanizer.Syllables.cs).
/// No reader: the syllables are found in the line by their spelling.
public class RomajiSyllableTests
{
    /// The romaji's syllables as "text:start-end", for a line timed a character a second from 1 s.
    static string? Sung(string text, string romaji, bool timed = true)
    {
        var line = RomajiByWordTests.ByCharacter(text, new(romaji));
        var lyrics = new Lyrics([timed ? line : line with { Words = null }], "test");
        new Romanizer().Fill(lyrics);
        var p = lyrics.Lines[0].Pronunciation!;
        Assert.Equal(romaji, p.Text);
        Assert.Equal(PronunciationOrigin.Source, p.Origin);
        if (p.Words is not { } words) return null;
        Assert.Equal(romaji, string.Concat(words.Select(w => w.Text)));
        return string.Join('|', words.Select(w => FormattableString.Invariant($"{w.Text}:{w.Start:0.##}-{w.End:0.##}")));
    }

    [Fact]
    public void KanaAreFoundBySpellingAndKanjiTakeWhatsBetween() =>
        // 君 is "ki mi", whatever it reads: the kana after it say where it ends. は is written as said.
        Assert.Equal("ki:1-1.5| mi:1.5-2| no:2-3| na:3-4| wa:4-5", Sung("君の名は", "ki mi no na wa"));

    [Fact]
    public void KanjiTogetherShareTheirSyllablesEvenly() =>
        // Nothing says 東 is "to u" and 京 "kyo u": four syllables over two characters.
        Assert.Equal("to:1-1.5| u:1.5-2| kyo:2-2.5| u:2.5-3| e:3-4", Sung("東京へ", "to u kyo u e"));

    [Fact]
    public void ASmallTsuAndALongMarkGoWithWhatTheyreSaidWith()
    {
        Assert.Equal("ma:1-2| tte:2-4| koo:4-6| hii:6-8", Sung("待ってコーヒー", "ma tte koo hii"));
        // Between kanji and after one, they're part of the run.
        Assert.Equal("ma:1-2.5| ssu:2.5-4| gu:4-5", Sung("真っ直ぐ", "ma ssu gu"));
        Assert.Equal("to:1-1.75| u:1.75-2.5| kyo:2.5-3.25| uu!:3.25-4", Sung("東京ー！", "to u kyo uu!"));
    }

    [Fact]
    public void MarksStayWithTheSyllableBeforeThem() =>
        Assert.Equal("a:1-2| su:2-3| ka:3-4| ra,:4-5| mu:6-7| ko:7-8| u:8-9| ma:9-10| de:10-11", Sung("明日から、向こうまで", "a su ka ra, mu ko u ma de"));

    [Fact]
    public void SyllablesWrittenTogetherOrApartAreStillFound()
    {
        // ん before a vowel is written onto it; a mark with no space sets syllables apart.
        Assert.Equal("ta:1-2| ku:2-3| sa:3-4| n':4-5|a:5-6| tta:6-8", Sung("たくさんあった", "ta ku sa n'a tta"));
        Assert.Equal("a:1-2| i、:2-3|u:4-5| ta:5-6", Sung("あい、うた", "a i、u ta"));
        // A small kana as a syllable of its own, or with the kana before it.
        Assert.Equal("u:1-2| e:2-3| i:3-4", Sung("ウェイ", "u e i"));
        Assert.Equal("we:1-3| i:3-4", Sung("ウェイ", "we i"));
        Assert.Equal("gi:1-2| yu:2-3| tto:3-5", Sung("ぎゅっと", "gi yu tto"));
    }

    [Fact]
    public void LatinWordsAreThemselves()
    {
        Assert.Equal("ta:1-2| da:2-3| space:3-8", Sung("ただspace", "ta da space"));
        Assert.Equal("I:1-2| want:3-7| you:8-11| o:11-11.5| mo:11.5-12| i:12-13", Sung("I want you想い", "I want you o mo i"));
        Assert.Equal("ma:1-1.5| i:1.5-2| ni:2-2.5| chi:2.5-3| in:4-6| yu:7-7.5| me:7.5-8| no:8-9| na:9-9.5| ka:9.5-10", Sung("毎日 in 夢の中", "ma i ni chi in yu me no na ka"));
        Assert.Equal("Don':1-4|t:5-6| na:7-8| ku:8-9", Sung("Don't 泣く", "Don't na ku"));
        // Written onto the syllable after it: the two are sung as one.
        Assert.Equal("BANku:1-5| ru:5-6", Sung("BAN狂る", "BANku ru"));
        // A word the romaji leaves out isn't found in its neighbours' letters.
        Assert.Null(Sung("毎日 in 夢の中", "ma i ni chi yu me no na ka"));
    }

    [Fact]
    public void ANumberIsItselfOrReadOut()
    {
        Assert.Equal("ju:1-1.67| n:1.67-2.33| do:2.33-3| 100:3-6| ko:7-7.5| wa:7.5-8| i:8-9", Sung("純度100　怖い", "ju n do 100 ko wa i"));
        // Read out, it's read with the kanji after it.
        Assert.Equal("fu:1-1.67| ta:1.67-2.33| ri:2.33-3| de:3-4", Sung("2人で", "fu ta ri de"));
    }

    [Fact]
    public void WhatsInBracketsIsLeftOut()
    {
        // A backing voice, and a kanji's reading written after it: NetEase's romaji has neither.
        Assert.Equal("i:1-2| ka:2-3| na:3-4| i:4-5", Sung("行かない（ずっと）", "i ka na i"));
        Assert.Equal("to:1-2| ki:2-3| wo:7-8", Sung("時代(とき)を", "to ki wo"));
        Assert.Equal("su:1-1.5| su:1.5-2| me:6-7", Sung("進(すす)め", "su su me"));
        // A reading that would fit as said too, the kanji before it short: it's the kanji's all the same.
        Assert.Equal("na:1-1.5| ni:1.5-2| ni:6-7| ka:7-7.5| n:7.5-8| do:8-8.5| u:8.5-9| shi:15-16| te:16-17", Sung("何（なに）に感動（かんどう）して", "na ni ni ka n do u shi te"));
        Assert.Equal("ta:1-1.5| so:1.5-2| ga:2-2.5| re:2.5-3| ga:3-4| so:4-5| ra:5-6| ni:10-11", Sung("黄昏が空間(そら)に", "ta so ga re ga so ra ni"));
        // Romaji that writes it out isn't taken for the line's.
        Assert.Null(Sung("行かない（ずっと）", "i ka na i (zu tto)"));
    }

    [Fact]
    public void WhereMoreThanOneWayFitsKanjiStayNearTwoSyllablesEach()
    {
        // 物 "mo no", の, 音 "o to", rather than 物 "mo", の, 音 "no o to".
        Assert.Equal("mo:1-1.5| no:1.5-2| no:2-3| o:3-3.5| to:3.5-4", Sung("物の音", "mo no no o to"));
        // は is "wa" or "ha": the kanji either side settle which.
        Assert.Equal("ki:1-1.5| mi:1.5-2| wa:2-3| ha:3-3.5| shi:3.5-4| ru:4-5", Sung("君は走る", "ki mi wa ha shi ru"));
        // を is only ever "wo", whatever that makes the kanji: 顔 "ka o" and 見合 "mi a".
        Assert.Equal("ka:1-1.5| o:1.5-2| wo:2-3| mi:3-4| a:4-5| tte:5-7", Sung("顔を見合って", "ka o wo mi a tte"));
        Assert.Equal("ki:1-1.5| mi:1.5-2| wo:2-3| o:3-3.5| mo:3.5-4| u:4-5", Sung("君を想う", "ki mi wo o mo u"));
        // A kana is a whole syllable: に isn't the end of one and the start of the next.
        Assert.Equal("ze:1-1.5| n:1.5-2| i:2-2.5| n:2.5-3| ni:3-4| to:4-4.5| do:4.5-5| ku:5-6", Sung("全員に届く", "ze n i n ni to do ku"));
        Assert.Null(Sung("全員に届く", "ze n i n to do ku"));
    }

    [Fact]
    public void ASyllableStaysOnOneSideOfASpace()
    {
        Assert.Equal("za:1-1.5| n:1.5-2| ne:2-2.5| n:2.5-3| te:4-4.67| ma:4.67-5.33| e:5.33-6| ja:6-8", Sung("残念 手前じゃ", "za n ne n te ma e ja"));
        Assert.Equal("mi:1-1.67| ra:1.67-2.33| i:2.33-3| ko:4-4.5| wa:4.5-5| re:5-6", Sung("未来　壊れ", "mi ra i ko wa re"));
    }

    [Fact]
    public void AMarkInTheRomajiIsTheLinesMark() =>
        // 今日 is "kyo u" and 昨日 "ki no u": without the mark, three syllables each would be as likely.
        Assert.Equal("kyo:1-2| u、:2-3| ki:4-4.67| no:4.67-5.33| u:5.33-6| yo:6-7", Sung("今日、昨日よ", "kyo u、 ki no u yo"));

    [Fact]
    public void RomajiThatIsntTheLinesStaysAsItCame()
    {
        // Another line's romaji, a syllable missing, a different last word.
        Assert.Null(Sung("あなたがくれた", "o mo i mo su be te"));
        Assert.Null(Sung("役に立たない", "ya ku ni ta na i"));
        Assert.Null(Sung("ときめくもの", "to ki me ku ho do"));
        // A line that isn't timed by word has nothing to sing it with.
        Assert.Null(Sung("君の名は", "ki mi no na wa", timed: false));
    }

    [Fact]
    public void RomajiAlreadyTimedKeepsItsOwnTiming()
    {
        var syllables = new List<LyricWord> { new(1.2, 0.3, "ki"), new(1.6, 0.2, " mi"), new(2.4, 0.5, " no") };
        var lyrics = new Lyrics([RomajiByWordTests.ByCharacter("君の", new("ki mi no") { Words = syllables })], "test");
        new Romanizer().Fill(lyrics);
        Assert.Same(syllables, lyrics.Lines[0].Pronunciation!.Words);
    }

    [Fact]
    public void ByWordRomajiThatCantBeTimedFromOursIsTimedFromItsSyllables()
    {
        // The reader gives から another way than the line has it, so its place in the line isn't known:
        // the words are still sung, from the first of their syllables to the last.
        var reader = new FakeReader(("明日", "あした"), ("カラ", "から"), ("向こう", "むこう"), ("まで", "まで"));
        var lyrics = new Lyrics([RomajiByWordTests.ByCharacter("明日から向こうまで", new("a su ka ra mu ko u ma de"))], "test");
        new Romanizer(reader) { GroupJapaneseByWord = true }.Fill(lyrics);
        var p = lyrics.Lines[0].Pronunciation!;
        Assert.Equal("asu kara mukou made", p.Text);
        Assert.Equal([new LyricWord(1, 2, "asu"), new LyricWord(3, 2, " kara"), new LyricWord(5, 3, " mukou"), new LyricWord(8, 2, " made")], p.Words);

        // Romaji that came timed keeps its own times.
        string[] timed = ["a", " su", " ka", " ra", " mu", " ko", " u", " ma", " de"];
        lyrics = new Lyrics([RomajiByWordTests.ByCharacter("明日から向こうまで", new("a su ka ra mu ko u ma de") { Words = [.. timed.Select((t, k) => new LyricWord(20 + k, 1, t))] })], "test");
        new Romanizer(reader) { GroupJapaneseByWord = true }.Fill(lyrics);
        Assert.Equal([new LyricWord(20, 2, "asu"), new LyricWord(22, 2, " kara"), new LyricWord(24, 3, " mukou"), new LyricWord(27, 2, " made")], lyrics.Lines[0].Pronunciation!.Words);
    }
}
