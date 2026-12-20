using System.Text;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using RCsetup.Data;
using RCsetup.Domain;
using RCsetup.Logic;

namespace RCsetup;

/// <summary>Ekran ustawień: język, jednostki kąta, kopia zapasowa, informacje o aplikacji.</summary>
public sealed class SettingsPage : ContentPage
{
    const string PrivacyUrl = "https://olimek.github.io/RCsetup/privacy.html";
    const string LicenseUrl = "https://github.com/olimek/RCsetup/blob/main/LICENSE";
    readonly SetupRepository repository;
    readonly VerticalStackLayout body = new() { Padding = 18, Spacing = 13 };

    public SettingsPage(SetupRepository repository)
    {
        this.repository = repository;
        BackgroundColor = Ui.Paper;
        Content = new ScrollView { Content = body };
        Build();
    }

    void Build()
    {
        Title = AppSettings.T("Ustawienia", "Settings");
        body.Clear();
        bool en = AppSettings.English;
        bool rad = AppSettings.Radians;

        body.Add(Ui.Text(AppSettings.T("Ustawienia", "Settings"), 29, true));

        body.Add(Ui.Text(AppSettings.T("Język", "Language"), 20, true));
        body.Add(Ui.Row(
            Ui.Action("Polski", () => SetLanguage("pl"), !en),
            Ui.Action("English", () => SetLanguage("en"), en)));

        body.Add(Ui.Text(AppSettings.T("Jednostka kąta", "Angle unit"), 20, true));
        body.Add(Ui.Text(AppSettings.T("Dotyczy zapisanych wyników i pomiarów. Pomiary na żywo pokazują stopnie.",
            "Applies to saved results and measurements. Live meters show degrees."), 13));
        body.Add(Ui.Row(
            Ui.Action(AppSettings.T("Stopnie (°)", "Degrees (°)"), () => SetAngleUnit("deg"), !rad),
            Ui.Action(AppSettings.T("Radiany (rad)", "Radians (rad)"), () => SetAngleUnit("rad"), rad)));

        body.Add(Ui.Text(AppSettings.T("Kopia zapasowa", "Backup"), 20, true));
        body.Add(Ui.Text(AppSettings.T(
            "Jeden plik JSON ze wszystkimi setupami z garażu. Przywracanie dodaje lub aktualizuje setupy o tych samych ID.",
            "One JSON file with all garage setups. Restoring adds or updates setups with the same IDs."), 13));
        body.Add(Ui.Row(
            Ui.Action(AppSettings.T("Zapisz kopię", "Save backup"), ExportAll, true),
            Ui.Action(AppSettings.T("Przywróć", "Restore"), ImportAll)));

        body.Add(Ui.Text(AppSettings.T("O aplikacji", "About"), 20, true));
        body.Add(Ui.Card(new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                Ui.Text("RCsetup", 18, true),
                Ui.Text(AppSettings.T("Wersja ", "Version ") + AppInfo.Current.VersionString, 14),
                Ui.Text(AppSettings.T("Licencja: MIT (wolne oprogramowanie, kod źródłowy na GitHub)",
                    "License: MIT (free software, source code on GitHub)"), 14),
            }
        }));
        body.Add(Ui.Action(AppSettings.T("Polityka prywatności", "Privacy policy"), () => Open(PrivacyUrl)));
        body.Add(Ui.Action(AppSettings.T("Pełny tekst licencji", "Full license text"), () => Open(LicenseUrl)));
    }

    Task SetLanguage(string code)
    {
        Preferences.Default.Set(AppSettings.LanguageKey, code);
        Build();
        return Task.CompletedTask;
    }

    Task SetAngleUnit(string unit)
    {
        Preferences.Default.Set(AppSettings.AngleUnitKey, unit);
        Build();
        return Task.CompletedTask;
    }

    async Task Open(string url)
    {
        try { await Launcher.Default.OpenAsync(new Uri(url)); }
        catch (Exception ex) { await DisplayAlertAsync(AppSettings.T("Błąd", "Error"), ex.Message, "OK"); }
    }

    async Task ExportAll()
    {
        try
        {
            var all = await Task.Run(() => repository.ListAll());
            if (all.Count == 0)
            {
                await DisplayAlertAsync(AppSettings.T("Brak setupów", "No setups"),
                    AppSettings.T("Nie ma czego zapisać.", "Nothing to save."), "OK");
                return;
            }
            if (!await DisplayAlertAsync(AppSettings.T("Zapisać kopię?", "Save backup?"),
                AppSettings.T($"Plik zawiera {all.Count} setupów wraz z autorami, kierowcami, torami i notatkami.",
                    $"The file contains {all.Count} setups with authors, drivers, tracks and notes."),
                AppSettings.T("Udostępnij", "Share"), AppSettings.T("Anuluj", "Cancel"))) return;
            var path = Path.Combine(FileSystem.CacheDirectory, $"RCsetup-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
            await File.WriteAllTextAsync(path, SetupExchange.WriteBackup(all), Encoding.UTF8);
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "RCsetup backup", File = new ShareFile(path, "application/json")
            });
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(AppSettings.T("Błąd kopii", "Backup error"), ex.Message, "OK");
        }
    }

    async Task ImportAll()
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = AppSettings.T("Wybierz kopię RCsetup (.json)", "Choose RCsetup backup (.json)")
            });
            if (file is null) return;
            using var source = await file.OpenReadAsync();
            var bytes = new byte[SetupExchange.BackupLimit + 1];
            int count = await source.ReadAtLeastAsync(bytes.AsMemory(), bytes.Length, false);
            if (count > SetupExchange.BackupLimit) throw new InvalidDataException(AppSettings.T("Maksymalny rozmiar kopii to 4 MiB.", "Maximum backup size is 4 MiB."));
            var text = Encoding.UTF8.GetString(bytes, 0, count);
            var templates = Chassis.Discover().Select(x => x.Template).ToList();
            var setups = SetupExchange.ReadBackup(text, templates);
            await Task.Run(() =>
            {
                foreach (var setup in setups) repository.Save(setup);
            });
            await DisplayAlertAsync(AppSettings.T("Przywrócono", "Restored"),
                AppSettings.T($"Setupów w kopii: {setups.Count}.", $"Setups in backup: {setups.Count}."), "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(AppSettings.T("Nie można przywrócić kopii", "Cannot restore backup"),
                ex is InvalidDataException ? ex.Message : AppSettings.T(
                    "Wybierz plik kopii zapisany w RCsetup.", "Choose a backup file saved by RCsetup."), "OK");
        }
    }
}
