
namespace Liberty.Game.Common;

public partial struct CacheString
{
    public CacheString()
    {
        clear();
    }

    public CacheString(string? text)
    {
        value = StringAlloc(text, false);
    }

    public readonly string get_string()
    {
        return value;
    }

    public override readonly string ToString()
    {
        return value;
    }

    public static implicit operator string(CacheString text) => text.value;

    public static implicit operator CacheString(string? text) => new(text);

    public string value
    {
        readonly get => field ?? "";
        set => field = value;
    }
}

public partial struct UniqueCacheString
{
    public UniqueCacheString()
    {
        value = StringAlloc("", false);
    }

    public UniqueCacheString(string? text)
    {
        value = StringAlloc(text, true);
    }

    public readonly string get_string()
    {
        return value;
    }

    public override readonly string ToString()
    {
        return value;
    }

    public static implicit operator CacheString(UniqueCacheString text) => new() { value = text.value };

    public static implicit operator string(UniqueCacheString text) => text.value;

    public static implicit operator UniqueCacheString(string? text) => new(text);

    public string value
    {
        readonly get => field ?? "";
        set => field = value;
    }
}
