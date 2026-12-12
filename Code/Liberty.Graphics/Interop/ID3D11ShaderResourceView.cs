using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11ShaderResourceView(nint pointer) : ComObject(pointer), IComObject<ID3D11ShaderResourceView>
{
    public static Guid Iid { get; } = new("b0e06fe0-8192-4e1a-b1ca-36d7414710b2");

    public static ID3D11ShaderResourceView Wrap(nint pointer) => new(pointer);
}
