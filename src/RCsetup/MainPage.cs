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
    string[] tabs => AppSettings.English
        ? new[] { "Start", "Setup", "Measure", "Discover", "Garage" }
        : new[] { "Start", "Setup", "Pomiar", "Odkrywaj", "Garaż" };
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
            body.Add(Ui.Action("Spróbuj ponownie", Refresh));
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
        var choice = await DisplayActionSheetAsync("Kolor akcentu", "Anuluj", null, "Błękit", "Limonka", "Bursztyn");
        var hex = choice switch { "Błękit" => "#75D9FF", "Limonka" => "#C5F65B", "Bursztyn" => "#FFC375", _ => null };
        if (hex == null) return;
        Preferences.Default.Set("accentV2",hex);
        Show(tab);
    }

    Button Link(string title, int destination, bool primary = false) =>
        Ui.Action(title, () => { Show(destination); return Task.CompletedTask; }, primary);
    Task Edit(Setup? s = null, string? focus = null) =>
        Navigation.PushAsync(new EditPage(repository, s == null ? Universal : Model(s), s, focus));
    static Setup Copy(Setup s) => s with { Id = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow, Name = Ui.Name(s) + " · kopia" };
    Button NewSetup() => Ui.Action("+  Nowy setup", () => Edit(), true);

    void Home()
    {
        if (AppInfo.Current.PackageName.EndsWith(".workshop", StringComparison.Ordinal))
            body.Add(Ui.Highlight("WERSJA TESTOWA   ·   Osobny garaż", 13));
        var hero = new VerticalStackLayout { Spacing = 6 };
        hero.Add(Ui.Highlight(active == null ? "RC DRIFT   /   1:10" : "AKTYWNE PODWOZIE",12));
        hero.Add(Ui.Text(active == null ? "Twój pierwszy setup" : Car(active), 25, true));
        hero.Add(WorkshopArt.View(-1,Ui.Accent));
        if (active is Setup s)
        {
            hero.Add(Ui.Text(Ui.Name(s),18,true));
            hero.Add(Ui.Text(SetupForm.Fdr(s, Model(s).Template)));
            hero.Add(Link("Otwórz setup   →",1));
        }
        else hero.Add(NewSetup());
        body.Add(Ui.Card(hero));
        body.Add(Ui.Text("Szybkie akcje",20,true));
        body.Add(Ui.Row(Link("Zmierz kąt",2,true), active is Setup a && Current(a)
            ? Ui.Action("Udostępnij", () => Export(a)) : Link("Odkrywaj",3)));
        if (active != null) Preview(body,active);
        else body.Add(Link("Importuj setup od kierowcy",3));
    }

    static void Preview(VerticalStackLayout target, Setup s)
    {
        string Get(string id, string unit = "") => unit == "°"
            ? AppSettings.Angle(s.Values.GetValueOrDefault(id))
            : s.Values.TryGetValue(id,out var v) ? v + unit : "—";
        var table = new VerticalStackLayout { Spacing = 14 };
        table.Add(Ui.Row(Ui.Text("Parametr",13),Ui.Highlight("Przód"),Ui.Highlight("Tył")));
        void Pair(string title,string front,string rear) =>
            table.Add(Ui.Row(Ui.Text(title,14),Ui.Text(front,14,true),Ui.Text(rear,14,true)));
        Pair("Camber", Get("camber_front_deg","°"),Get("camber_rear_deg","°"));
        Pair("Toe / koło",Get("toe_front_per_wheel_deg","°"),Get("toe_rear_per_wheel_deg","°"));
        Pair("Sprężyny",Get("spring_front"),Get("spring_rear"));
        Pair("Olej",Get("shock_oil_front"),Get("shock_oil_rear"));
        target.Add(Ui.Card(table));
    }

    void Setups()
    {
        if (active is not Setup s) { body.Add(NewSetup()); body.Add(Link("Importuj setup",3)); return; }
        body.Add(Ui.Highlight(Car(s)));
        body.Add(Ui.Text(Ui.Name(s),21,true));
        if (Current(s))
        {
            body.Add(Ui.Row(Ui.Action("Geometria",()=>Edit(s,"Geometria")), Ui.Action("Zawieszenie",()=>Edit(s,"Zawieszenie"))));
            Preview(body,s);
            body.Add(Ui.Action("Edytuj setup",()=>Edit(s),true));
            body.Add(Ui.Row(Ui.Action("Nowa wersja",()=>Edit(Copy(s))),Ui.Action("Udostępnij",()=>Export(s))));
        }
        else body.Add(Ui.Text("Starsza wersja szablonu. Edycja zablokowana."));
        body.Add(Ui.Action("Porównaj konfiguracje",()=>Compare()));
        body.Add(Ui.Text("Historia podwozia",20,true));
        foreach (var record in items.Where(x => Car(x) == Car(s))) Record(record);
    }

    void Garage()
    {
        body.Add(NewSetup());
        body.Add(Ui.Action("Porównaj konfiguracje",()=>Compare()));
        if (items.Count == 0) body.Add(Ui.Text("Zapisane konfiguracje pojawią się tutaj."));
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
        info.Add(Ui.Text($"{s.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}   ·   {s.Values.GetValueOrDefault("track_surface") ?? "Brak nawierzchni"}",13));
        info.Add(Ui.Row(Ui.Action(s.Id == active?.Id ? "Aktywny" : "Otwórz", () =>
        {
            Preferences.Default.Set("activeSetup", s.Id.ToString());
            active = s;
            Show(1);
            return Task.CompletedTask;
        }, s.Id == active?.Id), Ui.Action("Więcej", async () =>
        {
            var choice = await DisplayActionSheetAsync(Ui.Name(s),"Anuluj","Usuń",
                Current(s) ? new[] { "Edytuj","Utwórz kopię","Udostępnij" } : Array.Empty<string>());
            if (choice == "Edytuj") await Edit(s);
            if (choice == "Utwórz kopię") await Edit(Copy(s));
            if (choice == "Udostępnij") await Export(s);
            if (choice == "Usuń" && await DisplayAlertAsync("Usunąć konfigurację?", Ui.Name(s),"Usuń","Anuluj"))
            {
                try { await Task.Run(()=>repository.Delete(s.Id)); await Refresh(); }
                catch (Exception e) { await DisplayAlertAsync("Błąd usuwania",e.Message,"OK"); }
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
        if (options.Count < 2) { await DisplayAlertAsync("Porównanie","Potrzebujesz dwóch konfiguracji.","OK"); return; }
        await Navigation.PushAsync(new ComparisonPage(options));
    }

    readonly Dictionary<Guid,Dictionary<string,string>> sessions = new();

    void Measurements()
    {
        var key = active?.Id ?? Guid.Empty;
        if (!sessions.TryGetValue(key, out var readings)) sessions[key] = readings = new();
        body.Add(Ui.Highlight(active is Setup current ? Car(current) + "   ·   " + Ui.Name(current) : "Nowy setup"));
        body.Add(Ui.Text("Przyłóż płaską krawędź telefonu bezpośrednio do opony."));
        var fields = Universal.Template.Fields.Where(f => f.Id is "camber_front_deg" or "camber_rear_deg"
            or "toe_front_per_wheel_deg" or "toe_rear_per_wheel_deg" or "caster_front_deg" or "ackermann_deg").ToList();
        foreach (var field in fields)
        {
            var id = field.Id;
            var title = field.Labels["pl"];
            var label = id == "ackermann_deg" ? "Ackermann i maks. skręt" : id == "caster_front_deg" ? "Caster przód" : title;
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
        body.Add(Ui.Text("Wyniki pozostają w tej sesji do wyczyszczenia.",13));
        body.Add(Ui.Action("Przenieś do nowej wersji",() =>
        {
            var draft = active is Setup s && Current(s) && s.TemplateId == Universal.Template.Id
                ? Copy(s) : new Setup(Guid.NewGuid(), Universal.Template.Id, Universal.Template.Version,
                    new Dictionary<string,string>(),DateTimeOffset.UtcNow,"Pomiar");
            var values = new Dictionary<string,string>(draft.Values);
            foreach (var pair in readings) values[pair.Key] = pair.Value;
            return Edit(draft with { Values = values },"Geometria");
        },true));
        body.Add(Ui.Action("Wyczyść wyniki",()=> { readings.Clear(); Show(2); return Task.CompletedTask; }));
    }
}
