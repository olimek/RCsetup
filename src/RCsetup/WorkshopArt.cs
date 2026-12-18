namespace RCsetup;

internal sealed class WorkshopArt(int icon, Color color) : IDrawable
{
    internal static GraphicsView View(int icon, Color color) => new()
    {
        Drawable = new WorkshopArt(icon, color),
        HeightRequest = icon < 0 ? 108 : 26,
        InputTransparent = true
    };

    public void Draw(ICanvas c, RectF bounds)
    {
        c.SaveState();
        c.StrokeColor = c.FillColor = color;
        c.StrokeSize = 1.8f;
        c.StrokeLineCap = LineCap.Round;
        void Line(float a,float b,float x,float y) => c.DrawLine(a,b,x,y);
        if (icon >= 0)
        {
            c.Translate(bounds.Width/2-12, 1);
            switch (icon)
            {
                case 0:
                    Line(2,11,12,3); Line(12,3,22,11); Line(5,9,5,21); Line(19,9,19,21);
                    Line(5,21,19,21); Line(12,21,12,15); break;
                case 1:
                    for (int i=0;i<3;i++) { int y=5+7*i; Line(3,y,21,y); c.FillCircle(i==1?16:8,y,2.7f); }
                    break;
                case 2:
                    c.DrawCircle(12,12,9); Line(12,13,17,7); c.FillCircle(12,13,2); Line(6,16,18,16); break;
                case 3:
                    c.DrawCircle(12,12,9); Line(8,16,11,11); Line(11,11,16,8);
                    Line(16,8,13,13); Line(13,13,8,16); break;
                case 4:
                    c.DrawRoundedRectangle(3,10,18,9,2); Line(4,10,7,5); Line(7,5,17,5); Line(17,5,20,10);
                    c.FillCircle(7,14,1.4f); c.FillCircle(17,14,1.4f); Line(6,19,6,21); Line(18,19,18,21); break;
            }
        }
        else
        {
            float k = Math.Min(1.05f,bounds.Width/326);
            c.Translate((bounds.Width-326*k)/2, (bounds.Height-102*k)/2);
            c.Scale(k,k);
            void Shape(Color fill, params int[] pts)
            {
                var path = new PathF();
                path.MoveTo(pts[0],pts[1]);
                for(int i=2;i<pts.Length;i+=2) path.LineTo(pts[i],pts[i+1]);
                path.Close();
                c.FillColor = fill;
                c.FillPath(path);
            }
            c.FillColor = Ui.Paper;
            c.FillEllipse(8,87,310,13);
            Shape(Ui.Muted,277,46,285,22,291,22,285,46,309,46,309,22,315,22,317,53);
            Shape(color,264,16,324,16,324,21,264,21);
            Shape(Color.FromArgb("#D2DFE6"),7,77,18,56,95,43,143,12,213,12,270,42,311,48,320,63,315,87,10,87);
            Shape(Ui.Field,109,43,147,17,207,17,254,43);
            Shape(Ui.Muted,169,17,177,17,172,43,164,43);
            Shape(Ui.Field,9,75,60,74,89,82,230,82,290,67,319,66,315,88,10,88);
            Shape(Ui.Field,89,60,252,48,193,74,127,74);
            Shape(color,94,60,229,52,150,68);
            Shape(Colors.White,20,59,53,55,43,65,15,68);
            Shape(Color.FromArgb("#EB7365"),291,51,313,53,317,61,291,60);
            Line(92,86,241,86);
            foreach(int x in new[]{67,265})
            {
                c.FillColor = Ui.Paper; c.FillCircle(x,76,25);
                c.StrokeColor = Ui.Muted; c.DrawCircle(x,76,17);
                for(int i=0;i<10;i++)
                    Line(x,76,x+16*MathF.Cos(i*MathF.PI/5),76+16*MathF.Sin(i*MathF.PI/5));
                c.FillColor = color; c.FillCircle(x,76,4);
            }
        }
        c.RestoreState();
    }
}
