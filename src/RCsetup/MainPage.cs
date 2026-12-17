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
        add = Ui.Action("+  Nowa konfiguracja", async () =>
        {
            models.SelectedIndex = Array.FindIndex(catalog, c => c.Template.Id == "universal-drift");
            await Edit(null);
        }, true);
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
                catalog = await Task.Run(Chassis.Discover);
                repository = await Task.Run(() => services.GetRequiredService<SetupRepository>());
                models.ItemsSource = catalog.Select(c => c.Template.Id == "universal-drift" ? "Moje konfiguracje" : "Archiwum • " + c.Name).ToList();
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
            compare.IsEnabled = records.Count > 0 && (records.Count >= 2 || catalog.Length > 1);
            if (records.Count == 0)
                cards.Add(Ui.Card(Ui.Text("Zapisz ustawienia bazowe. Po jeździe utwórz kopię, aby porównać zmiany.")));
            foreach (var s in records)
            {
                var body = new VerticalStackLayout { Spacing = 9 };
                body.Add(Ui.Text(Ui.Name(s), 20, true));
                body.Add(Ui.Text($"Utworzono {s.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}"));
                if (template.Fields.Any(f => f.Id == "spur_teeth"))
                    body.Add(Ui.Text(SetupForm.Fdr(s, template), 16, true));
                var context = new[] { "chassis_model", "driving_place", "track_surface", "tire" }
                    .Select(key => s.Values.GetValueOrDefault(key)).Where(v => !string.IsNullOrWhiteSpace(v));
                var details = string.Join("  ·  ", context);
                if (details.Length > 0) body.Add(Ui.Text(details));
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

    private async Task Compare()
    {
        var model = Current;
        var current = items;
        try
        {
            var options = await Task.Run(() => catalog.SelectMany(c =>
                (c == model ? current : repository!.ListByTemplate(c.Template.Id))
                .Where(s => s.TemplateVersion == c.Template.Version)
                .Select(s => (Model: c, Record: s)))
                .OrderByDescending(x => x.Model == model).ToList());
            if (options.Count < 2)
            {
                await DisplayAlertAsync("Porównanie", "Zapisz dwie konfiguracje w aktualnych szablonach. Mogą mieć różne podwozia.", "OK");
                return;
            }
            await Navigation.PushAsync(new ComparisonPage(options));
        }
        catch (Exception e) { await DisplayAlertAsync("Błąd porównania", e.Message, "OK"); }
    }
}
