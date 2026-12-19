using System;

namespace Liberty.Game.Common;

public readonly record struct ReputationGroupId(uint Value)
    : IGameId<ReputationGroupId>, IComparable<ReputationGroupId>, IComparable, ISpanFormattable
{
    public static ReputationGroupId None => new(uint.MaxValue);

    public static ReputationGroupId Nomads => new(25320);

    public static ReputationGroupId Create(uint value) => new(value);

    public static ReputationGroupId FromNickname(string name) => new(Crc16.MakeId(name));

    public int CompareTo(ReputationGroupId other) => Value.CompareTo(other.Value);

    int IComparable.CompareTo(object? other) => other is ReputationGroupId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
        IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
