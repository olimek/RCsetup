using Microsoft.Maui.Controls.Shapes;
using RCsetup.Domain;

namespace RCsetup;

internal static class Ui
{
    internal static readonly Color Ink = Color.FromArgb("#162942");
    internal static readonly Color Paper = Color.FromArgb("#EFF4F8");
    internal static readonly Color Accent = Color.FromArgb("#006B60");
    internal static readonly Color Muted = Color.FromArgb("#50637B");

    internal static Label Text(string text, double size = 15, bool strong = false) => new()
    {
        Text = text, FontSize = size, TextColor = strong ? Ink : Muted,
        FontAttributes = strong ? FontAttributes.Bold : FontAttributes.None
    };

    internal static Button Action(string title, Func<Task> run, bool primary = false)
    {
        var button = new Button
        {
            Text = title, CornerRadius = 13, MinimumHeightRequest = 48,
            BackgroundColor = primary ? Accent : Color.FromArgb("#DDE9F3"),
            TextColor = primary ? Colors.White : Ink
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
        Padding = 16, BackgroundColor = Colors.White, StrokeThickness = 0,
        StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(18) },
        Content = body
    };

    internal static Picker Select(string title) => new()
    {
        Title = title, TitleColor = Muted, TextColor = Ink, BackgroundColor = Colors.White
    };

    internal static Entry Input(string hint) => new()
    {
        Placeholder = hint, TextColor = Ink, PlaceholderColor = Muted,
        BackgroundColor = Colors.White, IsSpellCheckEnabled = false
    };

    internal static string Name(Setup s) => string.IsNullOrWhiteSpace(s.Name)
        ? $"Ustawienia {s.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}" : s.Name;
}
