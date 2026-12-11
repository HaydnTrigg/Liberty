using System;
using System.Numerics;

namespace Liberty.Rendering.Materials;

public enum MaterialOptionType : uint
{
    UInt32 = 1,

    Float = 2,

    Float3 = 3,

    Float4 = 4,

    String = 5,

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
}

[Flags]
public enum MaterialOptionFlags : uint
{
    None = 0,

    NotPersisted = 0x00001,

    Required = 0x00004,

    AddressU = 0x20000,

    AddressV = 0x40000,
}

public readonly record struct MaterialOption(MaterialOptionFlags Flags, string Name, string Description, MaterialOptionValue Default, MaterialOptionValue Minimum, MaterialOptionValue Maximum);
