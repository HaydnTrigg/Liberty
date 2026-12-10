using System;

namespace Liberty.Game.Runtime;

public readonly struct MsgArg : IEquatable<MsgArg>
{
    public readonly object? Ref;

    public readonly long Value;

    public MsgArg(object? reference)
    {
        Ref = reference;
        Value = 0;
    }

    public MsgArg(long value)
    {
        Ref = null;
        Value = value;
    }

    public T? AsObject<T>() where T : class => (T?)Ref;

    public int AsInt() => unchecked((int)Value);

    public uint AsUInt() => unchecked((uint)Value);

    public bool AsBool() => Value != 0;

    public static implicit operator MsgArg(int value) => new(value);

    public static implicit operator MsgArg(uint value) => new((long)value);

    public static implicit operator MsgArg(long value) => new(value);

    public static implicit operator MsgArg(bool value) => new(value ? 1L : 0L);

    public static implicit operator MsgArg(string? value) => new((object?)value);

    public static bool operator ==(MsgArg left, MsgArg right) => left.Equals(right);

    public static bool operator !=(MsgArg left, MsgArg right) => !left.Equals(right);

    public static MsgArg Of(object? reference) => new(reference);

    public bool Equals(MsgArg other) => ReferenceEquals(Ref, other.Ref) && Value == other.Value;

    public override bool Equals(object? obj) => obj is MsgArg other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Ref is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Ref), Value);
}
