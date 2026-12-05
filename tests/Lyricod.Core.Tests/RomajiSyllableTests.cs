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
    public void ASmallTsuAndALongMarkGoWithTheirKana() =>
        Assert.Equal("ma:1-2| tte:2-4| koo:4-6| hii:6-8", Sung("待ってコーヒー", "ma tte koo hii"));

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
        // Written onto the syllable after it: the two are sung as one.
        Assert.Equal("BANku:1-5| ru:5-6", Sung("BAN狂る", "BANku ru"));
    }

    [Fact]
    public void WhatsInBracketsMayBeLeftOut()
    {
        // A backing voice the romaji leaves out, and a kanji's reading written after it.
        Assert.Equal("i:1-2| ka:2-3| na:3-4| i:4-5", Sung("行かない（ずっと）", "i ka na i"));
        Assert.Equal("to:1-2| ki:2-3| wo:7-8", Sung("時代(とき)を", "to ki wo"));
        // Written out, it's sung where it is.
        Assert.Equal("i:1-2| ka:2-3| na:3-4| i:4-5| (zu:6-7| tto):7-9", Sung("行かない（ずっと）", "i ka na i (zu tto)"));
    }

    [Fact]
    public void WhereAKanaCouldBePartOfAKanjisReadingTheyShareEvenly()
    {
        // 物 "mo no", の, 音 "o to"; or 物 "mo", の, 音 "no o to": five syllables over the three characters.
        Assert.Equal("mo:1-1.6| no:1.6-2.2| no:2.2-2.8| o:2.8-3.4| to:3.4-4", Sung("物の音", "mo no no o to"));
        // What's sure either side stays exact.
        Assert.Equal("ko:1-2| no:2-3| mo:3-3.6| no:3.6-4.2| no:4.2-4.8| o:4.8-5.4| to:5.4-6| ga:6-7", Sung("この物の音が", "ko no mo no no o to ga"));
    }

    [Fact]
    public void KanjiEitherSideOfASpaceShareWithoutTheSpace() =>
        // Seven syllables over four kanji; the space between them is no one's.
        Assert.Equal("za:1-1.57| n:1.57-2.14| ne:2.14-2.71| n:2.71-4.29| te:4.29-4.86| ma:4.86-5.43| e:5.43-6| ja:6-8", Sung("残念 手前じゃ", "za n ne n te ma e ja"));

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
    }
}
