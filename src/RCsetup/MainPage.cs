using Microsoft.Extensions.DependencyInjection;
using RCsetup.Data;
using RCsetup.Domain;
using RCsetup.Logic;

namespace RCsetup;

public sealed class MainPage : ContentPage
{
    private readonly IServiceProvider services;
    private readonly Picker models = Ui.Select("Podwozie");
    private readonly VerticalStackLayout cards = new() { Spacing = 12 };
    private readonly Label summary = Ui.Text("");
    private readonly ScrollView scroll = new();
    private readonly Button add;
    private readonly Button compare;
    private Chassis[] catalog = [];
    private SetupRepository? repository;
    private int revision;

    public MainPage(IServiceProvider services)
    {
        this.services = services;
        Title = "RCsetup";
        BackgroundColor = Ui.Paper;
        add = Ui.Action("+  Nowa konfiguracja", () => Edit(null), true);
        compare = Ui.Action("Porównaj konfiguracje", Compare);
        add.IsEnabled = compare.IsEnabled = false;
        scroll.Content = new VerticalStackLayout
        {
            Padding = 18, Spacing = 12,
            Children = { Ui.Text("Garaż", 28, true), models, summary, add, compare, cards }
        };
        Content = scroll;
        models.SelectedIndexChanged += async (_, _) => await Refresh();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Start();
    }

    private async Task Start()
    {
        try
        {
            if (repository is null)
            {
                catalog = await Task.Run(() => new[]
                {
                    Chassis.Load("Rêve D RDX", "rdx.json"),
                    Chassis.Load("Rêve D MC-III", "mc3.json")
                });
                repository = await Task.Run(() => services.GetRequiredService<SetupRepository>());
                models.ItemsSource = catalog.Select(c => c.Name).ToList();
                models.SelectedIndex = 0;
            }
            else await Refresh();
        }
        catch (Exception ex) { Failure(ex); }
    }

    private void Failure(Exception ex)
    {
        cards.Clear();
        summary.Text = "Nie udało się otworzyć garażu.";
        cards.Add(Ui.Text(ex.Message));
        cards.Add(Ui.Action("Spróbuj ponownie", Start));
    }

    private Chassis Current => catalog[models.SelectedIndex];

    private Task Edit(Setup? setup) =>
        Navigation.PushAsync(new EditPage(repository!, Current, setup));

    private IReadOnlyList<Setup> items = [];
    private async Task Refresh()
    {
        if (models.SelectedIndex < 0 || repository is null) return;
        var request = ++revision;
        var template = Current.Template;
        cards.Clear();
        summary.Text = "Wczytywanie…";
        add.IsEnabled = compare.IsEnabled = false;
        try
        {
            var records = await Task.Run(() => repository.ListByTemplate(template.Id));
            if (request != revision) return;
            items = records;
            summary.Text = $"Konfiguracje  {records.Count}    ·    Pola szablonu  {template.Fields.Count}";
            add.IsEnabled = true;
            compare.IsEnabled = records.Count >= 2;
            if (records.Count == 0)
                cards.Add(Ui.Card(Ui.Text("Zapisz ustawienia bazowe. Po jeździe utwórz kopię, aby porównać zmiany.")));
            foreach (var s in records)
            {
                var body = new VerticalStackLayout { Spacing = 9 };
                body.Add(Ui.Text(Ui.Name(s), 20, true));
                body.Add(Ui.Text($"Utworzono {s.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}"));
                body.Add(Ui.Text(SetupForm.Fdr(s, template), 16, true));
                if (s.TemplateVersion == template.Version)
                {
                    body.Add(Ui.Action("Edytuj", () => Edit(s)));
                    body.Add(Ui.Action("Utwórz kopię", () => Edit(s with
                    {
                        Id = Guid.NewGuid(), Name = Ui.Name(s) + " (kopia)", CreatedAt = DateTimeOffset.UtcNow
                    })));
                }
                else body.Add(Ui.Text($"Wymagany szablon w wersji {s.TemplateVersion}. Edycja zablokowana."));
                var remove = Ui.Action("Usuń", async () =>
                {
                    if (!await DisplayAlertAsync("Usunąć konfigurację?", Ui.Name(s), "Usuń", "Anuluj")) return;
                    try { await Task.Run(() => repository.Delete(s.Id)); await Refresh(); }
                    catch (Exception e) { await DisplayAlertAsync("Błąd usuwania", e.Message, "OK"); }
                });
                remove.TextColor = Color.FromArgb("#9E2937");
                body.Add(remove);
                cards.Add(Ui.Card(body));
            }
            await scroll.ScrollToAsync(0, 0, false);
        }
        catch (Exception ex) { if (request == revision) Failure(ex); }
    }

    private Task Compare()
    {
        var records = items;
        var template = Current.Template;
        var left = Ui.Select("Pierwsza konfiguracja");
        var right = Ui.Select("Druga konfiguracja");
        var rows = new VerticalStackLayout { Spacing = 10 };
        var labels = records.Select((s, i) => $"{i + 1}. {Ui.Name(s)}").ToList();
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
            var a = records[left.SelectedIndex];
            var b = records[right.SelectedIndex];
            var differences = SetupComparer.Compare(a, b);
            rows.Add(Ui.Text($"Różnice w polach  {differences.Count}", 20, true));
            rows.Add(Ui.Text($"{SetupForm.Fdr(a, template)}  →  {SetupForm.Fdr(b, template)}"));
            foreach (var d in differences)
            {
                var field = template.Fields.FirstOrDefault(f => f.Id == d.FieldId);
                rows.Add(Ui.Card(new VerticalStackLayout
                {
                    Spacing = 6, Children =
                    {
                        Ui.Text($"{field?.Labels["pl"] ?? d.FieldId} {field?.Unit}", 15, true),
                        Ui.Text($"{d.Left ?? "—"}  →  {d.Right ?? "—"}", 17)
                    }
                }));
            }
        }
        left.SelectedIndexChanged += Render;
        right.SelectedIndexChanged += Render;
        left.SelectedIndex = 0;
        right.SelectedIndex = 1;
        return Navigation.PushAsync(new ContentPage
        {
            Title = "Porównanie", BackgroundColor = Ui.Paper,
            Content = new ScrollView { Content = new VerticalStackLayout
            {
                Padding = 18, Spacing = 12, Children = { Ui.Text(Current.Name, 22, true), left, right, rows }
            } }
        });
    }
}
