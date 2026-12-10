using System.Numerics;

namespace Liberty.Rendering.Materials;

public enum MaterialOptionType : uint
{
    None = 0,

    UInt32 = 1,

    Float = 2,

    Float3 = 3,

    Float4 = 4,

    String = 5,

    Component = 6,

    TextureName = 7,

    WrapMode = 8,

    AddressMode = 9,

    UInt32Ex = 10,
}

public struct MaterialOptionValue
{
    public MaterialOptionType Type;

    public uint UInt;

    public Vector4 Floats;

    public string? Text;

    public object? Component;
}

public static class MaterialOptionFlags
{
    public const uint NotPersisted = 0x00001;

    public const uint Required = 0x00004;

    public const uint AddressU = 0x20000;

    public const uint AddressV = 0x40000;
}

public readonly record struct MaterialOption(uint Flags, string Name, string Description, MaterialOptionValue Default, MaterialOptionValue Minimum, MaterialOptionValue Maximum);
