namespace Liberty.Game.Common;

public readonly record struct ArchetypeId(uint Value)
    : IGameId<ArchetypeId>, global::System.IComparable<ArchetypeId>, global::System.IComparable, global::System.ISpanFormattable
{
    public static ArchetypeId None => default;

    public static ArchetypeId Create(uint value) => new(value);

    public static ArchetypeId FromNickname(string? name) => new(NicknameId.Create(name));

    public bool IsValid => !NicknameId.IsNull(Value);

    public int CompareTo(ArchetypeId other) => Value.CompareTo(other.Value);

    int global::System.IComparable.CompareTo(object? other) => other is ArchetypeId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, global::System.IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(global::System.Span<char> destination, out int charsWritten, global::System.ReadOnlySpan<char> format,
        global::System.IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
