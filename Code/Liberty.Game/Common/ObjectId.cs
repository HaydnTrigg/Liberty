using System;

namespace Liberty.Game.Common;

public readonly record struct ObjectId(uint Value)
    : IGameId<ObjectId>, IComparable<ObjectId>, IComparable, ISpanFormattable
{
    public static ObjectId None => default;

    public static ObjectId Create(uint value) => new(value);

    public static ObjectId FromNickname(string? name) => new(NicknameId.Create(name));

    public bool IsValid => !NicknameId.IsNull(Value);

    public bool IsStatic => (Value & NicknameId.StaticBit) != 0;

    public int CompareTo(ObjectId other) => Value.CompareTo(other.Value);

    int IComparable.CompareTo(object? other) => other is ObjectId id ? CompareTo(id) : 1;

    public override string ToString() => Value.ToString();

    public string ToString(string? format, IFormatProvider? provider) => Value.ToString(format, provider);

    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
        IFormatProvider? provider) => Value.TryFormat(destination, out charsWritten, format, provider);
}
