using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11RenderTargetView(nint pointer) : ComObject(pointer), IComObject<ID3D11RenderTargetView>
{
    public static Guid Iid { get; } = new("dfdba067-0b8d-4865-875b-d7b4516cc164");

    public static ID3D11RenderTargetView Wrap(nint pointer) => new(pointer);
}
