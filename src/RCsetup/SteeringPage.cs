using Microsoft.Maui.Dispatching;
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
    readonly Picker edge = Ui.Select("Krawędź przy oponie");
    readonly Label summary = Ui.Text("", 16, true);
    readonly IDispatcherTimer timer;
    bool available;
    long armed;
    static int lastEdge;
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
        side.ItemsSource = ack ? new[] { "Wstaw Δ w lewo", "Wstaw Δ w prawo" }
            : new[] { "Lewe koło", "Prawe koło" };
        side.SelectedIndex = 0;
        edge.ItemsSource = new[] { "Lewa krawędź", "Prawa krawędź", "Górna krawędź", "Dolna krawędź" };
        edge.SelectedIndex = lastEdge;
        edge.SelectedIndexChanged += (_, _) =>
        {
            if (edge.SelectedIndex < 0) return;
            lastEdge = edge.SelectedIndex;
            reader.ShortEdge = lastEdge >= 2;
            reader.Clear();
            Cancel();
        };
        reader.ShortEdge = lastEdge >= 2;
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(80);
        timer.Tick += (_, _) => Poll();
        take = new Button { Text = "Pobierz kąt", BackgroundColor = Ui.Accent, TextColor = Colors.White, MinimumHeightRequest = 50 };
        take.Clicked += (_, _) =>
        {
            if (armed != 0) { Cancel(); hint.Text = Step(); return; }
            reader.Clear();
            armed = Environment.TickCount64 + 6000;
            take.Text = "Anuluj pobieranie";
            hint.Text = "Przytrzymaj nieruchomo…";
        };
        apply = Ui.Action("Wstaw wynik", async () =>
        {
            if (result is not double value) return;
            accept(value.ToString("0.0", CultureInfo.InvariantCulture));
            await Navigation.PopAsync();
        });
        Content = new ScrollView { Content = new VerticalStackLayout {
            Padding = 18, Spacing = 14, Children = {
                Ui.Text("Ekran do góry. Wybraną krawędź oprzyj o bok twardej opony w dwóch punktach na wysokości osi. Nie przesuwaj auta."),
                MeasurementGuide.View(false), edge, side,
                Ui.Text(ack ? "Zacznij na wprost. Dla każdej pary utrzymuj ten sam skręt. Wybierz wcześniej, którą różnicę wstawić."
                    : "Koła na wprost. Zbieżność dodatnia, rozbieżność ujemna."),
                live, hint, take, summary, apply,
                Ui.Action("Od początku", () => { Reset(); return Task.CompletedTask; })
            }
        }};
    }

    void Cancel()
    {
        armed = 0;
        take.Text = "Pobierz kąt";
    }

    void Reset()
    {
        Cancel();
        samples.Clear();
        reader.Clear();
        result = null;
        take.IsEnabled = available;
        side.IsEnabled = edge.IsEnabled = true;
        apply.IsEnabled = false;
        summary.Text = "";
        hint.Text = available ? Step() : "Brak czujnika orientacji. Wpisz wynik ręcznie.";
        live.Text = "—";
    }

    string Step()
    {
        string[] steps = ack
            ? ["Na wprost • lewe koło", "Na wprost • prawe koło",
               "Pełny skręt w lewo • lewe koło", "Trzymaj skręt w lewo • prawe koło",
               "Pełny skręt w prawo • lewe koło", "Trzymaj skręt w prawo • prawe koło",
               "Na wprost • ponownie lewe koło (kontrola)"]
            : ["Ustaw wybraną krawędź równolegle do osi auta.", "Przyłóż do wybranego koła.", "Wróć do osi auta (kontrola)."];
        return $"{samples.Count + 1}/{steps.Length}   {steps[samples.Count]}";
    }

    void Poll()
    {
        if (armed == 0) return;
        long now = Environment.TickCount64;
        if (now >= armed)
        {
            Cancel();
            hint.Text = "Wyrównaj telefon poziomo i ponów. " + Step();
            return;
        }
        if (reader.Stable(now) is not double yaw) return;
        Cancel();
        if (samples.Count == 0) started = now;
        if (now - started > (ack ? 90000 : 30000))
        {
            Reset();
            hint.Text = "Przekroczono czas serii. " + Step();
            return;
        }
        samples.Add(yaw);
        side.IsEnabled = false;
        MeasurementGuide.Signal();
        if (samples.Count < (ack ? 7 : 3))
        {
            hint.Text = Step();
            live.Text = $"Zapisano {samples.Count}";
            return;
        }
        double drift = SteeringMath.Line(samples[^1], samples[0]);
        if (Math.Abs(drift) > .5)
        {
            Reset();
            hint.Text = $"Błąd powrotu {drift:F1}°. Powtórz serię. " + Step();
            return;
        }
        if (ack)
        {
            var l = SteeringMath.Turn(samples[0], samples[1], samples[2], samples[3], true);
            var r = SteeringMath.Turn(samples[0], samples[1], samples[4], samples[5], false);
            if (new[] { l.Inner, l.Outer, r.Inner, r.Outer }.Any(a => a <= 0 || a >= 90))
            {
                Reset();
                hint.Text = "Sprawdź kierunek skrętu i krawędź. " + Step();
                return;
            }
            result = side.SelectedIndex == 0 ? l.Difference : r.Difference;
            summary.Text = $"Maks. skręt • wewn. / zewn. / Δ\nW lewo   {l.Inner:F1}° / {l.Outer:F1}° / {l.Difference:F1}°\nW prawo   {r.Inner:F1}° / {r.Outer:F1}° / {r.Difference:F1}°";
        }
        else result = SteeringMath.Toe(SteeringMath.Line(samples[1], samples[0]), side.SelectedIndex == 0);
        live.Text = $"{result:F1}°";
        hint.Text = $"Błąd powrotu {drift:F1}°. Wynik orientacyjny.";
        take.IsEnabled = edge.IsEnabled = false;
        apply.IsEnabled = true;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var sensor = manager?.GetDefaultSensor(SensorType.GameRotationVector);
        available = sensor != null && manager!.RegisterListener(reader, sensor, SensorDelay.Game);
        Reset();
        timer.Start();
    }

    protected override void OnDisappearing()
    {
        timer.Stop();
        Cancel();
        manager?.UnregisterListener(reader);
        base.OnDisappearing();
    }

    sealed class Reader : Java.Lang.Object, ISensorEventListener
    {
        readonly Queue<(long Time, double Angle)> window = new();
        public bool ShortEdge { get; set; }
        public void Clear() => window.Clear();
        public void OnAccuracyChanged(Sensor? sensor, SensorStatus accuracy) { }
        public void OnSensorChanged(SensorEvent? e)
        {
            var v = e?.Values;
            if (v == null || v.Count < 4) return;
            double x = v[0], y = v[1], z = v[2], w = v[3];
            double yaw = SteeringMath.Heading(x, y, z, w, ShortEdge);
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
