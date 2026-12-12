using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11RasterizerState(nint pointer) : ComObject(pointer), IComObject<ID3D11RasterizerState>
{
    public static Guid Iid { get; } = new("9bb4ab81-ab1a-4d8f-b506-fc04200b6ee7");

    public static ID3D11RasterizerState Wrap(nint pointer) => new(pointer);
}
