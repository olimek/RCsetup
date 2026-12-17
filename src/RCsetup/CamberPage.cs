using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Devices.Sensors;
using RCsetup.Logic;

namespace RCsetup;

internal sealed class CamberPage : ContentPage
{
    readonly CamberMeter meter = new();
    readonly Label angle = Ui.Text("—", 46, true);
    readonly Label status = Ui.Text("Ustaw telefon pionowo.");
    readonly Button zero, apply;
    readonly IDispatcherTimer timer;
    readonly Action<string> accept;
    long last, gyroAt;
    float speed;
    bool active, ownsGyro, ownsAccel;

    public CamberPage(string axle, Action<string> accept)
    {
        this.accept = accept;
        Title = axle;
        BackgroundColor = Ui.Paper;
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(100);
        timer.Tick += (_, _) => Render();
        zero = Ui.Action("Wyzeruj na wzorcu", () =>
        {
            if (Fresh()) meter.SetZero();
            Render();
            return Task.CompletedTask;
        });
        apply = Ui.Action("Wstaw do formularza", async () =>
        {
            if (!Fresh() || meter.Camber is not double a) return;
            this.accept(a.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            await Navigation.PopAsync();
        }, true);
        zero.IsEnabled = apply.IsEnabled = false;
        Content = new ScrollView { Content = new VerticalStackLayout
        {
            Padding = 20, Spacing = 16,
            Children = {
                Ui.Text("Camber • pomiar próbny", 22, true),
                Ui.Text("1. Ustaw auto na poziomej płycie. Oprzyj tył telefonu o pionowy wzorzec, górą do góry. Wyzeruj."),
                Ui.Text("2. Przyłóż tę samą powierzchnię do obręczy, ekranem na zewnątrz. Omiń wyspę aparatu i nie obciążaj zawieszenia."),
                angle, status, zero, apply,
                Ui.Text("Jedna wartość na oś. Góra koła do środka oznacza kąt ujemny. Konfigurację zapisz w edytorze.")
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
        gyroAt = Environment.TickCount64;
        if (speed > .04f) meter.ResetWindow();
    }

    void Sample(object? sender, AccelerometerChangedEventArgs e)
    {
        if (!active) return;
        last = Environment.TickCount64;
        meter.Add(last, e.Reading.Acceleration, ownsGyro && last - gyroAt > 250 ? float.NaN : speed);
    }

    bool Fresh() => active && Environment.TickCount64 - last <= 200;

    void Render()
    {
        if (!Fresh()) meter.ResetWindow();
        zero.IsEnabled = meter.Reading is >= -3 and <= 3;
        apply.IsEnabled = meter.Camber.HasValue;
        angle.Text = meter.Camber is double a ? $"{a:F1}°" : "—";
        status.Text = meter.Reading is null ? "Trzymaj telefon pionowo i nieruchomo."
            : !meter.Calibrated ? (zero.IsEnabled ? "Gotowy do zerowania." : "Sprawdź pion wzorca.")
            : "Stabilny odczyt względem wzorca.";
    }

    void StopSensors()
    {
        active = false;
        timer.Stop();
        Accelerometer.Default.ReadingChanged -= Sample;
        Gyroscope.Default.ReadingChanged -= Rotation;
        if (ownsAccel) Accelerometer.Default.Stop();
        if (ownsGyro) Gyroscope.Default.Stop();
        ownsAccel = ownsGyro = false;
        meter.ResetWindow();
    }

    protected override void OnDisappearing()
    {
        StopSensors();
        base.OnDisappearing();
    }
}
