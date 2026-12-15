using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

public sealed class QuaternionStream : ChannelObject
{
    private readonly float[] _lastResult = [1.0f, 0.0f, 0.0f, 0.0f];

    internal QuaternionStream(SceneEngine engine, ChannelArchetype archetype) : base(engine, archetype)
    {
    }

    internal QuaternionStream(SceneEngine engine, IVirtualChannel control) : base(engine, control)
    {
    }

    internal override ChannelDataType DataType => ChannelDataType.Quaternion;

    internal override Span<float> Result => _lastResult;

    internal override void InterpolateAndStore(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio) =>
        Blend(_lastResult, baseValue, nextValue, ratio);

    internal override void Blend(Span<float> destination, ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        Quaternion result = Quaternion.Slerp(Quaternion.From(baseValue), Quaternion.From(nextValue), ratio);

        if (Weight != 1.0f)
        {
            result = Quaternion.Slerp(Quaternion.Identity, result, Weight);
        }
        result.CopyTo(destination);
    }
}
