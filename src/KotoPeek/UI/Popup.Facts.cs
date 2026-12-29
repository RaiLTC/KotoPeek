using KotoPeek.Services;
using KotoPeek.Voice;
using SkiaSharp;

namespace KotoPeek.UI;

// The first line: pitch accents, frequency, and how well the player knows the word
public sealed partial class Popup
{
    private static string LabelOf(string state)
    {
        string label = state == "young" ? "learning" : state;
        return char.ToUpperInvariant(label[0]) + label[1..];
    }

    private void LayOutFacts(Page page)
    {
        string states = string.Join(", ", _card.States.Select(LabelOf));
        string frequency = _word!.Frequency > 0 ? $"#{_word.Frequency}" : "";
        float statesLeft = page.Width - page.Measure(states, 14);
        float boxWidth = frequency == "" ? 0 : page.Measure(frequency, 14, bold: true) + 16;
        float factsLeft = statesLeft - boxWidth - (frequency != "" && states != "" ? 8 : 0);
        float graphs = 0;
        foreach (bool[] pitch in _word.Pitches) graphs = DrawPitch(page, graphs, pitch);
        if (graphs == 0 && _guessedPitch != null) graphs = DrawPitch(page, 0, _guessedPitch);
        bool guessed = graphs > 0 && _guessedPitch != null;
        if (graphs > factsLeft) page.Y += 46; // a long word's graph fills the line
        bool alone = graphs == 0 || graphs > factsLeft;
        float middle = page.Y + (alone ? 12 : 22);
        page.Label(states, statesLeft, middle - 10.5f, 14, StateColor() ?? Theme.Muted);
        if (frequency != "") DrawFrequency(page, frequency, SKRect.Create(factsLeft, middle - 12, boxWidth, 24));
        if (guessed && alone) LayOutGuessLabel(page, middle);
        if (!alone) page.Y += 54;
        else if (frequency != "" || states != "" || guessed) page.Y += 33;
        if (!guessed || alone) return;
        LayOutGuessLabel(page, page.Y + 6);
        page.Y += 25;
    }

    /// <summary>Says that the graph isn't from the website.</summary>
    private void LayOutGuessLabel(Page page, float middle)
    {
        const string label = "VOICEVOX graph";
        page.Label(label, 0, middle - 10, 13, Theme.Muted);
        var bounds = SKRect.Create(page.Measure(label, 13) + 7, middle - 9, 18, 18);
        page.Button("pitch note", bounds, new ButtonLook(Theme.Title, Theme.Title), () => { });
        page.Label("!", bounds.MidX - page.Measure("!", 13, bold: true) / 2, middle - 9.75f, 13, Theme.Title, bold: true);
        ShowTip("pitch note", bounds, (HasService ? $"{_service.Name} lacks the pitch graph for this word" : "No service is selected") +
            ", so VOICEVOX was used. It has good accuracy, but it's still worth looking up the word to be sure.");
    }

    private async Task GuessPitchAsync(Word word)
    {
        int morae = Pitch.MoraeOf(word.Reading).Count;
        if (_guessPitch == null || morae == 0 || word.Pitches.Any(pitch => pitch.Length == morae + 1)) return;
        try
        {
            bool[]? pitch = await _guessPitch(word).ConfigureAwait(false);
            Arrived.Enqueue(() => _guessedPitch = pitch);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException) { } // VOICEVOX isn't open
    }

    private SKColor? StateColor()
    {
        if (_card.StateFor(Settings) is not { } state) return null;
        return Themes.WordColorsOf(Settings).Of(state) is { } color ? Theme.Ink(color) : null;
    }

    private void DrawFrequency(Page page, string label, SKRect box)
    {
        SKColor color = FrequencyColors.BoxOf(_word!.Frequency);
        SKColor edge = FrequencyColors.Contrast(color, Theme.Background) < 1.5 ? Theme.Muted : Theme.Outside; // black on the dark look
        page.Add(canvas =>
        {
            using var paint = new SKPaint { Color = edge, IsAntialias = true };
            canvas.DrawRoundRect(box, 3, 3, paint);
            paint.Color = color;
            canvas.DrawRoundRect(SKRect.Inflate(box, -1, -1), 2, 2, paint);
        });
        page.Label(label, box.Left + 8, box.MidY - 10.5f, 14, FrequencyColors.TextOn(color), bold: true);
    }

    private float DrawPitch(Page page, float left, bool[] pitch)
    {
        List<string> morae = Pitch.MoraeOf(_word!.Reading);
        bool hasParticle = pitch.Length == morae.Count + 1; // VOICEVOX only knows the word itself
        if (!hasParticle && pitch.Length != morae.Count) return left;
        // A long word's kana are closer together. More graphs are only drawn next to it when they fit.
        float step = left == 0 ? Math.Min(23, page.Width / pitch.Length) : 23;
        if (step < 13 || left + pitch.Length * step > page.Width) return left;
        float size = Math.Min(13, step * 0.75f);
        float top = page.Y;
        SKColor color = Theme.Text;
        SKPoint[] points = pitch.Select((high, i) => new SKPoint(left + 8 + i * step, top + (high ? 5 : 19))).ToArray();
        for (int i = 0; i < morae.Count; i++) page.Label(morae[i], points[i].X - page.Measure(morae[i], size) / 2, top + 25, size, color);
        page.Add(canvas =>
        {
            using var paint = new SKPaint { Color = color, IsAntialias = true, StrokeWidth = 2 };
            for (int i = 1; i < points.Length; i++)
            {
                // The line ends at the edge of the empty circle
                SKPoint way = points[i] - points[i - 1];
                float cut = hasParticle && i == points.Length - 1 ? 1 - 3 / way.Length : 1;
                canvas.DrawLine(points[i - 1], points[i - 1] + new SKPoint(way.X * cut, way.Y * cut), paint);
            }
            foreach (SKPoint point in points[..morae.Count]) canvas.DrawCircle(point, 3.5f, paint);
            if (!hasParticle) return;
            // The particle after the word is an empty circle
            paint.IsStroke = true;
            canvas.DrawCircle(points[^1], 3, paint);
        });
        return left + pitch.Length * step + 14;
    }
}
