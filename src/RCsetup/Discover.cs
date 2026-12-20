using RCsetup.Domain;
using RCsetup.Logic;
using Microsoft.Maui.ApplicationModel.DataTransfer;

namespace RCsetup;

public sealed partial class MainPage
{
    readonly List<Setup> inbox = [];
    int feed;

    async Task Export(Setup setup)
    {
        try
        {
            if (!await DisplayAlertAsync("Udostępnić setup?", "Plik JSON zawiera wszystkie zapisane pola, w tym autora, kierowcę, tor i notatki. Odbiorca może zaimportować kopię w RCsetup.", "Udostępnij", "Anuluj")) return;
            var path = Path.Combine(FileSystem.CacheDirectory, $"RCsetup-{Guid.NewGuid():N}.json");
            await File.WriteAllTextAsync(path,SetupExchange.Write(setup));
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = Ui.Name(setup), File = new ShareFile(path,"application/json")
            });
        }
        catch (Exception ex) { await DisplayAlertAsync("Błąd eksportu",ex.Message,"OK"); }
    }

    async Task Import()
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Wybierz setup RCsetup (.json)" });
            if (file is null) return;
            using var source = await file.OpenReadAsync();
            var bytes = new byte[SetupExchange.Limit + 1];
            int count = await source.ReadAtLeastAsync(bytes.AsMemory(),bytes.Length,false);
            if (count > SetupExchange.Limit) throw new InvalidDataException("Maksymalny rozmiar to 256 KiB.");
            var setup = SetupExchange.Read(System.Text.Encoding.UTF8.GetString(bytes,0,count),catalog.Select(x=>x.Template));
            inbox.Insert(0,setup);
            feed = 1;
            Show(3);
            await Details(setup);
        }
        catch (Exception e)
        {
            await DisplayAlertAsync("Nie można wczytać setupu",e is InvalidDataException ? e.Message : "Wybierz poprawny plik JSON wyeksportowany z RCsetup.","OK");
        }
    }

    Setup Example(string model, string name, string surface,string front,string rear) =>
        new(Guid.NewGuid(),Universal.Template.Id, Universal.Template.Version, new Dictionary<string,string>
        {
            ["chassis_model"]=model, ["track_surface"]=surface, ["camber_front_deg"]=front,
            ["camber_rear_deg"]=rear, ["toe_front_per_wheel_deg"]="-1", ["toe_rear_per_wheel_deg"]="2",
            ["shock_oil_front"]="300 cSt", ["shock_oil_rear"]="250 cSt",
            ["spring_front"]="Medium", ["spring_rear"]="Soft"
        },DateTimeOffset.UtcNow,name);

    void Discover()
    {
        body.Add(Ui.Text("Wymiana setupów przez pliki JSON. Katalog działa lokalnie.",14));
        body.Add(Ui.Row(Ui.Action("Importuj",Import,true),Ui.Action("Udostępnij",async () =>
        {
            var records = items.Where(Current).ToArray();
            if (records.Length == 0) { await DisplayAlertAsync("Brak setupów","Najpierw zapisz konfigurację.","OK"); return; }
            var labels = records.Select((x,i)=>$"{i+1}. {Car(x)} · {Ui.Name(x)}").ToArray();
            int idx = Array.IndexOf(labels,await DisplayActionSheetAsync("Wybierz setup","Anuluj",null,labels));
            if (idx >= 0) await Export(records[idx]);
        })));
        body.Add(Ui.Row(new[] { "Przykłady","Odebrane","Moje" }.Select((title,i) =>
            (View)Ui.Action(title,()=> { feed = i; Show(3); return Task.CompletedTask; },feed==i)).ToArray()));
        var query = Ui.Input("Szukaj podwozia, toru lub kierowcy");
        body.Add(query);
        var list = new VerticalStackLayout { Spacing = 12 };
        List<Setup> source = feed switch
        {
            1 => inbox,
            2 => items.Where(Current).ToList(),
            _ => [Example("Yokomo YD-2","Płynne przejścia","Beton","-7","-1.5"),
                Example("Rêve D RDX","Szybkie łuki","P-Tile","-6","-2"),
                Example("Rêve D MC-III","Techniczny tor","Płytki","-6.5","-1")]
        };
        var surface = Ui.Select("Nawierzchnia");
        surface.Items.Add("Wszystkie nawierzchnie");
        foreach (var value in source.Select(x=>x.Values.GetValueOrDefault("track_surface")).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct())
            surface.Items.Add(value!);
        surface.SelectedIndex = 0;
        body.Add(surface);
        body.Add(list);
        void Filter()
        {
            list.Clear();
            if (feed==1) list.Add(Ui.Text("Odebrane pliki są dostępne w tej sesji. Zapisz kopię, aby zachować setup w garażu.",13));
            int shown = 0;
            foreach (var s in source.OrderByDescending(x=>active != null && Car(x)==Car(active)))
            {
                var track = s.Values.GetValueOrDefault("track_surface") ?? "Brak nawierzchni";
                if (surface.SelectedIndex>0 && surface.SelectedItem as string != track) continue;
                if (!(Car(s)+" "+Ui.Name(s)+" "+s.Author+" "+string.Join(" ",s.Values.Values)).Contains(query.Text?.Trim() ?? "",StringComparison.OrdinalIgnoreCase)) continue;
                shown++;
                var stack = new VerticalStackLayout { Spacing=10 };
                stack.Add(Ui.Highlight(Car(s)+"   ·   "+track,13));
                stack.Add(Ui.Text(Ui.Name(s),20,true));
                if (feed==0) stack.Add(Ui.Text("Przykładowe ustawienia",13));
                if (!string.IsNullOrWhiteSpace(s.Author)) stack.Add(Ui.Text("Autor: " + s.Author));
                if (s.Values.TryGetValue("driver", out var driver)) stack.Add(Ui.Text(driver));
                stack.Add(Ui.Text($"Camber P / T     {AppSettings.Angle(s.Values.GetValueOrDefault("camber_front_deg"))}   /   {AppSettings.Angle(s.Values.GetValueOrDefault("camber_rear_deg"))}"));
                stack.Add(Ui.Row(Ui.Action("Szczegóły",()=>Details(s)),feed==2
                    ? Ui.Action("Udostępnij",()=>Export(s)) : Ui.Action("Kopiuj",()=>Edit(Copy(s)))));
                list.Add(Ui.Card(stack));
            }
            if (shown==0) list.Add(Ui.Text("Brak pasujących konfiguracji."));
        }
        query.TextChanged += (_,_)=>Filter();
        surface.SelectedIndexChanged += (_,_)=>Filter();
        Filter();
    }

    Task Details(Setup s)
    {
        var stack = new VerticalStackLayout { Spacing=12, Padding=18 };
        stack.Add(Ui.Highlight(Car(s)));
        stack.Add(Ui.Text(Ui.Name(s),24,true));
        if (!string.IsNullOrWhiteSpace(s.Author)) stack.Add(Ui.Text("Autor: " + s.Author));
        stack.Add(Ui.Action("Kopiuj do garażu",()=>Edit(Copy(s)),true));
        stack.Add(Ui.Action("Porównaj",()=>Compare(s)));
        foreach (var f in Model(s).Template.Fields)
            if (s.Values.TryGetValue(f.Id,out var value))
                stack.Add(Ui.Card(Ui.Row(Ui.Text(f.Labels["pl"]),Ui.Text(value+" "+f.Unit,15,true))));
        return Navigation.PushAsync(new ContentPage { Title="Szczegóły", BackgroundColor=Ui.Paper, Content=new ScrollView { Content=stack } });
    }
}
