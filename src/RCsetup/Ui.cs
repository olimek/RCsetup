using Microsoft.Maui.Controls.Shapes;
using RCsetup.Domain;

namespace RCsetup;

internal static class Ui
{
    internal static readonly Color Ink = Color.FromArgb("#F3F5F7");
    internal static readonly Color Paper = Color.FromArgb("#101214");
    internal static Color Accent => Color.FromArgb(Preferences.Default.Get("accentV2", "#75D9FF"));
    internal static readonly Color Surface = Color.FromArgb("#1B1E22");
    internal static readonly Color Field = Color.FromArgb("#292E33");

    internal static Grid Row(params View[] children)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        for (int i = 0; i < children.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            grid.Add(children[i], i, 0);
        }
        return grid;
    }

    internal static Label Highlight(string title, double size = 14)
    {
        var label = Text(title, size, true);
        label.TextColor = Accent;
        return label;
    }
    internal static readonly Color Muted = Color.FromArgb("#ABB4BF");

    internal static Label Text(string text, double size = 15, bool strong = false) => new()
    {
        Text = text, FontSize = size, TextColor = strong ? Ink : Muted,
        FontAttributes = strong ? FontAttributes.Bold : FontAttributes.None
    };

    internal static Button Action(string title, Func<Task> run, bool primary = false)
    {
        var button = new Button
        {
            Text = title, CornerRadius = 16, FontSize = 14, FontAttributes = FontAttributes.Bold, MinimumHeightRequest = 48,
            BackgroundColor = primary ? Accent : Field,
            TextColor = primary ? Paper : Ink
        };
        button.Clicked += async (_, _) =>
        {
            if (!button.IsEnabled) return;
            button.IsEnabled = false;
            try { await run(); }
            finally { button.IsEnabled = true; }
        };
        return button;
    }

    internal static Border Card(View body) => new()
    {
        Padding = 16, BackgroundColor = Surface, StrokeThickness = 0,
        StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(22) },
        Content = body
    };

    internal static Picker Select(string title) => new()
    {
        Title = title, TitleColor = Muted, TextColor = Ink, MinimumHeightRequest = 48, BackgroundColor = Field
    };

    internal static Entry Input(string hint) => new()
    {
        Placeholder = hint, TextColor = Ink, PlaceholderColor = Muted,
        MinimumHeightRequest = 48, BackgroundColor = Field, IsSpellCheckEnabled = false
    };

    internal static string Name(Setup s) => string.IsNullOrWhiteSpace(s.Name)
        ? AppSettings.T($"Ustawienia {s.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}", $"Setup {s.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}") : s.Name;
}
