using System;
using System.Runtime.CompilerServices;

namespace Liberty.Engine.Scene.Animation;

public struct Target : IComparable<Target>, IEquatable<Target>
{
    public Target()
    {
    }

    public TargetType Type = TargetType.Event;

    public IAnimationEventHandler? EventHandler;

    public EngineInstance? Instance;

    internal readonly EngineInstance? LiveInstance => EngineInstance.Live(Instance);

    public readonly bool Equals(Target other) => Type == other.Type && Type switch
    {
        TargetType.Joint or TargetType.Object => Instance == other.Instance,
        TargetType.Event => EventHandler == other.EventHandler,
        _ => false,
    };

    public override readonly bool Equals(object? other) => other is Target target && Equals(target);

    public override readonly int GetHashCode() => HashCode.Combine(Type, Type == TargetType.Event ? HandlerOrder.NumberOf(EventHandler) : IdOf(Instance));

    public readonly int CompareTo(Target other)
    {
        if (Type != other.Type)
        {
            return ((int)Type).CompareTo((int)other.Type);
        }
        return Type switch
        {
            TargetType.Joint or TargetType.Object => IdOf(Instance).CompareTo(IdOf(other.Instance)),
            TargetType.Event => HandlerOrder.NumberOf(EventHandler).CompareTo(HandlerOrder.NumberOf(other.EventHandler)),
            _ => 0,
        };
    }

    private static int IdOf(EngineInstance? instance) => instance?.Id ?? -1;

    public static bool operator ==(Target left, Target right) => left.Equals(right);

    public static bool operator !=(Target left, Target right) => !left.Equals(right);

    private static class HandlerOrder
    {
        private static readonly ConditionalWeakTable<IAnimationEventHandler, object> s_numbers = new();
        private static long s_next;

        public static long NumberOf(IAnimationEventHandler? handler) =>
            handler == null ? 0 : (long)s_numbers.GetValue(handler, static _ => ++s_next);
    }
}
