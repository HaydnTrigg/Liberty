using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11BlendState(nint pointer) : ComObject(pointer), IComObject<ID3D11BlendState>
{
    public static Guid Iid { get; } = new("75b68faa-347d-4159-8f45-a0640f01cd9a");

    public static ID3D11BlendState Wrap(nint pointer) => new(pointer);
}
