using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Liberty.Platform;

public static class FloatConversion
{
    public static int FloatToInt(float value) => Sse.ConvertToInt32WithTruncation(Vector128.CreateScalarUnsafe(value));

    public static int DoubleToInt(double value) => Sse2.ConvertToInt32WithTruncation(Vector128.CreateScalarUnsafe(value));

    public static int FloatToIntRounded(float value) => Sse.ConvertToInt32(Vector128.CreateScalarUnsafe(value));

    public static long FloatToLong(float value) => DoubleToLong(value);

    public static long DoubleToLong(double value) =>
        value >= -9223372036854775808.0 && value < 9223372036854775808.0 ? (long)value : long.MinValue;
}
