namespace Liberty.Client.Flight;

public class GateTunnelSpline : SplineValues
{
    public GateTunnelSpline()
    {
        MinValue = 0.0f;
        MaxValue = 1.0f;
    }

    public float MinValue;
    public float MaxValue;

    internal static float DrawValue(float min, float max)
    {
        return GameRandom.NextSingle(min, max);
    }

    public void Init(int count, float min, float max, int zeroFirst, int zeroLast)
    {
        float[] drawn = new float[count];

        MinValue = min;
        MaxValue = max;
        for (int valueIndex = 0; valueIndex < count; valueIndex++)
        {
            drawn[valueIndex] = DrawValue(MinValue, MaxValue);
        }
        for (int valueIndex = 0; valueIndex < zeroFirst; valueIndex++)
        {
            drawn[valueIndex] = 0.0f;
        }
        for (int valueIndex = count - zeroLast; valueIndex < count; valueIndex++)
        {
            drawn[valueIndex] = 0.0f;
        }
        Set(count, drawn, 1);
    }

    public void Shift(int keep)
    {
        int count = Values.Length;
        if (keep < 8 || count < 8)
        {
            return;
        }

        int valueIndex;
        for (valueIndex = 0; valueIndex < keep; valueIndex++)
        {
            Values[valueIndex] = Values[count - keep + valueIndex];
        }
        for (; valueIndex < count; valueIndex++)
        {
            Values[valueIndex] = DrawValue(MinValue, MaxValue);
        }
        BuildSpans(Values, count - 1, Spans);
    }
}
