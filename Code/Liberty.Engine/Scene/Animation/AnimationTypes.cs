using System;
using System.Runtime.CompilerServices;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

public static class AnimationFlags
{
    public const uint Forward = 0x00;

    public const uint Backwards = 0x01;

    public const uint Loop = 0x02;

    public const uint Oscillate = 0x04;

    public const uint TranslationBlendX = 0x08;

    public const uint TranslationBlendY = 0x10;

    public const uint TranslationBlendZ = 0x20;

    public const uint NoTranslationOffset = 0x40;

    public const uint Overlay = 0x80;
}

public static class AnimationTime
{
    public const float Begin = 0;

    public const float End = -1;

    public const float Current = -2;
}

public enum TargetType
{
    Joint,

    Object,

    Event,
}

public struct Target : IComparable<Target>, IEquatable<Target>
{
    public Target()
    {
    }

    public TargetType Type = TargetType.Event;

    public IAnimationEventHandler? EventHandler;

    public nint UserData;

    public int Instance = SceneEngine.InvalidIndex;

    public readonly bool Equals(Target other) => Type == other.Type && Type switch
    {
        TargetType.Joint or TargetType.Object => Instance == other.Instance,
        TargetType.Event => EventHandler == other.EventHandler,
        _ => false,
    };

    public override readonly bool Equals(object? other) => other is Target target && Equals(target);

    public override readonly int GetHashCode() => HashCode.Combine(Type, Type == TargetType.Event ? HandlerOrder.Of(EventHandler) : Instance);

    public readonly int CompareTo(Target other)
    {
        if (Type != other.Type)
        {
            return Type.CompareTo(other.Type);
        }
        return Type switch
        {
            TargetType.Joint or TargetType.Object => Instance.CompareTo(other.Instance),
            TargetType.Event => HandlerOrder.Of(EventHandler).CompareTo(HandlerOrder.Of(other.EventHandler)),
            _ => 0,
        };
    }

    public static bool operator ==(Target left, Target right) => left.Equals(right);

    public static bool operator !=(Target left, Target right) => !left.Equals(right);

    private static class HandlerOrder
    {
        private static readonly ConditionalWeakTable<IAnimationEventHandler, object> numbers = new();
        private static long next;

        public static long Of(IAnimationEventHandler? handler) =>
            handler == null ? 0 : (long)numbers.GetValue(handler, static _ => ++next);
    }
}

public sealed class StartParameters
{
    public float StartTime;

    public uint Flags;

    public float TimeScale = 1.0f;

    public float TransitionDuration;

    public float Weight = 1.0f;

    public float TranslationScale = 1.0f;

    public Transform? Transform;
}

public readonly record struct AnimationEvent(float Time, ChannelArchetype Channel, int DataOffset)
{
    public uint EventType => Channel.ReadEventType(DataOffset);

    public ReadOnlySpan<byte> Data => Channel.EventData(DataOffset + 4);
}

public interface IAnimationEventHandler
{
    void OnEvent(ChannelObject channel, nint userData, ReadOnlySpan<AnimationEvent> events);

    void OnLoop(ChannelObject channel, ref Transform transform, nint userData);
}

public interface IVirtualChannel
{
    int Update(Span<float> destination, ChannelObject channel, in Target target, float time);
}
