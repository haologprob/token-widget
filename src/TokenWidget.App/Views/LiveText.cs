using Avalonia.Controls;
using Avalonia.Media;

namespace TokenWidget.App.Views;

/// <summary>Texts that change with the clock (countdowns, "Updated …"). Updated once a second while the panel is open; the view itself is not rebuilt.</summary>
sealed class LiveText
{
    readonly List<(TextBlock Block, Func<string> Text)> items = [];

    public TextBlock Add(Func<string> text, double size, IBrush fg)
    {
        var tb = Ui.Text(text(), size, fg: fg);
        items.Add((tb, text));
        return tb;
    }

    public void Clear() => items.Clear();

    public void Tick()
    {
        foreach (var (block, text) in items)
        {
            var s = text();
            if (block.Text != s) block.Text = s;
        }
    }
}
