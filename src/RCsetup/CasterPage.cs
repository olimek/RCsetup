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
    readonly Picker wheel = Ui.Select(AppSettings.T("Mierzone koło", "Measured wheel"));
    readonly Picker contact = Ui.Select(AppSettings.T("Powierzchnia przy oponie", "Surface at tyre"));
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
        Title = AppSettings.T("Caster • pomiar telefonem", "Caster • phone measurement");
        BackgroundColor = Ui.Paper;
        wheel.ItemsSource = new[] { AppSettings.T("Lewe przednie", "Left front"), AppSettings.T("Prawe przednie", "Right front") };
        wheel.SelectedIndex = fixedLeft is false ? 1 : 0;
        car.Left = wheel.SelectedIndex == 0;
        contact.ItemsSource = new[] { AppSettings.T("Tył telefonu", "Phone back"), AppSettings.T("Lewa krawędź", "Left edge"), AppSettings.T("Prawa krawędź", "Right edge"), AppSettings.T("Górna krawędź", "Top edge"), AppSettings.T("Dolna krawędź", "Bottom edge") };
        contact.SelectedIndex = 0;
        carView = new GraphicsView { Drawable = car, HeightRequest = 260 };
        wheel.SelectedIndexChanged += (_, _) => { car.Left = wheel.SelectedIndex == 0; carView.Invalidate(); };
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(100);
        timer.Tick += (_, _) => Poll();
        start = Ui.Action(AppSettings.T("Rozpocznij pomiar", "Start measurement"), () => { Begin(); return Task.CompletedTask; }, true);
        apply = Ui.Action(AppSettings.T("Wstaw wynik", "Insert result"), async () =>
        {
            if (result is not double value) return;
            accept(value.ToString("0.0", CultureInfo.InvariantCulture));
            await Navigation.PopAsync();
        }, true);
        apply.IsVisible = false;
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 14, Children = {
            wheel, Ui.Card(carView), contact,
            Ui.Text(AppSettings.T("Auto na równej powierzchni, koła na wprost. Przyłóż wybraną powierzchnię telefonu płasko do zewnętrznego boku wybranego koła. Dla górnej lub dolnej krawędzi skieruj prawy bok telefonu do góry; w pozostałych przypadkach skieruj do góry górę telefonu. Nie naciskaj zawieszenia.", "Car on level ground, wheels straight. Press the chosen phone surface flat against the outer side of the chosen wheel. For the top or bottom edge, point the right side of the phone up; otherwise point the top of the phone up. Do not press on the suspension.")),
            Ui.Text(AppSettings.T("Przez cały pomiar nie odrywaj ani nie obracaj telefonu względem koła. Telefon musi przylegać płasko, bez podparcia o aparat lub przyciski.", "Do not lift or rotate the phone relative to the wheel during the measurement. The phone must lie flat, without resting on the camera or buttons.")),
            Ui.Card(new VerticalStackLayout { Spacing = 8, Children = { live, hint, detail } }), start, apply,
            Ui.Text(AppSettings.T("Wynik orientacyjny. Ugięcie zawieszenia, poślizg telefonu i dryf czujnika wpływają na pomiar. Powtórz pomiar i porównaj z geometrią podwozia.", "Indicative result. Suspension deflection, phone slip and sensor drift affect the measurement. Repeat the measurement and compare with the chassis geometry."), 13)
        } } };
        Reset();
    }

    void Reset(string? message = null)
    {
        stage = 0; result = null; firstAngle = 0;
        wheel.IsEnabled = fixedLeft is null; contact.IsEnabled = true; apply.IsVisible = false;
        start.Text = AppSettings.T("Rozpocznij pomiar", "Start measurement"); start.IsEnabled = available;
        car.Completed = false; car.Turn = 0; carView.Invalidate();
        live.Text = "—"; detail.Text = "";
        hint.Text = message ?? (available ? AppSettings.T("Ustaw koła na wprost i rozpocznij.", "Set the wheels straight and start.") : AppSettings.T("Brak czujnika orientacji. Wpisz wartość ręcznie.", "No orientation sensor. Enter the value manually."));
        reader.Clear();
    }

    void Begin()
    {
        if (stage != 0) { Reset(AppSettings.T("Pomiar anulowany.", "Measurement cancelled.")); return; }
        if (!available) return;
        wheel.IsEnabled = contact.IsEnabled = false; apply.IsVisible = false;
        stage = 1; started = Environment.TickCount64;
        reader.Clear();
        start.Text = AppSettings.T("Anuluj pomiar", "Cancel measurement");
        hint.Text = AppSettings.T("Koła na wprost. Przytrzymaj telefon nieruchomo.", "Wheels straight. Hold the phone still.");
    }

    void Poll()
    {
        if (source.Interrupted) { timer.Stop(); source.Stop(); available = false; Reset(AppSettings.T("Utracono dane czujnika. Wróć i otwórz pomiar ponownie.", "Sensor data lost. Go back and reopen the measurement.")); return; }
        if (stage == 0 || !available) return;
        long now = Environment.TickCount64;
        if (now - started > 90000) { Reset(AppSettings.T("Przekroczono czas pomiaru. Rozpocznij ponownie.", "Measurement timed out. Start again.")); return; }
        var current = reader.Latest(now);
        if (current is not Quaternion q) { live.Text = "—"; hint.Text = AppSettings.T("Brak aktualnych danych czujnika.", "No current sensor data."); return; }
        if (stage == 1)
        {
            // Phone's Y axis points up, and screen/back is nearly vertical.
            var up = Vector3.Transform(Up, q);
            var normal = Vector3.Transform(Normal, q);
            if (up.Z < .90f || Math.Abs(normal.Z) > .35f)
            { hint.Text = AppSettings.T("Ustaw wybraną powierzchnię pionowo przy oponie.", "Hold the chosen surface vertically against the tyre."); return; }
            if (reader.Stable(now) is not Quaternion reference) return;
            zero = reference; stage = 2; reader.Clear();
            MeasurementGuide.Signal();
            hint.Text = AppSettings.T("Skręć powoli koło w dowolną stronę do około 20°.", "Slowly turn the wheel either way to about 20°.");
            return;
        }
        double angle = CasterMath.Sweep(zero, q, Normal);
        if (!double.IsFinite(angle)) { hint.Text = AppSettings.T("Ustaw telefon pionowo i powtórz pomiar.", "Hold the phone vertically and repeat the measurement."); return; }
        live.Text = $"{angle:+0.0;-0.0;0.0}°";
        if (stage == 2)
        {
            hint.Text = AppSettings.T("Skręć w dowolną stronę do około 20° i zatrzymaj.", "Turn either way to about 20° and stop.");
            if (Math.Abs(angle) < 19 || Math.Abs(angle) > 22 || reader.Stable(now) is not Quaternion capture) return;
            first = capture; firstAngle = CasterMath.Sweep(zero, first, Normal); stage = 3; reader.Clear();
            carView.Invalidate();
            MeasurementGuide.Signal();
            hint.Text = AppSettings.T("Teraz skręć w przeciwną stronę do około 20°.", "Now turn the other way to about 20°.");
            return;
        }
        if (stage == 3)
        {
            hint.Text = AppSettings.T($"Skręć w przeciwną stronę do {(-firstAngle):+0.0;-0.0}° i zatrzymaj.", $"Turn the other way to {(-firstAngle):+0.0;-0.0}° and stop.");
            if (Math.Abs(angle + firstAngle) > 2 || reader.Stable(now) is not Quaternion capture) return;
            second = capture; stage = 4; reader.Clear();
            carView.Invalidate();
            MeasurementGuide.Signal();
            hint.Text = AppSettings.T("Wróć z telefonem do pozycji początkowej.", "Return the phone to the starting position.");
            return;
        }
        hint.Text = AppSettings.T("Wróć z telefonem do pozycji początkowej i zatrzymaj.", "Return the phone to the starting position and stop.");
        if (Math.Abs(angle) > 2 || reader.Stable(now) is not Quaternion returned) return;
        double drift = CasterMath.Difference(zero, returned);
        if (drift > 2) { Reset(AppSettings.T($"Powrót różni się o {drift:F1}°. Powtórz pomiar bez przesuwania telefonu.", $"The return differs by {drift:F1}°. Repeat the measurement without moving the phone.")); return; }
        result = CasterMath.Calculate(zero, first, second, wheel.SelectedIndex == 0, Normal);
        if (result is not double value) { Reset(AppSettings.T("Nieprawidłowy zakres lub kierunek skrętu. Powtórz pomiar.", "Invalid range or steering direction. Repeat the measurement.")); return; }
        stage = 0; car.Completed = true; car.Turn = 0; carView.Invalidate();
        live.Text = $"{value:+0.0;-0.0;0.0}°";
        hint.Text = AppSettings.T("Szacowany caster. Dodatni: górny punkt osi skierowany ku tyłowi auta.", "Estimated caster. Positive: the top of the axis points toward the rear of the car.");
        detail.Text = AppSettings.T($"Skręt {firstAngle:F1}° / {CasterMath.Sweep(zero, second, Normal):F1}° • różnica powrotu {drift:F1}°", $"Steering {firstAngle:F1}° / {CasterMath.Sweep(zero, second, Normal):F1}° • return difference {drift:F1}°");
        wheel.IsEnabled = contact.IsEnabled = false; start.Text = AppSettings.T("Powtórz pomiar", "Repeat measurement"); apply.IsVisible = true;
        MeasurementGuide.Signal();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        available = source.Start();
        Reset();
        if (available && source.UsingRaw) detail.Text = AppSettings.T("Tryb zgodności czujników • wynik wymaga kontroli powtarzalności.", "Sensor compatibility mode • result needs a repeatability check.");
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
