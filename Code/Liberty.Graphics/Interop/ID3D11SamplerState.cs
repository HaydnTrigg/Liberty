using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11SamplerState(nint pointer) : ComObject(pointer), IComObject<ID3D11SamplerState>
{
    public static Guid Iid { get; } = new("da6fea51-564c-4487-9810-f0d0f9b4e3a5");

    public static ID3D11SamplerState Wrap(nint pointer) => new(pointer);
}
