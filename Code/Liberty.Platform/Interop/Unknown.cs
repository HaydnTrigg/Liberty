using System;

namespace Liberty.Platform.Interop;

public sealed class Unknown(nint pointer) : ComObject(pointer), IComObject<Unknown>
{
    public static Guid Iid { get; } = new("00000000-0000-0000-c000-000000000046");

    public static Unknown Wrap(nint pointer) => new(pointer);
}
