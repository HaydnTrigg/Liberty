using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11DepthStencilState(nint pointer) : ComObject(pointer), IComObject<ID3D11DepthStencilState>
{
    public static Guid Iid { get; } = new("03823efb-8d8f-4e1c-9aa2-f64bb2cbfdf1");

    public static ID3D11DepthStencilState Wrap(nint pointer) => new(pointer);
}
