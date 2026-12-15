namespace Liberty.Game.Common;

public readonly record struct ObjectId(uint Value)
    : IGameId<ObjectId>, global::System.IComparable<ObjectId>, global::System.IComparable, global::System.ISpanFormattable
{
    public static ObjectId None => default;

    public static ObjectId Create(uint value) => new(value);

    public static ObjectId FromNickname(string? name) => new(NicknameId.Create(name));

    public bool IsValid => !NicknameId.IsNull(Value);

    public bool IsStatic => (Value & NicknameId.StaticBit) != 0;

    public int CompareTo(ObjectId other) => Value.CompareTo(other.Value);

    int global::System.IComparable.CompareTo(object? other) => other is ObjectId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, global::System.IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(global::System.Span<char> destination, out int charsWritten, global::System.ReadOnlySpan<char> format,
        global::System.IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
