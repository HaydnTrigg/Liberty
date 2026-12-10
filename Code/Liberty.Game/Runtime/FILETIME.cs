namespace Liberty.Game.Runtime;

public struct FILETIME
{
    public uint dwLowDateTime;

    public uint dwHighDateTime;

    public FILETIME(uint low, uint high)
    {
        dwLowDateTime = low;
        dwHighDateTime = high;
    }

    public FILETIME(long value)
        : this(unchecked((uint)value), unchecked((uint)(value >> 32)))
    {
    }

    public readonly long ToInt64() => unchecked((long)(((ulong)dwHighDateTime << 32) | dwLowDateTime));
}
