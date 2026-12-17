namespace RCsetup.Logic;

public static class SteeringMath
{
    public static double Delta(double yaw, double reference) =>
        Math.IEEERemainder(yaw - reference, 360);

    public static double Toe(double delta, bool left) => left ? -delta : delta;
    public static double Ackermann(double inner, double outer) => Math.Abs(inner) - Math.Abs(outer);
}
