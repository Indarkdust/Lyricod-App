using Lyricod.Core;
using Lyricod.Core.Romanization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace Lyricod;

public sealed partial class IslandWindow
{
    Windows.UI.Text.FontWeight LyricWeight => Fonts.Weight(_settings.IslandWeight);

    void Render()
    {
        if (!_shown) return;
        var lyrics = _model.Lyrics;
        var line = lyrics is { IsSynced: true } ? _model.CurrentLine : null;
        _song = lyrics != null ? Romanizer.SongLanguage(lyrics) : null;

        if (line == null)
        {
            // No line to sing: the song.
            _pieces = [];
            _piece = null;
            _pieceTimer.Stop();
            ShowUnder(null);
            Lyric.Text = _model.IsSong && _model.Track is { } t ? $"{t.Title} · {t.Artist}" : "";
            Lyric.FontFamily = Fonts.For(Lyric.Text, null);
            Lyric.FontSize = 13 * LayoutScale;
            Lyric.FontWeight = Fonts.SemiboldWeight;
            LyricDim.Opacity = Secondary;
            Lyric.MaxWidth = MaxText;
            Lyric.TextTrimming = TextTrimming.CharacterEllipsis;
            _pieceWidth = Math.Min(Math.Ceiling(MeasureLyric(Lyric.Text)) + 1, MaxText);
            LyricBox.Width = _pieceWidth;
            _transitionPending = false;
            _lineAnimation?.Stop();
            if (LyricBox.RenderTransform is TranslateTransform slide) slide.Y = 0;
            _sweep.Set(0, 1);
            FitText();
        }
        else
        {
            var font = Fonts.For(line.Text, _song);
            Lyric.FontFamily = font;
            Lyric.FontSize = 15 * LayoutScale;
            Lyric.FontWeight = LyricWeight;
            LyricDim.Opacity = Unsung;
            Lyric.MaxWidth = double.PositiveInfinity;
            Lyric.TextTrimming = TextTrimming.None;
            _pieces = LinePieces.Split(line, MaxText - 1, MeasureLyric);
            _piece = null;
            ShowPiece();
        }

        UpdateBars();
    }

    /// <summary>The row under the line: its translation or pronunciation, the part of it sung next, or the next line.</summary>
    void ShowUnder((string Text, bool IsExtra)? under)
    {
        HasSecondRow = under != null;
        SecondRow.Height = new GridLength(HasSecondRow ? SecondHeight : 0);
        Second.Visibility = HasSecondRow ? Visibility.Visible : Visibility.Collapsed;
        SecondText.Text = under?.Text ?? "";
        SecondDim.Opacity = under is { IsExtra: false } ? Unsung : Secondary;
        if (under is { } u)
        {
            SecondText.FontFamily = Fonts.For(u.Text, _song);
            SecondText.FontWeight = Fonts.SemiboldWeight;
        }
        _secondWidth = under is { } extra ? MeasureSecond(extra.Text) : 0;
        _secondLine = SecondLineExtensions.SungRow(under?.Text, _model.CurrentLine);
        if (_secondLine == null) _secondSweep.Set(0, 1);
    }

    void ShowPiece()
    {
        _pieceTimer.Stop();
        if (_pieces.Count == 0) return;
        double now = _model.Position();
        var piece = LinePieces.Current(_pieces, now)!;
        var next = _pieces.ElementAtOrDefault(_pieces.IndexOf(piece) + 1);
        if (!ReferenceEquals(piece, _piece))
        {
            _piece = piece;
            Lyric.Text = piece.Text;
            Lyric.FontSize = 15 * LayoutScale;
            double natural = MeasureLyric(piece.Text);
            // A single unbreakable word can exceed the split limit. Lay it out smaller.
            if (natural + 1 > MaxText) Lyric.FontSize *= (MaxText - 1) / natural;
            _pieceWidth = Math.Min(Math.Ceiling(MeasureLyric(piece.Text)) + 1, MaxText);
            LyricBox.Width = _pieceWidth;
            _lineAnimation?.Stop();
            if (LyricBox.RenderTransform is TranslateTransform slide) slide.Y = 0;
            // The song's first line just appears; each one after comes in with the transition.
            _transitionPending = _lineShown;
            _lineShown = true;
            ShowUnder(_settings.IslandSecondLine.RowUnder(_model.CurrentIndex, _model.Lyrics, next?.Text));
            FitText();
        }
        _sweep.Animate(piece, _pieceWidth, now, _model.IsPlaying, MeasureLyric);
        // The pronunciation under it, through the whole line (it isn't in pieces). One too wide
        // for the island ends in "…": it stays as it is rather than be lit out of step.
        if (_secondLine is { } second)
        {
            if (_secondWidth > MaxText) _secondSweep.Set(0, 1);
            else _secondSweep.Animate(second, Math.Ceiling(_secondWidth) + 1, now, _model.IsPlaying, MeasureSecond);
        }
        if (_model.IsPlaying && next != null)
        {
            _pieceTimer.Interval = TimeSpan.FromSeconds(Math.Max(next.Start - now, 0) + 0.005);
            _pieceTimer.Start();
        }
    }

    /// <summary>The next line comes in as the island's settings ask: at once, sliding up, or fading.</summary>
    void MoveIn()
    {
        var transition = _settings.IslandTransition;
        if (transition == LineTransition.Instant) return;
        var story = new Storyboard();
        var fade = new DoubleAnimation { From = 0, To = 1, Duration = TimeSpan.FromSeconds(0.28), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(fade, LyricBox);
        Storyboard.SetTargetProperty(fade, "Opacity");
        story.Children.Add(fade);
        if (transition == LineTransition.Slide)
        {
            if (LyricBox.RenderTransform is not TranslateTransform) LyricBox.RenderTransform = new TranslateTransform();
            var slide = new DoubleAnimation { From = 10 * LayoutScale, To = 0, Duration = TimeSpan.FromSeconds(0.32), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            Storyboard.SetTarget(slide, LyricBox.RenderTransform);
            Storyboard.SetTargetProperty(slide, "Y");
            story.Children.Add(slide);
        }
        _lineAnimation = story;
        story.Begin();
    }
}
