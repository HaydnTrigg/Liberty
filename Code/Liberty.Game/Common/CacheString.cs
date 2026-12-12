namespace Liberty.Game.Common;

public struct CacheString
{
    public CacheString()
    {
        Clear();
    }

    public CacheString(string? text)
    {
        Value = StringCache.Allocate(text, false);
    }

    public readonly string GetString()
    {
        return Value;
    }

    public override readonly string ToString()
    {
        return Value;
    }

    public static implicit operator string(CacheString text) => text.Value;

    public static implicit operator CacheString(string? text) => new(text);

    public string Value
    {
        readonly get => field ?? "";
        set => field = value;
    }

    public void Clear()
    {
        Value = StringCache.s_emptyString;
    }
}
