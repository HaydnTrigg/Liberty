using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11PixelShader(nint pointer) : ComObject(pointer), IComObject<ID3D11PixelShader>
{
    public static Guid Iid { get; } = new("ea82e40d-51dc-4f33-93d4-db7c9125ae8c");

    public static ID3D11PixelShader Wrap(nint pointer) => new(pointer);
}
