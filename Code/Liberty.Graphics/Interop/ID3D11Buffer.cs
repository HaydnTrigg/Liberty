using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11Buffer(nint pointer) : ComObject(pointer), IComObject<ID3D11Buffer>
{
    public static Guid Iid { get; } = new("48570b85-d1ee-4fcd-a250-eb350722b037");

    public static ID3D11Buffer Wrap(nint pointer) => new(pointer);
}
