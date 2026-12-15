using System;
using Liberty.Engine.Mathematics;
using Liberty.Files.FileSystems;

namespace Liberty.Engine.Scene.Animation;

public class ChannelObject
{
    public const int AnimationComplete = 1;

    private readonly IVirtualChannel? _control;
    private Target _target;
    private int _root = SceneEngine.InvalidIndex;

    private protected float PlaybackHead;

    private protected readonly SceneEngine Engine;

    internal ChannelObject(SceneEngine engine, ChannelArchetype archetype)
    {
        Engine = engine;
        Archetype = archetype;
    }

    internal ChannelObject(SceneEngine engine, IVirtualChannel control)
    {
        Engine = engine;
        _control = control;
    }

    public int Id { get; internal set; }

    internal AnimationOptions Options { get; private set; }

    internal ChannelArchetype? Archetype { get; }

    private protected ChannelArchetype RequiredArchetype => Archetype ?? throw new InvalidOperationException("A virtual channel has no frames.");

    internal float TimeScale { get; private set; } = 1.0f;

    internal float Weight { get; private set; } = 1.0f;

    internal float TranslationScale { get; private set; } = 1.0f;

    internal bool IsSuspended { get; private set; }

    internal bool IsFinished { get; private set; }

    internal Target Target => _target;

    internal int Root => _root;

    internal float CurrentTime => PlaybackHead;

    internal bool IsBackwards => TimeScale < 0.0;

    internal virtual ChannelDataType DataType => ChannelDataType.Event;

    internal float Duration => RequiredArchetype.Duration;

    internal virtual Span<float> Result => [];

    internal void GetLastResult(Span<float> destination) => Result.CopyTo(destination);

    internal void Finish() => IsFinished = true;

    internal virtual bool SetTarget(in Target newTarget, int newRoot)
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
            if (Engine.GetJointInfo(_target.Instance) is JointInfo info)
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

            if (Archetype.GetDataPair(time, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) == GeneralResult.Ok)
            {
                InterpolateAndStore(baseValue, nextValue, ratio);
            }
        }
    }

    private int DealWithEvents(float startTime, float endTime, bool includeStart, bool includeEnd, Span<AnimationEvent> events, ref uint count)
    {
        int result = 0;
        ChannelArchetype archetype = RequiredArchetype;
        float duration = archetype.Duration;
        uint length = (uint)events.Length;

        bool reachesEnd = IsBackwards ? endTime <= 0.0 : endTime >= duration;

        if (reachesEnd)
        {
            float toEnd = IsBackwards ? 0.0f - startTime : duration - startTime;

            uint additional = 0;

            if (includeStart)
            {
                archetype.GetEventsAtTime(startTime, events, out additional);
                count = Math.Min(count + additional, length);
            }

            if (toEnd != 0.0f)
            {
                float localEnd = startTime + toEnd;

                archetype.GetEvents(startTime, localEnd, events[(int)count..], out additional);
                count = Math.Min(count + additional, length);

                if (includeEnd)
                {
                    archetype.GetEventsAtTime(localEnd, events[(int)count..], out additional);
                    count = Math.Min(count + additional, length);
                }
            }

            if (Options.Loop)
            {
                additional = 0;

                if (IsBackwards)
                {
                    DealWithEvents(duration, duration + endTime, includeStart: true, includeEnd: true, events[(int)count..], ref additional);
                }
                else
                {
                    DealWithEvents(0.0f, endTime - duration, includeStart: true, includeEnd: true, events[(int)count..], ref additional);
                }

                count = Math.Min(count + additional, length);
            }
            else if (Options.Oscillate)
            {
                startTime = IsBackwards ? 0.0f : duration;
                endTime = startTime - endTime;

                TimeScale = -TimeScale;

                additional = 0;
                DealWithEvents(startTime, endTime, includeStart: false, includeEnd: true, events[(int)count..], ref additional);
                count = Math.Min(count + additional, length);
            }
            else
            {
                PlaybackHead = IsBackwards ? 0.0f : duration;

                IsFinished = true;
                result = AnimationComplete;
            }
        }
        else
        {
            uint additional;

            if (includeStart)
            {
                archetype.GetEventsAtTime(startTime, events, out additional);
                count = Math.Min(count + additional, length);
            }

            if (startTime != endTime)
            {
                archetype.GetEvents(startTime, endTime, events[(int)count..], out additional);
                count = Math.Min(count + additional, length);

                if (includeEnd)
                {
                    archetype.GetEventsAtTime(endTime, events[(int)count..], out additional);
                    count = Math.Min(count + additional, length);
                }
            }

            PlaybackHead = endTime;
        }
        return result;
    }

    internal int Update(float seconds)
    {
        int result = 0;

        if (IsSuspended || IsFinished)
        {
            return result;
        }

        float previous = PlaybackHead;

        PlaybackHead += seconds * TimeScale;

        if (_control != null)
        {
            return _control.Update(Result, this, _target, PlaybackHead);
        }

        ChannelArchetype archetype = RequiredArchetype;
        if (archetype.DataType == ChannelDataType.Event)
        {
            Span<AnimationEvent> events = new AnimationEvent[EventBufferSize];

            uint count = 0;
            result = DealWithEvents(previous, PlaybackHead, includeStart: true, includeEnd: true, events, ref count);

            if (count != 0 && _target.EventHandler != null)
            {
                _target.EventHandler.OnEvent(_target.UserData, events[..(int)count]);
            }
            return result;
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

                    _target.EventHandler?.OnLoop(this, ref loopTransform, _target.UserData);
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

        if (archetype.GetDataPair(PlaybackHead, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) == GeneralResult.Ok)
        {
            InterpolateAndStore(baseValue, nextValue, ratio);
        }

        return result;
    }

    internal const int EventBufferSize = 64;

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
