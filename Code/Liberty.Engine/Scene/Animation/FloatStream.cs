using System;

namespace Liberty.Engine.Scene.Animation;

public sealed class FloatStream : ChannelObject
{
    private readonly float[] _lastResult = new float[1];
    private JointType _targetJointType = JointType.None;

    internal FloatStream(SceneEngine engine, ChannelArchetype archetype) : base(engine, archetype)
    {
    }

    internal FloatStream(SceneEngine engine, IVirtualChannel control) : base(engine, control)
    {
    }

    internal override ChannelDataType DataType => ChannelDataType.Float;

    internal override Span<float> Result => _lastResult;

    internal override bool SetTarget(in Target newTarget, int newRoot)
    {
        bool result = base.SetTarget(newTarget, newRoot);
        if (result && Engine.GetJointInfo(newTarget.Instance) is JointInfo info)
        {
            _targetJointType = info.Type;
        }
        return result;
    }

    internal override void InterpolateAndStore(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio) =>
        Blend(_lastResult, baseValue, nextValue, ratio);

    internal override void Blend(Span<float> destination, ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        destination[0] = _targetJointType == JointType.Revolute
            ? InterpolateArc(baseValue[0], nextValue[0], ratio)
            : Interpolate(baseValue[0], nextValue[0], ratio);

        destination[0] *= Weight;
    }
}
