using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11InputLayout(nint pointer) : ComObject(pointer), IComObject<ID3D11InputLayout>
{
    public static Guid Iid { get; } = new("e4819ddc-4cf0-4025-bd26-5de82a3e07b7");

    public static ID3D11InputLayout Wrap(nint pointer) => new(pointer);
}
