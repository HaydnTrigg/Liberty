using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Rendering.Characters;

public struct DfmVertex
{
    public const VertexFormat Format = VertexFormat.Xyz | VertexFormat.Normal | VertexFormat.Texture1;

    public Vector Position;

    public Vector Normal;

    public float U;

    public float V;
}
