using static Liberty.Game.Common.CHARACTER_ID_cpp;

namespace Liberty.Game.Common;

public partial struct CHARACTER_ID : global::System.IComparable<CHARACTER_ID>
{
    public static bool operator <(CHARACTER_ID a, CHARACTER_ID b)
    {
        return CRuntime.StrICmp(text_of(a.charFilename), text_of(b.charFilename)) < 0;
    }

    public readonly int CompareTo(CHARACTER_ID other)
    {
        return CRuntime.StrICmp(text_of(charFilename), text_of(other.charFilename));
    }

    public static bool operator >(CHARACTER_ID a, CHARACTER_ID b)
    {
        return b < a;
    }

    public static bool operator ==(CHARACTER_ID a, CHARACTER_ID b)
    {
        return CRuntime.StrICmp(text_of(a.charFilename), text_of(b.charFilename)) == 0;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is CHARACTER_ID other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return CRuntime._strlwr(text_of(charFilename)).GetHashCode();
    }

    public static bool operator !=(CHARACTER_ID a, CHARACTER_ID b)
    {
        return CRuntime.StrICmp(text_of(a.charFilename), text_of(b.charFilename)) != 0;
    }
}

internal static partial class CHARACTER_ID_cpp
{
    internal static string text_of(in Array512<sbyte> chars)
    {
        return CRuntime.FromAnsi(global::System.Runtime.InteropServices.MemoryMarshal.Cast<sbyte, byte>((global::System.ReadOnlySpan<sbyte>)chars));
    }
}
