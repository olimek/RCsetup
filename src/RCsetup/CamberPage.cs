using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Devices.Sensors;
using RCsetup.Logic;

namespace RCsetup;

internal sealed class CamberPage : ContentPage
{
    readonly CamberMeter meter = new();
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
        SafeAreaEdges = Microsoft.Maui.SafeAreaRegions.Container;
        BackgroundColor = Ui.Paper;
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(100);
        timer.Tick += (_, _) => Render();
        zero = new Button
        {
            Text = "Wyzeruj na wzorcu", MinimumHeightRequest = 48,
            BackgroundColor = Ui.Accent, TextColor = Colors.White, CornerRadius = 13
        };
        zero.Clicked += (_, _) =>
        {
            if (!active) return;
            if (meter.Pending) meter.CancelZero();
            else if (Fresh() && Volatile.Read(ref motion) == 0) meter.ZeroFromButton(Environment.TickCount64);
            else meter.RequestZero(Environment.TickCount64);
            apply.IsEnabled = false;
            nextDisplay = 0;
        };
        apply = Ui.Action("Wstaw do formularza", async () =>
        {
            if (!Fresh() || Volatile.Read(ref motion) != 0 || meter.Camber is not double a) return;
            this.accept(a.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            await Navigation.PopAsync();
        }, true);
        zero.IsEnabled = apply.IsEnabled = false;
        state.HorizontalTextAlignment = angle.HorizontalTextAlignment = status.HorizontalTextAlignment = TextAlignment.Center;
        status.MinimumHeightRequest = 54;
        Content = new ScrollView { Content = new VerticalStackLayout
        {
            Padding = 20, Spacing = 16,
            Children = {
                Ui.Card(new VerticalStackLayout { Spacing = 8, Children = { state, angle, status } }),
                zero, apply,
                Ui.Text("1. Oprzyj tył telefonu o pionowy wzorzec i wyzeruj. Trzymaj telefon górą do góry."),
                Ui.Text("2. Przyłóż tę samą powierzchnię do obręczy, ekranem na zewnątrz. Nie obciążaj zawieszenia."),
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
            meter.Track(last, sample.G);
            if (!moving && now - last <= 200)
                meter.Add(last, sample.G, ownsGyro && !gyroMissing ? speed : 0f);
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
        apply.IsEnabled = meter.Camber.HasValue;
        var ready = meter.Camber.HasValue;
        state.Text = ready ? "STABILNY  •  GOTOWY DO ZAPISU"
            : meter.Pending ? "ZEROWANIE" : meter.Calibrated ? "PODGLĄD" : "KĄT SUROWY";
        state.TextColor = ready ? Ui.Accent : Color.FromArgb("#945000");
        apply.BackgroundColor = ready ? Ui.Accent : Color.FromArgb("#DDE9F3");
        apply.TextColor = ready ? Colors.White : Ui.Muted;
        var shown = meter.Camber ?? meter.Display(now);
        angle.Text = shown is double a ? $"{a:F1}°" : "—";
        status.Text = (meter.TimedOut ? $"Nie wyzerowano. {timeoutHint} Ponów próbę."
            : meter.Pending ? $"Zerowanie • {hint}"
            : !meter.Calibrated ? hint
            : ready ? "Wyzerowano. Możesz wstawić wynik."
            : $"Wyzerowano • {hint}")
            + (gyroMissing ? " Tylko akcelerometr." : "");
    }

    void StopSensors()
    {
        active = false;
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
