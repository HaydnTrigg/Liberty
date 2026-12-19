using System;

namespace Liberty.Game.Common;

public readonly record struct RoomId(uint Value)
    : IGameId<RoomId>, IComparable<RoomId>, IComparable, ISpanFormattable
{
    public static RoomId None => default;

    public static RoomId Create(uint value) => new(value);

    public bool IsValid => !NicknameId.IsNull(Value);

    public int CompareTo(RoomId other) => Value.CompareTo(other.Value);

    int IComparable.CompareTo(object? other) => other is RoomId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
        IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
