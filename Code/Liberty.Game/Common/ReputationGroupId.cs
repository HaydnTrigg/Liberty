namespace Liberty.Game.Common;

public readonly record struct ReputationGroupId(uint Value)
    : IGameId<ReputationGroupId>, global::System.IComparable<ReputationGroupId>, global::System.IComparable, global::System.ISpanFormattable
{
    public static ReputationGroupId None => new(uint.MaxValue);

    public static ReputationGroupId Nomads => new(25320);

    public static ReputationGroupId Create(uint value) => new(value);

    public static ReputationGroupId FromNickname(string name) => new(Crc16.MakeId(name));

    public int CompareTo(ReputationGroupId other) => Value.CompareTo(other.Value);

    int global::System.IComparable.CompareTo(object? other) => other is ReputationGroupId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, global::System.IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(global::System.Span<char> destination, out int charsWritten, global::System.ReadOnlySpan<char> format,
        global::System.IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
