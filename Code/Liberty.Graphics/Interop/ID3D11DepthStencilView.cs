using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11DepthStencilView(nint pointer) : ComObject(pointer), IComObject<ID3D11DepthStencilView>
{
    public static Guid Iid { get; } = new("9fdac92a-1876-48c3-afad-25b94f84a9b6");

    public static ID3D11DepthStencilView Wrap(nint pointer) => new(pointer);
}
