namespace Liberty.Game.Common;

public struct UniqueCacheString
{
    public UniqueCacheString()
    {
        Value = StringCache.Allocate("", false);
    }

    public UniqueCacheString(string? text)
    {
        Value = StringCache.Allocate(text, true);
    }

    public override readonly string ToString()
    {
        return Value;
    }

    public static implicit operator CacheString(UniqueCacheString text) => new() { Value = text.Value };

    public static implicit operator string(UniqueCacheString text) => text.Value;

    public static implicit operator UniqueCacheString(string? text) => new(text);

    public string Value
    {
        readonly get => field ?? "";
        set => field = value;
    }
}
