using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct WireVertex(Vector Position, uint Color)
{
    public const VertexFormat Format = VertexFormat.Xyz | VertexFormat.Diffuse;
}
