using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

public sealed class VectorStream : ChannelObject
{
    private readonly float[] _lastResult = new float[3];

    internal VectorStream(SceneEngine? engine, ChannelArchetype? archetype) : base(engine, archetype)
    {
    }

    internal VectorStream(SceneEngine? engine, IVirtualChannel control) : base(engine, control)
    {
    }

    internal override uint DataType => ChannelArchetype.VectorType;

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
