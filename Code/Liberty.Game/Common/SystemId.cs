using System;

namespace Liberty.Game.Common;

public readonly record struct SystemId(uint Value)
    : IGameId<SystemId>, IComparable<SystemId>, IComparable, ISpanFormattable
{
    public static SystemId None => default;

    public static SystemId Create(uint value) => new(value);

    public static SystemId FromNickname(string? name) => new(NicknameId.Create(name));

    public bool IsValid => !NicknameId.IsNull(Value);

    public int CompareTo(SystemId other) => Value.CompareTo(other.Value);

    int IComparable.CompareTo(object? other) => other is SystemId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
        IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
