
namespace Liberty.Game.Server;

public partial class ci_char_traits
{
    public static int compare(string? s1, string? s2, int n)
    {
        return CRuntime.StrICmp(s1, s2, n);
    }
}

public partial class ci_wchar_traits : IClone<ci_wchar_traits>
{
    public static int compare(string? s1, string? s2, int n)
    {
        return CRuntime.WcsICmp(s1, s2, n);
    }

    public ci_wchar_traits Clone()
    {
        return new ci_wchar_traits();
    }

    public void CopyFrom(ci_wchar_traits other)
    {
    }
}
