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
            if (!active) return Task.CompletedTask;
            if (meter.Pending) meter.CancelZero();
            else meter.RequestZero(Environment.TickCount64);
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
        if (Dispatcher.IsDispatchRequired)
        {
            Dispatcher.Dispatch(() => Rotation(sender, e));
            return;
        }
        if (!active) return;
        speed = e.Reading.AngularVelocity.Length();
        gyroAt = Environment.TickCount64;
        if (speed > .04f) meter.ResetWindow();
    }

    void Sample(object? sender, AccelerometerChangedEventArgs e)
    {
        if (!active) return;
        if (Dispatcher.IsDispatchRequired)
        {
            Dispatcher.Dispatch(() => Sample(sender, e));
            return;
        }
        last = Environment.TickCount64;
        meter.Add(last, e.Reading.Acceleration, ownsGyro && last - gyroAt > 250 ? float.NaN : speed);
    }

    bool Fresh() => active && Environment.TickCount64 - last <= 200;

    void Render()
    {
        if (!Fresh()) meter.ResetWindow();
        if (!active) return;
        var now = Environment.TickCount64;
        meter.CheckZero(now);
        zero.IsEnabled = true;
        zero.Text = meter.Pending ? "Anuluj zerowanie" : "Wyzeruj na wzorcu";
        apply.IsEnabled = meter.Camber.HasValue;
        angle.Text = meter.Camber is double a ? $"{a:F1}°"
            : meter.Reading is double raw ? $"{raw:F1}°" : "—";
        status.Text = meter.TimedOut ? "Nie wyzerowano. Sprawdź pion i ponów próbę."
            : !Fresh() ? "Brak aktualnych próbek akcelerometru."
            : ownsGyro && now - gyroAt > 250 ? "Brak aktualnych próbek żyroskopu."
            : meter.Pending ? (meter.Reading.HasValue
                ? "Zerowanie • odchylenie przekracza 3°. Popraw pion."
                : "Zerowanie • trzymaj nieruchomo" + new string('.', (int)(now / 300 % 4)))
            : !meter.Calibrated ? "Kąt surowy. Oprzyj telefon o pionowy wzorzec i wyzeruj."
            : meter.Camber.HasValue ? "Wyzerowano. Odczyt stabilny."
            : "Wyzerowano. Przyłóż telefon do obręczy i trzymaj nieruchomo.";
    }

    void StopSensors()
    {
        active = false;
        meter.CancelZero();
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
