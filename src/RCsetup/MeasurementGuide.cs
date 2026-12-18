namespace RCsetup;

internal sealed class MeasurementGuide(bool vertical) : IDrawable
{
    internal static GraphicsView View(bool vertical) => new()
    {
        HeightRequest = 94, Drawable = new MeasurementGuide(vertical)
    };

    public void Draw(ICanvas canvas, RectF bounds)
    {
        canvas.SaveState();
        canvas.Translate(bounds.Width / 2, 46);
        if (!vertical) canvas.Rotate(-90);
        canvas.StrokeSize = 2;
        canvas.StrokeColor = Ui.Ink;
        canvas.DrawRoundedRectangle(-38, -35, 38, 70, 7);
        canvas.DrawRoundedRectangle(0, -42, 19, 84, 4);
        canvas.StrokeColor = Ui.Accent;
        canvas.StrokeSize = 4;
        canvas.DrawLine(0, -30, 0, 30);
        canvas.FillColor = Ui.Accent;
        canvas.FillCircle(0, -28, 4);
        canvas.FillCircle(0, 28, 4);
        canvas.RestoreState();
    }

    internal static void Signal()
    {
        try { Microsoft.Maui.Devices.HapticFeedback.Default.Perform(Microsoft.Maui.Devices.HapticFeedbackType.Click); }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e.Message); }
        try
        {
            Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView
                .PlaySoundEffect(Android.Views.SoundEffects.Click);
        }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e.Message); }
    }
}
