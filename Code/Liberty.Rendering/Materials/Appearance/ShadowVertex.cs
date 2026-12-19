using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Appearance;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ShadowVertex(Vector Position, uint Color, float U, float V)
{
    public const VertexFormat Format = VertexFormat.Xyz | VertexFormat.Diffuse | VertexFormat.Texture1;
}
