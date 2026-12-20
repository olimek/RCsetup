namespace RCsetup;

// Top view: the nose points upwards, so the driver's left is on the left.
internal sealed class CarMeasurementGuide : IDrawable
{
    internal bool Rear { get; set; }
    internal bool Left { get; set; } = true;
    internal bool Vertical { get; set; }
    internal int Turn { get; set; }
    internal bool Completed { get; set; }

    public void Draw(ICanvas canvas, RectF bounds)
    {
        canvas.SaveState();
        float scale = Math.Min(bounds.Width / 300f, bounds.Height / 300f);
        canvas.Translate(bounds.Width / 2, bounds.Height / 2);
        canvas.Scale(scale, scale);
        canvas.FontColor = Ui.Ink;
        canvas.FontSize = 14;
        canvas.DrawString(AppSettings.T("PRZÓD", "FRONT"), -70, -145, 140, 25, HorizontalAlignment.Center, VerticalAlignment.Center);
        canvas.StrokeColor = Ui.Ink;
        canvas.StrokeSize = 2;
        canvas.DrawLine(0, -115, 0, -133);
        canvas.DrawLine(0, -133, -5, -127);
        canvas.DrawLine(0, -133, 5, -127);
        canvas.DrawRoundedRectangle(-45, -105, 90, 210, 25);
        canvas.DrawRoundedRectangle(-34, -60, 68, 105, 12);
        canvas.DrawString("L", -125, -15, 30, 30, HorizontalAlignment.Center, VerticalAlignment.Center);
        canvas.DrawString("P", 95, -15, 30, 30, HorizontalAlignment.Center, VerticalAlignment.Center);
        for (int i = 0; i < 4; i++)
        {
            bool left = i % 2 == 0;
            bool rear = i >= 2;
            float x = left ? -72 : 54;
            float y = rear ? 59 : -88;
            bool current = !Completed && left == Left && rear == Rear;
            canvas.FillColor = current ? Ui.Accent : Ui.Field;
            canvas.FillRoundedRectangle(x, y, 18, 30, 5);
            canvas.StrokeColor = current ? Ui.Accent : Ui.Muted;
            canvas.DrawRoundedRectangle(x, y, 18, 30, 5);
            if (current)
            {
                // Phone is shown touching the outer face of the selected tyre.
                canvas.StrokeColor = Ui.Accent;
                canvas.StrokeSize = 3;
                canvas.DrawRoundedRectangle(left ? -97 : 77, y - 5, 15, 40, 4);
                canvas.DrawLine(left ? -82 : 77, y, left ? -82 : 77, y + 30);
            }
        }
        canvas.FontColor = Ui.Ink;
        canvas.FontSize = 13;
        string caption = Completed ? AppSettings.T("POMIAR ZAKOŃCZONY", "MEASUREMENT COMPLETE") : (Vertical ? AppSettings.T("TELEFON PIONOWO", "PHONE UPRIGHT") : AppSettings.T("EKRAN DO GÓRY", "SCREEN UP"));
        canvas.DrawString(caption, -110, 108, 220, 22, HorizontalAlignment.Center, VerticalAlignment.Center);
        if (Turn != 0)
            canvas.DrawString(Turn < 0 ? AppSettings.T("SKRĘT W LEWO", "STEER LEFT") : AppSettings.T("SKRĘT W PRAWO", "STEER RIGHT"),
                -100, 130, 200, 20, HorizontalAlignment.Center, VerticalAlignment.Center);
        canvas.RestoreState();
    }
}
