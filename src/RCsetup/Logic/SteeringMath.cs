namespace RCsetup.Logic;

public static class SteeringMath
{
    public static double Delta(double yaw, double reference) =>
        Math.IEEERemainder(yaw - reference, 360);

    public static double Toe(double delta, bool left) => left ? -delta : delta;
    public static double Ackermann(double inner, double outer) => Math.Abs(inner) - Math.Abs(outer);

    // The contact edge defines a line, so reversing the phone adds no angle.
    public static double Line(double angle, double reference) =>
        Math.IEEERemainder(angle - reference, 180);

    // Yaw increases to the left. With toe-in the right wheel points left.
    public static (double Total, double Mean) PairToe(double left, double right)
    {
        double total = Line(right, left);
        return (total, total / 2);
    }

    public static double Heading(double x, double y, double z, double w, bool shortEdge) =>
        180 / Math.PI * (shortEdge
            ? Math.Atan2(2 * (x*y + z*w), 1 - 2 * (y*y + z*z))
            : Math.Atan2(2 * (z*w - x*y), 1 - 2 * (x*x + z*z)));

    public static (double Inner, double Outer, double Difference) Turn(
        double leftZero, double rightZero, double left, double right, bool turnLeft)
    {
        double l = Line(left, leftZero), r = Line(right, rightZero);
        double inner = turnLeft ? l : -r, outer = turnLeft ? r : -l;
        return (inner, outer, inner - outer);
    }
}
