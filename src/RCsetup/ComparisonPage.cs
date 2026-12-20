using RCsetup.Domain;
using RCsetup.Logic;

namespace RCsetup;

internal sealed class ComparisonPage : ContentPage
{
    public ComparisonPage(IReadOnlyList<(Chassis Model, Setup Record)> options)
    {
        Title = AppSettings.T("Porównanie", "Compare");
        BackgroundColor = Ui.Paper;
        var left = Ui.Select(AppSettings.T("Konfiguracja A", "Configuration A"));
        var right = Ui.Select(AppSettings.T("Konfiguracja B", "Configuration B"));
        var rows = new VerticalStackLayout { Spacing = 10 };
        var changes = new Switch { IsToggled = true, OnColor = Ui.Accent };
        var labels = options.Select((x, i) => $"{i + 1}. {x.Record.Values.GetValueOrDefault("chassis_model") ?? x.Model.Name} · {Ui.Name(x.Record)}").ToList();
        left.ItemsSource = right.ItemsSource = labels;
        void Render(object? sender, EventArgs args)
        {
            rows.Clear();
            if (left.SelectedIndex < 0 || right.SelectedIndex < 0) return;
            if (left.SelectedIndex == right.SelectedIndex)
            {
                rows.Add(Ui.Text(AppSettings.T("Wybierz dwie różne konfiguracje.", "Choose two different configurations.")));
                return;
            }
            var (first, a) = options[left.SelectedIndex];
            var (second, b) = options[right.SelectedIndex];
            var data = SetupComparer.Rows(a, first.Template, b, second.Template);
            var shared = data.Where(r => r.InLeft && r.InRight).ToList();
            rows.Add(Ui.Text($"{AppSettings.T("Różnice", "Differences")}  {shared.Count(r => r.Changed)}", 20, true));
            rows.Add(Ui.Text(AppSettings.T($"A   {SetupForm.Fdr(a, first.Template)}\nB   {SetupForm.Fdr(b, second.Template)}", $"A   {SetupForm.Fdr(a, first.Template)}\nB   {SetupForm.Fdr(b, second.Template)}")));
            if (first != second) rows.Add(Ui.Text($"{AppSettings.T("Wspólne pola", "Shared fields")}  {shared.Count}   ·   — {AppSettings.T("brak wpisu", "no entry")}"));
            else if (!shared.Any(r => r.Changed)) rows.Add(Ui.Text(AppSettings.T("Ustawienia są identyczne.", "Settings are identical.")));
            foreach (var r in shared.Where(r => !changes.IsToggled || r.Changed))
            {
                var value = Ui.Text($"{r.Left ?? "—"}  →  {r.Right ?? "—"}", 17, r.Changed);
                if (r.Changed) value.TextColor = Ui.Accent;
                rows.Add(Ui.Card(new VerticalStackLayout
                {
                    Spacing = 4, Children = {
                        Ui.Text($"{AppSettings.Label(r.Field)} {r.Field.Unit}" + (r.Changed ? AppSettings.T("  ·  zmiana", "  ·  changed") : "")), value }
                }));
            }
            foreach (var group in data.Where(r => !r.InLeft || !r.InRight).GroupBy(r => r.InLeft))
            {
                var title = group.Key ? first.Name : second.Name;
                rows.Add(Ui.Text(AppSettings.T($"Tylko {title} ({group.Count()})", $"Only {title} ({group.Count()})"), 18, true));
                rows.Add(Ui.Card(Ui.Text(string.Join("\n", group.Select(r =>
                    $"{AppSettings.Label(r.Field)} {r.Field.Unit}   {(group.Key ? r.Left : r.Right) ?? "—"}")))));
            }
        }
        changes.Toggled += (sender, e) => Render(sender, e);
        left.SelectedIndexChanged += Render;
        right.SelectedIndexChanged += Render;
        left.SelectedIndex = 0;
        right.SelectedIndex = 1;
        Content = new ScrollView { Content = new VerticalStackLayout
        {
            Padding = 18, Spacing = 12,
            Children = { Ui.Text(AppSettings.T("A  ·  Punkt odniesienia", "A  ·  Reference"), 16, true), left,
                Ui.Text(AppSettings.T("B  ·  Porównaj z", "B  ·  Compare with"), 16, true), right, Ui.Row(Ui.Text(AppSettings.T("Tylko różnice", "Differences only"), 16, true), changes), rows }
        } };
    }
}
