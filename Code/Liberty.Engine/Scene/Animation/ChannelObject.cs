using System;
using Liberty.Engine.Mathematics;
using Liberty.Files.FileSystems;

namespace Liberty.Engine.Scene.Animation;

public class ChannelObject
{
    public const int AnimationComplete = 1;

    internal const uint IncludeT0 = 1;

    internal const uint IncludeT1 = 2;

    private readonly IVirtualChannel? control;
    private Target target;
    private int root = SceneEngine.InvalidIndex;

    private protected float PlaybackHead;

    private protected readonly SceneEngine? Engine;

    internal ChannelObject(SceneEngine? engine, ChannelArchetype? archetype)
    {
        Engine = engine;
        Archetype = archetype;
    }

    internal ChannelObject(SceneEngine? engine, IVirtualChannel control)
    {
        Engine = engine;
        this.control = control;
    }

    public int Id { get; internal set; }

    internal uint Flags { get; private set; }

    internal ChannelArchetype? Archetype { get; }

    internal float TimeScale { get; private set; } = 1.0f;

    internal float Weight { get; private set; } = 1.0f;

    internal float TranslationScale { get; private set; } = 1.0f;

    internal bool IsSuspended { get; private set; }

    internal bool IsFinished { get; private set; }

    internal Target Target => target;

    internal int Root => root;

    internal float CurrentTime => PlaybackHead;

    internal bool IsBackwards => TimeScale < 0.0;

    internal virtual uint DataType => ChannelArchetype.Event;

    internal float Duration => Archetype!.Duration;

    internal virtual Span<float> Result => [];

    internal void GetLastResult(Span<float> destination) => Result.CopyTo(destination);

    internal void Finish() => IsFinished = true;

    internal virtual bool SetTarget(in Target newTarget, int newRoot)
    {
        target = newTarget;
        root = newRoot;

        if (control != null)
        {
            return true;
        }

        uint dataType = Archetype!.DataType;

        if (target.Type == TargetType.Joint && Engine != null)
        {
            int dataSize = 0;
            if (Engine.GetJointInfo(target.Instance) is JointInfo info)
            {
                dataSize = info.StateVectorSize;
            }
            return dataSize * 4 == ChannelArchetype.GetFrameSize(dataType);
        }
        if (target.Type == TargetType.Event)
        {
            return dataType == ChannelArchetype.Event;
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
        Flags = parameters.Flags;
        TimeScale = parameters.TimeScale;
        Weight = parameters.Weight;
        TranslationScale = parameters.TranslationScale;

        SetCurrentTime(parameters.StartTime);

        IsSuspended = IsFinished = false;
    }

    internal bool SetCurrentTime(float time)
    {
        bool result = true;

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
        else if (time == AnimationTime.Current)
        {
        }
        else if (time < 0.0f)
        {
            result = false;
        }
        else
        {
            PlaybackHead = time;
        }
        return result;
    }

    internal void Suspend()
    {
        IsSuspended = true;

        if (Archetype != null && Archetype.DataType != ChannelArchetype.Event)
        {
            float time = PlaybackHead;

            if (IsFinished)
            {
                time = IsBackwards ? 0 : Archetype.Duration;
            }

            if (Archetype.GetDataPair(time, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) == GenResult.Ok)
            {
                InterpolateAndStore(baseValue, nextValue, ratio);
            }
        }
    }

    private int DealWithEvents(float t0, float t1, uint include, Span<AnimationEvent> events, ref uint count)
    {
        int result = 0;
        ChannelArchetype archetype = Archetype!;
        float duration = archetype.Duration;
        uint length = (uint)events.Length;

        bool transition = IsBackwards ? t1 <= 0.0 : t1 >= duration;

        if (transition)
        {
            float toEnd = IsBackwards ? 0.0f - t0 : duration - t0;

            uint additional = 0;

            if ((include & IncludeT0) != 0)
            {
                archetype.GetEventsAtTime(t0, events, out additional);
                count = Math.Min(count + additional, length);
            }

            if (toEnd != 0.0f)
            {
                float localEnd = t0 + toEnd;

                archetype.GetEvents(t0, localEnd, events[(int)count..], out additional);
                count = Math.Min(count + additional, length);

                if ((include & IncludeT1) != 0)
                {
                    archetype.GetEventsAtTime(localEnd, events[(int)count..], out additional);
                    count = Math.Min(count + additional, length);
                }
            }

            if ((Flags & AnimationFlags.Loop) != 0)
            {
                additional = 0;

                if (IsBackwards)
                {
                    DealWithEvents(duration, duration + t1, IncludeT1 | IncludeT0, events[(int)count..], ref additional);
                }
                else
                {
                    DealWithEvents(0.0f, t1 - duration, IncludeT0 | IncludeT1, events[(int)count..], ref additional);
                }

                count = Math.Min(count + additional, length);
            }
            else if ((Flags & AnimationFlags.Oscillate) != 0)
            {
                t0 = IsBackwards ? 0.0f : duration;
                t1 = t0 - t1;

                TimeScale = -TimeScale;

                additional = 0;
                DealWithEvents(t0, t1, IncludeT1, events[(int)count..], ref additional);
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
            uint additional = 0;

            if ((include & IncludeT0) != 0)
            {
                archetype.GetEventsAtTime(t0, events, out additional);
                count = Math.Min(count + additional, length);
            }

            if (t0 != t1)
            {
                archetype.GetEvents(t0, t1, events[(int)count..], out additional);
                count = Math.Min(count + additional, length);

                if ((include & IncludeT1) != 0)
                {
                    archetype.GetEventsAtTime(t1, events[(int)count..], out additional);
                    count = Math.Min(count + additional, length);
                }
            }

            PlaybackHead = t1;
        }
        return result;
    }

    internal int Update(float dt)
    {
        int result = 0;

        if (IsSuspended || IsFinished)
        {
            return result;
        }

        float previous = PlaybackHead;

        PlaybackHead += dt * TimeScale;

        if (control != null)
        {
            return control.Update(Result, this, target, PlaybackHead);
        }

        ChannelArchetype archetype = Archetype!;
        if (archetype.DataType == ChannelArchetype.Event)
        {
            Span<AnimationEvent> events = new AnimationEvent[EventBufferSize];

            uint count = 0;
            result = DealWithEvents(previous, PlaybackHead, IncludeT0 | IncludeT1, events, ref count);

            if (count != 0 && target.EventHandler != null)
            {
                target.EventHandler.OnEvent(this, target.UserData, events[..(int)count]);
            }
            return result;
        }

        float duration = archetype.Duration;

        float fromEnd = IsBackwards ? PlaybackHead - 0.0f : duration - PlaybackHead;

        if (fromEnd <= 0.0)
        {
            uint times = 0;
            if (duration != 0)
            {
                times = (uint)Math.Abs((int)(fromEnd / duration));
            }

            float remainder = Math.Abs(fromEnd) - times * duration;

            if ((Flags & AnimationFlags.Loop) != 0)
            {
                Transform loopTransform = default;

                if (target.Type == TargetType.Object)
                {
                    archetype.GetDataAtExtreme(!IsBackwards, out ReadOnlySpan<float> value);

                    InterpolateAndStore(value, value, dt);

                    FullStream full = (FullStream)this;
                    loopTransform.Translation = full.Position;
                    loopTransform.Orientation = new Matrix3(full.Orientation);

                    target.EventHandler?.OnLoop(this, ref loopTransform, target.UserData);
                }

                StartParameters parameters = new()
                {
                    StartTime = IsBackwards ? duration : 0,
                    TimeScale = TimeScale,
                    Weight = Weight,
                    Flags = Flags,
                    TranslationScale = TranslationScale,
                };
                if (target.Type == TargetType.Object)
                {
                    parameters.Transform = loopTransform;
                }

                StartWithoutErrorCheck(parameters);

                if (duration != 0)
                {
                    PlaybackHead = IsBackwards ? duration - remainder : remainder;
                }
            }
            else if ((Flags & AnimationFlags.Oscillate) != 0)
            {
                StartParameters parameters = new()
                {
                    TimeScale = (times & 1) != 0 ? TimeScale : -TimeScale,
                    Weight = Weight,
                    Flags = Flags,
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

        if (archetype.GetDataPair(PlaybackHead, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) == GenResult.Ok)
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

    internal virtual Vector GetTranslation(float dt) => new(0, 0, 0);

    internal static float Interpolate(float b, float n, float ratio) => b + (n - b) * ratio;

    internal static float InterpolateArc(float b, float n, float ratio)
    {
        if (n - b < -MathConstants.Pi)
        {
            n += 2 * MathConstants.Pi;
        }
        else if (n - b > MathConstants.Pi)
        {
            n -= 2 * MathConstants.Pi;
        }
        return b + (n - b) * ratio;
    }
}

public sealed class FloatStream : ChannelObject
{
    private readonly float[] lastResult = new float[1];
    private JointType targetJointType = JointType.None;

    internal FloatStream(SceneEngine? engine, ChannelArchetype? archetype) : base(engine, archetype)
    {
    }

    internal FloatStream(SceneEngine? engine, IVirtualChannel control) : base(engine, control)
    {
    }

    internal override uint DataType => ChannelArchetype.Float;

    internal override Span<float> Result => lastResult;

    internal override bool SetTarget(in Target newTarget, int newRoot)
    {
        bool result = base.SetTarget(newTarget, newRoot);
        if (result && Engine!.GetJointInfo(newTarget.Instance) is JointInfo info)
        {
            targetJointType = info.Type;
        }
        return result;
    }

    internal override void InterpolateAndStore(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio) =>
        Blend(lastResult, baseValue, nextValue, ratio);

    internal override void Blend(Span<float> destination, ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        destination[0] = targetJointType == JointType.Revolute
            ? InterpolateArc(baseValue[0], nextValue[0], ratio)
            : Interpolate(baseValue[0], nextValue[0], ratio);

        destination[0] *= Weight;
    }
}

public sealed class QuaternionStream : ChannelObject
{
    private readonly float[] lastResult = [1.0f, 0.0f, 0.0f, 0.0f];

    internal QuaternionStream(SceneEngine? engine, ChannelArchetype? archetype) : base(engine, archetype)
    {
    }

    internal QuaternionStream(SceneEngine? engine, IVirtualChannel control) : base(engine, control)
    {
    }

    internal override uint DataType => ChannelArchetype.QuaternionType;

    internal override Span<float> Result => lastResult;

    internal override void InterpolateAndStore(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio) =>
        Blend(lastResult, baseValue, nextValue, ratio);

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

public sealed class VectorStream : ChannelObject
{
    private readonly float[] lastResult = new float[3];

    internal VectorStream(SceneEngine? engine, ChannelArchetype? archetype) : base(engine, archetype)
    {
    }

    internal VectorStream(SceneEngine? engine, IVirtualChannel control) : base(engine, control)
    {
    }

    internal override uint DataType => ChannelArchetype.VectorType;

    internal override Span<float> Result => lastResult;

    internal override void InterpolateAndStore(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio) =>
        Blend(lastResult, baseValue, nextValue, ratio);

    internal override void Blend(Span<float> destination, ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        Vector b = Vector.From(baseValue);
        Vector result = b + (Vector.From(nextValue) - b) * ratio;
        result *= Weight * TranslationScale;
        result.CopyTo(destination);
    }
}

public sealed class FullStream : ChannelObject
{
    private readonly float[] lastResult = [0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f];
    private Matrix3 startOrientation = Matrix3.Identity;
    private Vector startPosition;

    internal FullStream(SceneEngine? engine, ChannelArchetype? archetype) : base(engine, archetype)
    {
    }

    internal FullStream(SceneEngine? engine, IVirtualChannel control) : base(engine, control)
    {
    }

    internal override uint DataType => ChannelArchetype.QuaternionType | ChannelArchetype.VectorType;

    internal override Span<float> Result => lastResult;

    internal Vector Position
    {
        get => Vector.From(lastResult);
        private set => value.CopyTo(lastResult);
    }

    internal Quaternion Orientation
    {
        get => Quaternion.From(lastResult.AsSpan(3));
        private set => value.CopyTo(lastResult.AsSpan(3));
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
        Span<float> u = stackalloc float[7];
        InterpolateRelative(u, baseValue, nextValue, ratio);

        Vector p = Vector.From(u);
        Quaternion o = Quaternion.From(u[3..]);

        if (Target.Type == TargetType.Object)
        {
            Vector offset = p * (TranslationScale * Weight);
            Position = startOrientation * offset + startPosition;
            Orientation = new Quaternion(startOrientation) * o;
        }
        else if (Target.Type == TargetType.Joint)
        {
            Position = p;
            Orientation = o;
        }
    }

    internal override void Blend(Span<float> destination, ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        Vector.Lerp(Vector.From(baseValue), Vector.From(nextValue), ratio).CopyTo(destination);
        Quaternion.Slerp(Quaternion.From(baseValue[3..]), Quaternion.From(nextValue[3..]), ratio).CopyTo(destination[3..]);
    }

    private static Vector Between(ReadOnlySpan<float> baseValue, ReadOnlySpan<float> nextValue, float ratio)
    {
        Vector b = Vector.From(baseValue);
        return b + (Vector.From(nextValue) - b) * ratio;
    }

    internal override Vector GetTranslation(float dt)
    {
        ChannelArchetype archetype = Archetype!;

        dt *= TimeScale;

        float duration = archetype.Duration;

        Vector total = new(0, 0, 0);

        float t0 = PlaybackHead;
        float t1 = IsBackwards ? t0 - dt : t0 + dt;

        bool overrun = IsBackwards ? t1 < 0 : t1 > duration;

        if (archetype.GetDataPair(t0, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) != GenResult.Ok)
        {
            return total;
        }

        Vector offset0 = Between(baseValue, nextValue, ratio);
        offset0 *= Weight * TranslationScale;

        if (overrun && (Flags & AnimationFlags.Loop) != 0)
        {
            archetype.GetDataAtExtreme(!IsBackwards, out ReadOnlySpan<float> lastValue);

            Vector intermediate0 = Vector.From(lastValue) * Weight * TranslationScale;
            total = intermediate0 - offset0;

            archetype.GetDataAtExtreme(IsBackwards, out ReadOnlySpan<float> firstValue);

            Vector intermediate1 = Vector.From(firstValue) * Weight * TranslationScale;

            if (IsBackwards)
            {
                t1 = duration - t1;
            }
            else
            {
                t1 -= duration;
            }

            if (archetype.GetDataPair(t1, out baseValue, out nextValue, out ratio) == GenResult.Ok)
            {
                Vector offset1 = Between(baseValue, nextValue, ratio);
                offset1 *= Weight * TranslationScale;

                total += offset1 - intermediate1;
            }
        }
        else
        {
            if (archetype.GetDataPair(t1, out baseValue, out nextValue, out ratio) == GenResult.Ok)
            {
                Vector offset1 = Between(baseValue, nextValue, ratio);
                offset1 *= Weight * TranslationScale;

                total = offset1 - offset0;
            }
            else
            {
                total = new Vector(0, 0, 0);
            }
        }

        return startOrientation * total;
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
            if (archetype.GetDataAtExtreme(!IsBackwards, out baseValue) != GenResult.Ok)
            {
                return;
            }
            nextValue = baseValue;
            ratio = 0;
        }
        else if (archetype.GetDataPair(PlaybackHead, out baseValue, out nextValue, out ratio) != GenResult.Ok)
        {
            return;
        }

        Span<float> u = stackalloc float[7];
        InterpolateRelative(u, baseValue, nextValue, ratio);

        offset = Vector.From(u);
        absolute = startPosition + startOrientation * offset;
    }

    internal override void AdjustStartPosition(in Vector delta)
    {
        startPosition += delta;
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
            startOrientation = Matrix3.Identity;
            startPosition = default;
            return;
        }

        ChannelArchetype archetype = Archetype!;
        ReadOnlySpan<float> baseValue = default;
        ReadOnlySpan<float> nextValue = default;
        float ratio = 0;

        if (parameters.StartTime == 0.0f || (parameters.Flags & AnimationFlags.NoTranslationOffset) != 0 ||
            archetype.GetDataPair(PlaybackHead, out baseValue, out nextValue, out ratio) != GenResult.Ok)
        {
            if (parameters.Transform is Transform start)
            {
                startOrientation = start.Orientation;
                startPosition = start.Translation;
            }
            else
            {
                startOrientation = Engine!.GetOrientation(Target.Instance);
                startPosition = Engine.GetPosition(Target.Instance);
            }
        }
        else
        {
            Span<float> data = stackalloc float[7];
            InterpolateRelative(data, baseValue, nextValue, ratio);
            Vector positionOffset = Vector.From(data) * (TranslationScale * Weight);
            Quaternion orientationOffset = Quaternion.From(data[3..]);

            if (parameters.Transform is Transform start)
            {
                startOrientation = start.Orientation;
                startPosition = start.Translation - startOrientation * positionOffset;
            }
            else
            {
                startOrientation = Engine!.GetOrientation(Target.Instance) * new Matrix3(orientationOffset).Transpose();
                startPosition = Engine.GetPosition(Target.Instance) - startOrientation * positionOffset;
            }
        }
    }

    internal override void ChangePosition(in Vector position)
    {
        if (Target.Type != TargetType.Object)
        {
            return;
        }

        if (Archetype!.GetDataPair(PlaybackHead, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) != GenResult.Ok)
        {
            return;
        }

        Vector offset = Between(baseValue, nextValue, ratio) * Weight * TranslationScale;

        startPosition = position - startOrientation * offset;

        Position = position;
    }

    internal override void ChangeOrientation(in Matrix3 orientation)
    {
        if (Target.Type != TargetType.Object)
        {
            return;
        }

        if (Archetype!.GetDataPair(PlaybackHead, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) != GenResult.Ok)
        {
            return;
        }

        Span<float> f = stackalloc float[7];
        InterpolateRelative(f, baseValue, nextValue, ratio);

        Vector positionOffset = Vector.From(f);
        Quaternion orientationOffset = Quaternion.From(f[3..]);

        Matrix3 relative = orientation * Engine!.GetOrientation(Target.Instance).Transpose();

        Matrix3 newStartOrientation = relative * startOrientation;

        Vector position = startPosition + startOrientation * positionOffset;
        Vector newStartPosition = position - newStartOrientation * positionOffset;

        startPosition = newStartPosition;
        startOrientation = newStartOrientation;

        Position = startPosition + startOrientation * positionOffset;
        Orientation = new Quaternion(newStartOrientation * new Matrix3(orientationOffset));
    }
}
