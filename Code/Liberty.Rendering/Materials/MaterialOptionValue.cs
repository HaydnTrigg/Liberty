using System.Numerics;

namespace Liberty.Rendering.Materials;

public struct MaterialOptionValue
{
    public MaterialOptionType Type;

    public uint UInt;

    public Vector4 Floats;

    public string? Text;
}
