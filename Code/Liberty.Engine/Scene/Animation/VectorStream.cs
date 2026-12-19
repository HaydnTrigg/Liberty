using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

public sealed class VectorStream : ChannelObject
{
    private readonly float[] _lastResult = new float[Vector.FloatCount];

    internal VectorStream(ChannelArchetype? archetype, IVirtualChannel? control) : base(archetype, control)
    {
    }

    internal override ChannelDataType DataType => ChannelDataType.Vector;

    internal override Span<float> Result => _lastResult;

    internal override void InterpolateAndStore(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio) =>
        Blend(_lastResult, baseValue, nextValue, ratio);

    internal override void Blend(Span<float> destination, ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        Vector baseVector = Vector.From(baseValue);
        Vector result = baseVector + (Vector.From(nextValue) - baseVector) * ratio;
        result *= Weight * TranslationScale;
        result.CopyTo(destination);
    }
}
