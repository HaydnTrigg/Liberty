using System;

namespace Liberty.Game.Common;

public readonly record struct ClientId(uint Value)
    : IGameId<ClientId>, IComparable<ClientId>, IComparable, ISpanFormattable
{
    public static ClientId None => default;

    public static ClientId All => default;

    public static ClientId SinglePlayer => new(1);

    public static ClientId Local => new(uint.MaxValue);

    public static ClientId Create(uint value) => new(value);

    public static ClientId FromSlot(uint slot) => new(slot + 1);

    public uint Slot => Value - 1;

    public int CompareTo(ClientId other) => Value.CompareTo(other.Value);

    int IComparable.CompareTo(object? other) => other is ClientId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
        IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
