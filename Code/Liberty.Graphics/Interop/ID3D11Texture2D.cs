using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11Texture2D(nint pointer) : ComObject(pointer), IComObject<ID3D11Texture2D>
{
    public static Guid Iid { get; } = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    public static ID3D11Texture2D Wrap(nint pointer) => new(pointer);
}
