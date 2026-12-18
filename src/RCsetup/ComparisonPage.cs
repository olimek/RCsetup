using RCsetup.Domain;
using RCsetup.Logic;

namespace RCsetup;

internal sealed class ComparisonPage : ContentPage
{
    public ComparisonPage(IReadOnlyList<(Chassis Model, Setup Record)> options)
    {
        Title = "Porównanie";
        BackgroundColor = Ui.Paper;
        var left = Ui.Select("Konfiguracja A");
        var right = Ui.Select("Konfiguracja B");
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
                rows.Add(Ui.Text("Wybierz dwie różne konfiguracje."));
                return;
            }
            var (first, a) = options[left.SelectedIndex];
            var (second, b) = options[right.SelectedIndex];
            var data = SetupComparer.Rows(a, first.Template, b, second.Template);
            var shared = data.Where(r => r.InLeft && r.InRight).ToList();
            rows.Add(Ui.Text($"Różnice  {shared.Count(r => r.Changed)}", 20, true));
            rows.Add(Ui.Text($"A   {SetupForm.Fdr(a, first.Template)}\nB   {SetupForm.Fdr(b, second.Template)}"));
            if (first != second) rows.Add(Ui.Text($"Wspólne pola  {shared.Count}   ·   — brak wpisu"));
            else if (!shared.Any(r => r.Changed)) rows.Add(Ui.Text("Ustawienia są identyczne."));
            foreach (var r in shared.Where(r => !changes.IsToggled || r.Changed))
            {
                var value = Ui.Text($"{r.Left ?? "—"}  →  {r.Right ?? "—"}", 17, r.Changed);
                if (r.Changed) value.TextColor = Ui.Accent;
                rows.Add(Ui.Card(new VerticalStackLayout
                {
                    Spacing = 4, Children = {
                        Ui.Text($"{r.Field.Labels["pl"]} {r.Field.Unit}" + (r.Changed ? "  ·  zmiana" : "")), value }
                }));
            }
            foreach (var group in data.Where(r => !r.InLeft || !r.InRight).GroupBy(r => r.InLeft))
            {
                var title = group.Key ? first.Name : second.Name;
                rows.Add(Ui.Text($"Tylko {title} ({group.Count()})", 18, true));
                rows.Add(Ui.Card(Ui.Text(string.Join("\n", group.Select(r =>
                    $"{r.Field.Labels["pl"]} {r.Field.Unit}   {(group.Key ? r.Left : r.Right) ?? "—"}")))));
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
            Children = { Ui.Text("A  ·  Punkt odniesienia", 16, true), left,
                Ui.Text("B  ·  Porównaj z", 16, true), right, Ui.Row(Ui.Text("Tylko różnice", 16, true), changes), rows }
        } };
    }
}
