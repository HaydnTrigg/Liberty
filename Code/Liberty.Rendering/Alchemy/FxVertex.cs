using System.Runtime.InteropServices;

namespace Liberty.Rendering.Alchemy;

[StructLayout(LayoutKind.Sequential)]
internal struct FxVertex
{
    public float X, Y, Z;

    public uint Color;

    public float U, V;
}
