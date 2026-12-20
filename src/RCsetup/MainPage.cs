using Microsoft.Extensions.DependencyInjection;
using RCsetup.Data;
using RCsetup.Domain;
using RCsetup.Logic;

namespace RCsetup;

public sealed partial class MainPage : ContentPage
{
    readonly IServiceProvider services;
    readonly VerticalStackLayout body = new() { Padding = 18, Spacing = 13 };
    readonly ScrollView scroll = new();
    readonly ContentView footer = new();
    readonly ContentView header = new();
    Chassis[] catalog = [];
    SetupRepository repository = null!;
    List<Setup> items = [];
    Setup? active;
    int tab, revision;
    string[] tabs => new[] { AppSettings.T("Start", "Start"), AppSettings.T("Setup", "Setup"), AppSettings.T("Pomiar", "Measure"), AppSettings.T("Odkrywaj", "Discover"), AppSettings.T("Garaż", "Garage") };
    Chassis Universal => catalog.First(x => x.Template.Id == "universal-drift");
    Chassis Model(Setup s) => catalog.First(x => x.Template.Id == s.TemplateId);
    string Car(Setup s) => s.Values.GetValueOrDefault("chassis_model") ??
        (s.TemplateId == "universal-drift" ? "RC Drift" : Model(s).Name);
    bool Current(Setup s) => Model(s).Template.Version == s.TemplateVersion;

    public MainPage(IServiceProvider services)
    {
        this.services = services;
        NavigationPage.SetHasNavigationBar(this, false);
        const Microsoft.Maui.SafeAreaRegions bars = Microsoft.Maui.SafeAreaRegions.Container;
        SafeAreaEdges = new Microsoft.Maui.SafeAreaEdges(bars, bars, bars, bars);
        BackgroundColor = Ui.Paper;
        scroll.Content = body;
        var grid = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto),
            new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) } };
        var wallpaper = new Image { Source = "wallpaper.png", Aspect = Aspect.AspectFill, InputTransparent = true, Opacity = 0.9 };
        grid.Add(wallpaper, 0, 0);
        Grid.SetRowSpan(wallpaper, 3);
        grid.Add(header, 0, 0);
        grid.Add(scroll, 0, 1);
        grid.Add(footer, 0, 2);
        Content = grid;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Refresh();
    }

    async Task Refresh()
    {
        int request = ++revision;
        try
        {
            if (catalog.Length == 0) catalog = await Task.Run(Chassis.Discover);
            repository ??= await Task.Run(() => services.GetRequiredService<SetupRepository>());
            var records = await Task.Run(() => catalog.SelectMany(x => repository.ListByTemplate(x.Template.Id))
                .OrderByDescending(x => x.CreatedAt).ToList());
            if (request != revision) return;
            items = records;
            string key = Preferences.Default.Get("activeSetup", "");
            active = items.FirstOrDefault(x => x.Id.ToString() == key) ?? items.FirstOrDefault();
            Show(tab);
        }
        catch (Exception ex)
        {
            body.Clear();
            body.Add(Ui.Text(ex.Message));
            body.Add(Ui.Action(AppSettings.T("Spróbuj ponownie", "Try again"), Refresh));
        }
    }

    void Show(int index)
    {
        tab = index;
        body.Clear();
        var logo = Ui.Highlight($"RCsetup  {AppInfo.Current.VersionString}", 18);
        logo.FontAttributes = FontAttributes.Bold | FontAttributes.Italic;
        logo.VerticalTextAlignment = TextAlignment.Center;
        var palette = Ui.Action(AppSettings.T("Motyw", "Theme"), Palette);
        palette.BackgroundColor = Ui.Paper;
        palette.TextColor = Ui.Accent;
        var settings = Ui.Action(AppSettings.T("Ustawienia", "Settings"),
            () => Navigation.PushAsync(new SettingsPage(repository)));
        settings.BackgroundColor = Ui.Paper;
        settings.TextColor = Ui.Accent;
        header.Content = new ContentView { Padding = new Thickness(18,4,8,0),
            Content = Ui.Row(logo, palette, settings) };
        var buttons = tabs.Select((title,i) =>
        {
            var color = i == tab ? Ui.Accent : Ui.Muted;
            var caption = Ui.Text(title, 11, i == tab);
            caption.HorizontalTextAlignment = TextAlignment.Center;
            caption.TextColor = color;
            var box = new VerticalStackLayout { Spacing = 4, Padding = new Thickness(0,10),
                BackgroundColor = Ui.Surface, Children = { WorkshopArt.View(i,color), caption } };
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_,_) => Show(i);
            box.GestureRecognizers.Add(tap);
            SemanticProperties.SetDescription(box, title);
            return (View)box;
        }).ToArray();
        var bar = Ui.Row(buttons);
        bar.BackgroundColor = Ui.Surface;
        bar.ColumnSpacing = 0;
        footer.Content = bar;
        body.Add(Ui.Text(index == 0 ? AppSettings.T("Twój warsztat", "Your workshop") : tabs[index], 29, true));
        switch (tab)
        {
            case 0: Home(); break;
            case 1: Setups(); break;
            case 2: Measurements(); break;
            case 3: Discover(); break;
            case 4: Garage(); break;
        }
        _ = scroll.ScrollToAsync(0, 0, false);
    }

    async Task Palette()
    {
        string blue = AppSettings.T("Błękit", "Blue"), lime = AppSettings.T("Limonka", "Lime"), amber = AppSettings.T("Bursztyn", "Amber");
        var choice = await DisplayActionSheetAsync(AppSettings.T("Kolor akcentu", "Accent colour"), AppSettings.T("Anuluj", "Cancel"), null, blue, lime, amber);
        var hex = choice == blue ? "#75D9FF" : choice == lime ? "#C5F65B" : choice == amber ? "#FFC375" : null;
        if (hex == null) return;
        Preferences.Default.Set("accentV2",hex);
        Show(tab);
    }

    Button Link(string title, int destination, bool primary = false) =>
        Ui.Action(title, () => { Show(destination); return Task.CompletedTask; }, primary);
    Task Edit(Setup? s = null, string? focus = null) =>
        Navigation.PushAsync(new EditPage(repository, s == null ? Universal : Model(s), s, focus));
    static Setup Copy(Setup s) => s with { Id = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow, Name = Ui.Name(s) + " · kopia" };
    Button NewSetup() => Ui.Action("+  " + AppSettings.T("Nowy setup", "New setup"), () => Edit(), true);

    void Home()
    {
        if (AppInfo.Current.PackageName.EndsWith(".workshop", StringComparison.Ordinal))
            body.Add(Ui.Highlight(AppSettings.T("WERSJA TESTOWA   ·   Osobny garaż", "TEST VERSION   ·   Separate garage"), 13));
        var hero = new VerticalStackLayout { Spacing = 6 };
        hero.Add(Ui.Highlight(active == null ? AppSettings.T("RC DRIFT   /   1:10", "RC DRIFT   /   1:10") : AppSettings.T("AKTYWNE PODWOZIE", "ACTIVE CHASSIS"),12));
        hero.Add(Ui.Text(active == null ? AppSettings.T("Twój pierwszy setup", "Your first setup") : Car(active), 25, true));
        hero.Add(WorkshopArt.View(-1,Ui.Accent));
        if (active is Setup s)
        {
            hero.Add(Ui.Text(Ui.Name(s),18,true));
            hero.Add(Ui.Text(SetupForm.Fdr(s, Model(s).Template)));
            hero.Add(Link(AppSettings.T("Otwórz setup   →", "Open setup   →"),1));
        }
        else hero.Add(NewSetup());
        body.Add(Ui.Card(hero));
        body.Add(Ui.Text(AppSettings.T("Szybkie akcje", "Quick actions"),20,true));
        body.Add(Ui.Row(Link(AppSettings.T("Zmierz kąt", "Measure angle"),2,true), active is Setup a && Current(a)
            ? Ui.Action(AppSettings.T("Udostępnij", "Share"), () => Export(a)) : Link(AppSettings.T("Odkrywaj", "Discover"),3)));
        if (active != null) Preview(body,active);
        else body.Add(Link(AppSettings.T("Importuj setup od kierowcy", "Import setup from a driver"),3));
    }

    static void Preview(VerticalStackLayout target, Setup s)
    {
        string Get(string id, string unit = "") => unit == "°"
            ? AppSettings.Angle(s.Values.GetValueOrDefault(id))
            : s.Values.TryGetValue(id,out var v) ? v + unit : "—";
        var table = new VerticalStackLayout { Spacing = 14 };
        table.Add(Ui.Row(Ui.Text(AppSettings.T("Parametr", "Parameter"),13),Ui.Highlight(AppSettings.T("Przód", "Front")),Ui.Highlight(AppSettings.T("Tył", "Rear"))));
        void Pair(string title,string front,string rear) =>
            table.Add(Ui.Row(Ui.Text(title,14),Ui.Text(front,14,true),Ui.Text(rear,14,true)));
        Pair("Camber", Get("camber_front_deg","°"),Get("camber_rear_deg","°"));
        Pair(AppSettings.T("Zbieżność / koło", "Toe / wheel"),Get("toe_front_per_wheel_deg","°"),Get("toe_rear_per_wheel_deg","°"));
        Pair(AppSettings.T("Sprężyny", "Springs"),Get("spring_front"),Get("spring_rear"));
        Pair(AppSettings.T("Olej", "Oil"),Get("shock_oil_front"),Get("shock_oil_rear"));
        target.Add(Ui.Card(table));
    }

    void Setups()
    {
        if (active is not Setup s) { body.Add(NewSetup()); body.Add(Link(AppSettings.T("Importuj setup", "Import setup"),3)); return; }
        body.Add(Ui.Highlight(Car(s)));
        body.Add(Ui.Text(Ui.Name(s),21,true));
        if (Current(s))
        {
            body.Add(Ui.Row(Ui.Action(AppSettings.T("Geometria", "Geometry"),()=>Edit(s,AppSettings.T("Geometria", "Geometry"))), Ui.Action(AppSettings.T("Zawieszenie", "Suspension"),()=>Edit(s,AppSettings.T("Zawieszenie", "Suspension")))));
            Preview(body,s);
            body.Add(Ui.Action(AppSettings.T("Edytuj setup", "Edit setup"),()=>Edit(s),true));
            body.Add(Ui.Row(Ui.Action(AppSettings.T("Nowa wersja", "New version"),()=>Edit(Copy(s))),Ui.Action(AppSettings.T("Udostępnij", "Share"),()=>Export(s))));
        }
        else body.Add(Ui.Text(AppSettings.T("Starsza wersja szablonu. Edycja zablokowana.", "Older template version. Editing locked.")));
        body.Add(Ui.Action(AppSettings.T("Porównaj konfiguracje", "Compare configurations"),()=>Compare()));
        body.Add(Ui.Text(AppSettings.T("Historia podwozia", "Chassis history"),20,true));
        foreach (var record in items.Where(x => Car(x) == Car(s))) Record(record);
    }

    void Garage()
    {
        body.Add(NewSetup());
        body.Add(Ui.Action(AppSettings.T("Porównaj konfiguracje", "Compare configurations"),()=>Compare()));
        if (items.Count == 0) body.Add(Ui.Text(AppSettings.T("Zapisane konfiguracje pojawią się tutaj.", "Saved configurations will appear here.")));
        foreach (var group in items.GroupBy(Car))
        {
            body.Add(Ui.Highlight(group.Key + "   ·   " + group.Count(),18));
            foreach (var item in group) Record(item);
        }
    }

    void Record(Setup s)
    {
        var info = new VerticalStackLayout { Spacing = 8 };
        info.Add(Ui.Text(Ui.Name(s),18,true));
        info.Add(Ui.Text($"{s.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}   ·   {s.Values.GetValueOrDefault("track_surface") ?? AppSettings.T("Brak nawierzchni", "No surface")}",13));
        info.Add(Ui.Row(Ui.Action(s.Id == active?.Id ? AppSettings.T("Aktywny", "Active") : AppSettings.T("Otwórz", "Open"), () =>
        {
            Preferences.Default.Set("activeSetup", s.Id.ToString());
            active = s;
            Show(1);
            return Task.CompletedTask;
        }, s.Id == active?.Id), Ui.Action(AppSettings.T("Więcej", "More"), async () =>
        {
            string cancel = AppSettings.T("Anuluj", "Cancel"), edit = AppSettings.T("Edytuj", "Edit"),
                copy = AppSettings.T("Utwórz kopię", "Make a copy"), share = AppSettings.T("Udostępnij", "Share"),
                delete = AppSettings.T("Usuń", "Delete");
            var choice = await DisplayActionSheetAsync(Ui.Name(s), cancel, delete,
                Current(s) ? new[] { edit, copy, share } : Array.Empty<string>());
            if (choice == edit) await Edit(s);
            if (choice == copy) await Edit(Copy(s));
            if (choice == share) await Export(s);
            if (choice == delete && await DisplayAlertAsync(AppSettings.T("Usunąć konfigurację?", "Delete this configuration?"), Ui.Name(s), delete, cancel))
            {
                try { await Task.Run(()=>repository.Delete(s.Id)); await Refresh(); }
                catch (Exception e) { await DisplayAlertAsync(AppSettings.T("Błąd usuwania", "Delete error"), e.Message, "OK"); }
            }
        })));
        body.Add(Ui.Card(info));
    }

    async Task Compare(Setup? other = null)
    {
        var options = items.Where(Current).OrderByDescending(s => s.Id == active?.Id)
            .Select(s => (Model: Model(s), Record:s)).ToList();
        if (other != null)
        {
            options.RemoveAll(x => x.Record.Id == other.Id);
            options.Insert(Math.Min(1,options.Count),(Model(other),other));
        }
        if (options.Count < 2) { await DisplayAlertAsync(AppSettings.T("Porównanie", "Compare"), AppSettings.T("Potrzebujesz dwóch konfiguracji.", "You need two configurations."), "OK"); return; }
        await Navigation.PushAsync(new ComparisonPage(options));
    }

    readonly Dictionary<Guid,Dictionary<string,string>> sessions = new();

    void Measurements()
    {
        var key = active?.Id ?? Guid.Empty;
        if (!sessions.TryGetValue(key, out var readings)) sessions[key] = readings = new();
        body.Add(Ui.Highlight(active is Setup current ? Car(current) + "   ·   " + Ui.Name(current) : AppSettings.T("Nowy setup", "New setup")));
        body.Add(Ui.Text(AppSettings.T("Przyłóż płaską krawędź telefonu bezpośrednio do opony.", "Press the flat edge of the phone directly against the tyre.")));
        var fields = Universal.Template.Fields.Where(f => f.Id is "camber_front_deg" or "camber_rear_deg"
            or "toe_front_per_wheel_deg" or "toe_rear_per_wheel_deg" or "caster_front_deg" or "ackermann_deg").ToList();
        foreach (var field in fields)
        {
            var id = field.Id;
            var title = AppSettings.Label(field);
            var label = id == "ackermann_deg" ? AppSettings.T("Ackermann i maks. skręt", "Ackermann and max. steering") : id == "caster_front_deg" ? AppSettings.T("Caster przód", "Front caster") : title;
            if (readings.TryGetValue(id,out var value)) label += "   ·   " + AppSettings.Angle(value);
            body.Add(Ui.Action(label, () =>
            {
                void Accept(string result) => readings[id] = result;
                Page sensor = id.StartsWith("camber") ? new CamberPage(title,Accept) :
                    id == "caster_front_deg" ? new CasterPage(Accept) :
                    new SteeringPage(title,id=="ackermann_deg",Accept);
                return Navigation.PushAsync(sensor);
            }));
        }
        if (readings.Count == 0) return;
        body.Add(Ui.Text(AppSettings.T("Wyniki pozostają w tej sesji do wyczyszczenia.", "Results stay in this session until cleared."),13));
        body.Add(Ui.Action(AppSettings.T("Przenieś do nowej wersji", "Move to a new version"),() =>
        {
            var draft = active is Setup s && Current(s) && s.TemplateId == Universal.Template.Id
                ? Copy(s) : new Setup(Guid.NewGuid(), Universal.Template.Id, Universal.Template.Version,
                    new Dictionary<string,string>(),DateTimeOffset.UtcNow,AppSettings.T("Pomiar", "Measure"));
            var values = new Dictionary<string,string>(draft.Values);
            foreach (var pair in readings) values[pair.Key] = pair.Value;
            return Edit(draft with { Values = values },AppSettings.T("Geometria", "Geometry"));
        },true));
        body.Add(Ui.Action(AppSettings.T("Wyczyść wyniki", "Clear results"),()=> { readings.Clear(); Show(2); return Task.CompletedTask; }));
    }
}
