using Microsoft.Maui.Dispatching;
using RCsetup.Logic;
using System.Numerics;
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
    readonly CarMeasurementGuide car = new();
    readonly GraphicsView carView;
    readonly Reader reader = new();
    readonly OrientationSource source;
    readonly List<double> samples = [];
    double? result;
    long started;

    public SteeringPage(string title, bool ack, Action<string> accept)
    {
        source = new OrientationSource(reader.OnQuaternion);
        Title = title;
        this.ack = ack;
        car.Rear = !ack && title.Contains("tył", StringComparison.OrdinalIgnoreCase);
        carView = new GraphicsView { Drawable = car, HeightRequest = 300 };
        BackgroundColor = Ui.Paper;
        side.IsVisible = ack;
        side.ItemsSource = new[] { "Wstaw Δ w lewo", "Wstaw Δ w prawo" };
        side.SelectedIndex = 0;
        edge.ItemsSource = new[] { "Lewa krawędź", "Prawa krawędź", "Górna krawędź", "Dolna krawędź" };
        edge.SelectedIndex = lastEdge;
        edge.SelectedIndexChanged += (_, _) =>
        {
            if (edge.SelectedIndex < 0 || result.HasValue) return;
            lastEdge = edge.SelectedIndex;
            reader.ShortEdge = lastEdge >= 2;
            reader.Clear();
            Cancel();
        };
        reader.ShortEdge = lastEdge >= 2;
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(80);
        timer.Tick += (_, _) => Poll();
        take = new Button { Text = "Pobierz kąt", BackgroundColor = Ui.Accent, TextColor = Ui.Paper, MinimumHeightRequest = 50 };
        take.Clicked += (_, _) =>
        {
            if (!available || result.HasValue) return;
            if (armed != 0) { Cancel(); hint.Text = Step(); return; }
            reader.Clear();
            reader.Collect = true;
            timer.Start();
            armed = Environment.TickCount64 + 6000;
            take.Text = "Anuluj pobieranie";
            hint.Text = "Przytrzymaj nieruchomo…";
        };
        apply = Ui.Action("Wstaw wynik", async () =>
        {
            if (result is not double value) return;
            accept(value.ToString("0.0", CultureInfo.InvariantCulture));
            await Navigation.PopAsync();
        }, true);
        Content = new ScrollView { Content = new VerticalStackLayout {
            Padding = 18, Spacing = 14, Children = {
                Ui.Text("Ekran do góry. Wybraną krawędź oprzyj o bok twardej opony w dwóch punktach na wysokości osi. Nie przesuwaj auta."),
                Ui.Card(carView), Ui.Card(MeasurementGuide.View(false)), edge, side,
                Ui.Text(ack ? "Zacznij na wprost. Dla każdej pary utrzymuj ten sam skręt. Wybierz wcześniej, którą różnicę wstawić."
                    : "Koła na wprost. Zmierz oba koła tej samej osi. Znak + oznacza zbieżność, − rozbieżność."),
                Ui.Card(new VerticalStackLayout { Spacing = 8, Children = { live, hint, summary } }), take, apply,
                Ui.Action("Od początku", () => { Reset(); return Task.CompletedTask; })
            }
        }};
    }

    void Cancel()
    {
        timer.Stop();
        reader.Collect = false;
        armed = 0;
        take.Text = "Pobierz kąt";
    }

    void Reset()
    {
        Cancel();
        samples.Clear();
        reader.Clear();
        result = null;
        take.IsVisible = true;
        apply.IsVisible = false;
        take.IsEnabled = available;
        side.IsEnabled = edge.IsEnabled = true;
        apply.IsEnabled = false;
        summary.Text = "";
        UpdateCar();
        hint.Text = available ? Step() : "Brak czujnika orientacji. Wpisz wynik ręcznie.";
        live.Text = "—";
    }

    void UpdateCar()
    {
        car.Completed = result.HasValue;
        car.Left = samples.Count % 2 == 0;
        car.Turn = !ack || samples.Count < 2 || samples.Count >= 6 ? 0 : samples.Count < 4 ? -1 : 1;
        carView.Invalidate();
    }

    string Step()
    {
        UpdateCar();
        string[] steps = ack
            ? ["Na wprost • lewe koło", "Na wprost • prawe koło",
               "Pełny skręt w lewo • lewe koło", "Trzymaj skręt w lewo • prawe koło",
               "Pełny skręt w prawo • lewe koło", "Trzymaj skręt w prawo • prawe koło",
               "Na wprost • ponownie lewe koło (kontrola)"]
            : source.UsingRaw ? ["Przyłóż telefon do lewego koła.", "Przełóż telefon do prawego koła.", "Wróć do lewego koła (kontrola dryfu)."]
            : ["Przyłóż telefon do lewego koła.", "Przełóż telefon do prawego koła."];
        return $"{samples.Count + 1}/{steps.Length}   {steps[samples.Count]}";
    }

    void Poll()
    {
        if (source.Interrupted) { available = false; Reset(); hint.Text = "Utracono dane czujnika. Wróć i otwórz pomiar ponownie."; return; }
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
        if (samples.Count < (ack ? 7 : source.UsingRaw ? 3 : 2))
        {
            hint.Text = Step();
            live.Text = ack ? $"Zapisano {samples.Count}" : "Lewe zapisane";
            MeasurementGuide.Signal();
            return;
        }
        if (!ack)
        {
            if (source.UsingRaw && Math.Abs(SteeringMath.Line(samples[2], samples[0])) > .5)
            {
                Reset(); hint.Text = "Zbyt duży dryf przy powrocie. Powtórz pomiar. " + Step(); return;
            }
            var toe = SteeringMath.PairToe(samples[0], samples[1]);
            result = toe.Mean;
            live.Text = $"{toe.Mean:+0.0;-0.0;0.0}°";
            hint.Text = "Średnia na koło • tę wartość wstawisz do formularza.";
            summary.Text = $"Łącznie na osi {toe.Total:+0.0;-0.0;0.0}°";
            Complete();
            return;
        }
        double drift = SteeringMath.Line(samples[^1], samples[0]);
        if (Math.Abs(drift) > .5)
        {
            Reset();
            hint.Text = $"Błąd powrotu {drift:F1}°. Powtórz serię. " + Step();
            return;
        }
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
        live.Text = $"{result:F1}°";
        hint.Text = $"Błąd powrotu {drift:F1}°. Wynik orientacyjny.";
        Complete();
    }

    void Complete()
    {
        UpdateCar();
        take.IsVisible = false;
        edge.IsEnabled = false;
        apply.IsVisible = true;
        apply.IsEnabled = true;
        MeasurementGuide.Signal();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        available = source.Start();
        Reset();
        if (available && source.UsingRaw) summary.Text = "Tryb zgodności czujników • wynik wymaga kontroli powtarzalności.";
    }

    protected override void OnDisappearing()
    {
        available = false;
        Cancel();
        source.Stop();
        base.OnDisappearing();
    }

    sealed class Reader
    {
        readonly Queue<(long Time, double Angle)> window = new();
        public bool Collect { get; set; }
        public bool ShortEdge { get; set; }
        public void Clear() => window.Clear();
        public void OnQuaternion(Quaternion q)
        {
            if (!Collect) return;
            double x = q.X, y = q.Y, z = q.Z, w = q.W;
            double yaw = SteeringMath.Heading(x, y, z, w, ShortEdge);
            long now = Environment.TickCount64;
            if (!double.IsFinite(yaw) || !(1 - 2 * (x*x + y*y) > .99)) { Clear(); return; }
            while (window.Count > 0 && now - window.Peek().Time > 500) window.Dequeue();
            window.Enqueue((now, yaw));
        }

        public double? Stable(long now)
        {
            if (window.Count < 3 || now - window.Last().Time > 300 ||
                window.Last().Time - window.Peek().Time < 320) return null;
            var first = window.Peek().Angle;
            var angles = window.Select(s => Math.IEEERemainder(s.Angle - first, 360)).ToArray();
            return angles.Max() - angles.Min() <= .4 ? first + angles.Average() : null;
        }
    }
}
