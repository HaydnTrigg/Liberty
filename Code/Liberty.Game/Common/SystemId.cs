namespace Liberty.Game.Common;

public readonly record struct SystemId(uint Value)
    : IGameId<SystemId>, global::System.IComparable<SystemId>, global::System.IComparable, global::System.ISpanFormattable
{
    public static SystemId None => default;

    public static SystemId Create(uint value) => new(value);

    public static SystemId FromNickname(string? name) => new(NicknameId.Create(name));

    public bool IsValid => !NicknameId.IsNull(Value);

    public int CompareTo(SystemId other) => Value.CompareTo(other.Value);

    int global::System.IComparable.CompareTo(object? other) => other is SystemId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, global::System.IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(global::System.Span<char> destination, out int charsWritten, global::System.ReadOnlySpan<char> format,
        global::System.IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
