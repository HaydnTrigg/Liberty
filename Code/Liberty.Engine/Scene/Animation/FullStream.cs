using System;
using Liberty.Engine.Mathematics;
using Liberty.Files.FileSystems;

namespace Liberty.Engine.Scene.Animation;

public sealed class FullStream : ChannelObject
{
    private readonly float[] _lastResult = [0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f];
    private Matrix3 _startOrientation = Matrix3.Identity;
    private Vector _startPosition;

    internal FullStream(SceneEngine? engine, ChannelArchetype? archetype) : base(engine, archetype)
    {
    }

    internal FullStream(SceneEngine? engine, IVirtualChannel control) : base(engine, control)
    {
    }

    internal override uint DataType => ChannelArchetype.QuaternionType | ChannelArchetype.VectorType;

    internal override Span<float> Result => _lastResult;

    internal Vector Position
    {
        get => Vector.From(_lastResult);
        private set => value.CopyTo(_lastResult);
    }

    internal Quaternion Orientation
    {
        get => Quaternion.From(_lastResult.AsSpan(3));
        private set => value.CopyTo(_lastResult.AsSpan(3));
    }

    private void InterpolateRelative(Span<float> destination, ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        Blend(destination, baseValue, nextValue, ratio);

        if (Weight != 1.0f)
        {
            Quaternion.Slerp(Quaternion.Identity, Quaternion.From(destination[3..]), Weight).CopyTo(destination[3..]);
        }
    }

    internal override void InterpolateAndStore(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        Span<float> frame = new float[7];
        InterpolateRelative(frame, baseValue, nextValue, ratio);

        Vector framePosition = Vector.From(frame);
        Quaternion frameOrientation = Quaternion.From(frame[3..]);

        if (Target.Type == TargetType.Object)
        {
            Vector offset = framePosition * (TranslationScale * Weight);
            Position = _startOrientation * offset + _startPosition;
            Orientation = new Quaternion(_startOrientation) * frameOrientation;
        }
        else if (Target.Type == TargetType.Joint)
        {
            Position = framePosition;
            Orientation = frameOrientation;
        }
    }

    internal override void Blend(Span<float> destination, ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        Vector.Lerp(Vector.From(baseValue), Vector.From(nextValue), ratio).CopyTo(destination);
        Quaternion.Slerp(Quaternion.From(baseValue[3..]), Quaternion.From(nextValue[3..]), ratio).CopyTo(destination[3..]);
    }

    private static Vector Between(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        Vector baseVector = Vector.From(baseValue);
        return baseVector + (Vector.From(nextValue) - baseVector) * ratio;
    }

    internal override Vector GetTranslation(float interval)
    {
        ChannelArchetype archetype = Archetype!;

        interval *= TimeScale;

        float duration = archetype.Duration;

        Vector total = new(0, 0, 0);

        float startTime = PlaybackHead;
        float endTime = IsBackwards ? startTime - interval : startTime + interval;

        bool overrun = IsBackwards ? endTime < 0 : endTime > duration;

        if (archetype.GetDataPair(startTime, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) != GeneralResult.Ok)
        {
            return total;
        }

        Vector startOffset = Between(baseValue, nextValue, ratio);
        startOffset *= Weight * TranslationScale;

        if (overrun && (Flags & AnimationFlags.Loop) != 0)
        {
            archetype.GetDataAtExtreme(!IsBackwards, out ReadOnlySpan<float> lastValue);

            Vector lastOffset = Vector.From(lastValue) * Weight * TranslationScale;
            total = lastOffset - startOffset;

            archetype.GetDataAtExtreme(IsBackwards, out ReadOnlySpan<float> firstValue);

            Vector firstOffset = Vector.From(firstValue) * Weight * TranslationScale;

            if (IsBackwards)
            {
                endTime = duration - endTime;
            }
            else
            {
                endTime -= duration;
            }

            if (archetype.GetDataPair(endTime, out baseValue, out nextValue, out ratio) == GeneralResult.Ok)
            {
                Vector endOffset = Between(baseValue, nextValue, ratio);
                endOffset *= Weight * TranslationScale;

                total += endOffset - firstOffset;
            }
        }
        else
        {
            if (archetype.GetDataPair(endTime, out baseValue, out nextValue, out ratio) == GeneralResult.Ok)
            {
                Vector endOffset = Between(baseValue, nextValue, ratio);
                endOffset *= Weight * TranslationScale;

                total = endOffset - startOffset;
            }
            else
            {
                total = new Vector(0, 0, 0);
            }
        }

        return _startOrientation * total;
    }

    internal override void GetCurrentOffset(out Vector absolute, out Vector offset)
    {
        absolute = default;
        offset = default;

        ChannelArchetype archetype = Archetype!;
        ReadOnlySpan<float> baseValue;
        ReadOnlySpan<float> nextValue;
        float ratio;

        if (IsFinished)
        {
            if (archetype.GetDataAtExtreme(!IsBackwards, out baseValue) != GeneralResult.Ok)
            {
                return;
            }
            nextValue = baseValue;
            ratio = 0;
        }
        else if (archetype.GetDataPair(PlaybackHead, out baseValue, out nextValue, out ratio) != GeneralResult.Ok)
        {
            return;
        }

        Span<float> frame = new float[7];
        InterpolateRelative(frame, baseValue, nextValue, ratio);

        offset = Vector.From(frame);
        absolute = _startPosition + _startOrientation * offset;
    }

    internal override void AdjustStartPosition(in Vector delta)
    {
        _startPosition += delta;
        if (IsSuspended)
        {
            Suspend();
        }
    }

    internal override void StartWithoutErrorCheck(StartParameters parameters)
    {
        base.StartWithoutErrorCheck(parameters);

        if (Target.Type != TargetType.Object)
        {
            _startOrientation = Matrix3.Identity;
            _startPosition = default;
            return;
        }

        ChannelArchetype archetype = Archetype!;
        ReadOnlySpan<float> baseValue = default;
        ReadOnlySpan<float> nextValue = default;
        float ratio = 0;

        if (parameters.StartTime == 0.0f || (parameters.Flags & AnimationFlags.NoTranslationOffset) != 0 ||
            archetype.GetDataPair(PlaybackHead, out baseValue, out nextValue, out ratio) != GeneralResult.Ok)
        {
            if (parameters.Transform is Transform start)
            {
                _startOrientation = start.Orientation;
                _startPosition = start.Translation;
            }
            else
            {
                _startOrientation = Engine!.GetOrientation(Target.Instance);
                _startPosition = Engine.GetPosition(Target.Instance);
            }
        }
        else
        {
            Span<float> data = new float[7];
            InterpolateRelative(data, baseValue, nextValue, ratio);
            Vector positionOffset = Vector.From(data) * (TranslationScale * Weight);
            Quaternion orientationOffset = Quaternion.From(data[3..]);

            if (parameters.Transform is Transform start)
            {
                _startOrientation = start.Orientation;
                _startPosition = start.Translation - _startOrientation * positionOffset;
            }
            else
            {
                _startOrientation = Engine!.GetOrientation(Target.Instance) * new Matrix3(orientationOffset).Transpose();
                _startPosition = Engine.GetPosition(Target.Instance) - _startOrientation * positionOffset;
            }
        }
    }

    internal override void ChangePosition(in Vector position)
    {
        if (Target.Type != TargetType.Object)
        {
            return;
        }

        if (Archetype!.GetDataPair(PlaybackHead, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) != GeneralResult.Ok)
        {
            return;
        }

        Vector offset = Between(baseValue, nextValue, ratio) * Weight * TranslationScale;

        _startPosition = position - _startOrientation * offset;

        Position = position;
    }

    internal override void ChangeOrientation(in Matrix3 orientation)
    {
        if (Target.Type != TargetType.Object)
        {
            return;
        }

        if (Archetype!.GetDataPair(PlaybackHead, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) != GeneralResult.Ok)
        {
            return;
        }

        Span<float> frame = new float[7];
        InterpolateRelative(frame, baseValue, nextValue, ratio);

        Vector positionOffset = Vector.From(frame);
        Quaternion orientationOffset = Quaternion.From(frame[3..]);

        Matrix3 relative = orientation * Engine!.GetOrientation(Target.Instance).Transpose();

        Matrix3 newStartOrientation = relative * _startOrientation;

        Vector position = _startPosition + _startOrientation * positionOffset;
        Vector newStartPosition = position - newStartOrientation * positionOffset;

        _startPosition = newStartPosition;
        _startOrientation = newStartOrientation;

        Position = _startPosition + _startOrientation * positionOffset;
        Orientation = new Quaternion(newStartOrientation * new Matrix3(orientationOffset));
    }
}
