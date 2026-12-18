using RCsetup.Data;
using RCsetup.Domain;
using RCsetup.Logic;

namespace RCsetup;

internal sealed class EditPage : ContentPage
{
    private readonly SetupRepository repository;
    private readonly ChassisTemplate template;
    private readonly Setup original;
    private readonly Dictionary<string, string> draft;
    private readonly Entry name = Ui.Input("Np. Beton • trening 01");
    private readonly Entry author = Ui.Input("Imię lub pseudonim (opcjonalnie)");
    private readonly Picker section = Ui.Select("Sekcja");
    private readonly VerticalStackLayout fields = new() { Spacing = 14 };
    private readonly Label fdr = Ui.Text("", 16, true);
    private readonly ScrollView scroll = new();
    private readonly string[] sections;
    private bool saving;

    public EditPage(SetupRepository repository, Chassis chassis, Setup? setup, string? focus = null)
    {
        this.repository = repository;
        template = chassis.Template;
        original = setup ?? new Setup(Guid.NewGuid(), template.Id, template.Version,
            new Dictionary<string, string>(), DateTimeOffset.UtcNow);
        draft = new(original.Values);
        name.Text = original.Name;
        author.Text = original.Author;
        author.MaxLength = 80;
        Title = chassis.Name;
        BackgroundColor = Ui.Paper;
        sections = template.Fields.Select(f => Group(f.Id, f.Section)).Distinct().ToArray();
        section.ItemsSource = sections.Select(s => s switch
        {
            "General" => "Ogólne", "Drive" => "Napęd", "Front" => "Przód", "Rear" => "Tył",
            "Front shock" => "Amortyzatory przednie", "Rear shock" => "Amortyzatory tylne",
            "Chassis" => "Podwozie", "Wheel" => "Koła", "Electrical" => "Elektronika i napęd",
            _ => s
        }).ToList();
        var model = new VerticalStackLayout { Spacing = 6, IsVisible = template.Id == "universal-drift" };
        if (model.IsVisible)
        {
            Title = "Setup";
            var picker = Ui.Select("Wybierz podwozie");
            var options = new[] { "Rêve D RDX", "Rêve D MC-III", "Yokomo YD-2", "Yokomo RD2.0",
                "MST RMX 2.5", "3Racing Sakura D5", "Inne / własne" };
            picker.ItemsSource = options;
            var custom = Ui.Input("Producent i model");
            var current = draft.GetValueOrDefault("chassis_model");
            var index = Array.IndexOf(options, current);
            custom.IsVisible = index < 0 && current != null;
            if (custom.IsVisible) custom.Text = current;
            picker.SelectedIndex = custom.IsVisible ? options.Length - 1 : index;
            custom.TextChanged += (_, e) => { if (custom.IsVisible) Change("chassis_model", e.NewTextValue); };
            picker.SelectedIndexChanged += (_, _) =>
            {
                custom.IsVisible = picker.SelectedIndex == options.Length - 1;
                Change("chassis_model", custom.IsVisible ? custom.Text : picker.SelectedItem as string);
            };
            model.Add(Ui.Text("Podwozie", 17, true));
            model.Add(picker);
            model.Add(custom);
        }
        scroll.Content = new VerticalStackLayout
        {
            Padding = 16, Spacing = 12,
            Children = { Ui.Text("Nazwa konfiguracji", 17, true), name, Ui.Text("Autor", 17, true), author, model, fdr,
                Ui.Row(Shortcut("Geometria"), Shortcut("Zawieszenie")), section, Ui.Card(fields) }
        };
        var save = Ui.Action("Zapisz konfigurację", Save, true);
        Content = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) },
            Children = { scroll, save }
        };
        save.Margin = new Thickness(16, 8);
        Grid.SetRow(save, 1);
        section.SelectedIndexChanged += (_, _) => Render();
        section.SelectedIndex = Math.Max(0, Array.IndexOf(sections, focus));
        fdr.IsVisible = template.Fields.Any(f => f.Id == "spur_teeth");
        if (fdr.IsVisible) UpdateFdr();
    }

    private Button Shortcut(string label)
    {
        var button = Ui.Action(label, () =>
        {
            section.SelectedIndex = Array.IndexOf(sections, label);
            return Task.CompletedTask;
        });
        button.IsVisible = sections.Contains(label);
        return button;
    }

    private static string Group(string id, string fallback) => id switch
    {
        "camber_front_deg" or "camber_rear_deg" or "toe_front_per_wheel_deg" or
        "toe_rear_per_wheel_deg" or "caster_front_deg" or "ackermann_deg" or
        "camber_front_left_deg" or "camber_front_right_deg" or "camber_rear_left_deg" or
        "camber_rear_right_deg" or "caster_front_left_deg" or "caster_front_right_deg" => "Geometria",
        "spring_front" or "spring_rear" or "shock_oil_front" or "shock_oil_rear" => "Zawieszenie",
        _ => fallback
    };

    private void UpdateFdr()
    {
        var normalized = new Dictionary<string, string>();
        foreach (var f in template.Fields.Where(f => f.Id is "chassis_model" or "internal_ratio" or "spur_teeth" or "pinion_teeth"))
        {
            if (!draft.TryGetValue(f.Id, out var raw)) continue;
            if (!SetupForm.Normalize(f, raw, out var value)) { fdr.Text = "FDR  —"; return; }
            normalized[f.Id] = value;
        }
        fdr.Text = SetupForm.Fdr(original with { Values = normalized }, template);
    }

    private void Change(string id, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) draft.Remove(id);
        else draft[id] = value;
        if (id is "chassis_model" or "internal_ratio" or "spur_teeth" or "pinion_teeth") UpdateFdr();
    }

    private void Render()
    {
        fields.Clear();
        if (section.SelectedIndex < 0) return;
        if (sections[section.SelectedIndex] == "Zawieszenie" && template.Id == "universal-drift")
        {
            Entry Axis(string key, string example)
            {
                var entry = Ui.Input(example);
                entry.Text = draft.GetValueOrDefault(key);
                entry.TextChanged += (_, e) => Change(key, e.NewTextValue);
                return entry;
            }
            fields.Add(Ui.Row(Ui.Highlight("PRZÓD"), Ui.Highlight("TYŁ")));
            fields.Add(Ui.Text("Sprężyny", 16, true));
            fields.Add(Ui.Row(Axis("spring_front", "Np. Medium"), Axis("spring_rear", "Np. Soft")));
            fields.Add(Ui.Text("Olej amortyzatorów", 16, true));
            fields.Add(Ui.Row(Axis("shock_oil_front", "Np. 300 cSt"), Axis("shock_oil_rear", "Np. 250 cSt")));
            fields.Add(Ui.Text("Jedna lepkość dla obu amortyzatorów danej osi.", 13));
            return;
        }
        foreach (var f in template.Fields.Where(f => Group(f.Id, f.Section) == sections[section.SelectedIndex]))
        {
            if (f.Id == "chassis_model") continue;
            draft.TryGetValue(f.Id, out var value);
            var group = new VerticalStackLayout { Spacing = 3 };
            group.Add(Ui.Text($"{f.Labels["pl"]} {f.Unit}", 15, true));
            if (f.Type is FieldType.Choice or FieldType.Checkbox)
            {
                var options = f.Type == FieldType.Checkbox ? new[] { "true", "false" } : f.Choices!.ToArray();
                var picker = Ui.Select("Brak wartości");
                picker.Items.Add("Brak wartości");
                foreach (var option in options) picker.Items.Add(option);
                picker.SelectedIndex = Array.IndexOf(options, value) + 1;
                picker.SelectedIndexChanged += (_, _) =>
                    Change(f.Id, picker.SelectedIndex > 0 ? options[picker.SelectedIndex - 1] : null);
                group.Add(picker);
            }
            else if (f.Id == "memo")
            {
                var memo = new Editor { Text = value, BackgroundColor = Ui.Field, TextColor = Ui.Ink, HeightRequest = 112 };
                memo.TextChanged += (_, e) => Change(f.Id, e.NewTextValue);
                group.Add(memo);
            }
            else
            {
                var placeholder = f.Id switch
                {
                    "internal_ratio" when template.InternalRatio is double r =>
                        template.InternalRatioConfirmed ? $"Domyślnie {r}" : $"Domyślnie {r} (niepotwierdzone)",
                    "spring_front" or "spring_rear" when template.Id == "universal-drift" => "Np. 0,7 N/mm lub marka i oznaczenie",
                    "shock_oil_front" or "shock_oil_rear" when template.Id == "universal-drift" => "Np. 250 cSt lub marka i 25 WT",
                    _ => "—"
                };
                var input = Ui.Input(placeholder);
                input.Text = value;
                if (f.Id is "spur_teeth" or "pinion_teeth") input.Keyboard = Keyboard.Numeric;
                input.TextChanged += (_, e) => Change(f.Id, e.NewTextValue);
                group.Add(input);
                if (f.Id is "caster_front_deg" or "caster_front_left_deg" or "caster_front_right_deg")
                {
                    // Koło stałe dla pól L/P; pole osiowe zachowuje wybór koła na stronie.
                    bool? fixedLeft = f.Id switch { "caster_front_left_deg" => true, "caster_front_right_deg" => false, _ => null };
                    group.Add(Ui.Action("Zmierz telefonem", () =>
                        Navigation.PushAsync(new CasterPage(result => input.Text = result, fixedLeft))));
                }
                if (f.Id is "camber_front_deg" or "camber_rear_deg" or "camber_front_left_deg" or
                    "camber_front_right_deg" or "camber_rear_left_deg" or "camber_rear_right_deg")
                    group.Add(Ui.Action("Zmierz telefonem", () =>
                        Navigation.PushAsync(new CamberPage(f.Labels["pl"], result => input.Text = result))));
                if (f.Id is "toe_front_per_wheel_deg" or "toe_rear_per_wheel_deg" or "ackermann_deg")
                    group.Add(Ui.Action("Zmierz telefonem", () =>
                        Navigation.PushAsync(new SteeringPage(f.Labels["pl"], f.Id == "ackermann_deg",
                            result => input.Text = result))));
            }
            fields.Add(group);
        }
    }

    protected override bool OnBackButtonPressed()
    {
        if (saving) return true;
        return base.OnBackButtonPressed();
    }

    private async Task Save()
    {
        if (string.IsNullOrWhiteSpace(name.Text))
        {
            await scroll.ScrollToAsync(0, 0, false);
            name.Focus();
            await DisplayAlertAsync("Brak nazwy", "Podaj nazwę konfiguracji.", "OK");
            return;
        }
        var values = new Dictionary<string, string>(draft);
        foreach (var field in template.Fields)
        {
            if (!draft.TryGetValue(field.Id, out var raw)) continue;
            if (!SetupForm.Normalize(field, raw, out var value))
            {
                section.SelectedIndex = Array.IndexOf(sections, Group(field.Id, field.Section));
                var hint = field.Id is "spur_teeth" or "pinion_teeth"
                    ? "Podaj dodatnią, całkowitą liczbę zębów." : "Sprawdź wartość i dopuszczalny zakres.";
                await DisplayAlertAsync(field.Labels["pl"], hint, "OK");
                return;
            }
            values[field.Id] = value;
        }
        var result = original with { Name = name.Text.Trim(), Author = (author.Text ?? "").Trim(), Values = values };
        saving = true;
        scroll.IsEnabled = false;
        NavigationPage.SetHasBackButton(this, false);
        try
        {
            await Task.Run(() => repository.Save(result));
            Preferences.Default.Set("activeSetup", result.Id.ToString());
            await Navigation.PopAsync();
        }
        catch (Exception ex) { await DisplayAlertAsync("Błąd zapisu", ex.Message, "OK"); }
        finally
        {
            saving = false;
            scroll.IsEnabled = true;
            NavigationPage.SetHasBackButton(this, true);
        }
    }
}
