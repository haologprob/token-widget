using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using TokenWidget.Core.Model;
using Path = Avalonia.Controls.Shapes.Path;

namespace TokenWidget.App.Views;

/// <summary>Brushes, type and small building blocks shared by every view. UI is built in code (Native AOT, no reflection binding).</summary>
static class Ui
{
    public static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    public static readonly IBrush Ink = B("#1F2328"), Muted = B("#6B7280"), Faint = B("#9CA3AF"), Line = B("#E8EAED"), Accent = B("#007AFF");
    public static readonly IBrush OkFill = B("#14B8A6"), WarnFill = B("#F59E0B"), CritFill = B("#EF4444"), WarnText = B("#B45309");
    public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Glyphs = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static TextBlock Text(string s, double size = 13.5, FontWeight w = FontWeight.Normal, IBrush? fg = null) =>
        new() { Text = s, FontSize = size, FontWeight = w, Foreground = fg ?? Ink, FontFamily = Font, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

    public static IBrush FillFor(UsageLevel l) => l switch { UsageLevel.Crit => CritFill, UsageLevel.Warn => WarnFill, _ => OkFill };
    public static IBrush PctFor(UsageLevel l) => l switch { UsageLevel.Crit => B("#B91C1C"), UsageLevel.Warn => B("#B45309"), _ => Ink };

    public static Control Bar(double pct, UsageLevel level, double h = 8, bool dim = false)
    {
        var p = Math.Clamp(pct, 0, 100);
        var g = new Grid { Height = h, ColumnDefinitions = new ColumnDefinitions($"{Math.Max(p, 0.01)}*,{Math.Max(100 - p, 0.01)}*") };
        var track = new Border { Background = B("#EEF0F2"), CornerRadius = new CornerRadius(h / 2) };
        Grid.SetColumnSpan(track, 2);
        g.Children.Add(track);
        g.Children.Add(new Border { Background = dim ? B("#C9CED4") : FillFor(level), CornerRadius = new CornerRadius(h / 2) });
        return g;
    }

    static Control Svg(string data, IBrush? fill, IBrush? stroke = null, double thick = 0, double size = 18) =>
        new Viewbox
        {
            Width = size, Height = size,
            Child = new Canvas
            {
                Width = 24, Height = 24,
                Children = { new Path { Data = Geometry.Parse(data), Fill = fill, Stroke = stroke, StrokeThickness = thick, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round } },
            },
        };

    private static readonly IBrush Cat = B("#1D1D1F");

    public static Control Logo(double size) => new Viewbox
    {
        Width = size, Height = size,
        Child = new Canvas
        {
            Width = 512, Height = 512,
            Children =
            {
                new Border { Width = 512, Height = 512, CornerRadius = new CornerRadius(112), Background = Brushes.White, BorderBrush = B("#D1D1D6"), BorderThickness = new Thickness(8) },
                // The brand's cat, near-black on a white tile. Its eyes read ">" and "O"; here the O is a blue usage gauge.
                new Path
                {
                    Data = Geometry.Parse("M134 222L146 124L214 192Z M378 222L366 124L298 192Z"), Fill = Cat,
                    Stroke = Cat, StrokeThickness = 44, StrokeJoin = PenLineJoin.Round,
                },
                new Path { Data = Geometry.Parse("M96 296C96 204 160 176 256 176S416 204 416 296S352 416 256 416S96 388 96 296Z"), Fill = Cat },
                new Path
                {
                    Data = Geometry.Parse("M245 342L267 342L256 354Z"), Fill = Brushes.White,
                    Stroke = Brushes.White, StrokeThickness = 10, StrokeJoin = PenLineJoin.Round,
                },
                new Path
                {
                    Data = Geometry.Parse("M164 254L208 286L164 318"), Stroke = Brushes.White, StrokeThickness = 26,
                    StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
                },
                new Path { Data = Geometry.Parse("M286 286A42 42 0 1 1 370 286A42 42 0 1 1 286 286Z"), Fill = B("#355879") },
                new Path { Data = Geometry.Parse("M328 286L370 286A42 42 0 1 1 328 244Z"), Fill = B("#5AB0FF") },
            },
        },
    };

    public static readonly Dictionary<string, string> Tint = new()
    {
        ["overview"] = "#E5F1FF", ["settings"] = "#F3F4F6",
    };

    /// <summary>Tools are shown as plain monograms, no company logos or shapes. Each gets its own soft tile and a darker
    /// ink of the same hue, so the three are told apart at a glance.</summary>
    static (string Text, string Fill, string Ink)? Monogram(string id) => id switch
    {
        ToolIds.Claude => ("C", "#FFEDD5", "#C2410C"),
        ToolIds.Codex => (">_", "#F3F4F6", "#111827"),
        ToolIds.Antigravity => ("A", "#DBEAFE", "#2563EB"),
        _ => null,
    };

    static readonly FontFamily MonogramFont = new("Cascadia Mono, Consolas, Segoe UI");

    static TextBlock MonogramText(string text, string ink, double size) => new()
    {
        Text = text, FontSize = size, FontWeight = FontWeight.SemiBold, Foreground = B(ink),
        FontFamily = text == ">_" ? MonogramFont : Font,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>The bare mark, as on the edge tab: a tool's monogram in its ink, a glyph for the rest.</summary>
    public static Control Icon(string id) => Monogram(id) is { } m
        ? MonogramText(m.Text, m.Ink, m.Text.Length > 1 ? 12 : 15)
        : id switch
        {
            "overview" => Svg("M3 3H11V11H3Z M13 3H21V11H13Z M3 13H11V21H3Z M13 13H21V21H13Z", Accent),
            _ => new TextBlock { Text = "\uE713", FontFamily = Glyphs, FontSize = 17, Foreground = B("#4B5563"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };

    public static Border Tile(string id, double size = 30) => new()
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(9),
        Background = B(Monogram(id)?.Fill ?? Tint.GetValueOrDefault(id, "#F3F4F6")),
        Child = Monogram(id) is { } m
            ? MonogramText(m.Text, m.Ink, Math.Round(size * (m.Text.Length > 1 ? 0.36 : 0.46)))
            : new Panel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { Icon(id) } },
    };

    public static Ellipse Dot(IBrush fill, double size = 6) => new() { Width = size, Height = size, Fill = fill, VerticalAlignment = VerticalAlignment.Center };

    public static TextBlock Section(string s)
    {
        var t = Text(s.ToUpperInvariant(), 11.5, fg: Faint);
        t.Margin = new Thickness(0, 20, 0, 4);
        t.LetterSpacing = 0.8;
        return t;
    }
}
