using Microsoft.Maui.Dispatching;
using RCsetup.Logic;
using System.Globalization;
using System.Numerics;

namespace RCsetup;

internal sealed class CasterPage : ContentPage
{
    readonly OrientationSource source;
    readonly Reader reader = new();
    readonly IDispatcherTimer timer;
    readonly Picker wheel = Ui.Select("Mierzone koło");
    readonly Picker contact = Ui.Select("Powierzchnia przy oponie");
    Vector3 Normal => contact.SelectedIndex switch { 1 => Vector3.UnitX, 2 => -Vector3.UnitX, 3 => -Vector3.UnitY, 4 => Vector3.UnitY, _ => Vector3.UnitZ };
    Vector3 Up => contact.SelectedIndex >= 3 ? Vector3.UnitX : Vector3.UnitY;
    readonly Label live = Ui.Text("—", 38, true), hint = Ui.Text(""), detail = Ui.Text("");
    readonly Button start, apply;
    readonly CarMeasurementGuide car = new() { Vertical = true };
    readonly GraphicsView carView;
    readonly Action<string> accept;
    readonly bool? fixedLeft;
    Quaternion zero, first, second;
    int stage;
    double firstAngle;
    double? result;
    long started;
    bool available;

    // fixedLeft: true = lewe przednie, false = prawe przednie, null = wybór koła na stronie.
    public CasterPage(Action<string> accept, bool? fixedLeft = null)
    {
        this.accept = accept;
        this.fixedLeft = fixedLeft;
        source = new OrientationSource(reader.OnQuaternion);
        Title = "Caster • pomiar telefonem";
        BackgroundColor = Ui.Paper;
        wheel.ItemsSource = new[] { "Lewe przednie", "Prawe przednie" };
        wheel.SelectedIndex = fixedLeft is false ? 1 : 0;
        car.Left = wheel.SelectedIndex == 0;
        contact.ItemsSource = new[] { "Tył telefonu", "Lewa krawędź", "Prawa krawędź", "Górna krawędź", "Dolna krawędź" };
        contact.SelectedIndex = 0;
        carView = new GraphicsView { Drawable = car, HeightRequest = 260 };
        wheel.SelectedIndexChanged += (_, _) => { car.Left = wheel.SelectedIndex == 0; carView.Invalidate(); };
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(100);
        timer.Tick += (_, _) => Poll();
        start = Ui.Action("Rozpocznij pomiar", () => { Begin(); return Task.CompletedTask; }, true);
        apply = Ui.Action("Wstaw wynik", async () =>
        {
            if (result is not double value) return;
            accept(value.ToString("0.0", CultureInfo.InvariantCulture));
            await Navigation.PopAsync();
        }, true);
        apply.IsVisible = false;
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 14, Children = {
            wheel, Ui.Card(carView), contact,
            Ui.Text("Auto na równej powierzchni, koła na wprost. Przyłóż wybraną powierzchnię telefonu płasko do zewnętrznego boku wybranego koła. Dla górnej lub dolnej krawędzi skieruj prawy bok telefonu do góry; w pozostałych przypadkach skieruj do góry górę telefonu. Nie naciskaj zawieszenia."),
            Ui.Text("Przez cały pomiar nie odrywaj ani nie obracaj telefonu względem koła. Telefon musi przylegać płasko, bez podparcia o aparat lub przyciski."),
            Ui.Card(new VerticalStackLayout { Spacing = 8, Children = { live, hint, detail } }), start, apply,
            Ui.Text("Wynik orientacyjny. Ugięcie zawieszenia, poślizg telefonu i dryf czujnika wpływają na pomiar. Powtórz pomiar i porównaj z geometrią podwozia.", 13)
        } } };
        Reset();
    }

    void Reset(string? message = null)
    {
        stage = 0; result = null; firstAngle = 0;
        wheel.IsEnabled = fixedLeft is null; contact.IsEnabled = true; apply.IsVisible = false;
        start.Text = "Rozpocznij pomiar"; start.IsEnabled = available;
        car.Completed = false; car.Turn = 0; carView.Invalidate();
        live.Text = "—"; detail.Text = "";
        hint.Text = message ?? (available ? "Ustaw koła na wprost i rozpocznij." : "Brak czujnika orientacji. Wpisz wartość ręcznie.");
        reader.Clear();
    }

    void Begin()
    {
        if (stage != 0) { Reset("Pomiar anulowany."); return; }
        if (!available) return;
        wheel.IsEnabled = contact.IsEnabled = false; apply.IsVisible = false;
        stage = 1; started = Environment.TickCount64;
        reader.Clear();
        start.Text = "Anuluj pomiar";
        hint.Text = "Koła na wprost. Przytrzymaj telefon nieruchomo.";
    }

    void Poll()
    {
        if (source.Interrupted) { timer.Stop(); source.Stop(); available = false; Reset("Utracono dane czujnika. Wróć i otwórz pomiar ponownie."); return; }
        if (stage == 0 || !available) return;
        long now = Environment.TickCount64;
        if (now - started > 90000) { Reset("Przekroczono czas pomiaru. Rozpocznij ponownie."); return; }
        var current = reader.Latest(now);
        if (current is not Quaternion q) { live.Text = "—"; hint.Text = "Brak aktualnych danych czujnika."; return; }
        if (stage == 1)
        {
            // Phone's Y axis points up, and screen/back is nearly vertical.
            var up = Vector3.Transform(Up, q);
            var normal = Vector3.Transform(Normal, q);
            if (up.Z < .90f || Math.Abs(normal.Z) > .35f)
            { hint.Text = "Ustaw wybraną powierzchnię pionowo przy oponie."; return; }
            if (reader.Stable(now) is not Quaternion reference) return;
            zero = reference; stage = 2; reader.Clear();
            MeasurementGuide.Signal();
            hint.Text = "Skręć powoli koło w dowolną stronę do około 20°.";
            return;
        }
        double angle = CasterMath.Sweep(zero, q, Normal);
        if (!double.IsFinite(angle)) { hint.Text = "Ustaw telefon pionowo i powtórz pomiar."; return; }
        live.Text = $"{angle:+0.0;-0.0;0.0}°";
        if (stage == 2)
        {
            hint.Text = "Skręć w dowolną stronę do około 20° i zatrzymaj.";
            if (Math.Abs(angle) < 19 || Math.Abs(angle) > 22 || reader.Stable(now) is not Quaternion capture) return;
            first = capture; firstAngle = CasterMath.Sweep(zero, first, Normal); stage = 3; reader.Clear();
            carView.Invalidate();
            MeasurementGuide.Signal();
            hint.Text = "Teraz skręć w przeciwną stronę do około 20°.";
            return;
        }
        if (stage == 3)
        {
            hint.Text = $"Skręć w przeciwną stronę do {(-firstAngle):+0.0;-0.0}° i zatrzymaj.";
            if (Math.Abs(angle + firstAngle) > 2 || reader.Stable(now) is not Quaternion capture) return;
            second = capture; stage = 4; reader.Clear();
            carView.Invalidate();
            MeasurementGuide.Signal();
            hint.Text = "Wróć z telefonem do pozycji początkowej.";
            return;
        }
        hint.Text = "Wróć z telefonem do pozycji początkowej i zatrzymaj.";
        if (Math.Abs(angle) > 2 || reader.Stable(now) is not Quaternion returned) return;
        double drift = CasterMath.Difference(zero, returned);
        if (drift > 2) { Reset($"Powrót różni się o {drift:F1}°. Powtórz pomiar bez przesuwania telefonu."); return; }
        result = CasterMath.Calculate(zero, first, second, wheel.SelectedIndex == 0, Normal);
        if (result is not double value) { Reset("Nieprawidłowy zakres lub kierunek skrętu. Powtórz pomiar."); return; }
        stage = 0; car.Completed = true; car.Turn = 0; carView.Invalidate();
        live.Text = $"{value:+0.0;-0.0;0.0}°";
        hint.Text = "Szacowany caster. Dodatni: górny punkt osi skierowany ku tyłowi auta.";
        detail.Text = $"Skręt {firstAngle:F1}° / {CasterMath.Sweep(zero, second, Normal):F1}° • różnica powrotu {drift:F1}°";
        wheel.IsEnabled = contact.IsEnabled = false; start.Text = "Powtórz pomiar"; apply.IsVisible = true;
        MeasurementGuide.Signal();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        available = source.Start();
        Reset();
        if (available && source.UsingRaw) detail.Text = "Tryb zgodności czujników • wynik wymaga kontroli powtarzalności.";
        if (available) timer.Start();
    }

    protected override void OnDisappearing()
    {
        timer.Stop(); available = false; source.Stop(); reader.Clear();
        base.OnDisappearing();
    }

    sealed class Reader
    {
        readonly object gate = new();
        readonly Queue<(long Time, Quaternion Value)> values = new();
        public void Clear() { lock (gate) values.Clear(); }
        public void OnQuaternion(Quaternion q)
        {
            if (!float.IsFinite(q.LengthSquared()) || q.LengthSquared() < .9f) return;
            q = Quaternion.Normalize(q);
            lock (gate)
            {
                long now = Environment.TickCount64;
                values.Enqueue((now, q));
                while (values.Count > 0 && (now - values.Peek().Time > 650 || values.Count > 100)) values.Dequeue();
            }
        }
        public Quaternion? Latest(long now)
        {
            lock (gate) return values.Count > 0 && now - values.Last().Time < 350 ? values.Last().Value : null;
        }
        public Quaternion? Stable(long now)
        {
            lock (gate)
            {
                if (values.Count < 3 || now - values.Last().Time > 300 || values.Last().Time - values.Peek().Time < 400) return null;
                var reference = values.Peek().Value;
                if (values.Any(v => CasterMath.Difference(reference, v.Value) > .6)) return null;
                var sum = Vector4.Zero;
                foreach (var (_, q) in values)
                {
                    var v = new Vector4(q.X, q.Y, q.Z, q.W);
                    sum += Quaternion.Dot(reference, q) < 0 ? -v : v;
                }
                return Quaternion.Normalize(new Quaternion(sum.X, sum.Y, sum.Z, sum.W));
            }
        }
    }
}
