namespace Liberty.Game.Common;

public readonly record struct BaseId(uint Value)
    : IGameId<BaseId>, global::System.IComparable<BaseId>, global::System.IComparable, global::System.ISpanFormattable
{
    public static BaseId None => default;

    public static BaseId Create(uint value) => new(value);

    public static BaseId FromNickname(string? name) => new(NicknameId.Create(name));

    public bool IsValid => !NicknameId.IsNull(Value);

    public int CompareTo(BaseId other) => Value.CompareTo(other.Value);

    int global::System.IComparable.CompareTo(object? other) => other is BaseId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, global::System.IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(global::System.Span<char> destination, out int charsWritten, global::System.ReadOnlySpan<char> format,
        global::System.IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
