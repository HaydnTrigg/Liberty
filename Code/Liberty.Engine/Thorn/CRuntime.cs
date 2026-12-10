using System;

namespace Liberty.Engine.Thorn;

public static class CRuntime
{
    public static int Truncate(double value) =>
        double.IsNaN(value) || value >= 2147483648.0 || value < -2147483648.0 ? int.MinValue : (int)value;

    public static int Round(float value)
    {
        double rounded = Math.Round(value, MidpointRounding.ToEven);
        return double.IsNaN(rounded) || rounded >= 2147483648.0 || rounded < -2147483648.0 ? int.MinValue : (int)rounded;
    }
}
