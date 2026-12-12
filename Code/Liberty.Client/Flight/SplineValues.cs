using System.Collections.Generic;

namespace Liberty.Client.Flight;

public class SplineValues
{
    public float[] Values = [];
    public List<SplineSpan> Spans = [];

    public SplineValues()
    {
    }

    public void Set(int count, global::System.ReadOnlySpan<float> source, int stride)
    {
        Values = new float[count];
        for (int valueIndex = 0; valueIndex < count; valueIndex++)
        {
            Values[valueIndex] = source[valueIndex * stride];
        }
        BuildSpans(Values, count - 1, Spans);
    }

    public float Evaluate(float fraction)
    {
        int count = Spans.Count;
        if (fraction == 1.0f)
        {
            return Values[count];
        }

        double product = count * fraction;
        double whole = global::System.Math.Truncate(product);
        float spanFraction = (float)(product - whole);
        return Spans[DoubleToInt(whole)].Evaluate(spanFraction);
    }

    internal static void BuildSpans(global::System.ReadOnlySpan<float> values, int spanCount, List<SplineSpan> spans)
    {
        spans.Clear();

        float[] gamma = new float[spanCount + 1];
        float[] delta = new float[spanCount + 1];
        float[] derivatives = new float[spanCount + 1];

        gamma[0] = 0.5f;
        for (int pointIndex = 1; pointIndex < spanCount; pointIndex++)
        {
            gamma[pointIndex] = 1.0f / (4.0f - gamma[pointIndex - 1]);
        }
        gamma[spanCount] = 1.0f / (2.0f - gamma[spanCount - 1]);

        delta[0] = (values[1] - values[0]) * gamma[0] * 3.0f;
        for (int pointIndex = 1; pointIndex < spanCount; pointIndex++)
        {
            delta[pointIndex] = ((values[pointIndex + 1] - values[pointIndex - 1]) * 3.0f - delta[pointIndex - 1]) * gamma[pointIndex];
        }
        delta[spanCount] = ((values[spanCount] - values[spanCount - 1]) * 3.0f - delta[spanCount - 1]) * gamma[spanCount];

        derivatives[spanCount] = delta[spanCount];
        for (int pointIndex = spanCount - 1; pointIndex >= 0; pointIndex--)
        {
            derivatives[pointIndex] = delta[pointIndex] - gamma[pointIndex] * derivatives[pointIndex + 1];
        }

        for (int pointIndex = 0; pointIndex < spanCount; pointIndex++)
        {
            spans.Add(new SplineSpan
            {
                Constant = values[pointIndex],
                Linear = derivatives[pointIndex],
                Quadratic = (values[pointIndex + 1] - values[pointIndex]) * 3.0f - derivatives[pointIndex] * 2.0f - derivatives[pointIndex + 1],
                Cubic = (values[pointIndex] - values[pointIndex + 1]) * 2.0f + derivatives[pointIndex] + derivatives[pointIndex + 1],
            });
        }
    }
}
