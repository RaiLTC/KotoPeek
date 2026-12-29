using System.Text;
using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Lays out text and buttons from top to bottom. Everything is collected first, so the height is known before drawing.</summary>
public sealed class Page
{
    private const float Gap = 7;
    private const float ButtonPadding = 13;
    private const float FuriganaSize = 0.6f; // of the size of the text
    private const string NeverFirst = "、。，．・：；？！）」』】〕｝〉》ーぁぃぅぇぉっゃゅょァィゥェォッャュョ,.)!?;:%";
    private const string NeverLast = "（「『【〔｛〈《(";

    public const float ButtonHeight = 33;

    private readonly Fonts _fonts;
    private readonly Theme _theme;
    private readonly List<Action<SKCanvas>> _drawings = new();

    public Page(Fonts fonts, float width, Theme theme) => (_fonts, Width, _theme) = (fonts, width, theme);

    public float Width { get; }
    public float Y { get; set; }
    public List<ClickArea> Buttons { get; } = new();

    /// <summary>The button the mouse is on, which is drawn a bit brighter.</summary>
    public string? Hovered { get; init; }

    public void Draw(SKCanvas canvas) => _drawings.ForEach(draw => draw(canvas));

    public void Add(Action<SKCanvas> draw) => _drawings.Add(draw);

    /// <summary>Text on one line, without moving down.</summary>
    public void Label(string text, float x, float top, float size, SKColor color, bool bold = false) =>
        Add(canvas => _fonts.Draw(canvas, text, x, top, size, color, bold));

    public float Measure(string text, float size, bool bold = false) => _fonts.Measure(text, size, bold);

    public void Separator(SKColor color)
    {
        float y = Y + 12;
        Add(canvas =>
        {
            using var paint = new SKPaint { Color = color };
            canvas.DrawRect(0, y, Width, 1, paint);
        });
        Y += 25;
    }

    /// <summary>A band in another color behind everything that is added inside.</summary>
    /// <param name="outside">How far it goes past the sides.</param>
    public void Band(SKColor color, float outside, float padding, Action inside)
    {
        float top = Y + 12, bottom = 0;
        Add(canvas =>
        {
            _theme.Skin.DrawBand(canvas, new SKRect(-outside, top, Width + outside, bottom), color);
        });
        Y = top + padding;
        inside();
        bottom = Y + padding;
        Y = bottom + 12;
    }

    /// <summary>A paragraph. Furigana are written as {漢字|かんじ}.</summary>
    public void Text(string text, float size, SKColor color, float indent = 0, bool bold = false)
    {
        foreach (string paragraph in text.Split('\n'))
            foreach (List<Piece> line in LinesOf(PiecesOf(paragraph, size, bold), Width - indent))
            {
                bool furigana = line.Any(piece => piece.Reading != null);
                if (furigana) Y += size * 0.4f;
                float x = indent;
                foreach (Piece piece in line)
                {
                    Label(piece.Text, x + (piece.Width - _fonts.Measure(piece.Text, size, bold)) / 2, Y, size, color, bold);
                    if (piece.Reading != null)
                    {
                        float small = size * FuriganaSize;
                        Label(piece.Reading, x + (piece.Width - _fonts.Measure(piece.Reading, small)) / 2, Y - size * 0.55f, small, color);
                    }
                    x += piece.Width;
                }
                Y += size * 1.5f;
            }
    }

    /// <summary>Buttons next to each other, in as many rows as they need. Gives where each one is.</summary>
    public IReadOnlyList<SKRect> Row(IEnumerable<RowButton> buttons)
    {
        float x = 0;
        var places = new List<SKRect>();
        foreach (RowButton button in buttons)
        {
            float width = WidthOf(button);
            if (x > 0 && x + width > Width)
            {
                x = 0;
                Y += ButtonHeight + Gap;
            }
            var bounds = SKRect.Create(x, Y, width, ButtonHeight);
            Button(button, bounds);
            places.Add(bounds);
            x += width + Gap;
        }
        Y += ButtonHeight;
        return places;
    }

    public float WidthOf(RowButton button)
    {
        float dots = button.Dots == null ? 0 : DotsWidth(button.Dots) + 7;
        return Math.Min(Width, _fonts.Measure(button.Label, button.Size, bold: true) + 2 * ButtonPadding + dots);
    }

    private static float DotsWidth(IReadOnlyList<SKColor> dots) => (dots.Count - 1) * 13 + 4;

    /// <summary>A button at a fixed place, with its text in the middle.</summary>
    public void Button(RowButton button, SKRect bounds)
    {
        Button(button.Name, bounds, button.Look, button.OnClick);
        if (button.Dots is { } dots)
        {
            var pill = SKRect.Create(bounds.Right - ButtonPadding - DotsWidth(dots) + 4, bounds.MidY - 8, DotsWidth(dots), 16);
            Add(canvas =>
            {
                using var paint = new SKPaint { Color = dots[0], IsAntialias = true };
                canvas.DrawRoundRect(pill, 8, 8, paint);
                for (int i = 1; i < dots.Count; i++)
                {
                    paint.Color = dots[i];
                    canvas.DrawCircle(pill.Left + 8.5f + (i - 1) * 13, pill.MidY, 4.5f, paint);
                }
            });
            bounds.Right -= DotsWidth(dots) + 3;
        }
        string shown = Shorten(button.Label, button.Size, bounds.Width - 16, bold: true);
        float left = bounds.Left + (bounds.Width - _fonts.Measure(shown, button.Size, true)) / 2;
        Label(shown, left, bounds.MidY - button.Size * 0.75f, button.Size, button.Look.Text, true);
    }

    /// <summary>An empty button at a fixed place.</summary>
    public void Button(string name, SKRect bounds, ButtonLook look, Action onClick)
    {
        Buttons.Add(new ClickArea(name, bounds, onClick));
        Add(canvas =>
        {
            using var paint = new SKPaint { IsAntialias = true };
            bool hovered = Hovered == name;
            if (look.IsPressed && _theme.Skin.DrawPressedButton(canvas, bounds, look, hovered)) return;
            if (look.Fill is { } fill)
            {
                paint.Color = hovered ? Brighter(fill) : fill;
                canvas.DrawRoundRect(bounds, _theme.ButtonRadius, _theme.ButtonRadius, paint);
                if (look.Low is { } low)
                {
                    canvas.Save();
                    canvas.ClipRect(new SKRect(bounds.Left, bounds.Bottom - 4, bounds.Right, bounds.Bottom));
                    paint.Color = low;
                    canvas.DrawRoundRect(bounds, _theme.ButtonRadius, _theme.ButtonRadius, paint);
                    canvas.Restore();
                }
            }
            else if (hovered)
            {
                paint.Color = look.Border.WithAlpha(50);
                canvas.DrawRoundRect(bounds, _theme.ButtonRadius, _theme.ButtonRadius, paint);
            }
            if (look.Low != null) return;
            paint.Color = look.Border;
            paint.IsStroke = true;
            paint.StrokeWidth = 2;
            canvas.DrawRoundRect(SKRect.Inflate(bounds, -1, -1), _theme.ButtonRadius, _theme.ButtonRadius, paint);
        });
    }

    private static SKColor Brighter(SKColor color) => new(Up(color.Red), Up(color.Green), Up(color.Blue), color.Alpha);
    private static byte Up(byte value) => (byte)Math.Min(255, value * 1.12f + 6);

    public string Shorten(string label, float size, float width, bool bold = false)
    {
        if (_fonts.Measure(label, size, bold) <= width) return label;
        while (label.Length > 1 && _fonts.Measure(label + "…", size, bold) > width) label = label[..^1];
        return label + "…";
    }

    /// <summary>A part of a line that is never split.</summary>
    private sealed record Piece(string Text, string? Reading, float Width);

    private IEnumerable<Piece> PiecesOf(string text, float size, bool bold)
    {
        Piece Plain(string part) => new(part, null, _fonts.Measure(part, size, bold));
        var word = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            int middle, end;
            if (text[i] == '{' && (middle = text.IndexOf('|', i)) > 0 && (end = text.IndexOf('}', middle)) > 0)
            {
                if (word.Length > 0) yield return Plain(word.ToString());
                word.Clear();
                string kanji = text[(i + 1)..middle], reading = text[(middle + 1)..end];
                yield return new Piece(kanji, reading, Math.Max(
                    _fonts.Measure(kanji, size, bold),
                    _fonts.Measure(reading, size * FuriganaSize)));
                i = end;
                continue;
            }
            bool splits = text[i] >= '\u2e80' || text[i] == ' ' || word.Length > 0 && (word[^1] >= '\u2e80' || word[^1] == ' ');
            if (word.Length > 0 && splits && !char.IsLowSurrogate(text[i]))
            {
                yield return Plain(word.ToString());
                word.Clear();
            }
            word.Append(text[i]);
        }
        if (word.Length > 0) yield return Plain(word.ToString());
    }

    private static IEnumerable<List<Piece>> LinesOf(IEnumerable<Piece> pieces, float width)
    {
        var line = new List<Piece>();
        float x = 0;
        foreach (Piece piece in pieces)
        {
            if (x + piece.Width > width && line.Count > 0 && piece.Text != " ")
            {
                // Punctuation takes the piece before it along to the next line
                int cut = line.Count;
                bool first = NeverFirst.Contains(piece.Text[0]);
                while (cut > 1 && (first || NeverLast.Contains(line[cut - 1].Text[^1])))
                {
                    cut--;
                    first = NeverFirst.Contains(line[cut].Text[0]);
                }
                List<Piece> moved = first || cut == 0 ? new() : line.GetRange(cut, line.Count - cut);
                line.RemoveRange(line.Count - moved.Count, moved.Count);
                yield return line;
                line = moved.SkipWhile(p => p.Text == " ").ToList();
                x = line.Sum(p => p.Width);
            }
            if (line.Count == 0 && piece.Text == " ") continue;
            line.Add(piece);
            x += piece.Width;
        }
        if (line.Count > 0) yield return line;
    }
}
