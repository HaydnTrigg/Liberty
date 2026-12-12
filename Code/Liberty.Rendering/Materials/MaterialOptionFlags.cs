using System;

namespace Liberty.Rendering.Materials;

[Flags]
public enum MaterialOptionFlags : uint
{
    None = 0,

    NotPersisted = 0x00001,

    Required = 0x00004,

    AddressU = 0x20000,

    AddressV = 0x40000,
}
