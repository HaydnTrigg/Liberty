using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

public class ChannelObject
{
    public const int AnimationComplete = 1;

    private readonly IVirtualChannel? _control;
    private Target _target;
    private EngineInstance? _root;

    private protected float PlaybackHead;

    internal ChannelObject(ChannelArchetype? archetype, IVirtualChannel? control)
    {
        Archetype = archetype;
        _control = control;
    }

    internal static ChannelObject? Create(ChannelDataType type, ChannelArchetype? archetype, IVirtualChannel? control) => type switch
    {
        ChannelDataType.Float => new FloatStream(archetype, control),
        ChannelDataType.Vector => new VectorStream(archetype, control),
        ChannelDataType.Quaternion => new QuaternionStream(archetype, control),
        ChannelDataType.VectorAndQuaternion => new FullStream(archetype, control),
        ChannelDataType.Event => new ChannelObject(archetype, control),
        _ => null,
    };

    internal bool IsRegistered { get; set; }

    internal AnimationOptions Options { get; private set; }

    public ChannelArchetype? Archetype { get; }

    private protected ChannelArchetype RequiredArchetype => Archetype ?? throw new InvalidOperationException("A virtual channel has no frames.");

    internal float TimeScale { get; private set; } = 1.0f;

    internal float Weight { get; private set; } = 1.0f;

    internal float TranslationScale { get; private set; } = 1.0f;

    internal bool IsSuspended { get; private set; }

    internal bool IsFinished { get; private set; }

    public Target Target => _target;

    internal EngineInstance? Root => _root;

    internal float CurrentTime => PlaybackHead;

    internal bool IsBackwards => TimeScale < 0.0;

    internal virtual ChannelDataType DataType => ChannelDataType.Event;

    internal float Duration => RequiredArchetype.Duration;

    internal virtual Span<float> Result => [];

    internal void GetLastResult(Span<float> destination) => Result.CopyTo(destination);

    internal void Finish() => IsFinished = true;

    internal virtual bool SetTarget(in Target newTarget, EngineInstance? newRoot)
    {
        _target = newTarget;
        _root = newRoot;

        if (_control != null)
        {
            return true;
        }

        ChannelDataType dataType = RequiredArchetype.DataType;

        if (_target.Type == TargetType.Joint)
        {
            int dataSize = 0;
            if (_target.Instance?.JointInfo is JointInfo info)
            {
                dataSize = info.StateVectorSize;
            }
            return dataSize * 4 == ChannelArchetype.GetFrameSize(dataType);
        }
        if (_target.Type == TargetType.Event)
        {
            return dataType == ChannelDataType.Event;
        }
        return ChannelArchetype.GetFrameSize(dataType) == 16 + 12;
    }

    internal bool Start(StartParameters parameters)
    {
        bool result = LegalStartParameters(parameters);
        if (result)
        {
            StartWithoutErrorCheck(parameters);
        }
        return result;
    }

    private bool LegalStartParameters(StartParameters parameters)
    {
        if (parameters.StartTime != AnimationTime.End && parameters.StartTime != AnimationTime.Begin &&
            parameters.StartTime != AnimationTime.Current)
        {
            if (Archetype == null)
            {
                return parameters.StartTime >= 0.0f;
            }
            return parameters.StartTime <= Archetype.Duration && parameters.StartTime >= 0.0f;
        }
        return true;
    }

    internal virtual void StartWithoutErrorCheck(StartParameters parameters)
    {
        Options = parameters.Options;
        TimeScale = parameters.TimeScale;
        Weight = parameters.Weight;
        TranslationScale = parameters.TranslationScale;

        SetCurrentTime(parameters.StartTime);

        IsSuspended = IsFinished = false;
    }

    internal void SetCurrentTime(float time)
    {
        if (time == AnimationTime.End)
        {
            if (Archetype != null)
            {
                PlaybackHead = Duration;
            }
        }
        else if (time == AnimationTime.Begin)
        {
            PlaybackHead = 0.0f;
        }
        else if (!(time < 0.0f))
        {
            PlaybackHead = time;
        }
    }

    internal void Suspend()
    {
        IsSuspended = true;

        if (Archetype != null && Archetype.DataType != ChannelDataType.Event)
        {
            float time = PlaybackHead;

            if (IsFinished)
            {
                time = IsBackwards ? 0 : Archetype.Duration;
            }

            if (Archetype.GetDataPair(time, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio))
            {
                InterpolateAndStore(baseValue, nextValue, ratio);
            }
        }
    }

    private int DealWithEvents(float endTime)
    {
        float duration = RequiredArchetype.Duration;
        if (!(IsBackwards ? endTime <= 0.0 : endTime >= duration))
        {
            PlaybackHead = endTime;
            return 0;
        }
        if (Options.Loop)
        {
            DealWithEvents(IsBackwards ? duration + endTime : endTime - duration);
            return 0;
        }
        if (Options.Oscillate)
        {
            float startTime = IsBackwards ? 0.0f : duration;
            TimeScale = -TimeScale;
            DealWithEvents(startTime - endTime);
            return 0;
        }
        PlaybackHead = IsBackwards ? 0.0f : duration;
        IsFinished = true;
        return AnimationComplete;
    }

    internal int Update(float seconds)
    {
        int result = 0;

        if (IsSuspended || IsFinished)
        {
            return result;
        }

        PlaybackHead += seconds * TimeScale;

        if (_control != null)
        {
            return _control.Update(Result, this, _target, PlaybackHead);
        }

        ChannelArchetype archetype = RequiredArchetype;
        if (archetype.DataType == ChannelDataType.Event)
        {
            return DealWithEvents(PlaybackHead);
        }

        float duration = archetype.Duration;

        float fromEnd = IsBackwards ? PlaybackHead - 0.0f : duration - PlaybackHead;

        if (fromEnd <= 0.0)
        {
            uint wholeDurationsPassed = 0;
            if (duration != 0)
            {
                wholeDurationsPassed = (uint)Math.Abs((int)(fromEnd / duration));
            }

            float remainder = Math.Abs(fromEnd) - wholeDurationsPassed * duration;

            if (Options.Loop)
            {
                Transform loopTransform = default;

                if (_target.Type == TargetType.Object)
                {
                    archetype.GetDataAtExtreme(!IsBackwards, out ReadOnlySpan<float> value);

                    InterpolateAndStore(value, value, seconds);

                    FullStream full = (FullStream)this;
                    loopTransform.Translation = full.Position;
                    loopTransform.Orientation = new Matrix3(full.Orientation);

                    _target.EventHandler?.OnLoop(this, ref loopTransform);
                }

                StartParameters parameters = new()
                {
                    StartTime = IsBackwards ? duration : 0,
                    TimeScale = TimeScale,
                    Weight = Weight,
                    Options = Options,
                    TranslationScale = TranslationScale,
                };
                if (_target.Type == TargetType.Object)
                {
                    parameters.Transform = loopTransform;
                }

                StartWithoutErrorCheck(parameters);

                if (duration != 0)
                {
                    PlaybackHead = IsBackwards ? duration - remainder : remainder;
                }
            }
            else if (Options.Oscillate)
            {
                StartParameters parameters = new()
                {
                    TimeScale = (wholeDurationsPassed & 1) != 0 ? TimeScale : -TimeScale,
                    Weight = Weight,
                    Options = Options,
                    TranslationScale = TranslationScale,
                };
                parameters.StartTime = parameters.TimeScale < 0 ? duration - remainder : remainder;

                StartWithoutErrorCheck(parameters);
            }
            else
            {
                PlaybackHead = IsBackwards ? 0.0f : duration;

                IsFinished = true;

                if (!IsSuspended)
                {
                    result = AnimationComplete;
                }
            }
        }

        if (archetype.GetDataPair(PlaybackHead, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio))
        {
            InterpolateAndStore(baseValue, nextValue, ratio);
        }

        return result;
    }

    internal virtual void InterpolateAndStore(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
    }

    internal virtual void Blend(Span<float> destination, ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
    }

    internal virtual void ChangePosition(in Vector position)
    {
    }

    internal virtual void ChangeOrientation(in Matrix3 orientation)
    {
    }

    internal virtual void AdjustStartPosition(in Vector delta)
    {
    }

    internal virtual void GetCurrentOffset(out Vector absolute, out Vector offset)
    {
        absolute = default;
        offset = default;
    }

    internal virtual Vector GetTranslation(float interval) => new(0, 0, 0);

    internal static float Interpolate(float baseValue, float nextValue, float ratio) => baseValue + (nextValue - baseValue) * ratio;

    internal static float InterpolateArc(float baseValue, float nextValue, float ratio)
    {
        if (nextValue - baseValue < -MathConstants.Pi)
        {
            nextValue += 2 * MathConstants.Pi;
        }
        else if (nextValue - baseValue > MathConstants.Pi)
        {
            nextValue -= 2 * MathConstants.Pi;
        }
        return baseValue + (nextValue - baseValue) * ratio;
    }
}
