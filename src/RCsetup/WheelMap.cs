using RCsetup.Logic;

namespace RCsetup;

internal sealed class WheelMap : VerticalStackLayout
{
    readonly List<Action> refresh = new();
    public void UpdateValues() { foreach (var run in refresh) run(); }

    public WheelMap(Dictionary<string,string> data, Func<string,bool,Task> measure, Func<string,Task> toggle)
    {
        Spacing = 8;
        Add(Ui.Text("Camber  •  dotknij koła, aby zmierzyć", 15, true));
        var plan = new Grid { HeightRequest = 222, RowSpacing = 0 };
        foreach (var width in new[] { 1f, 1.15f, 1f })
            plan.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(width, GridUnitType.Star)));
        foreach (var height in new[] { 76, 70, 76 })
            plan.RowDefinitions.Add(new RowDefinition(new GridLength(height)));
        var outline = new GraphicsView { Drawable = new ChassisDrawing(), InputTransparent = true };
        plan.Add(outline, 0, 0);
        Grid.SetColumnSpan(outline, 3);
        Grid.SetRowSpan(outline, 3);
        Add(plan);
        foreach (string axle in new[] { "Front", "Rear" })
        {
            bool front = axle == "Front";
            string id = front ? "camber_front_deg" : "camber_rear_deg";
            int row = front ? 0 : 2;
            string title = front ? "Przód" : "Tył";
            string? Value(bool right) => data.GetValueOrDefault(Wheels.Key(id, Wheels.Split(data, axle), right));
            foreach (bool right in new[] { false, true })
            {
                string code = (front ? "F" : "R") + (right ? "R" : "L");
                var wheel = Ui.Action(code, () => measure(axle, right), true);
                wheel.LineBreakMode = LineBreakMode.WordWrap;
                wheel.FontSize = 16;
                wheel.Padding = 2;
                wheel.BackgroundColor = Ui.Ink;
                refresh.Add(() => wheel.Text = code + "\n" + (Value(right) is string s ? s + "°" : "—"));
                plan.Add(wheel, right ? 2 : 0, row);
            }
            var delta = Ui.Text("", 13, true);
            delta.HorizontalTextAlignment = TextAlignment.Center;
            delta.VerticalTextAlignment = TextAlignment.Center;
            delta.BackgroundColor = Colors.White;
            delta.Margin = new Thickness(5, 14);
            plan.Add(delta, 1, row);
            var mode = Ui.Action("", () => toggle(axle));
            Add(mode);
            refresh.Add(() =>
            {
                bool split = Wheels.Split(data, axle);
                mode.Text = title + (split ? "  ·  Połącz strony" : "  ·  Rozdziel strony");
                static bool Parse(string? s, out double n) => double.TryParse(s?.Replace(',', '.'),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out n)
                    && double.IsFinite(n);
                delta.Text = title + "\n" + (!split ? "Wspólnie" :
                    Parse(Value(false), out var l) && Parse(Value(true), out var r)
                        ? $"Δ {Math.Abs(l-r):0.##}°" : "Δ —");
            });
        }
        UpdateValues();
    }

    sealed class ChassisDrawing : IDrawable
    {
        public void Draw(ICanvas canvas, RectF bounds)
        {
            float x = bounds.Width / 2;
            canvas.FillColor = Color.FromArgb("#DDE9F3");
            canvas.FillRoundedRectangle(x-36, 4, 72, 214, 18);
            canvas.StrokeColor = Ui.Muted;
            canvas.StrokeSize = 4;
            foreach (float y in new[] { 38f, 184f }) canvas.DrawLine(x*.55f, y, x*1.45f, y);
            canvas.StrokeColor = Ui.Accent;
            canvas.DrawLine(x, 132, x, 91);
            canvas.DrawLine(x, 91, x-10, 102);
            canvas.DrawLine(x, 91, x+10, 102);
        }
    }
}
