using RCsetup.Logic;
using Android.Hardware;
using System.Globalization;

namespace RCsetup;

internal sealed class SteeringPage : ContentPage
{
    readonly Label hint = Ui.Text("");
    readonly Label live = Ui.Text("—", 32, true);
    readonly Picker side = Ui.Select("Strona");
    readonly Button take, apply;
    readonly bool ack;
    readonly Reader reader = new();
    readonly SensorManager? manager = Android.App.Application.Context
        .GetSystemService(Android.Content.Context.SensorService) as SensorManager;
    readonly List<double> samples = [];
    double? result;
    long started;

    public SteeringPage(string title, bool ack, Action<string> accept)
    {
        Title = title;
        this.ack = ack;
        BackgroundColor = Ui.Paper;
        side.ItemsSource = new[] { "Lewe koło", "Prawe koło" };
        side.SelectedIndex = 0;
        side.IsVisible = !ack;
        take = Ui.Action("Pobierz kąt", () => { Capture(); return Task.CompletedTask; }, true);
        apply = Ui.Action("Wstaw wynik", async () =>
        {
            if (result is not double value) return;
            accept(value.ToString("0.0", CultureInfo.InvariantCulture));
            await Navigation.PopAsync();
        });
        Content = new ScrollView { Content = new VerticalStackLayout {
            Padding = 18, Spacing = 14, Children = {
                Ui.Text("Pomiar orientacyjny • ekran do góry, górna krawędź w stronę przodu auta. Użyj długiego boku telefonu i płaskiej przystawki do obręczy."),
                Ui.Text(ack ? "Utrzymaj stały skręt obu kół w tę samą stronę. Wynik to różnica bezwzględnych kątów względem osi auta."
                    : "Ustaw kierownicę na wprost. Zbieżność dodatnia, rozbieżność ujemna."),
                side, live, hint, take, apply,
                Ui.Action("Od początku", () => { Reset(); return Task.CompletedTask; })
            }
        }};
    }

    void Reset()
    {
        samples.Clear();
        result = null;
        take.IsEnabled = side.IsEnabled = true;
        apply.IsEnabled = false;
        hint.Text = "Ustaw bok równolegle do osi podłużnej auta. Pobierz odniesienie.";
        live.Text = "—";
        reader.Clear();
    }

    void Capture()
    {
        long now = Environment.TickCount64;
        if (samples.Count > 0 && now - started > 30000)
        {
            Reset();
            hint.Text = "Minęło 30 s. Pobierz ponownie odniesienie osi auta.";
            return;
        }
        if (reader.Stable(now) is not double yaw)
        {
            hint.Text = "Trzymaj telefon poziomo i nieruchomo przez 0,5 s. " + Step();
            return;
        }
        reader.Clear();
        if (samples.Count == 0) started = now;
        samples.Add(yaw);
        side.IsEnabled = false;
        hint.Text = Step();
        if (samples.Count == 1) return;
        double Delta(int i) => SteeringMath.Delta(samples[i], samples[0]);
        live.Text = $"{Delta(samples.Count - 1):F1}°";
        if (samples.Count < (ack ? 4 : 3)) return;
        double drift = Delta(samples.Count - 1);
        double a = Delta(1), b = Delta(2);
        if (Math.Abs(drift) > .5 || Math.Abs(a) > 90 || (ack && (Math.Abs(b) > 90 || a * b < 0)))
        {
            Reset();
            hint.Text = $"Sprawdź ułożenie i powtórz od osi auta. Błąd powrotu {drift:F1}°.";
            return;
        }
        result = ack ? SteeringMath.Ackermann(a, b) : SteeringMath.Toe(a, side.SelectedIndex == 0);
        live.Text = $"{result:F1}°";
        hint.Text = (ack ? $"Wewn. {Math.Abs(a):F1}° • zewn. {Math.Abs(b):F1}°. " : "")
            + $"Błąd powrotu {drift:F1}°. Sprawdź powtarzalność.";
        take.IsEnabled = false;
        apply.IsEnabled = true;
    }

    string Step() => samples.Count switch
    {
        0 => "Ustaw równolegle do osi auta.",
        1 => ack ? "Przyłóż do koła wewnętrznego." : "Przyłóż do wybranego koła.",
        2 when ack => "Przyłóż do koła zewnętrznego.",
        _ => "Wróć do osi auta, żeby sprawdzić dryf."
    };

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Reset();
        var sensor = manager?.GetDefaultSensor(SensorType.GameRotationVector);
        if (sensor == null || !manager!.RegisterListener(reader, sensor, SensorDelay.Game))
        {
            take.IsEnabled = false;
            hint.Text = "Brak czujnika orientacji. Wpisz wynik ręcznie w formularzu.";
        }
    }

    protected override void OnDisappearing()
    {
        manager?.UnregisterListener(reader);
        base.OnDisappearing();
    }

    sealed class Reader : Java.Lang.Object, ISensorEventListener
    {
        readonly Queue<(long Time, double Angle)> window = new();
        public void Clear() => window.Clear();
        public void OnAccuracyChanged(Sensor? sensor, SensorStatus accuracy) { }
        public void OnSensorChanged(SensorEvent? e)
        {
            var v = e?.Values;
            if (v == null || v.Count < 4) return;
            double x = v[0], y = v[1], z = v[2], w = v[3];
            // Project the device +Y axis onto the horizontal plane. Positive yaw turns left.
            double yaw = Math.Atan2(2 * (z*w - x*y), 1 - 2 * (x*x + z*z)) * 180 / Math.PI;
            long now = Environment.TickCount64;
            if (!double.IsFinite(yaw) || !(1 - 2 * (x*x + y*y) > .99)) { Clear(); return; }
            while (window.Count > 0 && now - window.Peek().Time > 500) window.Dequeue();
            window.Enqueue((now, yaw));
        }

        public double? Stable(long now)
        {
            if (window.Count < 5 || now - window.Last().Time > 150 ||
                window.Last().Time - window.Peek().Time < 320) return null;
            var first = window.Peek().Angle;
            var angles = window.Select(s => Math.IEEERemainder(s.Angle - first, 360)).ToArray();
            return angles.Max() - angles.Min() <= .4 ? first + angles.Average() : null;
        }
    }
}
