namespace Liberty.Game.Common;

public readonly record struct RoomId(uint Value)
    : IGameId<RoomId>, global::System.IComparable<RoomId>, global::System.IComparable, global::System.ISpanFormattable
{
    public static RoomId None => default;

    public static RoomId Create(uint value) => new(value);

    public bool IsValid => !NicknameId.IsNull(Value);

    public int CompareTo(RoomId other) => Value.CompareTo(other.Value);

    int global::System.IComparable.CompareTo(object? other) => other is RoomId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, global::System.IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(global::System.Span<char> destination, out int charsWritten, global::System.ReadOnlySpan<char> format,
        global::System.IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
