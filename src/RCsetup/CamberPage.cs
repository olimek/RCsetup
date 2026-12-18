using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Devices.Sensors;
using RCsetup.Logic;

namespace RCsetup;

internal sealed class CamberPage : ContentPage
{
    static readonly CamberMeter[] Session = [new(), new(), new(), new(), new()];
    static ContactFace lastFace;
    CamberMeter meter = Session[(int)lastFace];
    readonly CamberCapture capture = new();
    readonly Button hold;
    ContactFace face = lastFace;
    long armedUntil;
    readonly Label angle = Ui.Text("—", 60, true);
    readonly Label state = Ui.Text("PODGLĄD", 14, true);
    readonly Label status = Ui.Text("Ustaw telefon pionowo.");
    readonly Button zero, apply;
    readonly IDispatcherTimer timer;
    readonly Action<string> accept;
    long last, gyroAt;
    readonly System.Threading.Channels.Channel<(long Ms, System.Numerics.Vector3 G)> pending =
        System.Threading.Channels.Channel.CreateBounded<(long, System.Numerics.Vector3)>(
            new System.Threading.Channels.BoundedChannelOptions(16)
            {
                FullMode = System.Threading.Channels.BoundedChannelFullMode.DropOldest
            });
    int motion;
    long nextDisplay;
    volatile float speed;
    string timeoutHint = "";
    bool active, ownsGyro, ownsAccel;

    public CamberPage(string axle, Action<string> accept)
    {
        this.accept = accept;
        Title = axle;
        const Microsoft.Maui.SafeAreaRegions bars = Microsoft.Maui.SafeAreaRegions.Container;
        SafeAreaEdges = new Microsoft.Maui.SafeAreaEdges(bars, bars, bars, bars);
        BackgroundColor = Ui.Paper;
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(100);
        timer.Tick += (_, _) => Render();
        zero = new Button
        {
            Text = "Wyzeruj na wzorcu", MinimumHeightRequest = 48,
            BackgroundColor = Ui.Accent, TextColor = Ui.Paper, CornerRadius = 13
        };
        zero.Clicked += (_, _) =>
        {
            if (!active) return;
            capture.Clear();
            armedUntil = 0;
            if (meter.Pending) meter.CancelZero();
            else if (Fresh() && Volatile.Read(ref motion) == 0) meter.ZeroFromButton(Environment.TickCount64);
            else meter.RequestZero(Environment.TickCount64);
            apply.IsEnabled = false;
            nextDisplay = 0;
        };
        apply = Ui.Action("Wstaw do formularza", async () =>
        {
            var value = capture.Held ?? (Fresh() && Volatile.Read(ref motion) == 0 ? meter.Camber : null);
            if (armedUntil != 0 || value is not double a) return;
            this.accept(a.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            await Navigation.PopAsync();
        }, true);
        var car = new CarMeasurementGuide { Rear = axle.Contains("tył", StringComparison.OrdinalIgnoreCase), Vertical = true };
        var carView = new GraphicsView { Drawable = car, HeightRequest = 300 };
        var wheel = Ui.Select("Mierzone koło");
        wheel.ItemsSource = new[] { "Lewe koło", "Prawe koło" };
        wheel.SelectedIndex = 0;
        wheel.SelectedIndexChanged += (_, _) => { car.Left = wheel.SelectedIndex != 1; carView.Invalidate(); };
        var contact = Ui.Select("Powierzchnia pomiarowa");
        contact.ItemsSource = new[] { "Tył telefonu", "Lewa krawędź", "Prawa krawędź", "Górna krawędź", "Dolna krawędź" };
        contact.SelectedIndex = (int)face;
        contact.SelectedIndexChanged += (_, _) =>
        {
            if (contact.SelectedIndex < 0) return;
            face = (ContactFace)contact.SelectedIndex;
            meter.CancelZero();
            meter.ResetWindow();
            lastFace = face;
            meter = Session[(int)face];
            meter.ResetWindow();
            capture.Clear();
            armedUntil = 0;
            apply.IsEnabled = false;
            nextDisplay = 0;
        };
        hold = Ui.Action("Zatrzymaj wynik", () =>
        {
            if (capture.Held.HasValue)
            {
                capture.Repeat();
                meter.ResetWindow();
            }
            else if (armedUntil != 0) armedUntil = 0;
            else if (Fresh() && Volatile.Read(ref motion) == 0 && meter.Camber is double stable)
                HoldSample(stable);
            else if (meter.Calibrated) armedUntil = Environment.TickCount64 + 5000;
            nextDisplay = 0;
            return Task.CompletedTask;
        });
        hold.IsEnabled = zero.IsEnabled = apply.IsEnabled = false;
        state.HorizontalTextAlignment = angle.HorizontalTextAlignment = status.HorizontalTextAlignment = TextAlignment.Center;
        status.MinimumHeightRequest = 54;
        Content = new ScrollView { Content = new VerticalStackLayout
        {
            Padding = 20, Spacing = 16,
            Children = {
                wheel, Ui.Card(carView), contact, Ui.Card(MeasurementGuide.View(true)),
                Ui.Card(new VerticalStackLayout { Spacing = 8, Children = { state, angle, status } }),
                zero, hold, apply,
                Ui.Text("1. Wyzeruj na pionowym wzorcu raz na sesję dla każdej powierzchni. Po zmianie etui powtórz zerowanie. Oprzyj krawędź bezpośrednio o bok opony. Dla krótkiej krawędzi skieruj prawy bok telefonu ku górze, dla długiej trzymaj telefon pionowo górą do góry."),
                Ui.Text("2. Przyłóż tę samą powierzchnię do boku opony, omijając przyciski i aparat. Nie obciążaj zawieszenia."),
                Ui.Text("Góra koła do środka oznacza kąt ujemny. Zapisz konfigurację w edytorze.", 13)
            }
        }};
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (active) return;
        try
        {
            if (!Accelerometer.Default.IsSupported) throw new NotSupportedException();
            active = true;
            if (Gyroscope.Default.IsSupported && !Gyroscope.Default.IsMonitoring)
            {
                Gyroscope.Default.ReadingChanged += Rotation;
                Gyroscope.Default.Start(SensorSpeed.UI);
                ownsGyro = true;
            }
            if (Accelerometer.Default.IsMonitoring) throw new InvalidOperationException();
            Accelerometer.Default.ReadingChanged += Sample;
            Accelerometer.Default.Start(SensorSpeed.UI);
            ownsAccel = true;
            timer.Start();
            Render();
        }
        catch (Exception)
        {
            StopSensors();
            status.Text = "Czujnik niedostępny. Wróć i wpisz kąt ręcznie.";
        }
    }

    void Rotation(object? sender, GyroscopeChangedEventArgs e)
    {
        speed = e.Reading.AngularVelocity.Length();
        Volatile.Write(ref gyroAt, Environment.TickCount64);
        if (!float.IsFinite(speed) || speed > CamberMeter.MotionLimit) Interlocked.Exchange(ref motion, 1);
    }

    void Sample(object? sender, AccelerometerChangedEventArgs e)
    {
        pending.Writer.TryWrite((Environment.TickCount64, e.Reading.Acceleration));
    }

    bool Fresh() => active && Environment.TickCount64 - last <= 200;

    void HoldSample(double value)
    {
        capture.Hold(value);
        MeasurementGuide.Signal();
    }

    void Render()
    {
        if (!active) return;
        var now = Environment.TickCount64;
        var gyroMissing = ownsGyro && now - Volatile.Read(ref gyroAt) > 250;
        var moving = Interlocked.Exchange(ref motion, 0) != 0;
        if (moving) meter.ResetWindow();
        for (int i = 0; i < 16 && pending.Reader.TryRead(out var sample); i++)
        {
            last = sample.Ms;
            var projected = CamberCapture.Project(sample.G, face);
            meter.Track(last, projected);
            if (!moving && now - last <= 200)
                meter.Add(last, projected, ownsGyro && !gyroMissing ? speed : 0f);
        }
        if (!Fresh()) meter.ResetWindow();
        var hint = !Fresh() ? "Brak próbek akcelerometru."
            : moving ? "Wykryto ruch telefonu." : meter.Hint;
        if (meter.Pending) timeoutHint = hint;
        meter.CheckZero(now);
        if (now < nextDisplay) return;
        nextDisplay = now + 90;
        zero.IsEnabled = true;
        zero.Text = meter.Pending ? "Anuluj zerowanie" : "Wyzeruj na wzorcu";
        if (armedUntil != 0)
        {
            if (now >= armedUntil) armedUntil = 0;
            else if (meter.Camber is double stable)
            {
                HoldSample(stable);
                armedUntil = 0;
            }
        }
        hold.IsEnabled = meter.Calibrated;
        hold.Text = capture.Held.HasValue ? "Powtórz pomiar" : armedUntil != 0 ? "Anuluj zatrzymanie" : "Zatrzymaj wynik";
        if (capture.Held is double held)
        {
            state.Text = "WYNIK ZATRZYMANY";
            state.TextColor = Ui.Accent;
            angle.Text = $"{held:F1}°";
            status.Text = capture.Difference is double delta
                ? $"Poprzedni {capture.First:F1}°   •   Różnica {delta:F2}°"
                : "Możesz odłożyć telefon. Aby sprawdzić wynik, odsuń telefon, wybierz Powtórz i przyłóż go ponownie.";
            apply.IsEnabled = true;
            apply.BackgroundColor = Ui.Accent;
            apply.TextColor = Ui.Paper;
            return;
        }
        apply.IsEnabled = meter.Camber.HasValue;
        var ready = meter.Camber.HasValue;
        state.Text = ready ? "STABILNY  •  GOTOWY DO ZAPISU"
            : meter.Pending ? "ZEROWANIE" : meter.Calibrated ? "PODGLĄD" : "KĄT SUROWY";
        state.TextColor = ready ? Ui.Accent : Color.FromArgb("#F8BC77");
        apply.BackgroundColor = ready ? Ui.Accent : Ui.Field;
        apply.TextColor = ready ? Ui.Paper : Ui.Muted;
        var shown = meter.Camber ?? meter.Display(now);
        angle.Text = shown is double a ? $"{a:F1}°" : "—";
        status.Text = (meter.TimedOut ? $"Nie wyzerowano. {timeoutHint} Ponów próbę."
            : meter.Pending ? $"Zerowanie • {hint}"
            : !meter.Calibrated ? hint
            : ready ? (capture.First is double prior ? $"Poprzedni {prior:F1}°   •   Różnica {Math.Abs(prior - meter.Camber!.Value):F2}°" : "Wyzerowano. Możesz wstawić wynik.")
            : $"Wyzerowano • {hint}")
            + (gyroMissing ? " Tylko akcelerometr." : "");
    }

    void StopSensors()
    {
        active = false;
        armedUntil = 0;
        meter.CancelZero();
        timer.Stop();
        last = nextDisplay = 0;
        Accelerometer.Default.ReadingChanged -= Sample;
        Gyroscope.Default.ReadingChanged -= Rotation;
        if (ownsAccel) Accelerometer.Default.Stop();
        if (ownsGyro) Gyroscope.Default.Stop();
        ownsAccel = ownsGyro = false;
        for (int i = 0; i < 16 && pending.Reader.TryRead(out _); i++) { }
        meter.ResetWindow();
    }

    protected override void OnDisappearing()
    {
        StopSensors();
        base.OnDisappearing();
    }
}
