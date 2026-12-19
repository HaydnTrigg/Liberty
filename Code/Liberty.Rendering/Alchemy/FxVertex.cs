using System.Runtime.InteropServices;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

[StructLayout(LayoutKind.Sequential)]
internal struct FxVertex
{
    public float X, Y, Z;

    public uint Color;

    public float U, V;

    public const VertexFormat Format = VertexFormat.Xyz | VertexFormat.Diffuse | VertexFormat.Texture1;
}
