using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed class ID3D11VertexShader(nint pointer) : ComObject(pointer), IComObject<ID3D11VertexShader>
{
    public static Guid Iid { get; } = new("3b301d64-d678-4289-8897-22f8928b72f3");

    public static ID3D11VertexShader Wrap(nint pointer) => new(pointer);
}
