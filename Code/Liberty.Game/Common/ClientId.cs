namespace Liberty.Game.Common;

public readonly record struct ClientId(uint Value)
    : IGameId<ClientId>, global::System.IComparable<ClientId>, global::System.IComparable, global::System.ISpanFormattable
{
    public static ClientId None => default;

    public static ClientId All => default;

    public static ClientId SinglePlayer => new(1);

    public static ClientId Local => new(uint.MaxValue);

    public static ClientId Create(uint value) => new(value);

    public static ClientId FromSlot(uint slot) => new(slot + 1);

    public uint Slot => Value - 1;

    public int CompareTo(ClientId other) => Value.CompareTo(other.Value);

    int global::System.IComparable.CompareTo(object? other) => other is ClientId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, global::System.IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(global::System.Span<char> destination, out int charsWritten, global::System.ReadOnlySpan<char> format,
        global::System.IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
